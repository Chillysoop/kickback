using System;
using System.IO;
using System.Collections;
using UnityEngine;

namespace Kickback
{
    // Optional repeatable integration pass in a real Windows player.
    // Use -rangeCheck to capture frames into the player's persistent data path.
    public sealed partial class Playground
    {
        bool testing;
        string folder;
        int step;
        bool linkTest,testingHost,wholeCourse,skyTest,quick,internetTest,announced;
        int expectedMask;
        float joinAt;
        string testPin;
        void SetupLinkTest()
        {
            var args=Environment.GetCommandLineArgs();
            testingHost=Array.IndexOf(args,"-testHost")>=0;
            linkTest=testingHost||Array.IndexOf(args,"-testGuest")>=0;
            if(!linkTest)return;
            wholeCourse=Array.IndexOf(args,"-testCourse")>=0;
            skyTest=Array.IndexOf(args,"-testSkyward")>=0;
            internetTest=Array.IndexOf(args,"-testInternet")>=0;
            testPin=Environment.GetEnvironmentVariable(internetTest?"KICKBACK_TEST_CODE":"KICKBACK_TEST_PIN");
            if(internetTest&&!RoomRelay.TryCode(testPin,out testPin)){Application.Quit(4);return;}
            if(string.IsNullOrEmpty(testPin)){Application.Quit(4);return;}
            expectedMask=Environment.GetEnvironmentVariable("KICKBACK_TEST_FOUR")=="yes"?15:3;
            AudioListener.volume=0;Application.targetFrameRate=75;
            lobby=true;
            if(internetTest)
            {
                if(testingHost){HostRoom();if(skyTest)net.SetSkyward(true);}
                else JoinOnlineRoom(testPin);
                return;
            }
            if(testingHost)
            {
                net=new SquadNet{ BuildId=Application.buildGUID,Pin=testPin };
                net.HostLoopback();if(skyTest)net.SetSkyward(true);
                Application.runInBackground=true;
                Debug.Log("Link test waiting");
            }
            else if(ParseInvite("127.0.0.1#"+testPin)) JoinRoom(roomAddress,roomPin);
            else Application.Quit(4);
        }
        void DriveConnection()
        {
            if(internetTest&&testingHost&&!announced&&net!=null&&net.Connected)
            {announced=true;Debug.Log("Link test waiting");}
            if(Time.realtimeSinceStartup>(wholeCourse?(internetTest?300:180):48)){Debug.LogError("Link timeout");Application.Quit(5);return;}
            if(!online&&!testingHost&&net!=null&&net.Connected&&!net.Started&&!net.Ready)net.SetReady(true);
            if(!online&&testingHost&&net!=null&&net.Mask==expectedMask&&net.CanStart)
            {
                if(joinAt==0)joinAt=Time.realtimeSinceStartup+.35f;
                if(Time.realtimeSinceStartup>joinAt)StartRoom();
            }
        }
        Command TestCommand()
        {
            var p=motor.Pos;
            if(ascent)return FlightBot(net.Self);
            if(wholeCourse)
            {
                var target=Remaining>0?Closest(p):V(p.x+10,5);
                var shot=(target-p-V(0,.12f)).normalized;
                bool blocked=ground.Ray(p,shot,(p-target).magnitude,.06f,out _);
                return new Command{Aim=shot,Weapon=blocked?2:0,Fire=Remaining>0,
                    Axis=Remaining==0?1:Mathf.Clamp((target.x-p.x)/12,-1,1),
                    Jet=p.y<target.y-1&&motor.Fuel>.04f,JumpPressed=frameIndex%47<2,JumpHeld=true};
            }
            Vector2 dir=Remaining>0?(Closest(p)-p-V(0,.12f)).normalized:Vector2.right;
            if(net.Self==1&&frameIndex<20)dir=Vector2.down;
            return new Command{Aim=dir,Weapon=net.Self==1?2:0,Fire=frameIndex>2,
                Axis=frameIndex<35?0:1,Jet=frameIndex%97<20&&frameIndex>30,JumpPressed=frameIndex%65==55,JumpHeld=true};
        }
        void RecordNetworkTest()
        {
            if(internetTest&&frameIndex==360)Debug.Log("Relay RTT ms "+Mathf.RoundToInt(net.RttSeconds*1000));
            if(wholeCourse)
            {
                if(joinAt>=0 && (frameIndex%600==0||flightWon))
                    Debug.Log("RUN "+frameIndex+" "+levelKills+" "+flightWon+" "+WorldDigest().ToString("X8")+" "+net.Mask);
                if(flightWon && joinAt>=0)joinAt=-frameIndex;
                if(flightWon && frameIndex+joinAt>(testingHost?100:35))Application.Quit();
                return;
            }
            // Exercise a separate encounter without spending several minutes in transit.
            if(frameIndex==239&&skyTest)
            {
                if(!ascent)throw new Exception("Wrong co-op starting level");
                leg=4;StartLeg();Snap();
            }
            if(frameIndex==239&&!skyTest)
            {
                drones.Clear();raiders.Clear();
                wave=Layout.Waves.Length-1;
                ground.Limit=Ground.Length;ready=false;
                checkpoint=V(330,3.2f);
                for(int i=0;i<4;i++)
                {
                    var player=team[i];if(player==null)continue;
                    player.arm.Clear();
                    player.body.Reset(player.prev=checkpoint+V(i*.82f,0));
                }
                Progress();Snap();
            }
            if(frameIndex%60==0 && frameIndex<=420)
            {
                string s="SYNC "+frameIndex+" "+net.Mask+" "+ground.Revision+" "+levelKills+" "+Remaining+" "+WorldDigest().ToString("X8");
                if(boss.Alive)s+=" boss "+boss.Health01.ToString("F4")+" "+boss.Pos.ToString("F4");
                if(mother.Alive)s+=" mothership "+mother.Health01.ToString("F4")+" "+mother.Pos.ToString("F4");
                foreach(var p in team)if(p!=null)s+=" "+p.hp+" "+p.body.Pos.ToString("F4");
                Debug.Log(s);
            }
            if(frameIndex==448 && !testingHost) Application.Quit();
            if(frameIndex==520 && testingHost) Application.Quit();
        }
        void SetupQA()
        {
            var a=Environment.GetCommandLineArgs();
            quick=Array.IndexOf(a,"-quickCheck")>=0;
            testing=quick||Array.IndexOf(a,"-rangeCheck")>=0;
            if(Array.IndexOf(a,"-skyPreview")>=0)StartCoroutine(SkyPreview());
            if(Array.IndexOf(a,"-firstFrame")>=0)StartCoroutine(Preview());
            if(Array.IndexOf(a,"-firstLobby")>=0){lobby=true;StartCoroutine(Preview());}
            if(!testing)return;
            Application.runInBackground=true;AudioListener.volume=0;
            folder=Path.Combine(Environment.GetEnvironmentVariable("KICKBACK_CHECKS")??Application.persistentDataPath,"Checks");
            Directory.CreateDirectory(folder);
        }
        IEnumerator Preview()
        {
            yield return null; // Start has now applied any requested lobby mode.
            if(internetTest)for(int i=0;i<600&&(net==null||!net.Connected);i++)yield return null;
            for(int i=0;i<28;i++)yield return null;
            ScreenCapture.CaptureScreenshot(Path.Combine(Environment.GetEnvironmentVariable("KICKBACK_CHECKS")??Application.persistentDataPath,"FirstFrame.png"));
        }
        IEnumerator Capture(string id)
        {
            yield return new WaitForEndOfFrame();
            var last=RenderTexture.active;
            var rt=RenderTexture.GetTemporary(Screen.width,Screen.height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default,4);
            eye.targetTexture=rt;
            eye.Render();
            var target=RenderTexture.GetTemporary(Screen.width,Screen.height,0,RenderTextureFormat.ARGB32);
            Graphics.Blit(rt,target);
            RenderTexture.active=target;
            var snap=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
            snap.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);
            snap.Apply();
            eye.targetTexture=null;
            RenderTexture.active=last;
            RenderTexture.ReleaseTemporary(target);
            RenderTexture.ReleaseTemporary(rt);
            File.WriteAllBytes(Path.Combine(folder,id+".png"),snap.EncodeToPNG());
            Destroy(snap);
        }
        void TrialFrame()
        {
            step++;
            aim=V(1,.33f).normalized;
            if(step==6)started=true;
            if(step>=6&&step<=155 && drones.Count>0)
              aim=(drones.Nearest(motor.Pos)-motor.Pos-V(0,.12f)).normalized;
            if(step==157)
            {
                Debug.Log("Live fire test. Drones remaining "+drones.Count+" gate at "+ground.Limit);
                SetPause(true);
            }
            if(step==159)SetPause(false);
            if(step==160){practice=true;Begin();started=true;guns.Weapon=2;}
            if(step>=160&&step<=183)aim=Vector2.down;
            if(step==215)
            {
                Debug.Log("Rocket apex "+motor.Pos+"   distance below "+ground.Distance(Home));
                Begin();started=true;guns.Weapon=1;
            }
            if(step==270)
            {
                practice=false;Begin();started=true;
                for(int i=0;i<Layout.Waves.Length;i++)
                {
                    if(wave!=i||Remaining==0||ground.Limit!=(i+1)*36)throw new Exception("Wave lock "+i);
                    ClearPatrol();
                    Progress();
                    if(i==Layout.Waves.Length-1)
                    {
                        if(!boss.Alive)throw new Exception("Boss missing");
                        for(int b=0;b<11;b++)boss.Impact(boss.Pos,2.35f);
                        Progress();
                        if(!complete)throw new Exception("Boss victory did not register");
                    }
                    if(ground.Limit!=Ground.Length)throw new Exception("Progression locked");
                    motor.Reset(V((i+1)*36,18));
                    Progress();
                }
                Debug.Log("Traversal. Kills "+levelKills+" complete "+complete);
                Begin(); started=true; guns.Weapon=2;
            }
            if(step>=285&&step<=307)aim=V(1,.18f).normalized;
            if(step>=311&&step<=321)
            {
                if(step==311){Begin();started=true;}
                if(step>311)
                {
                    ClearPatrol();
                    Progress();
                    if(!complete&&!boss.Alive)
                    {
                        motor.Reset(V((wave+1)*36,15));Progress();
                        motor.Reset(V(wave*36+8,6));Snap();
                    }
                }
                lag=0;cam=V(wave*36+18,5);
            }
            if(step==321){motor.Reset(V(330,3.05f));checkpoint=motor.Pos;immune=100;}
            if(step>=321)
            {
                if(step==460 || step==608)
                {
                    for(int n=0;n<4;n++)boss.Impact(boss.Pos,2.35f);
                }
                aim=(boss.Pos-motor.Pos).normalized;
            }
            if(!paused)
            {
                for(int i=0;i<(step>=321?4:2);i++)Simulate(step>=216&&step<=265?1:0,step==220,step>=220&&step<=246,
                 step>=236&&step<260,false, (step>=6&&step<=155&&drones.Count>0)||step==164||step==243||step==287);
                Present(1/60f);
                reticle=eye.WorldToScreenPoint(motor.Pos+aim*7.8f+V(0,.12f));
            }
            if(step==4||step==8||step==35||step==158||step==170||step==210||step==246||step==295||
                step==302||(step>=311&&step<=320))StartCoroutine(Capture("range-"+step));
            if(step==398||step==539||step==682)StartCoroutine(Capture("range-"+step));
            if(step==700){DriveCourse();Debug.Log("Captures saved "+folder);Application.Quit();}
        }
        void ClearPatrol()
        {
            for(int c=0;c<100&&drones.Count>0;c++)drones.Impact(drones.Nearest(motor.Pos),2.35f);
            for(int c=0;c<100&&raiders.Count>0;c++)raiders.Impact(raiders.Nearest(motor.Pos),2.35f);
            if(drones.Count+raiders.Count>0)throw new Exception("Patrol did not take damage");
        }
        void DriveCourse()
        {
            practice=false;Begin();started=true;
            for(int i=0;i<120*240&&!complete;i++)
            {
                var p=motor.Pos;
                var target=Remaining>0?Closest(p):V(p.x+10,5);
                aim=(target-p-V(0,.12f)).normalized;
                bool blocked=ground.Ray(p,aim,(p-target).magnitude,.06f,out _);
                guns.Weapon=blocked||i%400>306?2:0;
                float axis=Remaining==0?1:Mathf.Clamp((target.x-p.x)/12,-1,1);
                bool boost=p.y<target.y-1&&motor.Fuel>.04f;
                Simulate(axis,i%67==0,i%67<27,boost,false,Remaining>0);
                if(i%1200==0)Debug.Log("Course at "+(i/120)+" s. "+p+"  kills "+levelKills);
            }
            Debug.Log("Course live controller run. Kills "+levelKills+" clear "+complete+" at "+motor.Pos);
        }
    }
}
