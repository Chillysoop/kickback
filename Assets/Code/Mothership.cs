using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Kickback
{
    // A mobile star shrine. The eye tracks a target, closes its outer iris
    // during charge, then commits to its firing angle until the next salvo.
    public sealed class Mothership : MonoBehaviour
    {
        public Action<Vector2> HurtPlayer, Death, Detonated;
        public Action<int,Vector2> HurtSlot;
        public Motor[] Targets;
        public bool Alive => health>0;
        public float Health01 => health/maximum;
        public int Phase => Health01>2f/3 ? 1 : Health01>1f/3 ? 2 : 3;
        public Vector2 Pos {get;private set;}
        static Vector2 V(float x,float y) => new Vector2(x,y);
        static Vector2 Unit(float a) => V(Cos(a),Sin(a));
        static Vector2 Side(Vector2 d) => V(-d.y,d.x);
        static Vector2 Turn(Vector2 d,float a) => d*Cos(a)+Side(d)*Sin(a);

        float maximum=225, health, clock, glide, wait, charge, flash, hit, change, wreck;
        int target=-1, sequence, burst, nShots, nSparks;
        Vector2 aim;
        enum Pattern { Fan, Petals, Crossfire, Bloom }
        Pattern pattern;
        struct Shot { public Vector2 p,d; public float age,speed; public bool seed; }
        struct Particle { public Vector2 p,v; public float age,duration,size; public int kind; }
        readonly Shot[] shots = new Shot[256];
        readonly Particle[] sparks = new Particle[384];
        const float EngineX=5.87f;
        Vector2 Engine(int sign) => Pos+V(EngineX*sign,-1.31f);
        // Central reactor, overlapping hull sections and outboard drives. The
        // animated vanes and energy trails are ornamental and have no collision.
        static readonly Vector3[] Hull = {
            new(0,0,2.19f),new(1.81f,.27f,1.58f),new(-1.81f,.27f,1.58f),
            new(3.28f,.17f,1.39f),new(-3.28f,.17f,1.39f),
            new(4.8f,.03f,1.09f),new(-4.8f,.03f,1.09f),
            new(5.87f,-.32f,1.07f),new(-5.87f,-.32f,1.07f),
            new(6.98f,.07f,.79f),new(-6.98f,.07f,.79f),
            new(8.01f,.21f,.55f),new(-8.01f,.21f,.55f),
            new(8.77f,.36f,.39f),new(-8.77f,.36f,.39f)
        };
        public float PropDistance(Vector2 p,Vector2 dir,float length,float r)
        {
            if(!Alive)return length;
            foreach(var h in Hull)
            {
                Vector2 delta=Pos+V(h.x,h.y)-p;
                float along=Vector2.Dot(dir,delta), side=Vector2.Dot(Side(dir),delta);
                float radius=r+h.z;
                if(along < -radius || along > length+radius)continue;
                float chord=radius*radius-side*side;
                if(chord<0)continue;
                float half=Sqrt(chord);
                if(along+half>=0)length=Min(length,Max(0,along-half));
            }
            return length;
        }
        public void Impact(Vector2 point,float radius)
        {
            if(!Alive)return;
            float gap=float.PositiveInfinity;
            foreach(var h in Hull)
                gap=Min(gap,Vector2.Distance(point,Pos+V(h.x,h.y))-h.z);
            bool blast=radius>.5f;
            if(gap>(blast?radius:.045f))return;
            float damage=blast?Lerp(14,2,InverseLerp(.14f,radius,gap)):radius>.16f?1.35f:1f;
            bool core=(point-Pos).sqrMagnitude<2.43f*2.43f;
            int phase=Phase;
            health=Max(0,health-damage*(core?1.5f:1f));
            hit=core?1:.52f;
            Fragments(point,4,.57f);
            if(!Alive)
            {
                nShots=0;
                wreck=2.05f;
                Nova(Pos,3.21f);
                Nova(Engine(-1),1.68f);
                Nova(Engine(1),1.68f);
                Death?.Invoke(Pos);
            }
            else if(Phase!=phase)
            {
                change=1;wait=.68f;burst=0;charge=0;
                pattern=Phase==2?Pattern.Crossfire:Pattern.Bloom;
                Nova(Engine(phase==1?-1:1),.98f);
                Detonated?.Invoke(Pos);
            }
        }
        public void Clear()
        {
            nShots=nSparks=sequence=burst=0;
            health=clock=glide=flash=charge=hit=change=wreck=0;
            target=-1;
            if(mesh)mesh.Clear();
        }
        public void Spawn()
        {
            Clear();
            int size=0;
            if(Targets!=null)foreach(var m in Targets)if(m!=null)size++;
            maximum=health=225+135*Max(0,size-1);
            pattern=Pattern.Fan;
            Pos=V(342,272);
            aim=Vector2.down;
            wait=.93f;
        }
        public void Step(Ground g,Motor motor,float dt)
        {
            if(Alive)
            {
                clock+=dt;glide+=dt*(.45f+.102f*Phase);
                Pos=V(342+5.5f*Sin(glide),272+.58f*Sin(glide*2.17f)+.21f*Sin(clock*2.4f));
                hit=Max(0,hit-10*dt);flash=Max(0,flash-5*dt);change=Max(0,change-dt);
                int old=target;
                var player=CombatTargets.Pick(Targets,motor,Pos,ref target,charge>0||burst>0);
                if(old!=target)charge=0;
                if(player!=null)Attack(player.Pos,dt);
                Advance(motor,dt);
            }
            else if(wreck>0)
            {
                float before=wreck;
                wreck=Max(0,wreck-dt);
                if(before>1.78f && wreck<=1.78f)
                    for(int i=-1;i<=1;i+=2)Nova(Pos+V(i*8.05f,.42f),1.39f);
                if(before>1.47f && wreck<=1.47f)Nova(Pos+V(0,-.81f),2.26f);
            }
            for(int i=nSparks-1;i>=0;i--)
            {
                ref var p=ref sparks[i];
                p.age+=dt;
                if(p.age>p.duration){p=sparks[--nSparks];continue;}
                p.p+=p.v*dt;
                if(p.kind==1)p.v.y-=6*dt;
            }
        }
        void Attack(Vector2 player,float dt)
        {
            wait-=dt;
            if(burst==0)
            {
                if(charge<.58f)aim=(player-Pos).sqrMagnitude>.01f?(player-Pos).normalized:Vector2.down;
                if(wait>0)return;
                charge+=dt/(pattern==Pattern.Bloom?.85f:.73f);
                if(charge<1)return;
                charge=0;
                burst=pattern==Pattern.Bloom?1:pattern==Pattern.Petals?3:2+Phase;
            }
            if(wait>0)return;
            flash=1;
            float spin=sequence%2==0?1:-1;
            switch(pattern)
            {
                case Pattern.Fan:
                    int edges=2+Phase;
                    for(int i=-edges;i<=edges;i++)
                        Launch(Pos,Turn(aim,.183f*i+spin*.067f*(burst-2)),7.35f+.51f*Phase);
                    wait=.337f;
                    break;
                case Pattern.Petals:
                    int count=15+Phase*3;
                    for(int i=0;i<count;i++)
                        Launch(Pos,Turn(aim,2*PI*i/count+spin*(burst-2)*.125f),6.24f+Phase*.49f);
                    wait=.43f;
                    break;
                case Pattern.Crossfire:
                    for(int sign=-1;sign<=1;sign+=2)
                    {
                        var dir=Turn(aim,sign*(-.32f+.153f*(burst-2)));
                        for(int i=-1;i<=1;i++)Launch(Engine(sign),Turn(dir,i*.304f),6.5f+.28f*Phase);
                    }
                    wait=.39f;
                    break;
                case Pattern.Bloom:
                    for(int sign=-1;sign<=1;sign+=2)
                        Launch(Engine(sign),Turn(aim,-sign*.26f),5.37f,true);
                    for(int i=-2;i<=2;i++)Launch(Pos,Turn(aim,i*.21f),8.4f);
                    break;
            }
            if(--burst>0)return;
            wait=1.06f-.21f*Phase;
            sequence++;
            pattern=(sequence%4) switch {
                1=>Pattern.Petals,2=>Pattern.Crossfire,
                3 when Phase>1=>Pattern.Bloom,_=>Pattern.Fan
            };
        }
        void Launch(Vector2 p,Vector2 d,float speed,bool seed=false)
        {
            if(nShots<shots.Length)shots[nShots++]=new Shot{p=p,d=d,speed=speed,seed=seed};
        }
        void Advance(Motor solo,float dt)
        {
            for(int i=nShots-1;i>=0;i--)
            {
                var s=shots[i];
                s.age+=dt;s.p+=s.d*(dt*s.speed);
                if(s.p.x<323.45f||s.p.x>360.55f||s.p.y<256.28f||s.p.y>277.68f||s.age>6)
                {shots[i]=shots[--nShots];continue;}
                // A generous arming window also applies to rings born from pods.
                int touched=s.age<.195f ? 0 : CombatTargets.Hits(Targets,solo,s.p,s.seed?.55f:.435f);
                if(touched!=0)
                {
                    shots[i]=shots[--nShots];
                    Fragments(s.p,6,.4f);
                    CombatTargets.Damage(Targets,touched,s.d,HurtPlayer,HurtSlot);
                    if(!Alive||nShots==0)break;
                }
                else if(s.seed && s.age>1.08f)
                {
                    shots[i]=shots[--nShots];
                    Fragments(s.p,10,.78f);
                    Detonated?.Invoke(s.p);
                    for(int j=0;j<10;j++)Launch(s.p,Turn(s.d,j*PI*.2f),5.68f);
                }
                else shots[i]=s;
            }
        }
        void Add(Vector2 p,Vector2 v,int kind,float life,float size)
        {
            if(nSparks<sparks.Length)
                sparks[nSparks++]=new Particle{p=p,v=v,kind=kind,duration=life,size=size};
        }
        void Fragments(Vector2 p,int count,float size)
        {
            for(int i=0;i<count;i++)
                Add(p,Unit(2.4f*i+clock)*(i%7+4)*size,0,.21f+.017f*(i%6),.08f*size);
        }
        void Nova(Vector2 p,float r)
        {
            Add(p,Vector2.zero,2,.59f,r);
            for(int i=0;i<19;i++)
                Add(p,Unit(i*2.4f)*(3+i%9),1,.67f+.049f*i,r*(.06f+.028f*(i%4)));
            Fragments(p,23,1.5f);
        }

        const int Ink=0x0d0925,Black=0x160f35,Dark=0x352061,Violet=0x8040d8,Lilac=0xd999ff;
        const int Gold=0xffbf43,Sun=0xffffb7,Bronze=0x994423,Silver=0xe2c8ff,White=0xfffefc;
        const int Aqua=0x42fff0,Sea=0x0a81aa,Pink=0xff1469;
        static Color32 C(int rgb,float alpha=1) =>
            new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,(byte)(255*Clamp01(alpha)));
        readonly List<Vector3> points = new(16000);
        readonly List<Color32> colors = new(8192);
        readonly List<int> indices = new(40000);
        readonly Vector2[] ring = new Vector2[32];
        Mesh mesh;
        Vector2 basePoint, axis, normal;
        Vector2 P(float x,float y) => basePoint+axis*x+normal*y;
        Vector2 P(Vector2 p) => P(p.x,p.y);

        void Awake()
        {
            var child=new GameObject("Mothership and plasma");
            child.transform.SetParent(transform,false);
            mesh=new Mesh {name="Mothership",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
            mesh.MarkDynamic();
            child.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=child.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=Art.Material(Texture2D.whiteTexture);
            renderer.sortingOrder=15;
            for(int i=0;i<ring.Length;i++)ring[i]=Unit(i*2*PI/ring.Length);
        }
        void OnDestroy(){ if (mesh) Destroy(mesh); }
        void Vert(Vector2 p,Color32 c) {points.Add(p);colors.Add(c);}
        void Tri(int a,int b,int c){indices.Add(a);indices.Add(b);indices.Add(c);}
        void Quad(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color32 top,Color32 bottom)
        {
            int k=points.Count;
            Vert(a,top);Vert(b,top);Vert(c,bottom);Vert(d,bottom);
            Tri(k,k+1,k+2);Tri(k,k+2,k+3);
        }
        void Line(Vector2 a,Vector2 b,float width,int color,float alpha=1)
        {
            var n=Side((b-a).normalized)*(.5f*width);
            Quad(a+n,b+n,b-n,a-n,C(color,alpha),C(color,alpha));
        }
        void Ellipse(Vector2 p,Vector2 u,Vector2 v,int color,float opacity=1,bool glow=false)
        {
            int k=points.Count;
            Vert(p,C(color,opacity));
            var c=C(color,glow ? 0 : opacity);
            int stride=u.sqrMagnitude<.018f ? 4 : u.sqrMagnitude<.19f ? 2 : 1;
            for(int i=0;i<ring.Length;i+=stride)
            {
                Vert(p+u*ring[i].x+v*ring[i].y,c);
                int j=i/stride;
                Tri(k,k+1+j,k+1+(j+1)%(ring.Length/stride));
            }
        }
        void Dot(Vector2 p,float r,int c,float alpha=1,bool glow=false)
            => Ellipse(p,V(r,0),V(0,r),c,alpha,glow);
        void L(float x,float y,float a,float b,float w,int c,float opacity=1)
            => Line(P(x,y),P(a,b),w,c,opacity);
        void Q(float x,float y,float a,float b,float c,float d,float e,float f,int top,int bottom)
            => Quad(P(x,y),P(a,b),P(c,d),P(e,f),C(top),C(bottom));
        void Panel(Vector2[] shape,int top,int bottom)
        {
            float lo=10, hi=-10;
            foreach(var p in shape){ lo=Min(lo,p.y);hi=Max(hi,p.y); }
            int k=points.Count;
            for(int i=0;i<shape.Length;i++)
            {
                var p=shape[i];
                Vert(P(p),Color32.Lerp(C(bottom),C(top),InverseLerp(lo,hi,p.y)));
                if(i>=2) Tri(k,k+i-1,k+i);
            }
        }
        void Rim(Vector2 a,Vector2 b,float width)
        {
            Line(a,b,width+.2f,0xff2929,.18f);
            Line(a,b,width+.09f,0xff3243,.77f);
            Line(a,b,width,Ink);
        }
        void Rim(Vector2[] shape)
        {
            var a=P(shape[^1]);
            foreach(var point in shape)
            {
                var b=P(point);
                Rim(a,b,.104f);
                Dot(b,.086f,0xff4035,.73f);
                a=b;
            }
        }
        void Stud(float x,float y,float size=.045f)
        {
            Dot(P(x,y),size,Ink);
            Dot(P(x-.005f,y+.009f),size*.56f,Silver);
        }
        void Light(Vector2 p,float r,int color,float intensity)
        {
            Dot(p,r*4.8f,color,.42f*intensity,true);
            Ellipse(p,V(r*3.4f,0),V(0,r*.42f),color,.83f*intensity,true);
            Dot(p,r,color,intensity);Dot(p,r*.53f,White,intensity);
        }

        static readonly Vector2[] Wing={
            V(.13f,1.49f), V(2.46f,1.73f), V(4.96f,1.19f),
            V(7.66f,.88f), V(9.68f,.54f), V(9.26f,.09f),
            V(6.05f,-.91f), V(2.52f,-1.53f), V(.25f,-1.6f)
        };
        static readonly Vector2[] Drive={
            V(4.55f,-.25f),V(7.09f,-.11f),V(6.61f,-1.18f),
            V(6.18f,-1.45f),V(5.34f,-1.45f),V(4.91f,-1.12f)
        };
        static readonly Vector2[] Barb={
            V(1.64f,-.22f),V(3.98f,-.069f),V(3.96f,-1.42f),
            V(3.34f,-2.23f),V(2.14f,-1.75f)
        };

        void Band(Vector2 p,float rx,float ry,float from,float angle,float width,int rgb,float opacity=1)
        {
            int count=Max(2,CeilToInt(Abs(angle)*9));
            float half=.5f*width;
            Vector2 a=p+V((rx+half)*Cos(from),(ry+half)*Sin(from));
            Vector2 b=p+V((rx-half)*Cos(from),(ry-half)*Sin(from));
            var color=C(rgb,opacity);
            for(int i=1;i<=count;i++)
            {
                float t=from+angle*i/count;
                var c=p+V((rx+half)*Cos(t),(ry+half)*Sin(t));
                var d=p+V((rx-half)*Cos(t),(ry-half)*Sin(t));
                Quad(a,c,d,b,color,color);
                a=c;b=d;
            }
        }
        void Fin(float x,float y,float length,float lift,float width)
        {
            var a=P(x,y); var b=P(x+length,y+lift);
            var mid=P(x+.57f*length,y+.23f*lift);
            var toe=mid-normal*width;
            var root=a-normal*width*.57f;
            Rim(a,mid,.118f);Rim(mid,b,.124f);
            Rim(toe,b,.107f);Rim(root,toe,.12f);
            Quad(a,mid,toe,root,C(Lilac),C(Dark));
            Quad(mid,b,b,toe,C(Gold),C(0xee660b));
            Line(mid,b,.072f,Sun);
            Line(a,mid,.047f,Gold);
            Line(mid-normal*.126f,Vector2.Lerp(toe,b,.66f),.096f,Ink);
            Dot(a,.253f,Ink);Dot(a,.177f,Gold);Dot(a,.105f,Dark);
        }
        void Thruster(int sign)
        {
            var p=P(EngineX,-1.37f);
            int flame=Phase==3?0xff72ec:Aqua;
            float lit=(pattern==Pattern.Crossfire||pattern==Pattern.Bloom)?Max(charge,flash):0;
            float plume=.86f+.28f*Sin(18*clock+sign)+.16f*Sin(26*clock)+lit*.61f;
            Ellipse(p,axis*1.55f,normal*2.04f,flame,.38f,true);
            Quad(p-axis*.64f,p+axis*.64f,p+axis*.27f-normal*plume,p-axis*.27f-normal*plume,C(flame,.85f),C(flame,0));
            for(int i=-1;i<=1;i++)
            {
                var a=p+axis*i*.36f;
                Ellipse(a,axis*.151f,normal*plume*(i==0?1:.6f),White,.96f,true);
            }
            Rim(Drive);Panel(Drive,Gold,Bronze);
            Q(4.83f,-.31f,6.94f,-.25f,6.46f,-1.14f,5.09f,-1.14f,Ink,Dark);
            for(int i=-3;i<=3;i++)
            {
                float x=5.78f+.165f*i;
                L(x+.018f*i,-.54f,x,-1.08f,.089f,SteelPurple);
            }
            L(5.22f,-1.23f,6.42f,-1.23f,.15f,Ink);
            L(5.29f,-1.29f,6.41f,-1.29f,.092f,flame);
            Light(p,.142f,.01f<lit?Pink:flame,.8f);
        }
        const int SteelPurple=0x6e55ac;
        void DrawWing(int sign)
        {
            float fold=.37f*Sin(clock*2.1f)+.37f*change+.11f*charge;
            Fin(3.17f,1.13f,2.81f,1.44f+fold,.54f);
            Fin(5.35f,.52f,3.29f,1.47f-fold*.66f,.58f);
            Fin(7.52f,.31f,2.76f,.88f+fold,.31f);
            Thruster(sign);
            Rim(Barb);Panel(Barb,Violet,Ink);
            Q(2.12f,-.88f,3.94f,-.71f,3.37f,-2.098f,2.48f,-1.66f,Dark,0x9454b6);
            L(3.91f,-1.35f,3.39f,-2.119f,.105f,Gold);
            L(3.36f,-2.09f,2.39f,-1.73f,.067f,Bronze);
            for(int i=0;i<3;i++)
                L(2.8f+i*.225f,-1.37f,2.98f+i*.225f,-1.73f,.081f,i==1?Aqua:Sea);
            Rim(Wing);Panel(Wing,0x924aff,0x221043);
            Q(.46f,.22f,9.57f,.54f,6.24f,-.76f,1.9f,-1.451f,0x391f74,Ink);
            Q(.44f,1.39f,2.53f,1.61f,3.69f,.23f,.83f,-.43f,Lilac,Dark);
            Q(2.57f,1.61f,4.92f,1.133f,5.96f,.241f,3.78f,.196f,0xb468ff,0x492090);
            Q(4.98f,1.109f,7.61f,.82f,8.69f,.49f,6.19f,.288f,Lilac,0x5638a4);
            L(2.47f,1.635f,4.96f,1.11f,.104f,Gold);
            L(4.96f,1.112f,7.69f,.797f,.074f,Sun);
            L(7.69f,.81f,9.58f,.522f,.059f,Gold);
            // Concentric shell seams and descending brass blade edges.
            for(int j=0;j<4;j++)
            {
                float x=3.32f+j*1.40f,y=1.355f-j*.193f;
                L(x,y,x+.674f,.29f+j*.049f,.087f,Ink);
                L(x+.059f,y,x+.734f,.315f+j*.049f,.029f,Silver);
            }
            L(1.64f,-.15f,6.14f,.15f,.68f,Ink);
            L(6.05f,.128f,9.139f,.356f,.45f,Ink);
            L(1.64f,.157f,9.32f,.634f,.128f,Gold);
            L(1.73f,.196f,9.32f,.657f,.041f,Sun);
            L(1.69f,-.51f,6.075f,-.154f,.109f,Bronze);
            L(6.075f,-.154f,9.14f,.079f,.068f,Gold);
            for(int j=0;j<18;j++)
            {
                float x=2.21f+j*.378f,y=-.155f+.029f*j;
                float glow=.5f+.5f*Cos(clock*4-j*.68f);
                L(x,y-.088f,x+.105f,y+.113f,.193f,Sea);
                L(x,y-.067f,x+.092f,y+.089f,.113f,Aqua,.52f+glow*.48f);
                if(j%3==0)Light(P(x+.061f,y+.02f),.089f,Aqua,glow);
            }
            for(int j=0;j<6;j++)
            {
                float x=2.28f+j*.34f,y=-1.214f+j*.065f;
                L(x,y,x+.194f,-.559f+j*.029f,.117f,0x7a4bb0);
                L(x+.025f,y,x+.22f,-.559f+j*.029f,.051f,Lilac);
            }
            L(2.21f,-1.414f,4.85f,-1.03f,.079f,Gold);
            Light(P(9.133f,.384f),.13f,Aqua,.94f);
            // Paired moving gyros on the rim.
            var p=P(4.67f,.065f);
            Dot(p,.79f,Ink);Dot(p,.713f,Bronze);Dot(p,.665f,Gold);
            Dot(p,.566f,Dark);Dot(p,.492f,Ink);
            for(int j=0;j<4;j++)
                Band(p,.409f,.409f,sign*clock*2+j*PI*.5f,1.04f,.08f,Gold);
            int glowColor=Phase>=2 && (sign==-1||Phase==3)?0xff6c19:Aqua;
            Light(p,.243f,glowColor,.83f+.17f*Sin(clock*7));
            Stud(7.28f,.689f,.076f); Stud(2.66f,1.27f,.074f);
            if(hit>0)Ellipse(P(4,0),axis*4.9f,normal*2.4f,0xffebdf,.43f*hit,true);
        }

        void Eye()
        {
            var p=Pos;
            float tilt=Sin(clock*1.8f);
            var ir=p+aim*.263f;
            int glow=Phase==1?Aqua:Phase==2?0xffc246:0xff487a;
            Ellipse(p,V(4.38f,0),V(0,3.72f),Violet,.44f,true);
            // Revolving crown, matching keel and a pair of tracking gold collars.
            for(int j=-1;j<=1;j+=2)
            {
                float y=j*.15f*tilt;
                Vector2 tip=p+V(0,j*2.85f+y);
                Quad(p+V(-1.36f,1.42f*j),p+V(1.36f,1.42f*j),tip,tip,C(Bronze),C(Sun));
                Line(p+V(-1.33f,1.42f*j),tip,.07f,Gold);
                Line(p+V(1.33f,1.42f*j),tip,.07f,Gold);
                Light(tip,.091f,glow,1);
            }
            Dot(p,2.28f,0xff344a,.52f);Dot(p,2.204f,Ink);
            for(int i=0;i<18;i++)
            {
                float a=i*PI/9+clock*.23f;
                Band(p,2.073f,2.073f,a,.296f,.18f,i%3==0?Sun:Gold);
                var d=Unit(a+.152f);
                if(i%3==0)
                {
                    var side=Side(d)*.137f;
                    Quad(p+d*1.92f-side,p+d*1.92f+side,p+d*2.45f,p+d*2.45f,C(Bronze),C(Sun));
                }
                else Dot(p+d*2.055f,.044f,Ink);
            }
            Dot(p,1.918f,Violet);Dot(p,1.84f,Black);
            for(int j=0;j<12;j++)
            {
                float a=j*PI/6-clock*.47f;
                var d=Unit(a);var q=Unit(a+.44f);
                float close=1.34f-.368f*charge;
                Quad(p+d*1.795f,p+q*1.795f,p+Turn(q,.257f)*close,p+Turn(d,.257f)*close,
                    C(j%2==0?Lilac:SteelPurple),C(Dark));
                Dot(p+d*1.56f,.041f,Sun);
                Band(p,1.875f,1.875f,a,.255f,.065f,Aqua);
            }
            Dot(p,1.31f-.24f*charge,Gold);Dot(p,1.22f-.24f*charge,Ink);
            Dot(ir,1.123f-.285f*charge,Sea);
            Dot(ir,.989f-.269f*charge,0x061634);
            float pulse=.5f+.5f*Cos(clock*4.38f);
            Dot(ir,1.41f,glow,.74f,true);
            for(int j=0;j<8;j++)
                Band(ir,.85f-.21f*charge,.85f-.21f*charge,clock+j*PI*.25f,.641f,.064f,White);
            Dot(ir,.743f-.199f*charge,glow);
            Dot(ir,.641f-.134f*charge,White,.8f,true);
            Ellipse(ir,V(.274f-.14f*charge,0),V(0,.628f-.13f*charge),Ink);
            Ellipse(ir,V(.081f,0),V(0,.24f+.12f*pulse),White);
            Dot(ir+V(-.32f,.23f),.119f,White);
            Ellipse(ir,V(3.84f,0),V(0,.097f),White,.77f,true);
            if(attackLight>0)Light(ir,.48f,Pink,attackLight);
            if(hit>0)Dot(p,2.91f,Sun,hit*.49f,true);
            if(change>0)Band(p,2+7*(1-change),2+7*(1-change),0,2*PI,.066f,glow,change);
        }
        float attackLight=>Max(charge,flash);

        void Warning(Vector2 p,Vector2 d)
        {
            Light(p,.121f+charge*.17f,Pink,attackLight);
            if(charge<=0)return;
            for(int i=0;i<8;i++)
            {
                var a=p+d*(.57f+i*.63f);
                Line(a,a+d*.315f,.053f,Pink,.64f*charge);
            }
            for(int j=0;j<4;j++)
            {
                float a=clock*5+j*PI*.5f;
                float r=1.06f-.72f*charge;
                Band(p,r,r,a,1.08f,.051f,White,charge);
            }
        }
        void DrawShot(Shot s)
        {
            var p=s.p;
            if(s.seed)
            {
                Dot(p,.758f,Pink,.71f,true);
                Dot(p,.351f,Ink);Dot(p,.296f,Pink);
                Dot(p,.154f+.063f*Cos(clock*25),White);
                for(int j=0;j<5;j++)
                {
                    var d=Unit(10*clock+j*.4f*PI);
                    Line(p+d*.379f,p+d*(.441f+.177f*s.age),.068f,White);
                }
            }
            else
            {
                float a=Clamp01(.3f+s.age*4);
                var n=Side(s.d);
                Ellipse(p-s.d*.089f,s.d*.556f,n*.32f,Pink,.81f*a,true);
                Ellipse(p,s.d*.251f,n*.143f,Pink,a);
                Ellipse(p,s.d*.174f,n*.082f,White,a);
            }
        }
        void DrawPiece(Particle b)
        {
            float t=b.age/b.duration,fade=1-t;
            Vector2 p=b.p;
            float r=b.size;
            if(b.kind==0)Line(p,p-b.v*.07f,r*fade,Sun);
            else if(b.kind==1)
            {
                var d=Unit(t*12+r*16)*r;
                Line(p-d,p+d,r,Ink,fade*2);
                Line(p-d*.87f,p+d*.87f,r*.69f,b.v.x>0?Gold:Lilac,fade*2);
            }
            else
            {
                r*=.37f+1-fade*fade;
                Band(p,r*1.72f,r*1.72f,0,2*PI,.167f*fade,Aqua,fade);
                Dot(p,r*1.89f,Violet,fade,true);
                Dot(p,r*1.43f,Aqua,fade,true);
                for(int j=0;j<15;j++)
                {
                    var d=Unit(j*2*PI/15);
                    var side=Side(d)*r*.138f;
                    var end=p+d*(r*(1+.36f*Sin(j*12)));
                    Quad(p-side,p+side,end,end,C(White,fade),C(Aqua,fade*.56f));
                }
                Dot(p,r*.64f,White,fade);
                Ellipse(p,V(r*2.7f,0),V(0,r*.16f),White,fade,true);
            }
        }
        void LateUpdate()
        {
            if(!Alive && wreck<=0 && nSparks==0)
            {
                if(mesh.vertexCount!=0)mesh.Clear();
                return;
            }
            points.Clear();colors.Clear();indices.Clear();
            if(Alive||wreck>1.09f)
            {
                float falling=Alive?0:2.05f-wreck;
                for(int j=-1;j<=1;j+=2)
                {
                    basePoint=Pos+V(j*falling*2.3f,-4*falling*falling);
                    var a=Unit(-falling*1.16f);
                    axis=V(j*a.x,a.y);normal=V(-j*a.y,a.x);
                    DrawWing(j);
                }
            }
            if(Alive)
            {
                Eye();
                if(attackLight>0)
                {
                    if(pattern==Pattern.Fan || pattern==Pattern.Petals)
                        Warning(Pos+aim*2.22f,aim);
                    else for(int j=-1;j<=1;j+=2)
                        Warning(Engine(j),Turn(aim,-j*.26f));
                }
            }
            for(int i=0;i<nSparks;i++)DrawPiece(sparks[i]);
            for(int i=0;i<nShots;i++)DrawShot(shots[i]);
            mesh.Clear();
            mesh.SetVertices(points);mesh.SetColors(colors);mesh.SetTriangles(indices,0);
        }
    }
}
