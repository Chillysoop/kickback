using System;
using UnityEngine;
using static UnityEngine.Input;
using static UnityEngine.KeyCode;
using static UnityEngine.Mathf;

namespace Kickback
{
    // Each peer uses its own camera and pilot artwork. The host orders all commands.
    // One network frame feeds two 120 Hz simulation ticks, in stable slot order.
    public sealed partial class Playground
    {
        SquadNet net;
        bool online,lobby,confirmExit;
        string netError="";
        int chosenWeapon,frameIndex;
        float sendTimer;
        Motor solo;
        class Member
        {
            public Motor body;
            public Arsenal arm;
            public Pilot art;
            public Vector2 prev,dir=Vector2.right;
            public float guard;
            public float down;
            public int hp=6;
            public bool braking;
        }
        readonly Member[] team=new Member[4];
        readonly Motor[] targets=new Motor[4];
        static Color SlotTint(int i)=>Pilot.SlotColor(i);

        void HostRoom()
        {
            netError="";net?.Dispose();
            net=new SquadNet{BuildId=Application.buildGUID};
            net.HostOnline(linkTest&&internetTest?testPin:RoomRelay.NewCode());
            Application.runInBackground=true;
        }
        void JoinOnlineRoom(string raw)
        {
            if(!RoomRelay.TryCode(raw,out var code)){netError="Check the room code.";return;}
            netError="";net?.Dispose();
            net=new SquadNet{BuildId=Application.buildGUID};
            net.JoinOnline(code);
            Application.runInBackground=true;
        }
        void HostLanRoom()
        {
            netError="";
            net?.Dispose();net=new SquadNet{ BuildId=Application.buildGUID, Pin=SquadNet.GeneratePin() };
            if(linkTest)net.HostLoopback(); else net.Host();
            Application.runInBackground=true;
        }
        void JoinRoom(string address,string pin)
        {
            netError="";
            if(string.IsNullOrWhiteSpace(address)||pin==null||pin.Length!=4){netError="Enter an address and four-digit PIN";return;}
            net?.Dispose();net=new SquadNet{BuildId=Application.buildGUID,Pin=pin};
            net.Join(address.Trim());
            Application.runInBackground=true;
        }
        void StartRoom()
        {
            if(net!=null&&net.CanStart)net.StartRound();
        }
        void LeaveRoom()
        {
            ResetPrediction();
            net?.Dispose();net=null;
            online=lobby=confirmExit=false;
            Application.runInBackground=false;
            netError="";
            if(solo!=null)
            {
                for(int i=0;i<4;i++)Drop(i);
                mother.Targets=boss.Targets=drones.Targets=raiders.Targets=null;
                guns.Squad=null;
                motor=solo;solo=null;BindGun(guns,motor);pilot.SetSlot(0);
                ShowMenu();
            }
            else {shiftChoice=1;shiftLatch=-1;}
        }
        void Drop(int i)
        {
            var player=team[i];
            if(player!=null&&player.arm!=guns)Destroy(player.arm.gameObject);
            team[i]=null;targets[i]=null;
        }
        void EnterRound()
        {
            ResetPrediction();
            lobby=false;online=true;confirmExit=false;
            solo=motor;motor=new Motor();
            practice=false;Begin();
            started=true;chosenWeapon=0;frameIndex=0;sendTimer=0;
            Cursor.lockState=linkTest?CursorLockMode.None:CursorLockMode.Confined;
            for(int i=0;i<4;i++)
            {
                if((net.Mask&(1<<i))==0)continue;
                bool self=i==net.Self;
                var root=self?gameObject:new GameObject("Pilot "+(i+1));
                var member=team[i]=new Member {
                    body=self?motor:new Motor(),
                    arm=self?guns:root.AddComponent<Arsenal>(),
                    art=self?pilot:root.AddComponent<Pilot>()
                };
                member.art.SetSlot(i);
                if(!self)member.arm.MatchTuning(guns);
                member.arm.Squad=targets;
                member.arm.Weapon=0;
                member.prev=Home+V(-i*.68f,.05f);
                member.body.Reset(member.prev);
                targets[i]=member.body;
                BindGun(member.arm,member.body);
            }
            mother.Targets=drones.Targets=raiders.Targets=boss.Targets=targets;
            mother.HurtSlot=drones.HurtSlot=raiders.HurtSlot=boss.HurtSlot=DamageSlot;
            if(net.Skyward){Launch(false);return;}
            Snap();
            Notice("SQUAD ONLINE    /    P"+(net.Self+1));
        }
        void DamageSlot(int index,Vector2 incoming)
        {
            if(ascent){FlightHit(index,incoming);return;}
            var player=team[index];
            if(player==null||player.guard>0||complete)return;
            player.guard=.86f;
            player.body.Kick(incoming*3.7f+V(0,1.9f));
            if(index==net.Self)hit=.28f;
            if(--player.hp>0)return;
            player.hp=6;player.guard=2.5f;
            player.body.Reset(checkpoint);
            player.prev=checkpoint;
            player.arm.Clear();
            if(index==net.Self){ ResetPrediction();Snap();Notice("RECOVERED    /    CHECKPOINT"); }
        }
        void OnlineUpdate()
        {
            if(linkTest)DriveConnection();
            if(net!=null)
            {
                net.Poll();
                if(!string.IsNullOrEmpty(net.Error))
                {
                    string error=net.Error;
                    LeaveRoom();lobby=true;netError=error;
                    if(linkTest){Debug.LogError(error);Application.Quit(3);}
                    return;
                }
                if(net.Started&&!online)EnterRound();
            }
            float dt=Min(.1f,Time.unscaledDeltaTime);
            if(!online){Idle(dt);return;}
            if(GetKeyDown(Escape))
            {
                confirmExit=!confirmExit;
                Cursor.visible=confirmExit;
                Cursor.lockState=confirmExit?CursorLockMode.None:CursorLockMode.Confined;
            }
            if(confirmExit&&GetKeyDown(KeyCode.Return)){LeaveRoom();return;}
            if(GetKeyDown(F3))stats=!stats;
            if(GetKeyDown(Alpha1))chosenWeapon=0;
            if(GetKeyDown(Alpha2))chosenWeapon=1;
            if(GetKeyDown(Alpha3))chosenWeapon=2;
            if(GetKeyDown(Q)||mouseScrollDelta.y<0)chosenWeapon=(chosenWeapon+1)%3;
            if(mouseScrollDelta.y>0)chosenWeapon=(chosenWeapon+2)%3;
            reticle=mousePosition;
            shotBuffer|=GetMouseButtonDown(0);
            jumpBuffer|=GetKeyDown(W)||GetKeyDown(UpArrow)||GetKeyDown(KeyCode.Space);
            sendTimer-=dt;lag+=dt;
            const float step=2*Tick;
            if(sendTimer<=0||jumpBuffer||shotBuffer)
            {
                Vector2 pointer=(Vector2)eye.ScreenToWorldPoint(reticle)-(RoomGuest&&poseReady?shownPosition:motor.Pos)-V(0,.12f);
                var command=new Command {
                    Axis=(GetKey(D)||GetKey(RightArrow)?1:0)-(GetKey(A)||GetKey(LeftArrow)?1:0),
                    Aim=pointer.sqrMagnitude<.001f?Vector2.right:pointer.normalized,
                    Weapon=chosenWeapon,
                    JumpPressed=jumpBuffer,JumpHeld=GetKey(KeyCode.Space)||GetKey(W)||GetKey(UpArrow),
                    Jet=GetMouseButton(1)||GetKey(LeftShift)||GetKey(RightShift),
                    Brake=GetKey(S)||GetKey(DownArrow),
                    Fire=GetMouseButton(0),FirePressed=shotBuffer
                };
                if(confirmExit||!Application.isFocused)command=new Command{Aim=aim,Weapon=chosenWeapon};
                if(linkTest)command=TestCommand();
                TrackPrediction(command);
                net.Submit(command);
                jumpBuffer=shotBuffer=false;
                sendTimer=Max(0,sendTimer)+step;
                if(!net.IsHost)sendTimer=step*.65f;
            }
            // Only loopback automation runs faster than real time.
            if(linkTest&&!internetTest&&net.IsHost)lag+=dt*(wholeCourse?2:1);
            int budget=20;
            while(budget-->0 && (net.IsHost?lag>=step:net.Pending>0))
            {
                if(!net.Next(out var frame))break;
                for(int i=0;i<4;i++)
                    if(team[i]!=null&&(net.Mask&(1<<i))==0)Drop(i);
                TeamTick(frame,true);TeamTick(frame,false);
                AcknowledgePrediction(frame[net.Self]);
                frameIndex++;
                net.CheckState(frameIndex,frameIndex%60==0?WorldDigest():0);
                if(linkTest)RecordNetworkTest();
                if(!string.IsNullOrEmpty(net.Error))return;
                lag=Max(0,lag-step);
            }
            lag=Min(lag,.12f);
            var me=team[net.Self];
            health=me.hp;aim=me.dir;brake=me.braking;previous=me.prev;
            float display=Clamp01(lag/(2*Tick));
            float carry=lag;lag=display*Tick;
            for(int i=0;i<4;i++)
            {
                var p=team[i];
                if(p==null||i==net.Self)continue;
                p.art.Pose(p.body,p.down>0?V(0,0):Vector2.Lerp(p.prev,p.body.Pos,display),p.dir,p.arm.Weapon,p.arm.Flash,p.braking,simTime,dt);
            }
            Present(dt);
            lag=carry;
        }
        // Exclude presentation, real time and camera state from the consistency check.
        int WorldDigest()
        {
            int hash=17;
            void Add(int n){unchecked{hash=hash*31+n;}}
            void Scalar(float n)=>Add(RoundToInt(n*1024));
            void Pair(Vector2 p){Scalar(p.x);Scalar(p.y);}
            Add(wave);Add(levelKills);Add(Remaining);Add(ground.Revision);Add(ground.CutHistory);
            Pair(checkpoint);Scalar(boss.Health01);if(boss.Alive)Pair(boss.Pos);
            if(ascent){Scalar(altitude);Add(leg);Add(flightWave);Scalar(launchDelay);Scalar(mother.Health01);if(mother.Alive)Pair(mother.Pos);}
            for(int i=0;i<4;i++)
            {
                var p=team[i];if(p==null)continue;
                Add(i);Add(p.hp);Scalar(p.guard);Scalar(p.down);Pair(p.body.Pos);Pair(p.body.Vel);Scalar(p.body.Fuel);
                Add(p.arm.Weapon);Scalar(p.arm.Cooldown);Add(p.arm.RocketCount);
                if(Remaining>0)Pair(Closest(p.body.Pos));
            }
            return hash;
        }
        void TeamTick(Command[] frame,bool first)
        {
            if(ascent){FlightTick(frame,first);return;}
            simTime+=Tick;hit=Max(0,hit-Tick);flash=Max(0,flash-Tick);clock-=Tick;helpTime-=Tick;
            for(int i=0;i<4;i++)
            {
                var p=team[i];if(p==null)continue;
                var input=frame[i];p.guard-=Tick;
                if(first)p.prev=p.body.Pos;
                p.body.Step(ground,input.Axis,first&&input.JumpPressed,input.JumpHeld,input.Jet,input.Brake,Tick);
                p.dir=input.Aim.sqrMagnitude>.01f?input.Aim:Vector2.right;
                p.braking=input.Brake;
                if(i==0)yard.Step(p.body,Tick);else yard.Bounce(p.body,Tick,i);
            }
            drones.Step(ground,targets[0],Tick);raiders.Step(ground,targets[0],Tick);
            if(bossStarted)boss.Step(ground,targets[0],Tick);
            for(int i=0;i<4;i++)
            {
                var p=team[i];if(p==null)continue;
                p.arm.Weapon=frame[i].Weapon;
                p.arm.Muted=guns.Muted;
                p.arm.Step(ground,p.body,p.dir,frame[i].Fire||(first&&frame[i].FirePressed),Tick);
            }
            Progress();
        }
        void SquadHud()
        {
            if(Event.current.type!=EventType.Repaint)return;
            float y=sh-113;
            for(int i=0;i<4;i++)
            {
                var p=team[i];if(p==null||i==net.Self)continue;
                var c=SlotTint(i);
                SquadUnit(y,i,p.hp);
                y-=29;
                if(p.down>0)continue;
                var q=eye.WorldToViewportPoint(p.body.Pos);
                if(q.x<0||q.x>1||q.y<0||q.y>1)
                {
                    var x=Clamp(q.x*sw,26,sw-26);var v=Clamp((1-q.y)*sh,95,sh-113);
                    if(Abs(v-sh*.5f)<121)x=Max(x,158);
                    Round(x,v,16,ink);Label(x,v,"P"+(i+1),16,c,strong,true);
                }
            }
            if(confirmExit)
            {
                Box(sw*.5f-245,sh*.5f-48,490,96,ink);
                Label(sw*.5f,sh*.5f-18,net.IsHost?"END SESSION FOR EVERYONE?":"LEAVE SQUAD?",26,amber,strong,true);
                Label(sw*.5f,sh*.5f+17,"ENTER    Confirm        ESC    Return to game",17,white,body,true);
            }
        }
    }
}
