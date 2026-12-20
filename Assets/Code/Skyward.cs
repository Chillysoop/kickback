using UnityEngine;
using static UnityEngine.Mathf;
namespace Kickback
{
    public sealed partial class Playground
    {
        Ground tower,refinery;
        SkyArt skyArt;
        Mothership mother;
        bool ascent,flightWon,guardPost,wipe;
        int leg,flightWave;
        float altitude,launchDelay,takeoff;
        float BottomLine=>altitude-3.125f;
        string FlightZone=>altitude>=260?"ORBIT":altitude>=195?"THE RING":altitude>=130?"EXOSPHERE":altitude>=65?"ICE LINE":"SKYWARD";
        readonly Member[] singleTeam=new Member[1];
        readonly Command[] singleInput=new Command[1];
        Member[] Crew=>online?team:singleTeam;
        bool flightLost=>ascent&&Crew[online?net.Self:0].down>0;
        float retryIn=>flightLost?Crew[online?net.Self:0].down:0;
        void RestartLevel()
        {
            if(ascent)Launch(false);else Begin();
        }

        void Launch(bool carry)
        {
            // The gantry is in the final 36 metres of the refinery.
            if(refinery==null)refinery=ground;
            if(tower==null){tower=new Ground(true);skyArt=new SkyArt(tower);}
            if(!carry)
            {
                levelKills=0;yard.Restore();
                if(refinery.Revision!=0)refinery.Reset();
            }
            tower.LaunchFrom(carry?refinery:null);
            ground=tower;yard.Ascend(ground);
            if(!online)singleTeam[0]=new Member{body=motor,arm=guns,art=pilot};
            ascent=started=true;
            practice=menu=complete=flightWon=bossStarted=false;
            SetPause(false);
            if(linkTest||testing)Cursor.lockState=CursorLockMode.None;
            boss.Clear();raiders.Clear();drones.Idling=false;
            leg=0;helpTime=12;hit=flash=clock=takeoff=0;
            StartLeg();
            Snap();
        }

        void StartLeg()
        {
            drones.Clear();mother.Clear();wipe=guardPost=false;
            altitude=65*leg;flightWave=0;
            checkpoint=V(leg==0?343.75f:342,altitude+4);
            for(int i=0;i<Crew.Length;i++)
            {
                var p=Crew[i];if(p==null)continue;
                Revive(i,checkpoint+V(i==0?0:i==1?-1.6f:i==2?1.6f:-3.2f,0));
            }
            // A little acceleration time before the first ledge enters play.
            launchDelay=leg==0?2.4f:1.15f;
            if(leg==4){mother.Spawn();Notice("MOTHERSHIP",1.45f);}
            else if(leg>0)Notice("RELAUNCH   /   "+FlightZone,1.25f);
        }
        void Revive(int i,Vector2 at)
        {
            var p=Crew[i];p.hp=6;p.down=0;p.guard=2.1f;
            p.body.Reset(p.prev=at);p.arm.Clear();p.dir=Vector2.up;
            if(online)targets[i]=p.body;
            if(!online||i==net.Self){ResetPrediction();previous=renderPos=at;health=6;hit=0;}
        }
        void FlightHit(int i,Vector2 incoming)
        {
            var p=Crew[i];
            if(p==null||p.guard>0||p.down>0||flightWon)return;
            p.guard=.85f;p.body.Kick(incoming*3.4f+V(0,1.45f));
            if(!online||i==net.Self)hit=.26f;
            if(--p.hp<=0)LosePilot(i);
        }
        void LosePilot(int i)
        {
            var p=Crew[i];
            if(p.down>0||flightWon)return;
            p.hp=0;p.down=1.6f;
            p.arm.Clear();p.body.Vel=Vector2.zero;
            if(online)targets[i]=null;
            if(!online||i==net.Self){hit=.36f;health=0;}
        }

        void NextSkyWave()
        {
            if(leg>=4||launchDelay>0)return;
            if(guardPost)
            {
                if(drones.Count>0)return;
                guardPost=false;leg++;flightWave=0;
                checkpoint=V(342,altitude+4);
                foreach(var p in Crew)if(p!=null&&p.down<=0){p.hp=6;p.guard=1.35f;}
                Notice("CLEAR   /   "+FlightZone,1.1f);
                return;
            }
            altitude=Min(65*(leg+1),altitude+(2.48f+leg*.28f)*Tick);
            float rel=altitude-leg*65;
            drones.RetireBelow(BottomLine-.8f);
            if(rel>=65)
            {
                drones.Clear();
                if(leg==3)
                {
                    leg=4;mother.Spawn();checkpoint=V(342,264);
                    foreach(var p in Crew)if(p!=null&&p.down<=0){p.hp=6;p.guard=2;}
                    Notice("MOTHERSHIP",1.5f);
                    return;
                }
                guardPost=true;
                drones.Spawn(V(334,altitude+10),1);
                drones.Spawn(V(350,altitude+10),leg==0?0:2);
                if(leg==2)drones.Spawn(V(342,altitude+12),0);
                Notice("CLEAR THE PATROL",2);
                return;
            }
            if(flightWave>=4||rel<3+flightWave*15)return;
            int n=leg*4+flightWave++;
            float x=342+(n%2==0?1:-1)*(5+n*7%8);
            drones.Spawn(V(x,altitude+16),n%3);
            if((n%3)==1||leg>=2)drones.Spawn(V(684-x,altitude+14),leg==3?1:0);
        }

        void FlightTick(Command[] frame,bool first)
        {
            simTime+=Tick;hit=Max(0,hit-Tick);flash=Max(0,flash-Tick);clock-=Tick;helpTime-=Tick;
            if(flightWon)
            {
                mother.Step(ground,motor,Tick);
                foreach(var pilot in Crew)if(pilot!=null)
                {
                    pilot.prev=pilot.body.Pos;pilot.body.Jetting=false;
                    pilot.arm.Step(ground,pilot.body,pilot.dir,false,Tick);
                }
                return;
            }
            Member buddy=null;
            foreach(var p in Crew)if(p!=null&&p.down<=0){buddy=p;break;}
            if(buddy==null)wipe=true;
            if(wipe)
            {
                bool wait=false;
                foreach(var p in Crew)if(p!=null)
                {
                    p.down=Max(.001f,p.down-Tick);wait|=p.down>.001f;
                }
                if(!wait)StartLeg();
                return;
            }
            launchDelay=Max(0,launchDelay-Tick);
            NextSkyWave();
            for(int i=0;i<Crew.Length;i++)
            {
                var p=Crew[i]; if(p==null)continue;
                if(p.down>0)
                {
                    p.down-=Tick;
                    if(p.down<=0)
                    {
                        if(buddy.down>0)p.down=Tick;
                        else Revive(i,buddy.body.Pos);
                    }
                    continue;
                }
                var input=frame[i];p.guard-=Tick;
                if(first)p.prev=p.body.Pos;
                var b=p.body;
                // Keep the pilot in the visible airspace without adding a solid
                // projectile wall. Ease off thrust before reaching the top.
                bool fly=input.Jet&&b.Pos.y<altitude+14.45f;
                bool hold=input.JumpHeld||input.Jet&&!fly;
                b.Step(ground,input.Axis,first&&input.JumpPressed,hold,fly,input.Brake,Tick);
                float top=altitude+15.72f;
                if(b.Pos.y>top){b.Pos.y=top;b.Vel.y=Min(b.Vel.y,0);}
                if(b.Pos.y<BottomLine){LosePilot(i);continue;}
                p.dir=input.Aim.sqrMagnitude>.01f?input.Aim:Vector2.up;
                p.braking=input.Brake;
            }
            // Upright props and fuel drums at the launch site stay destructible.
            if(altitude<15)yard.Step(Crew[0].body,Tick);
            drones.Step(ground,online?targets[0]:motor,Tick);
            if(leg==4)mother.Step(ground,online?targets[0]:motor,Tick);
            for(int i=0;i<Crew.Length;i++)
            {
                var p=Crew[i];if(p==null||p.down>0)continue;
                p.arm.Weapon=frame[i].Weapon;p.arm.Muted=guns.Muted;
                p.arm.Step(ground,p.body,p.dir,frame[i].Fire||first&&frame[i].FirePressed,Tick);
            }
            if(!online)health=Crew[0].hp;
        }
    }
}
