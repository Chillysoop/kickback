using UnityEngine;
using static UnityEngine.Mathf;

namespace Kickback
{
    // Guest-side presentation only. The command stream, authoritative motors,
    // terrain, damage, equipment and state checks all stay on the host timeline.
    public sealed partial class Playground
    {
        struct Intent
        {
            public Command command;
            public double sent;
        }
        readonly Motor previewBody=new Motor();
        readonly Intent[] pendingMotion=new Intent[192];
        readonly float[] previewWait=new float[3];
        int motionHead,motionCount;
        Command submittedMotion,confirmedMotion;
        Vector2 shownVelocity,shownPosition;
        double confirmedAt,shownAt;
        float previewFlash;
        bool motionReady,poseReady;
        Ground previewField;
        bool RoomGuest => online && net!=null && net.IsOnlineRoom && !net.IsHost;
        bool CanPreview => RoomGuest && !(ascent && (flightLost || flightWon || wipe));

        void ResetPrediction()
        {
            motionReady=poseReady=false;
            motionCount=motionHead=0;
            submittedMotion=confirmedMotion=default;
            previewField=null;
            previewFlash=0;
        }
        static bool SameControls(Command a,Command b) =>
            a.Axis==b.Axis && a.Brake==b.Brake && a.Jet==b.Jet &&
            a.JumpHeld==b.JumpHeld && a.Fire==b.Fire && a.Weapon==b.Weapon;
        Intent MotionAt(int i)=>pendingMotion[(motionHead+i)%pendingMotion.Length];
        void ConsumeMotion(int count)
        {
            motionHead=(motionHead+count)%pendingMotion.Length;
            motionCount-=count;
        }
        double MotionDelay()
        {
            float rtt=net.RttSeconds;
            return rtt>0 ? Clamp(rtt+.012f,.034f,.89f) : .385;
        }
        void TrackPrediction(Command command)
        {
            if(!CanPreview)return;
            if(previewField!=ground)ResetPrediction();
            double now=Time.unscaledTimeAsDouble;
            if(!motionReady)
            {
                previewField=ground;
                motionReady=true;
                confirmedMotion.Aim=submittedMotion.Aim=Vector2.right;
                confirmedAt=now-MotionDelay();
            }
            // Sample every command, including changes in firing direction. The
            // ring is bounded even when the guest temporarily stalls on receive.
            submittedMotion=command;
            if(motionCount==pendingMotion.Length) ConsumeMotion(1);
            pendingMotion[(motionHead+motionCount++)%pendingMotion.Length]=
                new Intent { sent=now, command=command };
        }

        void AcknowledgePrediction(Command echoed)
        {
            if(!motionReady || !CanPreview)return;
            if(previewField!=ground){ResetPrediction();return;}
            double now=Time.unscaledTimeAsDouble;
            double expected=now-MotionDelay()-2.0*Tick*net.Pending;
            // The host merges button edges and repeats held commands. Re-anchor
            // on echoed changes. Repeated identical samples are NOT acknowledgments
            // of every pending keypress, especially when changing direction twice.
            double next=confirmedAt+2.0*Tick;
            bool transition=!SameControls(echoed,confirmedMotion) || echoed.JumpPressed || echoed.FirePressed;
            int match=-1;
            if(transition)
            {
                for(int i=0;i<motionCount;i++)
                {
                    var sample=MotionAt(i);
                    var c=sample.command;
                    if(!SameControls(c,echoed))continue;
                    if(echoed.JumpPressed && !c.JumpPressed && i==0)continue;
                    if(echoed.FirePressed && !c.FirePressed && i==0)continue;
                    match=i;
                    break;
                }
            }
            if(match>=0)
            {
                next=MotionAt(match).sent+2.0*Tick;
                ConsumeMotion(match+1);
            }
            else
            {
                // Track the host clock in whole simulation frames, gently
                // correcting long-term drift without following packet bursts.
                double skew=expected-next;
                if(skew>.052)next+=.002;
                else if(skew<-.052)next-=.002;
            }
            confirmedMotion=echoed;
            confirmedMotion.JumpPressed=confirmedMotion.FirePressed=false;
            while(motionCount>0 && MotionAt(0).sent<=next)
            {
                var item=MotionAt(0);
                var c=item.command;
                if((!SameControls(c,echoed)||c.JumpPressed||c.FirePressed) && item.sent>expected-.16)
                {
                    // Preserve an unseen edge until echoed or superseded.
                    next=item.sent;
                    break;
                }
                ConsumeMotion(1);
            }
            confirmedAt=System.Math.Min(now,next);
        }

        // A small, read-only recoil approximation. It never creates shots,
        // removes ground, touches a cooldown, or fires any gameplay callbacks.
        void PreviewRecoil(Command c)
        {
            int gun=c.Weapon;
            if(!(c.Fire||c.FirePressed) || previewWait[gun]>.00001f)return;
            previewWait[gun]=gun==0?.1f:gun==1?.55f:.825f;
            previewFlash=1;
            var dir=c.Aim.sqrMagnitude>.01f ? c.Aim.normalized : Vector2.right;
            previewBody.Kick(-dir*(gun==0 ? guns.RifleKick : gun==1 ? guns.ScatterKick : guns.LauncherKick));
            // Only predict a rocket blast that cannot leave the barrel. Distant
            // rockets, barrels, enemy hits and pad launches come from the host.
            if(gun==2 && ground.Ray(previewBody.Pos+V(0,.12f),dir,1,.105f,out var hitPoint))
            {
                var delta=previewBody.Pos+V(0,.12f)-hitPoint;
                float range=delta.magnitude;
                previewBody.Kick((range>.0001f?delta/range:Vector2.up)*
                    (guns.BlastKick*InverseLerp(guns.ForceRadius,.93f,range)));
            }
        }

        void ReplayMotion(double now)
        {
            previewBody.CopyFrom(motor);
            previewFlash=guns.Flash;
            previewWait[0]=.1f*(1-guns.Ready(0));
            previewWait[1]=.55f*(1-guns.Ready(1));
            previewWait[2]=.825f*(1-guns.Ready(2));
            Command c=confirmedMotion;
            double t=confirmedAt;
            int index=0;
            // Fixed ticks through the same capsule solver as gameplay. Limit
            // speculative time, particularly during a dropped connection.
            for(int i=0;i<114 && t<now-.000001;i++,t+=Tick)
            {
                bool jump=false,fire=false;
                while(index<motionCount && MotionAt(index).sent<=t+.000001)
                {
                    c=MotionAt(index++).command;
                    jump|=c.JumpPressed;
                    fire|=c.FirePressed;
                }
                float dt=Min(Tick,(float)(now-t));
                bool fly=c.Jet && (!ascent || previewBody.Pos.y<altitude+14.45f);
                var before=previewBody.Pos;
                previewBody.Step(ground,c.Axis,jump,c.JumpHeld||c.Jet&&!fly,fly,c.Brake,dt);
                if(ascent)
                {
                    // A moving camera bound may intersect a ledge. Never push
                    // the presentation capsule into or through it when clamping.
                    float low=BottomLine+.19f, high=altitude+15.72f;
                    if(previewBody.Pos.y>high || previewBody.Pos.y<low)
                    {
                        bool falling=previewBody.Pos.y<low;
                        var edge=V(previewBody.Pos.x,falling?low:high);
                        previewBody.Pos=ClearCorrection(previewBody.Pos,edge)?edge:before;
                        previewBody.Vel.y=falling?0:Min(0,previewBody.Vel.y);
                        if(falling)break; // Death and respawn belong to the host.
                    }
                }
                previewFlash=Max(0,previewFlash-17*dt);
                for(int j=0;j<3;j++)previewWait[j]-=dt;
                c.FirePressed=fire;
                PreviewRecoil(c);
            }
        }

        // Only smooth corrections through clear space. A straight interpolation
        // between two legal positions can otherwise cut through a wall or lip.
        bool ClearCorrection(Vector2 from,Vector2 to)
        {
            int steps=Max(1,CeilToInt((to-from).magnitude/.06f));
            if(steps>144)return false;
            float half=Motor.HalfHeight-Motor.Radius;
            for(int i=1;i<=steps;i++)
            {
                var p=Vector2.Lerp(from,to,(float)i/steps);
                for(int j=-4;j<=4;j++)
                    if(ground.Distance(p+V(0,j*half*.25f))<Motor.Radius-.003f)return false;
            }
            return true;
        }
        Motor PredictDisplay(float dt,ref Vector2 position)
        {
            if(!motionReady)return motor;
            if(!CanPreview || ground!=previewField)
            {
                ResetPrediction();
                return motor;
            }
            double now=Time.unscaledTimeAsDouble;
            ReplayMotion(now);
            var raw=previewBody.Pos;
            var shown=raw;
            if(poseReady && now-shownAt<.126 && dt>0)
            {
                var continued=shownPosition+(shownVelocity+previewBody.Vel)*(.5f*dt);
                var error=continued-raw;
                float miss=error.magnitude;
                if(miss>.045f && miss<8f)
                {
                    var candidate=raw+error*Exp(-dt*(miss>2?17f:12f));
                    if(ClearCorrection(raw,candidate) && ClearCorrection(shownPosition,candidate))
                        shown=candidate;
                }
            }
            shownAt=now;poseReady=true;shownVelocity=previewBody.Vel;
            position=shownPosition=previewBody.Pos=shown;
            return previewBody;
        }

        void PresentPilot(Motor shown,float dt)
        {
            bool guest=ReferenceEquals(shown,previewBody);
            var facing=aim;
            if(guest && !confirmExit && Application.isFocused)
            {
                Vector2 pointer=(Vector2)eye.ScreenToWorldPoint(reticle)-renderPos-V(0,.12f);
                if(pointer.sqrMagnitude>.001f)facing=pointer.normalized;
            }
            pilot.Pose(shown,ascent&&flightLost ? V(0,0) : renderPos,facing,
                guest?chosenWeapon:guns.Weapon,guest?previewFlash:guns.Flash,
                guest?submittedMotion.Brake:brake,simTime,dt);
        }
    }
}
