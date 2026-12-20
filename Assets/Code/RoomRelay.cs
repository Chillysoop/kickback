using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Kickback
{
    // The public project id is NOT a service credential. Rooms are ephemeral.
    // Each player uses one outbound TLS socket. No inbound listener is opened.
    public sealed class RoomRelay : IDisposable
    {
        const string Project="sp_2c7b26a248407f9d";
        const string Alphabet="ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        const byte Hello=1, Payload=2, Bye=3, Ping=4, Echo=5, Busy=6;
        const int Record=69, Tag=32, Header=8, Block=32;
        static double Now=>(double)Stopwatch.GetTimestamp()/Stopwatch.Frequency;
        readonly object gate=new();
        readonly bool hosting;
        readonly int local;
        readonly byte[] key;
        readonly Uri endpoint;
        readonly ClientWebSocket socket=new();
        readonly CancellationTokenSource stop=new();
        readonly Queue<int> opened=new();
        readonly Dictionary<int,Pipe> pipes=new();
        readonly Queue<byte[]> output=new();
        readonly Queue<string> inbox=new();
        readonly Task runner;
        volatile bool connected,ending,locked;
        volatile float roundTrip;
        volatile string error="";
        public float RttSeconds=>roundTrip;
        public bool Connected=>connected;
        public string Error=>error;
        int host,serial;
        class Pipe
        {
            public string peer;
            public bool closed;
            public int last;
            public readonly Queue<byte> input=new();
        }
#pragma warning disable CS0649
        [Serializable] class Event { public string type,peer_id; public string @event; public Body data; public Peer[] peers; }
        [Serializable] class Body { public string p; }
        [Serializable] class Peer { public string peer_id; }
#pragma warning restore CS0649
        public static string NewCode()
        {
            var b=new byte[10];
            using(var rng=RandomNumberGenerator.Create())rng.GetBytes(b);
            var chars=new char[10];
            for(int i=0;i<10;i++)chars[i]=Alphabet[b[i]&31];
            return new string(chars).Insert(5,"-");
        }
        public static bool TryCode(string raw,out string canonical)
        {
            canonical="";
            if(string.IsNullOrEmpty(raw)||raw.Length>40)return false;
            var s=raw.Trim().ToUpperInvariant().Replace("-","").Replace(" ","");
            if(s.Length!=10)return false;
            for(int i=0;i<s.Length;i++)if(Alphabet.IndexOf(s[i])<0)return false;
            canonical=s.Insert(5,"-");
            return true;
        }
        public RoomRelay(string code,bool isHost)
        {
            if(!TryCode(code,out var invite))throw new ArgumentException("Invalid room code");
            hosting=isHost;
            var seed=new byte[4];
            using(var rng=RandomNumberGenerator.Create())rng.GetBytes(seed);
            local=(BitConverter.ToInt32(seed,0)&0x3fffffff)+1;
            using var sha=SHA256.Create();
            key=sha.ComputeHash(Encoding.ASCII.GetBytes("kickback-packet-v1/"+invite));
            byte[] name=sha.ComputeHash(Encoding.ASCII.GetBytes("kickback-room-v1/"+invite));
            var room=BitConverter.ToString(name,0,15).Replace("-","").ToLowerInvariant();
            endpoint=new Uri("wss://spark.boqsc.eu/api/socket?project="+Project+"&room="+room+"&fmt=j");
            if(!isHost)pipes.Add(0,new Pipe());
            runner=Task.Run(Connect);
        }

        public int TakeOpened(){lock(gate)return opened.Count>0?opened.Dequeue():0;}
        public bool Closed(int id){lock(gate)return !pipes.TryGetValue(id,out var p)||p.closed&&p.input.Count==0;}
        public int Read(int id,byte[] bytes,int offset,int count)
        {
            lock(gate)
            {
                if(!pipes.TryGetValue(id,out var p))return 0;
                int length=Math.Min(count,p.input.Count);
                for(int i=0;i<length;i++)bytes[offset+i]=p.input.Dequeue();
                return length;
            }
        }
        public bool Send(int id,byte[] bytes,int offset,int count)
        {
            if(!connected||ending||count!=64)return false;
            lock(gate)
            {
                if(id!=-1&&(!pipes.TryGetValue(id,out var p)||p.closed))return false;
                return Enqueue(Payload,id,bytes,offset);
            }
        }
        public void Seal(){locked=true;}
        public void Close(int id)
        {
            lock(gate)
            {
                if(!pipes.TryGetValue(id,out var p))return;
                if(!p.closed)Enqueue(Bye,id);
                pipes.Remove(id);
            }
        }
        public void Dispose()
        {
            lock(gate)
            {
                if(ending)return;
                if(connected)Enqueue(Bye,hosting?-1:0);
                ending=true;connected=false;
            }
            if(!stop.IsCancellationRequested)stop.CancelAfter(350);
            // Let the outbound loop flush the leave message, even on app quit.
            try{runner.Wait(475);}catch(AggregateException){}
        }

        static void Put(byte[] b,int at,int n)
        { b[at]=(byte)n;b[at+1]=(byte)(n>>8);b[at+2]=(byte)(n>>16);b[at+3]=(byte)(n>>24); }
        static int Get(byte[] b,int at)=>b[at]|(b[at+1]<<8)|(b[at+2]<<16)|(b[at+3]<<24);
        bool Enqueue(byte kind,int dest,byte[] data=null,int offset=0)
        {
            if(ending)return false;
            if(output.Count>=240){Fail("Room connection stalled. Host a new room.");return false;}
            byte[] record=new byte[Record];
            record[0]=kind;
            Put(record,1,dest);
            if(data!=null)Buffer.BlockCopy(data,offset,record,5,kind==Payload?64:8);
            output.Enqueue(record);
            return true;
        }
        void Fail(string reason)
        {
            if(!ending&&string.IsNullOrEmpty(error))error=reason;
            stop.Cancel();
        }
        async Task Connect()
        {
            try
            {
                stop.CancelAfter(13000);
                await socket.ConnectAsync(endpoint,stop.Token).ConfigureAwait(false);
                if(ending)return;
                var receiving=ReceiveLoop();
                var sending=SendLoop();
                var done=await Task.WhenAny(receiving,sending).ConfigureAwait(false);
                await done.ConfigureAwait(false);
                if(ending)await sending.ConfigureAwait(false);
                if(!ending)Fail("Room connection lost. Host a new room.");
            }
            catch(Exception)
            {
                if(!ending)
                {
                    Fail(connected?"Room connection lost. Host again.":"Cannot reach online rooms. Check internet and retry.");
                }
            }
            finally
            {
                stop.Cancel();
                socket.Dispose();
                connected=false;
            }
        }
        async Task SendLoop()
        {
            double start=Now,nextPing=0;
            using var signer=new HMACSHA256(key);
            while(!stop.IsCancellationRequested)
            {
                byte[] packet=null;
                lock(gate)
                {
                    if(!hosting&&connected&&!ending)
                    {
                        if(host==0 && Now-start>8){Fail("Room not found. Check the code and try again.");return;}
                        if(Now>=nextPing)
                        {
                            if(host==0)Enqueue(Hello,0);
                            else Enqueue(Ping,0,BitConverter.GetBytes(Now));
                            nextPing=Now+(host==0?1:2);
                        }
                    }
                    int n=Math.Min(Block,output.Count);
                    if(n>0)
                    {
                        packet=new byte[Header+n*Record+Tag];
                        Put(packet,0,local);Put(packet,4,++serial);
                        for(int i=0;i<n;i++)Buffer.BlockCopy(output.Dequeue(),0,packet,Header+i*Record,Record);
                    }
                    else if(ending)return;
                }
                if(packet!=null)
                {
                    int length=packet.Length-Tag;
                    Buffer.BlockCopy(signer.ComputeHash(packet,0,length),0,packet,length,Tag);
                    string msg="{\"type\":\"event\",\"event\":\"kb\",\"data\":{\"p\":\""+Convert.ToBase64String(packet)+"\"}}";
                    byte[] json=Encoding.UTF8.GetBytes(msg);
                    await socket.SendAsync(new ArraySegment<byte>(json),WebSocketMessageType.Text,true,stop.Token).ConfigureAwait(false);
                }
                // Coalesce multiple simulation ticks, heartbeats and all guest
                // traffic into a single event. Stay below 480 sends per 10 s.
                await Task.Delay(25,stop.Token).ConfigureAwait(false);
            }
        }
        async Task ReceiveLoop()
        {
            byte[] buf=new byte[16384];
            while(!stop.IsCancellationRequested&&!ending)
            {
                int size=0;
                WebSocketReceiveResult result;
                do
                {
                    if(size==buf.Length){Fail("Unexpected relay response.");return;}
                    result=await socket.ReceiveAsync(new ArraySegment<byte>(buf,size,buf.Length-size),stop.Token).ConfigureAwait(false);
                    if(result.MessageType==WebSocketMessageType.Close)return;
                    size+=result.Count;
                }while(!result.EndOfMessage);
                if(result.MessageType!=WebSocketMessageType.Text)continue;
                lock(gate)
                {
                    if(ending)return;
                    if(inbox.Count>=300){Fail("Online room fell behind. Rejoin the room.");return;}
                    inbox.Enqueue(Encoding.UTF8.GetString(buf,0,size));
                }
            }
        }
        // JsonUtility uses native Unity facilities, including during teardown.
        // Keep it and all game event dispatch on the game thread.
        public void Pump()
        {
            lock(gate)if(ending||inbox.Count==0)return;
            using var verifier=new HMACSHA256(key);
            for(int i=0;i<96;i++)
            {
                string json;
                lock(gate)
                {
                    if(ending||inbox.Count==0)return;
                    json=inbox.Dequeue();
                }
                Event ev;
                try{ev=JsonUtility.FromJson<Event>(json);}catch(ArgumentException){continue;}
                if(ev==null)continue;
                if(ev.type=="ready"&&!ending)
                {
                    stop.CancelAfter(Timeout.Infinite);
                    connected=true;continue;
                }
                if(ev.type=="error"){Fail("Relay declined the connection. Try again.");return;}
                if(ev.type=="presence"&&ev.peers!=null)
                {
                    lock(gate)foreach(var p in pipes.Values)
                        if(p.peer!=null&&!Array.Exists(ev.peers,x=>x?.peer_id==p.peer))p.closed=true;
                    continue;
                }
                if(ev.type!="event"||ev.@event!="kb"||ev.data?.p==null||string.IsNullOrEmpty(ev.peer_id))continue;
                byte[] b;
                try{b=Convert.FromBase64String(ev.data.p);}catch(FormatException){continue;}
                int end=b.Length-Tag;
                if(end<Header+Record||end>Header+Block*Record||(end-Header)%Record!=0)continue;
                var sig=verifier.ComputeHash(b,0,end);
                int diff=0;
                for(int j=0;j<Tag;j++)diff|=sig[j]^b[end+j];
                if(diff!=0)continue;
                int sender=Get(b,0),seq=Get(b,4);
                if(sender<=0||sender==local||seq<1)continue;
                lock(gate)
                {
                    if(ending)return;
                    int id=hosting?sender:0;
                    pipes.TryGetValue(id,out var pipe);
                    if(pipe!=null&&(pipe.closed||seq<=pipe.last||pipe.peer!=null&&pipe.peer!=ev.peer_id))continue;
                    for(int at=Header;at<end;at+=Record)
                    {
                        int to=Get(b,at+1);
                        byte kind=b[at];
                        if(hosting)
                        {
                            if(to!=0)continue;
                            if(kind==Hello&&pipe==null)
                            {
                                if(locked||pipes.Count>=3){Enqueue(Busy,id);continue;}
                                pipe=new Pipe{peer=ev.peer_id};pipes.Add(id,pipe);opened.Enqueue(id);
                            }
                            if(pipe==null)continue;
                            if(kind==Ping)Enqueue(Echo,id,b,at+5);
                        }
                        else
                        {
                            if(to!=local&&to!=-1||host!=0&&host!=sender)continue;
                            if(kind==Busy&&to==local){Fail("Room full or already in play.");return;}
                            if(host==0)
                            {
                                if(to!=local||kind!=Payload)continue;
                                host=sender;pipe.peer=ev.peer_id;
                            }
                            if(kind==Echo)
                            {
                                double elapsed=Now-BitConverter.ToDouble(b,at+5);
                                if(elapsed>0&&elapsed<5)roundTrip=roundTrip==0?(float)elapsed:.7f*roundTrip+.3f*(float)elapsed;
                            }
                        }
                        pipe.last=seq;
                        if(kind==Bye){pipe.closed=true;break;}
                        if(kind!=Payload)continue;
                        if(pipe.input.Count>=64*300){pipe.closed=true;break;}
                        for(int k=at+5;k<at+Record;k++)pipe.input.Enqueue(b[k]);
                    }
                }
            }
        }
    }
}
