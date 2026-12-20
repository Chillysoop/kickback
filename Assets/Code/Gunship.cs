using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Kickback
{
    // The Warden. The firing solution locks before each salvo. Even a third-phase
    // salvo can be escaped by changing direction after the charge reticle closes.
    public sealed class Gunship : MonoBehaviour
    {
        public Action<Vector2> HurtPlayer, Death, Detonated;
        public Motor[] Targets;
        public Action<int,Vector2> HurtSlot;
        int target=-1;
        public bool Alive => health > 0;
        public float Health01 => health / maxHealth;
        public int Phase => Health01 > 2f/3f ? 1 : Health01 > 1f/3f ? 2 : 3;
        public Vector2 Pos { get; private set; }
        float maxHealth = 150f;
        static Vector2 V(float x, float y) => new Vector2(x,y);
        static Vector2 Unit(float a) => V(Cos(a), Sin(a));
        static Vector2 Side(Vector2 d) => V(-d.y,d.x);
        static Vector2 Rotate(Vector2 d, float a) => d * Cos(a) + Side(d) * Sin(a);

        struct Round { public Vector2 p,d; public float speed,t; public bool missile; }
        enum Effect { Spark, Cloud, Shrapnel, Fire, Wake }
        struct Piece { public Vector2 p,v; public float age,life,size; public Effect kind; }
        readonly Round[] shots = new Round[192];
        readonly Piece[] bits = new Piece[448];
        int nShots, nBits;
        enum Attack { Fan, Missiles, Spiral }
        Attack attack;
        int round, salvo;
        float health, clock, flight, bank, change, hit, recoil, charge, wait, interval, smoke, wreck;
        Vector2 aim, pivot, locked;
        Vector2 forward, up;
        Vector2 At(float x, float y) => Pos + forward*x + up*y;
        Vector2 Tip => pivot + aim*(1.45f - recoil*.19f);

        public void Clear()
        {
            nShots = nBits = round = salvo = 0;
            target=-1;
            health = clock = flight = hit = change = recoil = charge = interval = smoke = wreck = 0;
            if (mesh) mesh.Clear();
        }

        public void Spawn()
        {
            Clear();
            int squadSize=0;
            if(Targets!=null)foreach(var m in Targets)if(m!=null)squadSize++;
            health=maxHealth=150+105*Max(0,squadSize-1);
            attack = Attack.Fan;
            wait = .95f;
            aim = locked = V(-.94f, -.34f).normalized;
            Fly();
        }

        void Fly()
        {
            Pos = V(342.45f + 9.88f*Cos(flight),
                10.36f + 1.07f*Sin(flight*1.82f+.44f) + .17f*Sin(clock*3.4f));
            bank = .064f + .083f*Cos(flight+.7f) + .017f*Sin(3.16f*clock);
            forward = Unit(bank);
            up = Side(forward);
            pivot = At(-2.33f,-.68f);
        }

        // Overlapping discs follow the pitch of the fuselage, boom and tail.
        // Rotor tips are visual only. Never extend this query beyond cover.
        static readonly Vector3[] Hull = {
            new(-3.14f,-.26f,.55f),new(-2.55f,-.18f,.84f),new(-1.79f,-.04f,1.10f),
            new(-.87f,.05f,1.23f),new(.02f,.05f,1.18f),new(.87f,.16f,1.06f),
            new(1.67f,.22f,.84f),new(2.36f,.28f,.50f),new(2.98f,.37f,.41f),
            new(3.51f,.45f,.36f),new(4.04f,.53f,.31f),new(4.53f,.61f,.30f),
            new(4.99f,.68f,.29f),new(5.54f,.85f,.84f),new(-2.33f,-.68f,.54f)
        };
        public float PropDistance(Vector2 p, Vector2 dir, float length, float r)
        {
            if (!Alive) return length;
            foreach (var h in Hull)
            {
                Vector2 delta = At(h.x,h.y) - p;
                float along = Vector2.Dot(delta,dir), radius = r + h.z;
                if (along < -radius || along > length + radius) continue;
                float across = Vector2.Dot(delta,Side(dir));
                float half = radius*radius - across*across;
                if (half < 0) continue;
                half = Sqrt(half);
                if (along + half >= 0) length = Min(length,Max(0,along-half));
            }
            return length;
        }

        public void Impact(Vector2 point,float radius)
        {
            if (!Alive) return;
            float gap = float.PositiveInfinity;
            foreach (var h in Hull) gap = Min(gap,Vector2.Distance(point,At(h.x,h.y))-h.z);
            bool blast = radius > .5f;
            if (gap > (blast ? radius : .045f)) return;
            float damage = blast ? Lerp(14,2,InverseLerp(.14f,radius,gap)) : radius > .16f ? 1.5f : 1;
            int before = Phase;
            health = Max(0,health-damage);
            hit = 1;
            Sparks(point,blast ? 13 : 3);
            if (!Alive)
            {
                nShots = 0;
                wreck = 1.95f;
                Explode(Pos,2.55f);
                Explode(At(-2.5f,0),1.57f);
                Explode(At(3.55f,.5f),1.2f);
                Death?.Invoke(Pos);
            }
            else if (before != Phase)
            {
                Explode(At(Phase==2 ? 1.72f : -.18f,.35f),.84f);
                charge = interval = salvo = 0;
                change = wait = .81f;
                attack = Phase==2 ? Attack.Spiral : Attack.Missiles;
            }
        }

        public void Step(Ground g,Motor motor,float dt)
        {
            if (Alive)
            {
                clock += dt;
                hit = Max(0,hit-12*dt);
                recoil = Max(0,recoil-6*dt);
                change = Max(0,change-dt);
                flight += (.46f + Phase*.075f)*dt;
                Fly();
                if (Phase > 1 && (smoke -= dt) <= 0)
                {
                    smoke = Phase == 2 ? .115f : .061f;
                    Add(Effect.Cloud,At(1.86f,.7f),V(2.75f,1+Sin(clock*7)),.88f,.31f);
                    if (Phase == 3) Add(Effect.Spark,At(1.4f,.75f),V(5,2+Sin(clock*13)*4),.3f,.045f);
                }
                int previous=target;
                var player=CombatTargets.Pick(Targets,motor,pivot,ref target,charge>0||salvo>0);
                if(previous!=target) charge=0;
                if(player!=null) AttackPlayer(player.Pos,dt);
                Advance(g,motor,dt);
            }
            else if (wreck>0)
            {
                float last=wreck;
                wreck=Max(0,wreck-dt);
                if(last>1.69f && wreck<=1.69f) Explode(Pos+V(-1.3f,-.67f),1.57f);
                if(last>1.42f && wreck<=1.42f) Explode(Pos+V(2.6f,-2.2f),1.23f);
            }
            for (int i=nBits-1;i>=0;--i)
            {
                ref Piece b = ref bits[i];
                b.age += dt;
                if (b.age >= b.life) { b = bits[--nBits]; continue; }
                if (b.kind==Effect.Spark || b.kind==Effect.Shrapnel) b.v.y -= 20*dt;
                var next = b.p + b.v*dt;
                if (b.kind == Effect.Shrapnel && g.Distance(next)<0)
                    b.v = Vector2.Reflect(b.v,g.Gradient(next))*.46f;
                else b.p = next;
            }
        }

        void AttackPlayer(Vector2 player,float dt)
        {
            var toward = player-pivot;
            if (toward.sqrMagnitude < .001f) toward=Vector2.down;
            if (salvo==0)
            {
                if (charge<.63f) aim = toward.normalized;
                wait -= dt;
                if (wait>0 || player.x<317) return;
                charge += dt/(attack==Attack.Missiles ? .89f : .73f);
                if (charge<1) return;
                locked=aim; charge=0;
                salvo=attack==Attack.Missiles ? 1 : attack==Attack.Spiral ? 4 : 2+Phase;
            }
            interval -= dt;
            if (interval>0) return;
            recoil=1;
            if (attack==Attack.Missiles)
            {
                for(int j=-1;j<=1;j++) Fire(Rotate(locked,j*.30f),8.85f,true);
            }
            else if (attack==Attack.Spiral)
            {
                aim = Rotate(locked,(2.5f-salvo)*.139f);
                int spokes = Phase==2 ? 13 : 16;
                for(int j=0;j<spokes;j++) Fire(Rotate(aim,j*2*PI/spokes),6.1f+.38f*Phase);
                interval=.35f;
            }
            else
            {
                aim = Rotate(locked,.079f*Sin((salvo-1)*1.78f));
                int n=1+Phase;
                for(int j=-n;j<=n;j++) Fire(Rotate(aim,j*.186f),7.05f+.55f*Phase);
                interval=.34f;
            }
            if (--salvo==0)
            {
                ++round;
                interval=0;
                wait=1.12f-.21f*Phase;
                attack=round%3==1 ? Attack.Missiles : round%3==2 && Phase>=2 ? Attack.Spiral : Attack.Fan;
            }
        }

        void Fire(Vector2 dir,float speed,bool missile=false)
        {
            if (nShots < shots.Length)
                shots[nShots++] = new Round { p=Tip,d=dir,speed=speed,missile=missile };
        }
        void Advance(Ground g,Motor solo,float dt)
        {
            for (int i=nShots-1; i>=0; i--)
            {
                Round s=shots[i];
                float step=s.speed*dt, radius=s.missile ? .17f : .11f;
                bool wall = g.Ray(s.p,s.d,step,radius,out var impact);
                s.t+=dt;
                s.p = wall ? impact : s.p+s.d*step;
                int contacts=CombatTargets.Hits(Targets,solo,s.p,radius+.32f);
                if (wall || contacts!=0 || s.t>5f)
                {
                    shots[i]=shots[--nShots];
                    if (s.missile && (wall || contacts!=0))
                    {
                        g.Cut(s.p,1.17f);
                        Explode(s.p,1.02f);
                        contacts |= CombatTargets.Hits(Targets,solo,s.p,1.36f,true);
                        Detonated?.Invoke(s.p);
                    }
                    else if (wall || contacts!=0) Sparks(s.p,3);
                    CombatTargets.Damage(Targets,contacts,s.d,HurtPlayer,HurtSlot);
                    if (!Alive || nShots==0) break;
                }
                else
                {
                    if(s.missile && (int)(s.t*37)!=(int)((s.t-dt)*37))
                        Add(Effect.Wake,s.p-s.d*.55f,Vector2.up*.4f,.41f,.132f);
                    shots[i]=s;
                }
            }
        }

        void Add(Effect type,Vector2 p,Vector2 v,float life,float radius)
        {
            if(nBits<bits.Length)
                bits[nBits++]=new Piece { kind=type,p=p,v=v,life=life,size=radius };
        }
        void Sparks(Vector2 p,int count)
        {
            for(int i=0;i<count;i++)
                Add(Effect.Spark,p,Unit(i*2.4f+clock*9)*(3+i%6),.13f+.03f*(i%5),.044f);
        }
        void Explode(Vector2 p,float scale)
        {
            Add(Effect.Fire,p,Vector2.zero,.41f,scale);
            for(int i=0;i<14;i++)
            {
                Vector2 dir=Unit(2.4f*i);
                Add(Effect.Cloud,p+dir*scale*.41f,dir*2.2f+Vector2.up*1.4f,.73f+.054f*(i%9),scale*.35f);
                Add(Effect.Shrapnel,p,dir*(5+i*.49f)+Vector2.up*4,.86f+i*.049f,scale*(.079f+.015f*(i%6)));
            }
            Sparks(p,17);
        }

        // A single dynamic triangle batch. Hull panels use a local coordinate
        // frame so that the two major assemblies can separate on destruction.
        const int Ink=0x171725, Black=0x242333, Steel=0x596473, Silver=0xc6cbd3;
        const int Gold=0xffbe21, Rust=0xa94d0b, Sun=0xffef94, White=0xfffcee, Pink=0xff096b;
        static Color32 C(int rgb,float alpha=1) =>
            new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,(byte)(255*Clamp01(alpha)));
        readonly List<Vector3> points = new(8192);
        readonly List<Color32> colors = new(8192);
        readonly List<int> indices = new(18000);
        readonly Vector2[] ring = new Vector2[32];
        Mesh mesh;
        Vector2 basePoint, axis, normal;
        Vector2 P(float x,float y) => basePoint+axis*x+normal*y;
        Vector2 P(Vector2 p) => P(p.x,p.y);

        void Awake()
        {
            var child=new GameObject("Warden flight and ordnance");
            child.transform.SetParent(transform,false);
            mesh=new Mesh {name="Warden",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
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
            Line(a,b,width+.2f,0xff3329,.18f);
            Line(a,b,width+.09f,0xff3228,.77f);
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

        static readonly Vector2[] Boom={
            V(1.53f,.76f),V(5.57f,1.09f),V(5.65f,.61f),V(1.54f,-.36f)
        };
        static readonly Vector2[] Fin={
            V(4.9f,.66f),V(5.56f,2.16f),V(6.04f,2.19f),V(5.84f,.71f),V(5.58f,.09f),V(5.22f,.04f)
        };
        static readonly Vector2[] Chassis={
            V(-3.71f,-.27f),V(-3.38f,.04f),V(-2.14f,.91f),V(-1.45f,1.11f),
            V(1.64f,1.07f),V(2.24f,.79f),V(2.59f,.29f),V(2.23f,-.42f),
            V(.91f,-.96f),V(-1.32f,-1.16f),V(-2.85f,-.93f),V(-3.67f,-.61f)
        };
        static readonly Vector2[] Cabin={
            V(-3.51f,-.25f),V(-2.09f,.81f),V(-1.47f,.98f),V(-.86f,.97f),
            V(-.63f,-.18f),V(-.83f,-.45f),V(-2.88f,-.35f)
        };
        static readonly Vector2[] Engine={
            V(-1.59f,.93f),V(-.98f,1.39f),V(.83f,1.42f),V(1.53f,1.22f),V(1.93f,.77f),V(-.73f,.51f)
        };
        void Tail()
        {
            Rim(Fin);Panel(Fin,Gold,Rust);
            L(5.52f,2.1f,6,2.13f,.066f,Sun);
            L(5.44f,1.8f,5.99f,1.86f,.162f,Black);
            Rim(Boom);Panel(Boom,0x726268,Black);
            Q(1.7f,.716f,5.54f,1.05f,5.49f,.86f,1.74f,.17f,Gold,0xb66417);
            L(2.22f,.76f,5.21f,1.017f,.043f,Sun);
            L(3.7f,.214f,3.6f,.874f,.16f,Ink);
            L(3.62f,.246f,3.52f,.87f,.04f,Silver);
            L(4.1f,.302f,4,.905f,.08f,Black);
            Stud(3.07f,.409f);Stud(4.59f,.662f);
            Vector2 p=P(5.52f,.844f);
            Dot(p,1.06f,0xff3626,.32f,true);Dot(p,.957f,0xff3626,.54f);
            Dot(p,.912f,Ink);Dot(p,.842f,Gold);Dot(p,.753f,0x67402a);
            Dot(p,.691f,0x21212b);
            for(int i=0;i<5;i++)
            {
                var a=Unit(clock*24.8f+i*PI*.4f);
                var side=Side(a);
                var tip=p+a*.672f;
                Quad(p,p+side*.12f,tip+side*.211f,tip-side*.041f,C(0x52586b),C(0xaaa89d));
                Line(tip-a*.073f,tip-a*.066f+side*.18f,.065f,Gold);
            }
            Dot(p,.288f,Ink);Dot(p,.216f,Steel);Dot(p,.143f,Black);Dot(p,.087f,Silver);
            Light(P(5.79f,2.165f),.099f,0xff2111,.63f+.37f*Cos(7*clock));
        }

        void Rotors()
        {
            Rim(P(-.35f,1.15f),P(-.35f,2.1f),.23f);
            L(-.378f,1.27f,-.378f,2.15f,.061f,Silver);
            L(-.69f,1.51f,-.04f,1.51f,.21f,Ink);
            L(-.61f,1.53f,-.12f,1.53f,.064f,Steel);
            for(int layer=0;layer<2;layer++)
            {
                float span=layer==0 ? 4.81f : 4.53f;
                Vector2 hub=P(-.35f,1.82f+layer*.38f);
                var x=axis*span; var y=normal*.178f;
                Ellipse(hub,x,y,0x1f2631,.135f);
                Ellipse(hub,x*.976f,y*.59f,0x354558,.18f);
                for(int j=0;j<3;j++)
                {
                    float angle=j*2*PI/3+(clock*23.7f+.38f)*(layer==0?1:-1);
                    for(int trail=2;trail>=0;trail--)
                    {
                        float a=angle+trail*.172f;
                        var tip=hub+x*Cos(a)+y*Sin(a);
                        Line(hub,tip,.092f,Ink,trail==0 ? .79f : .13f);
                        if(trail!=0)continue;
                        Line(Vector2.Lerp(hub,tip,.14f),tip,.032f,Silver,.5f);
                        Line(Vector2.Lerp(hub,tip,.914f),tip,.074f,Gold,.82f);
                    }
                }
                Line(hub-axis*.399f,hub+axis*.399f,.147f,Ink);
                Line(hub-axis*.3f+normal*.027f,hub+axis*.3f+normal*.027f,.045f,Silver);
                Dot(hub,.146f,Ink);Dot(hub,.082f,Steel);
            }
        }

        void Skids()
        {
            for(int i=0;i<2;i++)
            {
                float x=-1.19f+i*2.16f;
                Rim(P(x,-.65f),P(x+.27f,-1.53f),.14f);
                L(x,-.65f,x+.27f,-1.49f,.06f,Steel);
                Rim(P(x+.81f,-.78f),P(x+.27f,-1.49f),.118f);
            }
            Rim(P(-1.79f,-1.51f),P(1.73f,-1.51f),.16f);
            Rim(P(-1.98f,-1.34f),P(-1.73f,-1.55f),.144f);
            L(-1.67f,-1.483f,1.72f,-1.483f,.049f,Silver);
            L(-1.39f,-1.532f,-1.12f,-1.532f,.111f,Gold);
            L(1.39f,-1.532f,1.57f,-1.532f,.111f,Gold);
        }

        void Canopy()
        {
            // Separate panes with a moving blue reflected sky line.
            Panel(Cabin,Ink,Black);
            Q(-2.06f,.734f,-1.81f,.775f,-2.18f,-.213f,-3.245f,-.205f,0x548da1,0x1b2336);
            Q(-1.67f,.819f,-1.022f,.84f,-.829f,-.22f,-2.01f,-.21f,0x527388,0x192438);
            float z=.075f*Sin(2.41f*clock);
            Q(-2.74f,.164f,-2.125f,.629f,-2.29f,.29f+z,-2.921f,.04f+z,0x93dfef,0x39617c);
            Q(-1.734f,.548f,-1.069f,.707f,-1.004f,.391f+z,-1.869f,.14f+z,0x9adffe,0x375571);
            L(-3.22f,-.186f,-2.088f,.71f,.042f,0xace5fc);
            L(-1.847f,.835f,-2.162f,-.259f,.049f,0xffc63d);
            L(-1.617f,.844f,-1.092f,.858f,.044f,0xb0dcf1);
            L(-1.13f,.68f,-.964f,.111f,.036f,White,.66f);
            L(-3.37f,-.295f,-.829f,-.362f,.063f,0xe88917);
            L(-3.14f,-.517f,-1.139f,-.56f,.089f,0x873515);
            L(-2.987f,-.508f,-1.416f,-.531f,.035f,Sun);
            L(-3.529f,-.411f,-3.149f,-.411f,.21f,Ink);
            L(-3.487f,-.397f,-3.19f,-.397f,.107f,0x5bddff);
            Light(P(-3.389f,-.418f),.107f,0x5eeaff,.89f+.11f*Cos(8*clock));
        }

        void Fuselage()
        {
            Skids();
            Rim(Engine);Panel(Engine,0x6e6d70,Black);
            L(-.956f,1.331f,.71f,1.359f,.046f,Silver);
            for(int j=0;j<6;j++)
                L(.21f+j*.154f,1.3f,.304f+j*.154f,1.08f,.087f,Ink);
            Rim(Chassis);Panel(Chassis,0xffcb36,0x8d3e10);
            Q(-3.53f,-.473f,2.329f,-.213f,.951f,-.883f,-1.35f,-1.067f,0x46404b,Ink);
            Q(-3.617f,-.305f,2.245f,-.039f,1.56f,-.315f,-2.99f,-.631f,0xffb61d,0xba570c);
            L(-2.239f,.798f,-1.377f,1.061f,.042f,Sun);
            L(-1.38f,1.047f,1.49f,1.019f,.052f,Sun);
            Canopy();
            // Faceted access door, two-tone warning rail and split engine shroud.
            Q(-.953f,.984f,.672f,.954f,.886f,-.542f,-.62f,-.61f,Ink,Black);
            Q(-.865f,.927f,.612f,.907f,.805f,-.455f,-.544f,-.53f,0xffce53,0xd8720d);
            Q(-.84f,.913f,.61f,.912f,.697f,.411f,-.712f,.226f,0xffda52,Gold);
            L(-.748f,.846f,-.487f,-.4f,.049f,Sun);
            L(-.53f,-.441f,.735f,-.372f,.05f,0x9c400c);
            // White three-blade insignia and centre bolt.
            var hub=P(-.028f,.281f);
            for(int i=0;i<3;i++)
            {
                var dir=Unit(bank+PI*.5f+i*2*PI/3);
                var side=Side(dir);
                Quad(hub-side*.053f,hub+side*.053f,hub+dir*.464f+side*.101f,
                    hub+dir*.396f-side*.047f,C(0xfffce3),C(0xffe6b3));
            }
            Dot(hub,.112f,Rust);Dot(hub,.067f,Sun);
            Stud(-.681f,.755f);Stud(.521f,.751f);Stud(.651f,-.322f);Stud(-.42f,-.367f);
            Q(.765f,.973f,1.669f,.919f,1.893f,-.208f,.985f,-.321f,0xb46114,0x4b291e);
            Q(.856f,.879f,1.55f,.88f,1.8f,-.126f,1.085f,-.205f,0x675c59,Ink);
            for(int i=0;i<5;i++)
            {
                float x=1.023f+.033f*i,y=.727f-i*.172f;
                L(x,y,x+.483f,y,.096f,Ink);
                L(x,y+.057f,x+.478f,y+.057f,.029f,Steel);
            }
            Q(1.739f,.957f,2.191f,.758f,2.412f,.242f,1.958f,.212f,Gold,0xc35a15);
            L(2.021f,.123f,2.321f,.127f,.081f,Black);
            Stud(1.934f,.681f);Stud(1.987f,.314f);
            L(-1.546f,-.776f,.89f,-.706f,.279f,Ink);
            for(int j=0;j<10;j++)
                L(-1.445f+j*.228f,-.881f+j*.007f,-1.309f+j*.228f,-.679f+j*.007f,.114f,Gold);
            L(-1.54f,-.627f,.85f,-.579f,.034f,Silver);
            Stud(-1.147f,-.99f);Stud(-.834f,-.966f);Stud(.781f,-.865f);
            if (Phase>1)
            {
                L(1.515f,.87f,1.151f,.354f,.153f,Ink);
                L(1.151f,.354f,1.657f,.186f,.107f,Ink);
                L(1.5f,.86f,1.154f,.36f,.038f,0xff681d);
                Light(P(1.39f,.51f),.171f,0xff4e00,.72f+.22f*Sin(clock*24));
                if(Phase==3)
                {
                    L(-.594f,.737f,-.101f,.183f,.083f,Black);
                    L(-.101f,.183f,.317f,.103f,.101f,Ink);
                    L(-.053f,.233f,.082f,-.324f,.091f,Ink);
                    Light(hub,.18f,0xff3400,.76f+.24f*Sin(clock*31));
                }
            }
            if(hit>0) Ellipse(P(-.41f,.012f),axis*3.4f,normal*1.72f,0xffefcf,hit*.45f,true);
            Light(P(2.095f,-.136f),.106f,0xff1531,.53f+.43f*Cos(7.64f*clock));
        }

        void Cannon()
        {
            var n=Side(aim);
            Vector2 end=Tip;
            Rim(pivot,end,.366f);
            Line(pivot,end,.25f,Steel);
            Line(pivot+n*.067f,end+n*.067f,.063f,Silver);
            Line(pivot,end,.048f,Black);
            Line(end-aim*.58f,end-aim*.462f,.32f,Ink);
            Line(end-aim*.39f,end,.486f,Ink);
            Line(end-aim*.35f,end-aim*.096f,.354f,Steel);
            Line(end-aim*.32f,end-aim*.246f,.348f,Gold);
            Dot(pivot,.53f,Ink);Dot(pivot,.455f,Steel);Dot(pivot,.392f,Black);
            Dot(pivot,.276f,0x5b2332);Dot(pivot,.186f,0x280e20);
            var optic=pivot+aim*.074f;
            Light(optic,.127f,0xff204d,1);
            for(int i=0;i<6;i++) Dot(pivot+Rotate(aim,i*PI/3)*.335f,.037f,Silver);
            if(charge>0)
            {
                int color=attack==Attack.Missiles?0xff4a12:Pink;
                Light(end,.088f+.179f*charge,color,1);
                for(int i=0;i<4;i++)
                {
                    var d=Unit(i*PI*.5f+clock*4);
                    var a=end+d*(1.06f-.77f*charge);
                    Line(a,a+.22f*d,.076f,color,charge);
                    Line(a,a+.22f*d,.033f,White,charge);
                }
                for(int j=0;j<10;j++)
                {
                    var a=end+aim*(.61f+j*.65f);
                    Line(a,a+aim*.38f,.052f,color,charge*.47f);
                }
            }
            if(recoil>0)
            {
                Dot(end,.75f*recoil,Pink,.76f,true);
                Ellipse(end,aim*.58f*recoil,n*.193f*recoil,White);
            }
        }
        void Ordnance(Round s)
        {
            Vector2 p=s.p,d=s.d,n=Side(d);
            if(!s.missile)
            {
                Ellipse(p,d*.62f,n*.334f,Pink,.51f,true);
                Ellipse(p,d*.256f,n*.136f,0xff1b90);
                Ellipse(p,d*.19f,n*.076f,White);
            }
            else
            {
                var tail=p-d*.595f;
                Line(p,tail,.342f,Ink);
                Line(p-d*.056f,tail+d*.045f,.223f,0xab1728);
                Line(p-d*.06f,tail+d*.37f,.225f,0xff3340);
                Line(tail+d*.10f,tail+d*.19f,.222f,Gold);
                Line(p+n*.057f-d*.08f,tail+n*.057f+d*.28f,.058f,White);
                Line(tail+d*.089f,tail,.455f,Ink);
                Light(tail,.123f,Pink,1);
                Ellipse(tail-d*.18f,d*.22f,n*.075f,0xffb11a);
                Ellipse(tail-d*.11f,d*.15f,n*.045f,White);
            }
        }

        void Debris(Piece b)
        {
            float t=b.age/b.life,a=1-t,r=b.size;
            var p=b.p;
            switch(b.kind)
            {
                case Effect.Wake:
                    Dot(p,r*(1+t),0xffefe3,a*.86f);break;
                case Effect.Cloud:
                    Dot(p,r*(.45f+t),0x392638,a*.61f);
                    Dot(p+Vector2.up*r*.36f,r*(.24f+t),0x917071,a*.51f);break;
                case Effect.Spark:
                    Line(p,p-b.v*.049f,r*a,Gold);break;
                case Effect.Shrapnel:
                    var axis=Unit(t*13+r*36)*r;
                    Line(p-axis,p+axis,r,Ink,a*3);
                    Line(p-.8f*axis,p+.8f*axis,r*.67f,t>.6f?Steel:Gold,a*3);break;
                case Effect.Fire:
                    r*=.45f+1-a*a;
                    Dot(p,r*1.75f,0xff8c12,a,true);
                    for(int i=0;i<10;i++)
                    {
                        var d=Unit(2*PI*i/10);
                        Vector2 center=p+d*r*(.77f+.11f*Sin(i*4));
                        Dot(center,r*.51f,0xfb4614,a);
                        Dot(center,r*.42f,Gold,a);
                    }
                    Dot(p,r,White,a*1.7f,true);
                    Dot(p,r*.618f,White,a);break;
            }
        }

        void LateUpdate()
        {
            if(!Alive && wreck<=0 && nBits==0)
            {
                if(mesh.vertexCount>0) mesh.Clear();
                return;
            }
            points.Clear(); colors.Clear(); indices.Clear();
            for(int i=0;i<nBits;i++)
                if(bits[i].kind==Effect.Cloud || bits[i].kind==Effect.Wake)Debris(bits[i]);
            if(Alive)
            {
                basePoint=Pos;axis=forward;normal=up;
                Tail();Rotors();Fuselage();Cannon();
                if(change>0)
                    Ellipse(Pos,axis*(6-4*change),up*(3-2*change),0xff7900,.58f*change,true);
            }
            else if(wreck>.76f)
            {
                float t=1.95f-wreck;
                basePoint=Pos+V(1.47f*t,1.4f*t-12*t*t);
                axis=Unit(bank-1.08f*t);normal=Side(axis);
                Tail();
                basePoint=Pos+V(-1.18f*t,3*t-13*t*t);
                axis=Unit(bank+.91f*t);normal=Side(axis);
                Fuselage();
                basePoint=Pos+V(-2.71f*t,4.7f*t-10*t*t);
                axis=Unit(bank+3.81f*t);normal=Side(axis);
                Rotors();
            }
            for(int i=0;i<nBits;i++)
                if(bits[i].kind!=Effect.Cloud && bits[i].kind!=Effect.Wake)Debris(bits[i]);
            for(int i=0;i<nShots;i++) Ordnance(shots[i]);
            mesh.Clear();
            mesh.SetVertices(points);mesh.SetColors(colors);mesh.SetTriangles(indices,0);
        }
    }
}
