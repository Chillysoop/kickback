using System;
using System.Collections.Generic;
using UnityEngine;
using static Kickback.Art;
using static UnityEngine.Mathf;

namespace Kickback
{
    // Ground hunters use the same capsule, fixed-step solver and changing
    // distance field as the player. Their weapons have a visible lock period.
    public sealed class Raiders : MonoBehaviour
    {
        public Action<Vector2> HurtPlayer, Death;
        public Motor[] Targets;
        public Action<int,Vector2> HurtSlot;
        public int Count => pack.Count;

        sealed class Hunter
        {
            public readonly Motor body = new Motor();
            public bool rail, placed, sight;
            public int hp;
            public int target=-1;
            public Vector2 aim = Vector2.left, end, firedFrom, goal;
            public float look = -1, stride, cooldown, charge, dash, flash, hit;
            public float scan, jumpWait, lost, roam, boost;
            public Vector2 Center => body.Pos + V(0, rail ? .07f : -.065f);
            public float Radius => rail ? .755f : .685f;
        }

        struct Spark { public Vector2 p,v; public float life; }
        readonly List<Hunter> pack = new List<Hunter>(8);
        readonly Spark[] sparks = new Spark[192];
        int active;
        float clock;
        const float Range = 22f, Lock = .58f;
        static Vector2 V(float x,float y) => new Vector2(x,y);
        static Vector2 Left(Vector2 v) => V(-v.y,v.x);
        static Vector2 Axis(float a) => V(Cos(a),Sin(a));

        public void Clear()
        {
            pack.Clear();
            active=0; clock=0;
            if (mesh) mesh.Clear();
        }

        public void Spawn(Vector2 pos,int type)
        {
            bool rail=type==1;
            var e=new Hunter {
                rail=rail, hp=rail ? 7 : 4, stride=pack.Count*2.4f,
                cooldown=(rail ? 1.02f : .76f)+pack.Count*.19f
            };
            e.body.Reset(pos);
            e.body.Speed=rail ? 3.45f : 7.65f;
            e.body.JumpHeight=rail ? 3.5f : 4.8f;
            pack.Add(e);
        }

        public Vector2 Nearest(Vector2 playerPos)
        {
            Vector2 target=playerPos;
            float best=float.PositiveInfinity;
            foreach (var e in pack)
            {
                float d=(e.Center-playerPos).sqrMagnitude;
                if (d<best) {target=e.Center; best=d;}
            }
            return target;
        }

        public float PropDistance(Vector2 p,Vector2 dir,float length,float r)
        {
            foreach (var e in pack)
            {
                Vector2 d=e.Center-p;
                float t=Vector2.Dot(d,dir), side=Vector2.Dot(d,Left(dir));
                float radius=e.Radius+r, chord=radius*radius-side*side;
                if (chord<0) continue;
                float half=Sqrt(chord);
                if (t+half>=0) length=Min(length,Max(0,t-half));
            }
            return length;
        }

        void Burst(Vector2 p,int count)
        {
            for (int j=0;j<count && active<sparks.Length;j++)
                sparks[active++]=new Spark {
                    p=p, v=Axis(clock*9+j*2.4f)*(2+j%6)+V(0,2.5f), life=.19f+.05f*(j%6)
                };
        }

        public void Impact(Vector2 point,float radius)
        {
            bool blast=radius>.5f;
            for (int i=pack.Count-1;i>=0;--i)
            {
                var e=pack[i];
                Vector2 offset=e.Center-point;
                float d=offset.magnitude-e.Radius;
                if (d>(blast ? radius : .04f)) continue;
                e.hp-=blast ? CeilToInt(Lerp(13,2,d/radius)) : radius>.16f ? 2 : 1;
                e.hit=.1f;
                e.body.Kick(offset.normalized*(blast ? 8f : 1.55f));
                if (e.hp<=0)
                {
                    pack.RemoveAt(i);
                    Burst(e.Center,22);
                    Death?.Invoke(e.Center);
                }
                else Burst(point,3);
                if (!blast) break;
            }
        }

        // The player may remove the intended landing area before a group enters.
        // Also rescue a hunter sealed off for several seconds by the terrain.
        // Only redeploy onto open ground with a clear approach and a full windup.
        static bool Fits(Ground g,Vector2 p)
        {
            for (int i=-2;i<=2;i++)
                if (g.Distance(p+V(0,i*.18f))<.34f) return false;
            return true;
        }
        void Recover(Hunter e,Ground g,Vector2 player)
        {
            if (!e.placed)
            {
                e.placed=true;
                for (int i=0;i<24;i++)
                {
                    var p=e.body.Pos+V(0,.25f*i);
                    if (!Fits(g,p)) continue;
                    e.body.Reset(p);
                    return;
                }
            }
            e.lost=5f;
            for (int i=0;i<22;i++)
            {
                var p=player+V((i%2==0 ? 1 : -1)*(5f+i*.55f),5.5f);
                if (p.x<1 || p.x>g.Limit-1) continue;
                if (!g.Ray(p,Vector2.down,12f,.37f,out var basePoint)) continue;
                p=basePoint+V(0,.56f);
                var delta=player-p;
                if (!Fits(g,p) || g.Ray(p,delta.normalized,delta.magnitude,.18f,out _)) continue;
                Burst(e.Center,9);
                e.body.Reset(p);
                Burst(p,11);
                e.lost=e.scan=e.charge=e.dash=e.boost=0;
                e.cooldown=1.2f;
                return;
            }
        }

        // Closest point on the player's capsule spine to a finite rail segment.
        static bool Crosses(Vector2 a,Vector2 b,Vector2 player)
        {
            Vector2 d=b-a, to=player-a;
            float spine=Motor.HalfHeight-Motor.Radius;
            float y=Abs(d.x)>.0001f ? d.y*Clamp01(to.x/d.x) : Clamp(to.y,Min(0,d.y),Max(0,d.y));
            to.y+=Clamp(y-to.y,-spine,spine);
            float t=Clamp01(Vector2.Dot(to,d)/Max(.0001f,d.sqrMagnitude));
            return (to-t*d).sqrMagnitude<.38f*.38f;
        }

        void Attack(Hunter e,Ground g,Motor player,float dt)
        {
            e.charge+=dt/(e.rail ? 1.23f : .36f);
            if (e.charge<Lock)
            {
                e.goal=player.Pos;
                if (!e.rail) e.goal.x+=Clamp(player.Vel.x*.1f,-.86f,.86f);
                var to=e.goal-e.Center;
                if (to.sqrMagnitude>.001f) e.aim=to.normalized;
                if (Abs(to.x)>.02f) e.look=Sign(to.x);
            }
            if (e.rail) g.Ray(e.Center,e.aim,Range,.065f,out e.end);
            if (e.charge<1f) return;
            e.charge=0;
            e.cooldown=e.rail ? 1.72f : 1.32f;
            if (e.rail)
            {
                e.flash=.155f;
                e.firedFrom=e.Center;
                e.body.Kick(-e.aim*1.45f);
                Burst(e.end,5);
                int contacts=0;
                for(int i=0;i<(Targets?.Length??1);++i)
                {
                    var other=CombatTargets.Get(Targets,player,i);
                    if(other!=null && Crosses(e.firedFrom,e.end,other.Pos)) contacts|=1<<i;
                }
                CombatTargets.Damage(Targets,contacts,e.aim,HurtPlayer,HurtSlot);
            }
            else
            {
                // Commit to a ballistic leap. A late direction change evades it.
                var delta=e.goal-e.body.Pos;
                float flight=Clamp(Abs(delta.x)/12f,.22f,.52f);
                var launch=V(Clamp(delta.x/flight,-14,14),
                    Clamp(delta.y/flight+.5f*e.body.Gravity*flight,3.8f,18.75f));
                e.body.Kick(launch-e.body.Vel);
                e.dash=flight+.105f;
            }
        }

        void Move(Hunter e,Ground g,Motor player,float dt)
        {
            var m=e.body;
            if (!e.placed || e.lost>6.5f) Recover(e,g,player.Pos);
            e.hit=Max(0,e.hit-dt);
            e.flash=Max(0,e.flash-dt);
            e.cooldown-=dt; e.jumpWait-=dt; e.scan-=dt; e.boost-=dt;
            Vector2 delta=player.Pos-e.Center;
            float gap=delta.magnitude;
            if (e.scan<=0)
            {
                e.sight=gap<Range && !g.Ray(e.Center,delta.normalized,gap,.08f,out _);
                e.scan=.085f;
            }
            e.lost=e.sight || gap>29f ? 0 : e.lost+dt;
            bool leaping=e.dash>0;
            bool canAttack=e.sight && m.Grounded && e.cooldown<=0 &&
                (e.rail ? gap<Range : gap<6.3f && delta.y<3.75f);
            bool brace=!leaping && (canAttack || e.charge>0);
            float axis=0;
            bool jump=false;
            if (!brace && !leaping)
            {
                if (Abs(delta.x)>.1f) e.look=Sign(delta.x);
                if (gap>.001f) e.aim=delta/gap;
                bool chase=!e.sight || gap>(e.rail ? Range-1f : 2f) || delta.y>3.75f && !e.rail;
                if (chase)
                {
                    axis=e.look;
                    // Search sideways for a route if the target is behind a roof.
                    if (!e.sight && Abs(delta.x)<2f)
                    {
                        if (e.roam==0) e.roam=e.look;
                        axis=e.roam;
                    }
                    else if (Abs(delta.x)>4f || e.sight) e.roam=0;
                    if (m.Grounded && e.jumpWait<=0)
                    {
                        var ahead=m.Pos+V(axis*.83f,0);
                        bool wall=g.Distance(ahead)<.33f;
                        bool pit=g.Distance(ahead-Vector2.up)>1.0f;
                        bool freeAbove=g.Distance(m.Pos+V(0,1.25f))>.42f;
                        jump=freeAbove && (wall || delta.y>1.65f || pit && delta.y>-2f || e.lost>1.2f);
                        if (jump)
                        {
                            e.jumpWait=.78f;
                            if (delta.y>4f || e.lost>2.4f) e.boost=.54f;
                        }
                        else if (wall && !freeAbove) e.roam=-axis;
                    }
                }
            }
            if (brace) e.boost=0;
            m.Step(g,axis,jump,true,e.boost>0,brace,dt);
            if (m.Grounded) e.stride+=dt*Abs(m.Vel.x)*3.7f;
            if (brace)
            {
                if (m.Grounded) Attack(e,g,player,dt);
                else e.charge=0;
            }
            if (e.dash>0)
            {
                e.dash-=dt;
                // A leap is committed, but a different player can intercept it.
                float nearest=.98f*.98f;
                int contactSlot=-1;
                for(int i=0;i<(Targets?.Length??1);++i)
                {
                    var other=CombatTargets.Get(Targets,player,i);
                    if(other==null)continue;
                    Vector2 contact=other.Pos-e.Center;
                    contact.y-=Clamp(contact.y,-.36f,.36f);
                    if(contact.sqrMagnitude>=nearest ||
                       g.Ray(e.Center,contact.normalized,contact.magnitude,.03f,out _))continue;
                    nearest=contact.sqrMagnitude;
                    contactSlot=i;
                }
                if (contactSlot>=0)
                {
                    e.dash=0;
                    Burst(e.Center,6);
                    e.body.Kick(V(-e.look*5f,4)-e.body.Vel);
                    CombatTargets.Damage(Targets,1<<contactSlot,V(e.look,.35f),HurtPlayer,HurtSlot);
                }
            }
        }

        public void Step(Ground g,Motor motor,float dt)
        {
            clock+=dt;
            for (int i=pack.Count-1;i>=0 && i<pack.Count;--i)
            {
                var hunter=pack[i];
                int previous=hunter.target;
                var player=CombatTargets.Pick(Targets,motor,hunter.Center,ref hunter.target,hunter.charge>0||hunter.dash>0);
                if(previous!=hunter.target) hunter.scan=hunter.charge=hunter.lost=0;
                if(player!=null) Move(hunter,g,player,dt);
            }
            for (int i=active-1;i>=0;--i)
            {
                ref var s=ref sparks[i];
                s.life-=dt;
                if (s.life<=0) {s=sparks[--active];continue;}
                s.v.y-=21f*dt;
                s.p+=s.v*dt;
            }
        }

        // All walkers and rail trails use one animated mesh and draw call.
        Mesh mesh;
        readonly List<Vector3> vertices=new List<Vector3>(8192);
        readonly List<Color32> colors=new List<Color32>(8192);
        readonly List<int> indices=new List<int>(24576);
        static readonly Color32 Ink=C(0x1d1321), Steel=C(0x504558), Chrome=C(0xbdbbc5),
            Red=C(0xd82c30), Rust=C(0x862032), Amber=C(0xffb52e), White=C(0xfffae8),
            Pink=C(0xff1471), Rim=C(0xff3935,196), Fade=C(0xff4035,46);
        bool outline;
        void Awake()
        {
            var r=Art.Mesh("Ground patrol",15,Art.Material(Texture2D.whiteTexture),out mesh);
            r.transform.SetParent(transform,false);
            mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.MarkDynamic();
        }
        void Vertex(Vector2 p,Color32 tint) { vertices.Add(p);colors.Add(tint); }
        void Triangle(int a,int b,int c) { indices.Add(a);indices.Add(b);indices.Add(c); }
        void Bar(Vector2 a,Vector2 b,float width,Color32 tint)
        {
            Vector2 n=Left(b-a).normalized*(width*.5f);
            int k=vertices.Count;
            Vertex(a+n,tint); Vertex(b+n,tint); Vertex(b-n,tint); Vertex(a-n,tint);
            Triangle(k,k+1,k+2); Triangle(k,k+2,k+3);
        }
        static readonly Vector2[] ring=Ring();
        static Vector2[] Ring()
        {
            var r=new Vector2[16];
            for (int i=0;i<r.Length;i++) r[i]=Axis(i*PI/8);
            return r;
        }
        void Dot(Vector2 p,float size,Color32 tint)
        {
            int k=vertices.Count;
            for (int i=0;i<ring.Length;i++)
            {
                Vertex(p+size*ring[i],tint);
                if (i>1) Triangle(k,k+i-1,k+i);
            }
        }
        void Shell(Vector2 a,Vector2 b,float w)
        {
            if (!outline) {Bar(a,b,w,Ink);return;}
            var v=(b-a).normalized;
            Bar(a-v*.08f,b+v*.08f,w+.16f,Fade);
            Bar(a-v*.04f,b+v*.04f,w+.08f,Rim);
        }
        void Joint(Vector2 p,float r,Color32 tint)
        {
            if (outline) {Dot(p,r+.08f,Fade);Dot(p,r+.04f,Rim);return;}
            Dot(p,r,Ink);Dot(p,r*.77f,tint);Dot(p,r*.33f,Ink);Dot(p+V(0,r*.05f),r*.15f,Chrome);
        }

        void Hound(Hunter e)
        {
            var m=e.body;
            bool leaping=e.dash>0;
            float run=Clamp01(Abs(m.Vel.x)/5);
            Vector2 y=m.Grounded ? m.Normal : Vector2.up;
            Vector2 x=-Left(y)*e.look;
            float bob=.035f*run*Cos(e.stride*2)-.165f*e.charge;
            Vector2 P(float a,float b)=>e.Center+x*a+y*(bob+b);
            var paint=e.hit>0 ? White : Red;
            // Four independently phased legs with folding hocks and steel toes.
            for (int j=0;j<4;j++)
            {
                int s=j%2==0 ? -1 : 1;
                bool front=j>=2;
                float a=e.stride+PI*((j+1)/2);
                var hip=P(.35f*s+(front ? -.05f : .075f),-.02f);
                var knee=hip-x*(s*.115f)+y*(-.225f+Sin(a)*run*.078f);
                var foot=P(.43f*s+(front ? -.04f : .09f)+run*Cos(a)*.23f,
                    -.554f-bob+run*Max(0,Sin(a))*.195f);
                if (!m.Grounded) foot=hip+x*s*(leaping ? .41f : .19f)-y*(leaping ? .22f : .36f);
                Shell(hip,knee,.221f);Shell(knee,foot,.125f); Shell(foot-.078f*x,foot+.15f*x,.127f);
                if (!outline)
                {
                    Bar(hip,knee,.13f,front ? Rust : Steel);
                    Bar(knee,foot,.056f,Chrome);
                    Bar(foot,foot+.095f*x,.055f,front ? Amber : Chrome);
                }
                Joint(knee,.086f,Steel);
            }
            var tip=P(-.93f,.27f+.085f*Sin(e.stride+clock*4));
            Shell(P(-.38f,.07f),tip,.105f);
            Shell(P(-.58f,.065f),P(.474f,.065f),.515f);
            Shell(P(.34f,.19f),P(.78f,.21f),.467f);
            Shell(P(.57f,.055f),P(.94f,.045f),.19f);
            Shell(P(.452f,.33f),P(.335f,.596f),.125f);
            if (!outline)
            {
                Bar(P(-.55f,.139f),tip,.045f,Amber);
                Bar(P(-.516f,.091f),P(.373f,.091f),.315f,Rust);
                Bar(P(-.491f,.167f),P(.35f,.167f),.193f,paint);
                Bar(P(-.44f,.259f),P(.23f,.259f),.039f,Amber);
                for (int k=-1;k<=1;k++) Bar(P(k*.119f,.17f),P(k*.119f-.084f,-.02f),.065f,Ink);
                Bar(P(.349f,.28f),P(.728f,.313f),.155f,paint);
                Bar(P(.46f,.355f),P(.691f,.368f),.034f,Chrome);
                Bar(P(.49f,.145f),P(.745f,.21f),.071f,Pink);
                Bar(P(.56f,.162f),P(.706f,.199f),.041f,White);
                Bar(P(.63f,.036f),P(.86f,.036f),.061f,Chrome);
                if (e.charge>0 || leaping)
                {
                    var eye=P(.668f,.194f);
                    Dot(eye,.32f,C(0xff2453,89));
                    Bar(eye-.12f*x,eye+x*(.21f+.22f*e.charge),.036f,White);
                    if (leaping) Bar(P(-.73f,.1f),P(-1.48f,.1f),.072f,C(0xff8736,165));
                }
            }
            Joint(P(-.363f,.034f),.185f,paint);
            Joint(P(.285f,.02f),.185f,paint);
        }

        void Rail(Hunter e)
        {
            var m=e.body;
            var p=e.Center;
            var y=m.Grounded ? m.Normal : Vector2.up;
            var x=-Left(y);
            var u=e.aim; var v=Left(u)*e.look;
            var paint=e.hit>0 ? White : C(0xe6621b);
            float back=e.flash*.91f;
            var tip=p+u*(1.39f-back);
            for (int k=-1;k<=1;k++)
            {
                float phase=e.stride+k*2.1f;
                float run=Clamp01(Abs(m.Vel.x)/3f);
                var foot=p+x*(k*.543f+.19f*run*Sin(phase))+
                    y*(-.67f+.13f*run*Max(0,Cos(phase))+(m.Grounded ? 0 : .1f));
                var knee=p+x*(k*.424f)-y*.3f;
                Shell(p,knee,.206f);Shell(knee,foot,.168f);Shell(foot-.143f*x,foot+.143f*x,.152f);
                if (outline) continue;
                Bar(p,knee,.122f,Rust);Bar(knee,foot,.071f,Chrome);
                Bar(foot-.092f*x,foot+.092f*x,.062f,Amber);
            }
            Shell(p-u*.615f,p+u*.319f,.743f);
            Shell(p-u*.26f+v*.229f,p-u*.32f+v*.667f,.11f);
            Shell(p,tip,.223f);
            Shell(tip-u*.307f,tip,.349f);
            Shell(p+u*.047f+v*.33f,p+u*.64f+v*.33f,.237f);
            Joint(p,.493f,Steel);
            if (outline) return;
            Bar(p-u*.564f,p+u*.215f,.61f,paint);
            Bar(p-u*.522f+v*.245f,p+u*.14f+v*.245f,.047f,Amber);
            Bar(p,tip-u*.167f,.104f,Chrome);
            Bar(tip-u*.26f,tip-u*.077f,.236f,Steel);
            Bar(tip-u*.145f,tip-u*.095f,.241f,Amber);
            Bar(p+u*.124f+v*.327f,p+u*.545f+v*.327f,.129f,Red);
            Bar(p+u*.539f+v*.327f,p+u*.586f+v*.327f,.14f,White);
            Dot(p-u*.327f+v*.679f,.062f,Sin(clock*10)>0 ? Red : White);
            Dot(p,.386f,Ink);Dot(p,.325f,Rust);Dot(p,.254f,Ink);
            Dot(p,.195f,Pink);Dot(p+u*.056f,.107f,White);
            Dot(p-u*.077f+v*.105f,.035f,White);
            if (e.charge>0)
            {
                var hue=e.charge>=Lock ? Pink : C(0xff6436);
                Dot(tip,.19f+e.charge*.24f,C(0xff1877,72));
                Dot(tip,.08f+.105f*e.charge,hue);
                Dot(tip,.061f+.051f*e.charge,White);
            }
        }

        void LateUpdate()
        {
            vertices.Clear();indices.Clear();colors.Clear();
            foreach (var e in pack)
            {
                if (e.rail && e.charge>0)
                {
                    bool locked=e.charge>=Lock;
                    Bar(e.Center,e.end,locked ? .098f : .046f,C(0xff004a,locked ? (byte)105 : (byte)135));
                    if (locked) Bar(e.Center,e.end,.029f,C(0xffe9d6,202));
                    Dot(e.end,.11f,Pink);Dot(e.end,.055f,White);
                }
                if (e.flash>0)
                {
                    Bar(e.firedFrom,e.end,2.4f*e.flash,C(0xff0a6d,130));
                    Bar(e.firedFrom,e.end,1.57f*e.flash,Pink);
                    Bar(e.firedFrom,e.end,.83f*e.flash,White);
                }
                if (e.body.Jetting) Bar(e.Center-V(0,.34f),e.Center-V(0,1.14f),.12f,Amber);
                outline=true;
                if (e.rail) Rail(e); else Hound(e);
                outline=false;
                if (e.rail) Rail(e); else Hound(e);
            }
            for (int i=0;i<active;i++)
            {
                var s=sparks[i];
                Bar(s.p,s.p-s.v*.046f,Min(.069f,s.life*.57f),i%2==0 ? White : Amber);
            }
            mesh.Clear(false);
            if (vertices.Count==0) return;
            mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetTriangles(indices,0);
        }
    }
}
