using System;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace Kickback
{
    public struct Command
    {
        public float Axis;
        public Vector2 Aim;
        public int Weapon;
        public bool JumpPressed, JumpHeld, Jet, Brake, Fire, FirePressed;
    }

    // Both transports carry an ordered stream. The simulation consumes the exact
    // same single-precision values on every machine, including the host.
    // Callers own one instance per session and drive all state from the game
    // thread. DNS and connect run asynchronously without any game callbacks.
    public sealed class SquadNet : IDisposable
    {
        public const int Port = 47638;
        public string BuildId = "", Pin = "";
        public bool IsOnlineRoom => relay!=null;
        public string RoomCode { get; private set; } = "";
        public float RttSeconds => relay?.RttSeconds ?? 0f;
        public bool IsHost { get; private set; }
        public bool Connected { get; private set; }
        public bool Started { get; private set; }
        public string Error { get; private set; } = "";
        public int Mask { get; private set; }
        public int Self { get; private set; } = -1;
        public int Pending { get; private set; }
        public bool Skyward { get; private set; }
        public int ReadyMask { get; private set; }
        public bool Ready => Connected && (ReadyMask&(1<<Self))!=0;
        public bool CanStart => Connected && IsHost && !Started && Mask!=1 && ReadyMask==Mask;

        // Every packet is 64 bytes: signature, version, kind, mask, seat,
        // 16-bit tick (wraps), and four fixed 14-byte input records.
        const byte Version=3;
        const int Bytes=64, QueueSize=300, CheckInterval=60;
        enum Kind : byte { Challenge=1, Proof, Lobby, Begin, Input, Tick, Pulse, Refused, State, Ready }
        enum Rejection : byte { Full=1, Build, Code }
        static double Now => (double)Stopwatch.GetTimestamp()/Stopwatch.Frequency;
        static readonly Command Idle=new Command { Aim=new Vector2(1,0) };

        sealed class Link
        {
            public readonly Socket socket;
            public readonly int peer;
            public readonly byte[] rx=new byte[Bytes*32], tx;
            public byte[] proof;
            public int used, first, last;
            public bool ready, dead;
            public double received=Now, sent=Now;
            public Link(int id) { peer=id; }
            public Link(Socket s)
            {
                tx=new byte[Bytes*96];
                socket=s;
                s.Blocking=false;
                s.NoDelay=true;
            }
        }

        readonly Link[] links=new Link[4];
        readonly Command[] latest=new Command[4];
        readonly Command[][] frames=new Command[QueueSize][];
        readonly int[] masks=new int[QueueSize];
        // Either the simulation or the host digest can arrive first. The ring
        // spans more frames than the entire client backlog, with absolute keys
        // independent of the low 16 bits used for wire sequencing.
        struct Digest { public int frame, hash; public bool remote; }
        readonly Digest[] digests=new Digest[QueueSize/CheckInterval+2];
        int localCheck, remoteCheck;
        string drift;
        readonly byte[] packet=new byte[Bytes];
        RoomRelay relay;
        Socket listener, connecting;
        IAsyncResult resolving, dialing;
        IPAddress[] addresses;
        byte[] build, key;
        int addressIndex, port, write, read, tick, admitted, lobbyRevision;
        double deadline, attemptEnd;
        bool rosterChanged;

        public static string GeneratePin()
        {
            using var random=RandomNumberGenerator.Create();
            var b=new byte[2];
            int value;
            do {random.GetBytes(b); value=b[0]+(b[1]<<8);} while (value>=60000);
            return (value%10000).ToString("D4",System.Globalization.CultureInfo.InvariantCulture);
        }

        bool Prepare(string room=null)
        {
            Dispose();
            Error="";
            if(room!=null && room.Length==0)
            {
                Error="Enter a room code.";
                return false;
            }
            if (room==null && !string.IsNullOrEmpty(Pin) && (Pin.Length!=4 || Array.Exists(Pin.ToCharArray(), c=>c<'0'||c>'9')))
            {
                Error="Enter a four-digit room code.";
                return false;
            }
            using var hash=SHA256.Create();
            build=hash.ComputeHash(Encoding.UTF8.GetBytes(BuildId ?? ""));
            key=Encoding.UTF8.GetBytes(room ?? (string.IsNullOrEmpty(Pin) ? "-" : Pin));
            for(int i=0;i<4;i++) latest[i]=Idle;
            return true;
        }

        public void Host() => Listen(false);
        public void HostLoopback() => Listen(true);
        public void HostOnline(string code) => OpenRoom(code,true);
        public void JoinOnline(string code) => OpenRoom(code,false);

        void OpenRoom(string code,bool host)
        {
            code=(code??"").Trim();
            if(!Prepare(code))return;
            IsHost=host;
            RoomCode=code;
            deadline=Now+35;
            try {relay=new RoomRelay(code,host);}
            catch(Exception) {Fail("Could not connect to the online room.");}
        }

        bool PollRoom()
        {
            relay.Pump();
            var error=relay.Error;
            if(!string.IsNullOrEmpty(error)){Fail(error);return false;}
            if(!relay.Connected)
            {
                if(Connected || links[0]!=null)Fail("Online room disconnected.");
                else if(Now>deadline)Fail("Online room timed out. Check the code and retry.");
                return false;
            }
            if(!IsHost)
            {
                // Joining the relay does not yet admit the guest to the lobby.
                links[0]??=new Link(0);
                return true;
            }
            if(!Connected) {Self=0;Mask=ReadyMask=1;Connected=true;}
            for(int i=0;i<4;i++)
            {
                int id=relay.TakeOpened();
                if(id<=0)break;
                if(Started || relay.Closed(id)){relay.Close(id);continue;}
                bool known=false;
                for(int seat=1;seat<4;seat++) if(links[seat]?.peer==id)known=true;
                if(!known)Admit(new Link(id));
            }
            return true;
        }

        void Listen(bool local)
        {
            if(!Prepare())return;
            IsHost=true;
            try
            {
                if(!local && Socket.OSSupportsIPv6)
                {
                    try
                    {
                        listener=new Socket(AddressFamily.InterNetworkV6,SocketType.Stream,ProtocolType.Tcp);
                        listener.DualMode=true;
                    }
                    catch (Exception) {Close(listener);listener=null;}
                }
                listener??=new Socket(AddressFamily.InterNetwork,SocketType.Stream,ProtocolType.Tcp);
                var bind=local ? IPAddress.Loopback :
                    listener.AddressFamily==AddressFamily.InterNetworkV6 ? IPAddress.IPv6Any : IPAddress.Any;
                listener.Bind(new IPEndPoint(bind,Port));
                listener.Listen(8);
                listener.Blocking=false;
                Self=0; Mask=ReadyMask=1; Connected=true;
            }
            catch (Exception) {Fail("Cannot open TCP port "+Port+". Close any other host and retry.");}
        }

        public void Join(string address)
        {
            if(!Prepare())return;
            try
            {
                string name=(address??"").Trim(), suffix=null;
                port=Port;
                if(name.StartsWith("[",StringComparison.Ordinal))
                {
                    int end=name.IndexOf(']');
                    if(end<=1)throw new FormatException();
                    if(end+1<name.Length)
                    {
                        if(name[end+1]!=':')throw new FormatException();
                        suffix=name.Substring(end+2);
                    }
                    name=name.Substring(1,end-1);
                }
                else if(name.IndexOf(':')>=0 && name.IndexOf(':')==name.LastIndexOf(':'))
                {
                    int at=name.IndexOf(':');
                    suffix=name.Substring(at+1);
                    name=name.Substring(0,at);
                }
                if(name.Length==0 || name.Length>253 ||
                    (suffix!=null && (!int.TryParse(suffix,out port) || port<1 || port>65535)))
                    throw new FormatException();
                deadline=Now+10;
                if(string.Equals(name,"localhost",StringComparison.OrdinalIgnoreCase))
                    addresses=new[]{IPAddress.Loopback,IPAddress.IPv6Loopback};
                else if(IPAddress.TryParse(name,out var ip)) addresses=new[]{ip};
                else resolving=Dns.BeginGetHostAddresses(name,null,null);
            }
            catch (Exception) {Fail("Enter a host name or IP address, optionally followed by a port.");}
        }

        void Connect()
        {
            if(Now>deadline) {Fail("Connection timed out. Check the address and port.");return;}
            if(resolving!=null)
            {
                if(!resolving.IsCompleted)return;
                try {addresses=Dns.EndGetHostAddresses(resolving);}
                catch (Exception) {Fail("Could not find that host name.");return;}
                resolving=null;
            }
            if(dialing!=null)
            {
                if(!dialing.IsCompleted && Now<attemptEnd)return;
                try
                {
                    if(dialing.IsCompleted)
                    {
                        connecting.EndConnect(dialing);
                        links[0]=new Link(connecting);
                        connecting=null;dialing=null;addresses=null;
                        return;
                    }
                }
                catch (Exception) { /* Try another address if DNS returned several. */ }
                Close(connecting);connecting=null;dialing=null;
            }
            if(addressIndex>=addresses.Length)
            {
                Fail("Could not reach an open lobby. Check the address and port.");
                return;
            }
            try
            {
                var ip=addresses[addressIndex++];
                connecting=new Socket(ip.AddressFamily,SocketType.Stream,ProtocolType.Tcp);
                attemptEnd=addressIndex<addresses.Length ? Now+2.5 : deadline;
                dialing=connecting.BeginConnect(new IPEndPoint(ip,port),null,null);
            }
            catch (Exception) {Close(connecting);connecting=null;}
        }

        void Header(Kind type,int slot=0)
        {
            Array.Clear(packet,0,Bytes);
            packet[0]=(byte)'K'; packet[1]=(byte)'B'; packet[2]=Version; packet[3]=(byte)type;
            packet[4]=(byte)Mask;packet[5]=(byte)slot;
            packet[6]=(byte)(tick&255);packet[7]=(byte)((tick>>8)&255);
        }

        // A per-connection challenge prevents reusing a recorded join request.
        // Direct connections use the PIN. Online rooms use the complete code.
        byte[] Proof(byte[] challenge)
        {
            using var h=new HMACSHA256(key);
            return h.ComputeHash(challenge,8,56);
        }
        static bool Matches(byte[] b,byte[] expected)
        {
            int different=0;
            for(int i=0;i<expected.Length;i++) different|=b[i+8]^expected[i];
            return different==0;
        }

        void Accept()
        {
            for(int n=0;n<4 && listener.Poll(0,SelectMode.SelectRead);n++)
            {
                Socket s=null;
                try
                {
                    s=listener.Accept();
                    Admit(new Link(s));
                }
                catch (SocketException) {Close(s);return;}
            }
        }
        void Admit(Link p)
        {
            int seat=1;
            while(seat<4 && links[seat]!=null)seat++;
            if(seat==4) {Reject(p,Rejection.Full);CloseLink(p);return;}
            Header(Kind.Challenge);
            Buffer.BlockCopy(build,0,packet,8,32);
            var nonce=new byte[24];
            using(var random=RandomNumberGenerator.Create()) random.GetBytes(nonce);
            Buffer.BlockCopy(nonce,0,packet,40,24);
            p.proof=Proof(packet);
            links[seat]=p;
            Send(p);
        }
        void Reject(Link p,Rejection reason)
        {
            Header(Kind.Refused);
            packet[8]=(byte)reason;
            Send(p);
            p.dead=true;
        }

        static bool Waiting(SocketError e) => e==SocketError.WouldBlock || e==SocketError.IOPending ||
            e==SocketError.NoBufferSpaceAvailable || e==SocketError.InProgress;
        static void Flush(Link p)
        {
            if(p.dead || p.first==p.last)return;
            try
            {
                int n=p.socket.Send(p.tx,p.first,p.last-p.first,SocketFlags.None,out var code);
                if(Waiting(code))return;
                if(code!=SocketError.Success || n<=0) {p.dead=true;return;}
                p.first+=n;
                if(p.first==p.last)p.first=p.last=0;
                p.sent=Now;
            }
            catch (SocketException) {p.dead=true;}
        }
        void Send(Link p)
        {
            if(p==null || p.dead)return;
            if(relay!=null)
            {
                if(relay.Send(p.peer,packet,0,Bytes))p.sent=Now;
                else p.dead=true;
                return;
            }
            if(p.last+Bytes>p.tx.Length)
            {
                if(p.first<Bytes){p.dead=true;return;}
                Buffer.BlockCopy(p.tx,p.first,p.tx,0,p.last-p.first);
                p.last-=p.first;p.first=0;
            }
            Buffer.BlockCopy(packet,0,p.tx,p.last,Bytes);
            p.last+=Bytes;
            Flush(p);
        }
        void Broadcast()
        {
            // Only sealed runs have an identical recipient set. Handshake and
            // lobby data always go to an individual transport peer.
            if(relay!=null && Started && Mask!=1 && relay.Send(-1,packet,0,Bytes))
            {
                double sent=Now;
                for(int i=1;i<4;i++) if(links[i]?.ready==true)links[i].sent=sent;
                return;
            }
            for(int i=1;i<4;i++) if(links[i]?.ready==true) Send(links[i]);
        }
        // A ready vote is bound to this choice of starting level. A late
        // message from the previous selection cannot launch a different run.
        public void SetSkyward(bool skyward)
        {
            if(!IsHost || (!Connected && !IsOnlineRoom) || Started || skyward==Skyward)return;
            Skyward=skyward;
            lobbyRevision++;
            ReadyMask=Mask&1;
            Roster();
        }
        public void SetReady(bool ready)
        {
            if(IsHost || !Connected || Started || Ready==ready)return;
            ReadyMask=ready ? ReadyMask|(1<<Self) : ReadyMask&~(1<<Self);
            Header(Kind.Ready,Self);
            packet[8]=(byte)(ready ? 1 : 0);
            PutInt(packet,12,lobbyRevision);
            Send(links[0]);
        }
        void PackRoom()
        {
            packet[8]=(byte)ReadyMask;
            packet[9]=(byte)(Skyward ? 1 : 0);
            PutInt(packet,12,lobbyRevision);
        }
        void Roster()
        {
            rosterChanged=false;
            for(int i=1;i<4;i++)if(links[i]?.ready==true)
            {
                Header(Kind.Lobby,i);
                PackRoom();
                Send(links[i]);
            }
        }

        void Receive(Link p,int seat)
        {
            if(relay!=null)
            {
                int initial=p.used;
                for(int i=0;i<32 && p.used<p.rx.Length;i++)
                {
                    int space=p.rx.Length-p.used;
                    int n=relay.Read(p.peer,p.rx,p.used,space);
                    if(n<0 || n>space){p.dead=true;return;}
                    if(n==0)break;
                    p.used+=n;
                }
                if(initial==p.used){p.dead=relay.Closed(p.peer);return;}
            }
            else try
            {
                if(!p.socket.Poll(0,SelectMode.SelectRead))return;
                int n=p.socket.Receive(p.rx,p.used,p.rx.Length-p.used,SocketFlags.None,out var code);
                if(Waiting(code))return;
                if(code!=SocketError.Success || n<=0){p.dead=true;return;}
                p.used+=n;
            }
            catch(SocketException) {p.dead=true;return;}
            int offset=0;
            while(!p.dead && offset+Bytes<=p.used)
            {
                var data=p.rx;
                if(data[offset]!='K' || data[offset+1]!='B' || data[offset+2]!=Version)
                {
                    if(IsHost)Reject(p,Rejection.Build);
                    else Fail("Different KICKBACK version. Use the same build as the host.");
                    return;
                }
                Kind kind=(Kind)data[offset+3];
                if(IsHost)
                {
                    if(!p.ready && !Started && kind==Kind.Proof)
                    {
                        if(!Matches(data,p.proof)){Reject(p,Rejection.Code);return;}
                        p.ready=true; p.proof=null;
                        Mask|=1<<seat;rosterChanged=true;
                    }
                    else if(p.ready && kind==Kind.Ready && data[offset+8]<=1)
                    {
                        // The connection is authoritative for the seat. Ignore a
                        // late vote racing a launch or a changed destination.
                        if(!Started && GetInt(data,offset+12)==lobbyRevision)
                        {
                            ReadyMask=data[offset+8]!=0 ? ReadyMask|(1<<seat) : ReadyMask&~(1<<seat);
                            rosterChanged=true;
                        }
                    }
                    else if(p.ready && Started && kind==Kind.Input && Decode(data,offset+8,out var input))
                        Merge(seat,input);
                    else if(kind!=Kind.Pulse || !p.ready) p.dead=true;
                }
                else if(!FromHost(p,data,offset,kind))return;
                p.received=Now;
                offset+=Bytes;
            }
            p.used-=offset;
            if(p.used>0)Buffer.BlockCopy(p.rx,offset,p.rx,0,p.used);
        }

        bool FromHost(Link p,byte[] data,int offset,Kind kind)
        {
            int mask=data[offset+4], seat=data[offset+5];
            if(kind==Kind.Refused)
            {
                var why=(Rejection)data[offset+8];
                Fail(why==Rejection.Code ? "Incorrect room code." :
                     why==Rejection.Full ? "The lobby is full." : "Different KICKBACK version.");
                return false;
            }
            if(!p.ready && p.proof==null && kind==Kind.Challenge)
            {
                if(!Matches(data,build)) {Fail("Build mismatch. Use the same KICKBACK build as the host.");return false;}
                p.proof=Proof(data);
                Header(Kind.Proof);
                Buffer.BlockCopy(p.proof,0,packet,8,32);
                Send(p);
                return true;
            }
            if(kind==Kind.Pulse && p.ready)return true;
            if((mask&1)==0 || mask>15) return ProtocolError();
            if(!Started && kind==Kind.Lobby && p.proof!=null && seat>=1 && seat<=3 &&
               (mask&(1<<seat))!=0 && (Self==-1 || Self==seat))
            {
                int ready=data[offset+8], revision=GetInt(data,offset+12);
                if((ready&1)==0 || (ready&~mask)!=0 || data[offset+9]>1 || revision<lobbyRevision)
                    return ProtocolError();
                ReadyMask=ready; Skyward=data[offset+9]==1; lobbyRevision=revision;
                p.ready=true;Connected=true;Self=seat;Mask=admitted=mask;
                return true;
            }
            if(!p.ready || (mask&(1<<Self))==0 || (mask&~admitted)!=0)return ProtocolError();
            if(!Started && kind==Kind.Begin)
            {
                if(GetInt(data,offset+12)!=lobbyRevision || data[offset+9]!=(Skyward?1:0) ||
                   data[offset+8]!=mask)return ProtocolError();
                Started=true;ReadyMask=Mask=admitted=mask;
                return true;
            }
            if(!Started || (tick&65535)!=(data[offset+6]|(data[offset+7]<<8)))
                return ProtocolError();
            if(kind==Kind.State)
            {
                int index=GetInt(data,offset+8);
                if(index!=tick || index<=0 || index%CheckInterval!=0 || index<=remoteCheck || mask!=admitted)
                    return ProtocolError();
                remoteCheck=index;
                Compare(index,GetInt(data,offset+12),true);
                if(drift!=null){Fail(drift);return false;}
                return true;
            }
            if(kind!=Kind.Tick)return ProtocolError();
            if(Pending>=QueueSize){Fail("Fell too far behind the host. Rejoin a new lobby.");return false;}
            var frame=frames[write]??=new Command[4];
            for(int i=0;i<4;i++)
                if(!Decode(data,offset+8+14*i,out frame[i]))return ProtocolError();
            masks[write]=admitted=mask;
            write=(write+1)%QueueSize;Pending++;
            tick++;
            return true;
        }
        bool ProtocolError() {Fail("Invalid game data from host.");return false;}

        void CloseLink(Link link)
        {
            if(link==null)return;
            if(relay!=null)relay.Close(link.peer);
            else Close(link.socket);
        }
        void Drop(int seat)
        {
            CloseLink(links[seat]);
            links[seat]=null;latest[seat]=Idle;
            if((Mask&(1<<seat))!=0)
            {
                Mask&=~(1<<seat);
                ReadyMask&=Mask;
                rosterChanged=!Started;
            }
        }

        public void Poll()
        {
            if(drift!=null){Fail(drift);return;}
            if(relay!=null)
            {
                if(!PollRoom())return;
            }
            else if(!IsHost && links[0]==null)
            {
                if(resolving!=null || addresses!=null)Connect();
                return;
            }
            else if(listener!=null)
            {
                try {Accept();}
                catch (SocketException) {Fail("The lobby listener stopped.");return;}
            }
            for(int i=IsHost?1:0;i<(IsHost?4:1);i++)
            {
                var p=links[i];
                if(p==null)continue;
                if(relay==null)Flush(p);
                if(!p.dead)Receive(p,i);
                if(links[i]!=p)return;
                if(p.dead || Now-p.received>(p.ready || IsOnlineRoom ? 15:6))
                {
                    if(!IsHost){Fail(p.dead ? "Host disconnected." : "Host timed out.");return;}
                    Drop(i);continue;
                }
                if(p.ready && Now-p.sent>1.5)
                {
                    Header(Kind.Pulse);
                    Send(p);
                }
            }
            if(rosterChanged)Roster();
        }

        public void StartRound()
        {
            if(!CanStart)return;
            if(relay!=null)relay.Seal();
            else {Close(listener);listener=null;}
            for(int i=1;i<4;i++) if(links[i]!=null && !links[i].ready)Drop(i);
            Started=true;
            Header(Kind.Begin);PackRoom();Broadcast();
        }

        static void PutInt(byte[] b,int at,int u)
        {
            unchecked {b[at]=(byte)u;b[at+1]=(byte)(u>>8);b[at+2]=(byte)(u>>16);b[at+3]=(byte)(u>>24);}
        }
        static int GetInt(byte[] b,int at) => b[at]|(b[at+1]<<8)|(b[at+2]<<16)|(b[at+3]<<24);
        static void Put(byte[] b,int at,float value) => PutInt(b,at,BitConverter.SingleToInt32Bits(value));
        static float Get(byte[] b,int at) => BitConverter.Int32BitsToSingle(GetInt(b,at));
        void Encode(int at,Command c)
        {
            Put(packet,at,c.Axis);Put(packet,at+4,c.Aim.x);Put(packet,at+8,c.Aim.y);
            packet[at+12]=(byte)c.Weapon;
            packet[at+13]=(byte)((c.JumpPressed?1:0)|(c.JumpHeld?2:0)|(c.Jet?4:0)|(c.Brake?8:0)|
                (c.Fire?16:0)|(c.FirePressed?32:0));
        }
        static bool Decode(byte[] b,int at,out Command c)
        {
            byte f=b[at+13];
            c=new Command {
                Axis=Get(b,at),Aim=new Vector2(Get(b,at+4),Get(b,at+8)),Weapon=b[at+12],
                JumpPressed=(f&1)!=0,JumpHeld=(f&2)!=0,Jet=(f&4)!=0,
                Brake=(f&8)!=0,Fire=(f&16)!=0,FirePressed=(f&32)!=0
            };
            float length=c.Aim.sqrMagnitude;
            return f<64 && c.Weapon<=2 && c.Axis>=-1 && c.Axis<=1 && length>.999f && length<1.001f;
        }
        void Merge(int slot,Command c)
        {
            c.JumpPressed|=latest[slot].JumpPressed;
            c.FirePressed|=latest[slot].FirePressed;
            latest[slot]=c;
        }
        public void Submit(Command command)
        {
            if(!Started)return;
            command.Axis=float.IsNaN(command.Axis) ? 0 : Math.Max(-1f,Math.Min(1f,command.Axis));
            command.Weapon=Math.Max(0,Math.Min(2,command.Weapon));
            float n=command.Aim.sqrMagnitude;
            command.Aim=n>1e-10f && n<1e12f ? command.Aim/(float)Math.Sqrt(n) : Idle.Aim;
            if(IsHost)Merge(0,command);
            else
            {
                Header(Kind.Input,Self);
                Encode(8,command); Send(links[0]);
            }
        }

        // Returned arrays are borrowed from a ring. Consume on this simulation
        // tick, copying first if retaining input history beyond five seconds.
        public bool Next(out Command[] inputs)
        {
            inputs=null;
            if(!Started || drift!=null)return false;
            if(!IsHost)
            {
                if(Pending==0)return false;
                inputs=frames[read];Mask=masks[read];
                ReadyMask&=Mask;
                read=(read+1)%QueueSize;Pending--;
                return true;
            }
            Header(Kind.Tick);
            inputs=frames[write]??=new Command[4];
            for(int i=0;i<4;i++)
            {
                inputs[i]=latest[i];
                Encode(8+14*i,inputs[i]);
                latest[i].JumpPressed=latest[i].FirePressed=false;
            }
            Broadcast();
            write=(write+1)%QueueSize;tick++;
            return true;
        }

        // Called after both physics substeps. Only the host publishes checks.
        // A mismatch closes this guest on Poll, after the simulation has
        // finished using Self and Mask for the current Unity update.
        public void CheckState(int frameIndex,int hash)
        {
            if(!Started || frameIndex%CheckInterval!=0 || frameIndex<=localCheck ||
                frameIndex!=tick-Pending)return;
            localCheck=frameIndex;
            if(!IsHost) {Compare(frameIndex,hash,false);return;}
            Header(Kind.State);
            PutInt(packet,8,frameIndex);
            PutInt(packet,12,hash);
            Broadcast();
        }

        void Compare(int index,int hash,bool remote)
        {
            ref var entry=ref digests[(index/CheckInterval)%digests.Length];
            if(entry.frame==0)
            {
                entry=new Digest {frame=index,hash=hash,remote=remote};
                return;
            }
            if(entry.frame!=index || entry.remote==remote)
                drift="Missing game sync check. Rejoin a new lobby.";
            else if(entry.hash!=hash)
                drift="Out of sync with host at frame "+index+". Rejoin a new lobby.";
            entry=default;
        }

        static void Close(Socket s)
        {
            try {s?.Close();} catch(SocketException) {}
        }
        void Fail(string message) {Dispose();Error=message;}
        public void Dispose()
        {
            if(relay!=null)
            {
                relay.Dispose();
                relay=null;
            }
            else
            {
                Close(listener);Close(connecting);listener=connecting=null;
                for(int i=0;i<links.Length;i++)Close(links[i]?.socket);
            }
            Array.Clear(links,0,links.Length);
            RoomCode="";
            key=null;
            addresses=null;resolving=dialing=null;
            IsHost=Connected=Started=rosterChanged=false;
            Mask=Pending=read=write=tick=addressIndex=admitted=0;
            Skyward=false;ReadyMask=lobbyRevision=0;
            drift=null;localCheck=remoteCheck=0;
            Array.Clear(digests,0,digests.Length);
            Self=-1;
        }
    }
}
