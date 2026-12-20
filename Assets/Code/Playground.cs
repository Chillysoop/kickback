using System;
using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Input;
using static UnityEngine.KeyCode;

namespace Kickback
{
    // The world is never torn down between firefights. Defeating a group only
    // removes a limit on camera travel and capsule movement, then arms the next patrol.
    [DefaultExecutionOrder(100)]
    public sealed partial class Playground : MonoBehaviour
    {
        public Motor motor=new();
        const float Tick=1f/120;
        Camera eye;
        Ground ground;
        Arsenal guns;
        Hostiles drones;
        Raiders raiders;
        Gunship boss;
        bool bossStarted,menu;
        int Remaining=>drones.Count+raiders.Count+(boss.Alive||mother.Alive?1:0);
        Vector2 Closest(Vector2 p)
        {
            if(mother.Alive)return mother.Pos;
            if(boss.Alive)return boss.Pos;
            if(raiders.Count==0)return drones.Nearest(p);
            var walker=raiders.Nearest(p);
            if(drones.Count==0)return walker;
            var flyer=drones.Nearest(p);
            return (p-flyer).sqrMagnitude<(p-walker).sqrMagnitude?flyer:walker;
        }
        Pilot pilot;
        Yard yard;
        Vector2 cam,view,previous,renderPos,aim=Vector2.right,reticle;
        Vector2 checkpoint;
        float simTime,lag,hit,immune,flash,clock,helpTime;
        int wave,levelKills,health;
        bool ready,paused,practice,stats,boost,brake,jumpBuffer,shotBuffer,started,complete;
        string message="";
        static readonly Vector2 Home=new(15,3.71f);
        static Vector2 V(float x,float y)=>new(x,y);

        void Start()
        {
            QualitySettings.vSyncCount=0;
            Application.targetFrameRate=144;
            Application.runInBackground=false;
            eye=new GameObject("Tracking camera",typeof(AudioListener),typeof(Camera)).GetComponent<Camera>();
            eye.tag="MainCamera";eye.orthographic=true;eye.allowMSAA=true;
            eye.clearFlags=CameraClearFlags.SolidColor;eye.backgroundColor=new Color(.58f,.88f,.92f);
            ground=new Ground();
            yard=new Yard(ground);
            pilot=GetComponent<Pilot>();guns=GetComponent<Arsenal>();drones=GetComponent<Hostiles>();
            raiders=gameObject.AddComponent<Raiders>();
            boss=gameObject.AddComponent<Gunship>();
            mother=gameObject.AddComponent<Mothership>();
            BindGun(guns,motor);
            boss.HurtPlayer=raiders.HurtPlayer=drones.HurtPlayer=Damage;
            raiders.Death=drones.Death=p=>{levelKills++; flash=.15f;};
            boss.Death=p=>{levelKills++;flash=.3f;guns.Wreck(p);};
            boss.Detonated=p=>guns.ImpactSound(p);
            mother.HurtPlayer=Damage;mother.Detonated=p=>guns.ImpactSound(p);
            mother.Death=p=>{levelKills++;flightWon=complete=true;flash=.55f;guns.Wreck(p);};
            SetupHud();
            SetupQA();
            if(testing) Begin(false); else ShowMenu(false);
            SetupLinkTest();
        }
        void BindGun(Arsenal arm,Motor player)
        {
            arm.PropDistance=(p,d,l,r)=>{
                float t=drones.PropDistance(p,d,yard.Query(p,d,l,r),r);
                t=raiders.PropDistance(p,d,t,r);
                if(ascent)return mother.Alive?mother.PropDistance(p,d,t,r):t;
                return boss.Alive?boss.PropDistance(p,d,t,r):t;
            };
            arm.Impact=(p,r)=>{
                drones.Impact(p,r);raiders.Impact(p,r);
                if(boss.Alive)boss.Impact(p,r);
                if(mother.Alive)mother.Impact(p,r);
                yard.Strike(p,r,player,arm);
            };
        }
        void OnApplicationQuit(){net?.Dispose();}
        void OnDestroy()
        {
            net?.Dispose();
            Cursor.visible=true;Cursor.lockState=CursorLockMode.None;AudioListener.pause=false;
            FreeHud();FreeShiftMenu();(refinery??ground)?.Dispose();tower?.Dispose();skyArt?.Dispose();yard?.Dispose();Art.Dispose();
        }
        void ShowMenu(bool restore=true)
        {
            practice=false;
            Begin(restore);
            menu=true;
            shiftChoice=0;shiftLatch=-1;
            drones.Idling=true;
            ground.Limit=Ground.Length;
            Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
            guns.Weapon=0;
            aim=V(1,.14f).normalized;
            Present(0);
        }
        void ChooseShift(int selection)
        {
            if(selection==2){Application.Quit();return;}
            if(selection==3){lobby=true;netError="";return;}
            if(selection==4){practice=false;Launch(false);return;}
            practice=selection==1;
            Begin(false);
        }
        void Idle(float dt)
        {
            lag+=dt;
            while(lag>=Tick)
            {
                simTime+=Tick; lag-=Tick;
                previous=motor.Pos;
                motor.Step(ground,0,false,false,false,false,Tick);
                drones.Step(ground,motor,Tick);
            }
            aim=V(1,.13f+.09f*Sin(simTime*1.08f)).normalized;
            Present(dt);
        }
        void Begin(bool restore=true)
        {
            if(ascent)
            {
                ascent=false;skyArt.Hide();ground=refinery;yard.Ascend(ground);
                eye.rect=new Rect(0,0,1,1);
            }
            flightWon=false;mother.Clear();takeoff=0;
            menu=false;started=false;brake=false;bossStarted=false;SetPause(false);
            if(restore) {ground.Reset();yard.Restore();}
            ground.Limit=Ground.Length;
            motor.Reset(checkpoint=previous=renderPos=Home);
            guns.Clear();drones.Clear();drones.Idling=false;raiders.Clear();boss.Clear();health=6;
            simTime=hit=lag=immune=flash=clock=0;
            wave=levelKills=0;complete=ready=started=false;
            jumpBuffer=shotBuffer=false;message="";
            if(!practice)Encounter();
            helpTime=9;
            Snap();
        }
        void SetPause(bool state)
        {
            paused=state;
            Cursor.visible=paused;
            Cursor.lockState=paused||testing||!started?CursorLockMode.None:CursorLockMode.Confined;
            AudioListener.pause=paused;
            jumpBuffer=shotBuffer=false;
        }
        void OnApplicationFocus(bool focused)
        {
            if(!focused&&eye&&!testing&&!menu&&!online)SetPause(true);
        }
        void Notice(string msg,float duration=1.6f){message=msg;clock=duration;}
        void Encounter()
        {
            ready=false;
            ground.Limit=Layout.Span*(wave+1);
            var set=Layout.Waves[wave];
            for(int i=0;i<set.Length;i+=3)
            {
                int id=set[i+2];
                if(id<3)drones.Spawn(V(set[i],set[i+1]),id);
                else raiders.Spawn(V(set[i],set[i+1]),id-3);
            }
        }
        void Progress()
        {
            if(practice||ascent)return;
            if(complete){if((takeoff-=Tick)<=0)Launch(true);return;}
            if(!ready && Remaining==0)
            {
                if(wave==Layout.Waves.Length-1&&!bossStarted)
                {
                    bossStarted=true;health=6;immune=2;boss.Spawn();
                    if(online) foreach(var member in team)if(member!=null){member.hp=6;member.guard=2;}
                    Notice("INCOMING    /    GUNSHIP",2);
                    return;
                }
                ready=true;
                ground.Limit=Ground.Length;
                health=Min(6,health+2);
                if(online) foreach(var member in team)if(member!=null)member.hp=Min(6,member.hp+2);
                if(wave==Layout.Waves.Length-1)
                {
                    complete=true;takeoff=2.1f;
                    Notice("CLEAR    /    LIFT OFF",2);
                }
                else Notice("CLEAR     >>     PUSH RIGHT");
            }
            float next=(wave+1)*Layout.Span;
            var leader=online?targets[0]:motor;
            if(online)foreach(var member in targets)if(member!=null&&member.Pos.x>leader.Pos.x)leader=member;
            if(ready&&!complete&&leader.Pos.x>next-3.6f)
            {
                checkpoint=leader.Pos;
                wave++;Encounter();
            }
        }
        void Damage(Vector2 incoming)
        {
            if(ascent){FlightHit(0,incoming);return;}
            if(immune>0||practice||complete||!started)return;
            immune=.86f;hit=.28f;health--;
            motor.Kick(incoming*3.7f+V(0,1.9f));
            if(health<=0)Return("RECOVERED    /    CHECKPOINT");
        }
        void Return(string label)
        {
            motor.Reset(checkpoint);
            health=6;immune=2.5f;hit=0;
            guns.Clear(); Snap();Notice(label);
        }
        void Snap()
        {
            cam=V(motor.Pos.x+3,Max(4.75f,motor.Pos.y+1));
            previous=renderPos=motor.Pos;
            CameraStep(1);
        }
        void CameraStep(float dt)
        {
            if(ascent)
            {
                float fit=(float)Screen.width/Max(1,Screen.height)*9/16;
                float w=Min(1,1/fit), h=Min(1,fit);
                eye.rect=new Rect((1-w)*.5f,(1-h)*.5f,w,h);
                cam=V(342,altitude+7);view=V(36,20.25f);
                eye.orthographicSize=10.125f;
                eye.transform.position=new Vector3(cam.x,cam.y,-10);
                return;
            }
            float ratio=eye.aspect;
            float height=Clamp(36/ratio,18,23.4f);
            if(boss.Alive)
            {
                float distance=Abs(boss.Pos.y-renderPos.y);
                height=Max(height,Lerp(height,Clamp(distance+7,22,29),SmoothStep(0,1,(distance-9)/6)));
            }
            view=V(height*ratio,height);
            eye.orthographicSize=height*.5f;
            float ty=4.36f+Max(0,renderPos.y-7)*.86f+Min(0,renderPos.y-1.25f)*.9f;
            ty+=Clamp(motor.Vel.y*.07f,-1.65f,1.65f);
            float tx=renderPos.x+Clamp(3.6f+motor.Vel.x*.15f,-2,6);
            if(boss.Alive)
            {
                tx=renderPos.x+Clamp((boss.Pos.x-renderPos.x)*.49f,-view.x*.39f,view.x*.39f);
                ty=Lerp(renderPos.y,boss.Pos.y,.53f);
            }
            float right=Min(Ground.Length,ground.Limit+1.35f);
            tx=Clamp(tx,view.x*.5f,Max(view.x*.5f,right-view.x*.5f));
            ty=Clamp(ty,Ground.Bottom+height*.5f,Ground.Top-height*.5f);
            cam.x=Lerp(cam.x,tx,1-Exp(-7*dt));
            cam.y=Lerp(cam.y,ty,1-Exp(-8*dt));
            cam.y=Clamp(cam.y,renderPos.y-view.y*.36f,renderPos.y+view.y*.36f);
            cam.y=Max(cam.y,Ground.Bottom+height*.5f+.15f);
            cam.x=Clamp(cam.x,view.x*.5f,Ground.Length-view.x*.5f);
            float tremor=shakes ? .11f*guns.Shake+.2f*hit : 0;
            Vector2 center=cam+V(Sin(simTime*138),Cos(simTime*203))*tremor;
            eye.transform.position=new Vector3(center.x,center.y,-10);
        }

        void Update()
        {
            if(quick){QuickFrame();return;}
            if(testing){TrialFrame();return;}
            if(GetKeyDown(F11))Screen.fullScreen=!Screen.fullScreen;
            if(GetKeyDown(F12))ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Application.persistentDataPath,"Kickback-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".png"));
            if(!lobby&&GetKeyDown(M))guns.Muted=!guns.Muted;
            if(lobby||online){OnlineUpdate();return;}
            if(menu){ Idle(Min(Time.unscaledDeltaTime,.05f));return; }
            if(GetKeyDown(Escape)||GetKeyDown(F1))SetPause(!paused);
            if(GetKeyDown(F3))stats=!stats;
            if(GetKeyDown(F4)){practice=!practice;Begin();Notice(practice?"FREE PRACTICE":"COMBAT RUN");}
            if(GetKeyDown(R))RestartLevel();
            if(paused)return;
            if(GetKeyDown(T)&&!ascent)Return("CHECKPOINT");
            if(GetKeyDown(Alpha1))guns.Weapon=0;
            if(GetKeyDown(Alpha2))guns.Weapon=1;
            if(GetKeyDown(Alpha3))guns.Weapon=2;
            if(GetKeyDown(Q)||mouseScrollDelta.y<0)guns.Weapon=(guns.Weapon+1)%3;
            if(mouseScrollDelta.y>0)guns.Weapon=(guns.Weapon+2)%3;
            float axis=(GetKey(D)||GetKey(RightArrow)?1:0)-(GetKey(A)||GetKey(LeftArrow)?1:0);
            boost=GetMouseButton(1)||GetKey(LeftShift)||GetKey(RightShift);
            brake=GetKey(S)||GetKey(DownArrow);
            bool hold=GetKey(KeyCode.Space)||GetKey(W)||GetKey(UpArrow);
            bool firing=GetMouseButton(0);
            shotBuffer|=GetMouseButtonDown(0);
            jumpBuffer|=GetKeyDown(W)||GetKeyDown(UpArrow)||GetKeyDown(KeyCode.Space);
            if(!started&&(axis!=0||boost||hold||firing||jumpBuffer||shotBuffer))
            {started=true; Cursor.lockState=CursorLockMode.Confined;}
            reticle=mousePosition;
            if(!started && (reticle.x<18||reticle.y<18||reticle.x>Screen.width-18||reticle.y>Screen.height-18))
                reticle=eye.WorldToScreenPoint(motor.Pos+V(6,2.3f));
            reticle.x=Clamp(reticle.x,18,Screen.width-18);
            reticle.y=Clamp(reticle.y,18,Screen.height-18);
            float dt=Min(.075f,Time.unscaledDeltaTime);
            lag+=dt;
            while(lag>=Tick)
            {
                lag-=Tick;
                Vector2 delta=(Vector2)eye.ScreenToWorldPoint(reticle)-motor.Pos-V(0,.12f);
                if(delta.sqrMagnitude>.001f)aim=delta.normalized;
                Simulate(axis,jumpBuffer,hold,boost,brake,shotBuffer||firing);
                jumpBuffer=shotBuffer=false;
            }
            Present(dt);
        }
        void Simulate(float axis,bool jump,bool hold,bool thrust,bool drop,bool shoot)
        {
            if(ascent)
            {
                singleInput[0]=new Command{Axis=axis,JumpPressed=jump,JumpHeld=hold,Jet=thrust,Brake=drop,
                    Aim=aim,Weapon=guns.Weapon,Fire=shoot};
                FlightTick(singleInput,true);return;
            }
            previous=motor.Pos;
            simTime+=Tick;hit=Max(0,hit-Tick);flash=Max(0,flash-Tick);
            immune-=Tick;clock-=Tick;
            if(started)helpTime-=Tick;
            motor.Step(ground,axis,jump,hold,thrust,drop,Tick);
            yard.Step(motor,Tick);
            if(started)
            {
                drones.Step(ground,motor,Tick);
                raiders.Step(ground,motor,Tick);
                if(bossStarted)boss.Step(ground,motor,Tick);
            }
            guns.Step(ground,motor,aim,shoot,Tick);
            Progress();
        }
        void Present(float dt)
        {
            ground.Flush();
            renderPos=Vector2.Lerp(previous,motor.Pos,lag/Tick);
            Motor shown=PredictDisplay(dt,ref renderPos);
            CameraStep(dt);
            if(!testing&&!menu&&!online)
            {
                Vector2 target=(Vector2)eye.ScreenToWorldPoint(reticle)-renderPos-V(0,.12f);
                if(target.sqrMagnitude>.001f)aim=target.normalized;
            }
            PresentPilot(shown,dt);
            yard.Render(eye.transform.position,view,simTime,motor,!menu&&Remaining>0&&ground.Limit<Ground.Length);
            if(ascent)skyArt.Render(altitude,simTime);
        }
    }
}
