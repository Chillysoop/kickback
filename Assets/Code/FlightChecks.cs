using System;
using System.Collections;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Kickback
{
    public sealed partial class Playground
    {
        Command FlightBot(int slot)
        {
            var p=motor.Pos;
            float x=342+(slot==0?0:slot==1?-7:slot==2?7:3.8f);
            bool bossFight=mother.Alive;
            float goal=altitude+(bossFight?4:guardPost?6:9.8f);
            // Fly through the central route. Shoot openings ahead of the capsule.
            float steer=Clamp((x-p.x)*.82f-motor.Vel.x*.135f,-1,1);
            bool thrust=p.y+motor.Vel.y*.154f<goal;
            Vector2 v=Vector2.up;
            bool obstruction=!bossFight&&!guardPost&&ground.Ray(p,v,8,.59f,out _);
            var dir=obstruction?Vector2.up:(Closest(p)-p-V(0,.12f)).normalized;
            if(Remaining==0)dir=Vector2.up;
            int slotWeapon=0;
            if(obstruction)slotWeapon=guns.Ready(2)>.998f?2:guns.Ready(1)>.995f?1:0;
            if(bossFight)slotWeapon=guns.Ready(1)>.995f?1:0;
            return new Command{Axis=steer,Jet=thrust,JumpHeld=!thrust&&p.y<goal+.9f,
                Aim=dir,Weapon=slotWeapon,Fire=obstruction||Remaining>0};
        }

        // A render-independent, single-process smoke run. The long visual test
        // remains available separately, so normal builds avoid PNG readbacks.
        void QuickFrame()
        {
            try
            {
                if(step++>0)return;
                void Check(bool ok,string reason){if(!ok)throw new Exception(reason);}
                started=true;
                for(int i=0;i<Layout.Waves.Length;i++)
                {
                    Check(wave==i&&Remaining>0&&ground.Limit==36*(i+1),"Broken patrol lock");
                    ClearPatrol();Progress();
                    if(boss.Alive)break;
                    motor.Reset(V((i+1)*36,15));Progress();
                }
                Check(boss.Alive,"No gunship");
                for(int i=0;i<11;i++)boss.Impact(boss.Pos,2.35f);
                ground.Cut(V(342,3),2.1f);
                Progress();
                Check(complete&&levelKills==50,"Wrong refinery result");
                for(int i=0;i<260&&!ascent;i++)Progress();
                Check(ascent&&ground.Distance(V(342,3))>.8f,"Level change lost the crater");
                var start=motor.Pos;
                for(int i=0;i<192;i++)Simulate(0,false,false,true,false,false);
                Check(motor.Fuel==1&&motor.Pos.y>start.y+4,"Unlimited thrust unavailable");
                motor.Reset(V(342,BottomLine-1));
                Simulate(0,false,false,false,false,false);
                Check(flightLost,"Bottom line failed to kill");
                for(int i=0;i<220&&flightLost;i++)Simulate(0,false,false,false,false,false);
                Check(!flightLost&&health==6&&altitude==0,"Failed to relaunch");
                int deaths=0;
                for(int i=0;i<120*190&&!flightWon;i++)
                {
                    bool dead=flightLost;
                    var c=FlightBot(0);
                    guns.Weapon=c.Weapon;aim=c.Aim;
                    Simulate(c.Axis,false,c.JumpHeld,c.Jet,false,c.Fire);
                    if(!dead&&flightLost)deaths++;
                    if(i%1200==0)Debug.Log($"FLIGHT {i/120} s {altitude:F2}m {motor.Pos} kills {levelKills} losses {deaths} HP {health}");
                }
                Check(flightWon&&altitude==260,"Pilot failed to reach orbit");
                Debug.Log("QUICK PASS  /  Refinery to orbit, kill line, restart, unlimited thrust, both bosses. Deaths "+deaths);
                Application.Quit(0);
            }
            catch(Exception e){Debug.LogException(e);Application.Quit(7);}
        }
        IEnumerator SkyPreview()
        {
            yield return null;
            Application.runInBackground=true;AudioListener.volume=0;
            string dest=Environment.GetEnvironmentVariable("KICKBACK_CHECKS")??Application.persistentDataPath;
            Directory.CreateDirectory(dest);
            testing=quick=true;step=1;
            Launch(false);
            foreach(int height in new[]{0,36,93,166,225,260})
            {
                leg=height/65;StartLeg();altitude=height;
                var center=7+altitude;
                if(height>0&&height<260)
                {
                    for(int k=0;k<22;k++)
                    {
                        Vector2 sample=V(342+(k%2==1?1:-1)*k*.62f,center-2);
                        if(ground.Distance(sample)<1)continue;
                        motor.Reset(sample);break;
                    }
                    drones.Spawn(V(334,center+5),1);drones.Spawn(V(352,center+3),2);
                }
                var old=altitude;
                for(int n=0;n<(height==260?389:32);n++)
                {
                    launchDelay=1;
                    aim=(height==260?mother.Pos-motor.Pos:V(1,2)).normalized;
                    guns.Weapon=height==260?0:height==166?1:2;
                    if(height==260&&n==18)for(int j=0;j<5;j++)mother.Impact(mother.Pos,2.35f);
                    Simulate(0,false,true,false,false,height==260?n>348:n==26&&height!=0);
                }
                altitude=old;clock=0;Snap();Present(1f/60);
                reticle=eye.WorldToScreenPoint(motor.Pos+aim*7);
                for(int i=0;i<5;i++)yield return null;
                ScreenCapture.CaptureScreenshot(Path.Combine(dest,"sky-"+height+".png"));
                yield return new WaitForEndOfFrame();yield return null;
            }
            yield return new WaitForSecondsRealtime(.35f);
            Application.Quit();
        }
    }
}
