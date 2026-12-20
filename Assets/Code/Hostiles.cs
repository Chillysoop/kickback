using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Kickback
{
    // A null roster is solo play. In a network match only populated slots are
    // valid, including when the local player has temporarily left the arena.
    // Resolve ties in slot order on every peer. Once a warning starts, keep the
    // same target through the attack unless that player leaves.
    internal static class CombatTargets
    {
        public static Motor Pick(Motor[] team, Motor solo, Vector2 p, ref int slot, bool locked)
        {
            if(team==null) return solo;
            Motor current = slot>=0 && slot<team.Length ? team[slot] : null;
            if(current!=null && locked) return current;
            float nearest=float.PositiveInfinity;
            int best=-1;
            for(int i=0;i<team.Length;i++)
            {
                var m=team[i];
                if(m==null) continue;
                float d=(m.Pos-p).sqrMagnitude;
                if(d<nearest){nearest=d;best=i;}
            }
            // A small distance margin keeps side-by-side runners from making
            // enemies oscillate between two directions every simulation tick.
            if(current!=null && Sqrt(nearest)+.35f >= (current.Pos-p).magnitude) return current;
            slot=best;
            return best>=0 ? team[best] : null;
        }

        public static Motor Get(Motor[] team,Motor solo,int i) => team==null ? solo : team[i];

        // Return the affected slots as a mask. Ordinary rounds stop on the
        // nearest capsule. An explosive round's blast can cover the entire squad.
        public static int Hits(Motor[] team,Motor solo,Vector2 p,float range,bool splash=false)
        {
            int mask=0;
            float closest=range*range;
            for(int i=0;i<(team?.Length??1);i++)
            {
                var m=Get(team,solo,i);
                if(m==null)continue;
                Vector2 delta=m.Pos-p;
                delta.y-=Clamp(delta.y,-.36f,.36f);
                float distance=delta.sqrMagnitude;
                if(distance>=closest)continue;
                if(splash) mask|=1<<i;
                else { closest=distance; mask=1<<i; }
            }
            return mask;
        }
        public static void Damage(Motor[] team,int mask,Vector2 impulse,Action<Vector2> single,Action<int,Vector2> multi)
        {
            if(mask==0)return;
            if(team==null){single?.Invoke(impulse);return;}
            for(int i=0;i<team.Length;i++)
                if((mask & (1<<i))!=0 && team[i]!=null) multi?.Invoke(i,impulse);
        }
    }

    // Flying sentries. All combat and movement run on the world's fixed tick.
    // Shots continue to exist after their source is destroyed.
    public sealed class Hostiles : MonoBehaviour
    {
        public Action<Vector2> HurtPlayer, Death;
        public Motor[] Targets;
        public Action<int,Vector2> HurtSlot;
        public int Count => fleet.Count;
        public bool Idling;
        public void RetireBelow(float cutoff)
        {
            for(int i=fleet.Count-1;i>=0;i--)if(fleet[i].p.y<cutoff)fleet.RemoveAt(i);
        }

        enum Model { Scout, Gunner, Bomber }
        sealed class Drone
        {
            public Model model;
            public Vector2 p, origin, v, aim;
            public float radius, phase, cooldown, charge, hit, kick, scan;
            public int armor;
            public int target=-1;
            public bool clear, placed;
        }
        struct Shot
        {
            public Vector2 p, dir;
            public float speed, age;
            public bool bomb;
        }
        struct Shard
        {
            public Vector2 p,v;
            public float age, life, scale;
            public int kind;
        }

        readonly List<Drone> fleet = new List<Drone>(16);
        readonly Shot[] shots = new Shot[256];
        readonly Shard[] bits = new Shard[384];
        int countShots, countBits, serial;
        float clock;
        static Vector2 V(float x,float y) => new Vector2(x,y);
        static Vector2 Side(Vector2 v) => V(-v.y,v.x);
        static Vector2 Unit(float angle) => V(Cos(angle),Sin(angle));
        static Vector2 Rot(Vector2 p, float angle) => p*Cos(angle) + Side(p)*Sin(angle);

        public void Clear()
        {
            fleet.Clear();
            countBits = countShots = serial = 0;
            clock = 0;
            if (mesh) mesh.Clear();
        }

        public void Spawn(Vector2 pos, int type)
        {
            var model = (Model)Clamp(type,0,2);
            fleet.Add(new Drone {
                model = model, p = pos, origin = pos, aim = Vector2.left,
                phase = serial++*2.4f,
                armor = model==Model.Scout ? 3 : model==Model.Gunner ? 8 : 5,
                radius = model==Model.Scout ? .625f : model==Model.Gunner ? .89f : .775f,
                cooldown = 1.15f + (serial % 5)*.28f
            });
        }

        public Vector2 Nearest(Vector2 playerPos)
        {
            var nearest = playerPos;
            float best = float.PositiveInfinity;
            foreach (var e in fleet)
            {
                float d = (e.p-playerPos).sqrMagnitude;
                if (d<best) { best=d; nearest=e.p; }
            }
            return nearest;
        }

        public float PropDistance(Vector2 origin, Vector2 dir, float length, float radius)
        {
            foreach (var e in fleet)
            {
                var r = e.radius+radius;
                var delta = e.p-origin;
                var along = Vector2.Dot(dir,delta);
                if (along < -r || along > length+r) continue;
                float side = Vector2.Dot(Side(dir),delta);
                float chord = r*r-side*side;
                if (chord<0) continue;
                var half = Sqrt(chord);
                if (along+half>=0) length = Min(length,Max(0,along-half));
            }
            return length;
        }

        public void Impact(Vector2 point, float radius)
        {
            // A tracer is resolved against the first surface. A blast can reach
            // multiple hulls and loses strength near its outer edge.
            bool blast = radius>.5f;
            for (int i=fleet.Count-1; i>=0; --i)
            {
                var e = fleet[i];
                var delta = e.p-point;
                float d = delta.magnitude-e.radius;
                if (d>(blast ? radius : .04f)) continue;
                int damage = blast ? CeilToInt(Lerp(13f,2f,d/radius)) : radius>.16f ? 2 : 1;
                e.armor -= damage;
                e.hit = .115f;
                e.v += delta.normalized*(blast ? 5 : 1.35f);
                if (e.armor>0)
                    Sparks(point,4);
                else
                {
                    fleet.RemoveAt(i);
                    for (int j=0; j<12; j++)
                    {
                        var v = Unit(j*2.4f)*(1+j%5);
                        Piece(1,e.p,v+Vector2.up*3,.59f+j*.047f,.11f+.04f*(j%3));
                        if ((j&1)==0) Piece(2,e.p,v*.55f+Vector2.up,.55f+j*.025f,.48f);
                    }
                    Piece(3,e.p,Vector2.zero,.26f,1.65f*e.radius);
                    Sparks(e.p,16);
                    Death?.Invoke(e.p);
                }
                if (!blast) break;
            }
        }

        // Normally spawns are hand-authored in clear air. Correct a buried
        // point once, even when the signed distance field is clamped at depth.
        static void Place(Drone e, Ground g)
        {
            e.placed=true;
            if (g.Distance(e.p)>=e.radius+.05f) return;
            for (int r=1; r<=48; r++)
            for (int a=0; a<24; a++)
            {
                var p = e.p + Unit(a*PI/12)*(.42f*r);
                if (g.Distance(p)<e.radius+.05f) continue;
                e.p = e.origin = p;
                return;
            }
        }

        void Patrol(Drone e, Ground g, Vector2 player, float dt)
        {
            if (!e.placed) Place(e,g);
            e.hit=Max(0,e.hit-dt);
            e.kick=Max(0,e.kick-dt*6.5f);
            float t = clock*(e.model==Model.Scout ? 1.5f : .96f)+e.phase;
            var waypoint = e.origin+V(1.65f*Sin(t), .96f*Cos(t*1.57f));
            var away = e.p-player;
            float gap = away.magnitude;
            if (gap<4.2f) waypoint += away.normalized*Min(4.2f-gap,2.55f);
            foreach (var other in fleet)
            {
                if (other==e) continue;
                var offset = e.p-other.p;
                float minDist = other.radius+e.radius+.48f;
                if (offset.sqrMagnitude<minDist*minDist)
                    waypoint += offset.normalized*((minDist-offset.magnitude)*1.48f);
            }
            e.v += ((waypoint-e.p)*10f-e.v*5.4f)*dt;
            e.v = Vector2.ClampMagnitude(e.v,5.5f);
            var next = e.p+e.v*dt;
            // Travel is bounded to below 5 cm per tick. Reject a step if the
            // correction on a cliff would push the drone into a different wall.
            float free = g.Distance(next)-e.radius;
            if (free<.032f)
            {
                var n = g.Gradient(next);
                next += n*(.035f-free);
                e.v -= n*Min(0,Vector2.Dot(e.v,n));
                if (g.Distance(next)<e.radius) next = e.p;
            }
            e.p = next;
            if(Idling)return;

            var toPlayer = player-e.p;
            gap = toPlayer.magnitude;
            if (gap<.001f) return;
            var dir = toPlayer/gap;
            e.scan -= dt;
            float shell = e.model==Model.Bomber ? .205f : .102f;
            if (e.scan<=0)
            {
                e.clear = gap<17 && !g.Ray(e.p,dir,gap,shell,out _);
                e.scan = .102f;
            }
            // A visible charge builds, then the firing angle locks to allow a dodge.
            if (e.charge<.62f) e.aim = dir;
            e.cooldown=Max(0,e.cooldown-dt);
            if (e.cooldown>0 || !e.clear || gap<1.25f || gap>17)
            {
                e.charge=Max(0,e.charge-3*dt);
                return;
            }
            e.charge += dt/(e.model==Model.Scout ? .54f : .79f);
            if (e.charge<1) return;
            e.charge=0;
            e.kick=1;
            e.v -= e.aim*1.25f;
            e.cooldown = e.model==Model.Scout ? 1.45f : e.model==Model.Gunner ? 2.18f : 2.65f;
            if (e.model==Model.Gunner)
                for (int j=-2;j<=2;j++) Fire(e.p,Rot(e.aim,j*.173f),8.25f);
            else if (e.model==Model.Bomber) Fire(e.p,e.aim,5.8f,true);
            else Fire(e.p,e.aim,9.5f);
        }

        void Fire(Vector2 p, Vector2 dir, float speed, bool bomb=false)
        {
            if (countShots>=shots.Length) return;
            shots[countShots++] = new Shot { p=p, dir=dir, speed=speed, bomb=bomb };
        }

        void Advance(Ground g, Motor solo, float dt)
        {
            for (int i=countShots-1;i>=0;i--)
            {
                var s = shots[i];
                var step = s.speed*dt;
                float r = s.bomb ? .205f : .102f;
                s.age+=dt;
                bool wall = g.Ray(s.p,s.dir,step,r,out Vector2 hit);
                s.p += s.dir*step;
                int contacts = CombatTargets.Hits(Targets,solo,s.p,r+.32f);
                bool split = s.bomb && s.age>=1.01f;
                if (wall || contacts!=0 || split || s.age>4.25f)
                {
                    shots[i] = shots[--countShots];
                    if (wall) Sparks(hit,3);
                    else if (contacts!=0)
                    {
                        Sparks(s.p,6);
                        CombatTargets.Damage(Targets,contacts,s.dir,HurtPlayer,HurtSlot);
                        if (countShots==0) break;
                    }
                    else if (split)
                    {
                        for (int j=0; j<8; j++) Fire(s.p,Rot(s.dir,j*PI/4f),7.1f);
                    }
                }
                else shots[i]=s;
            }
        }

        public void Step(Ground g, Motor motor, float dt)
        {
            clock += dt;
            foreach (var e in fleet)
            {
                int previous=e.target;
                var player=CombatTargets.Pick(Targets,motor,e.p,ref e.target,e.charge>0);
                if(previous!=e.target) e.scan=e.charge=0;
                if(player!=null) Patrol(e,g,player.Pos,dt);
            }
            Advance(g,motor,dt);
            for(int i=countBits-1;i>=0;--i)
            {
                ref Shard b = ref bits[i];
                b.age+=dt;
                if (b.age>=b.life) { b = bits[--countBits]; continue; }
                if (b.kind<=1) b.v.y-=19*dt;
                var next=b.p+b.v*dt;
                if (b.kind==1 && g.Distance(next)<0)
                {
                    b.v=Vector2.Reflect(b.v,g.Gradient(next))*.43f;
                    next=b.p;
                }
                b.p=next;
            }
        }

        void Piece(int type, Vector2 p, Vector2 v, float life, float size)
        {
            if (countBits>=bits.Length) return;
            bits[countBits++]=new Shard {kind=type,p=p,v=v,life=life,scale=size};
        }

        void Sparks(Vector2 p, int count)
        {
            for(int i=0;i<count;i++)
                Piece(0,p,Unit(i*2.4f+clock*7)*(3+i%7),.15f+.035f*(i%5),.052f);
        }

        // All drones, shots and fragments share one draw. Use local coordinates
        // for the rotating weapon, and a separate bank angle for the chassis.
        Mesh mesh;
        readonly List<Vector3> verts = new List<Vector3>(12288);
        readonly List<Color32> tint = new List<Color32>(12288);
        readonly List<int> tris = new List<int>(36864);
        static readonly Vector2[] ring = MakeRing();
        static Vector2[] MakeRing()
        {
            var arr = new Vector2[20];
            for (int i=0;i<arr.Length;i++) arr[i]=Unit(i*PI*.1f);
            return arr;
        }
        static Color32 C(int rgb, float a=1) => new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,(byte)(255*Clamp01(a)));
        static readonly Color32 Ink=C(0x1d1321), Gun=C(0x393342), Silver=C(0x9c969d), Red=C(0xdc3329),
            Cherry=C(0x922036), Gold=C(0xffad29), White=C(0xfffcee), Pink=C(0xff1574);
        // Each drone paints its animated ink silhouette first. The opaque hull
        // hides the interior joins, leaving the original dark linework intact.
        const float RimWidth=.043f, FadeWidth=.069f;
        static readonly Color32 Rim=C(0xff3835,.77f), Fringe=C(0xff4035,.29f), ClearRed=C(0xff4035,0);
        static bool HullInk(Color32 c) => c.r==Ink.r && c.g==Ink.g && c.b==Ink.b && c.a==Ink.a;
        bool outlining;

        void Awake()
        {
            var art = new GameObject("Sentries");
            art.transform.SetParent(transform,false);
            mesh = new Mesh { name="Drone batch" };
            mesh.MarkDynamic();
            art.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = art.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = Art.Material(Texture2D.whiteTexture);
            renderer.sortingOrder = 16;
        }
        void OnDestroy()
        {
            if (mesh) Destroy(mesh);
        }
        void Push(Vector2 p,Color32 c) { verts.Add(p); tint.Add(c); }
        void Tri(int a,int b,int c) { tris.Add(a); tris.Add(b); tris.Add(c); }
        void Feather(int start, int count, bool clockwise)
        {
            int k=verts.Count;
            Vector2 previous=((Vector2)(verts[start]-verts[start+count-1])).normalized;
            for(int i=0;i<count;i++)
            {
                Vector2 p=verts[start+i];
                Vector2 next=((Vector2)verts[start+(i+1)%count]-p).normalized;
                Vector2 miter=Side(previous+next)*((clockwise ? FadeWidth : -FadeWidth)/
                    Max(.5f,1f+Vector2.Dot(previous,next)));
                Push(p,Fringe); Push(p+miter,ClearRed);
                previous=next;
                int a=k+2*i, b=k+2*((i+1)%count);
                if (clockwise) { Tri(a,a+1,b); Tri(b,a+1,b+1); }
                else { Tri(a,b,a+1); Tri(b,b+1,a+1); }
            }
        }
        void Line(Vector2 a, Vector2 b, float width, Color32 c)
        {
            if (outlining && !HullInk(c)) return;
            var k=verts.Count;
            var axis=(b-a).normalized;
            if (outlining)
            {
                a-=axis*RimWidth; b+=axis*RimWidth;
                width+=2*RimWidth;
                c=Rim;
            }
            var d=Side(axis)*(.5f*width);
            Push(a+d,c); Push(b+d,c); Push(b-d,c); Push(a-d,c);
            Tri(k,k+1,k+2); Tri(k,k+2,k+3);
            if (outlining) Feather(k,4,true);
        }
        void Oval(Vector2 p, Vector2 u, Vector2 v, Color32 c, bool fine=false)
        {
            if (outlining)
            {
                if (!HullInk(c)) return;
                u+=u.normalized*RimWidth; v+=v.normalized*RimWidth;
                c=Rim;
            }
            int stride = fine ? 1 : 2;
            int k=verts.Count;
            for (int i=0; i<ring.Length; i+=stride)
            {
                var q=ring[i];
                Push(p+u*q.x+v*q.y,c);
                if (i>=stride*2) Tri(k,k+i/stride,k+i/stride-1);
            }
            if (outlining) Feather(k,ring.Length/stride,false);
        }
        void Dot(Vector2 p, float size, Color32 c) => Oval(p,V(size,0),V(0,size),c);

        void DrawDrone(Drone e)
        {
            bool heavy=e.model==Model.Gunner, bomber=e.model==Model.Bomber;
            float r=e.radius;
            var x=Unit(-.052f*e.v.x)*r;
            var y=Side(x);
            var p=e.p;
            var aim=e.aim*r;
            var cross=Side(aim);
            var body=e.hit>.045f ? White : bomber ? C(0x79547f) : heavy ? C(0xb54720) : Red;
            var highlight=bomber ? C(0xd6a4ff) : heavy ? Gold : C(0xff9470);
            float rotor=Sin(clock*39+e.phase);
            // Ducts, twin rotors, and the bomber's underslung canister.
            if (bomber)
            {
                Oval(p-y*.35f,x*.49f,y*.59f,Ink,true);
                Oval(p-y*.36f,x*.385f,y*.475f,Gun,true);
                Line(p-y*.67f-x*.24f,p-y*.67f+x*.24f,r*.12f,Pink);
                Line(p-y*.8f-x*.11f,p-y*.8f+x*.11f,r*.04f,White);
                for (int i=-1; i<=1; i+=2)
                {
                    var fin=p+x*(.65f*i);
                    Line(p-y*.44f+(.25f*i)*x,fin+y*.16f,r*.24f,Ink);
                    Line(p-y*.44f+(.25f*i)*x,fin+y*.16f,r*.09f,highlight);
                }
            }
            Line(p-x*.87f,p+x*.87f,r*.26f,Ink);
            for (int s=-1;s<=1;s+=2)
            {
                var pod=p+x*(.74f*s)+y*(bomber ? .24f : .07f);
                float h=heavy ? .46f : .31f;
                var top=pod+y*h;
                var nozzle=pod-y*h;
                Oval(nozzle-y*.051f,x*.119f,y*(.203f+.05f*rotor),C(0xff6919,.69f));
                Oval(nozzle-y*.038f,x*.075f,y*.148f,Gold);
                Line(pod-y*h,top,r*.41f,Ink);
                Line(pod-y*(h*.7f),pod+y*(h*.8f),r*.278f,body);
                Line(pod-y*.114f,pod+y*.066f,r*.26f,Gun);
                Line(pod-y*.09f,pod-y*.022f,r*.182f,Silver);
                Line(pod+y*.117f,pod+y*.178f,r*.257f,highlight);
                Line(pod-x*.082f+y*.035f,pod-x*.082f+y*(h*.71f),r*.035f,White);
                top+=y*.073f;
                Oval(top,x*.384f,y*.079f,C(0x2a1a29,.34f));
                Line(top-x*(.34f*rotor),top+x*(.34f*rotor),r*.066f,Ink);
                Dot(top,r*.083f,Ink);
                Dot(top-y*.015f,r*.037f,Silver);
            }
            if (heavy)
            {
                Line(p-y*.33f-x*.421f,p+y*.387f-x*.421f,r*.33f,Ink);
                Line(p-y*.33f+x*.421f,p+y*.387f+x*.421f,r*.33f,Ink);
                Line(p-y*.466f-x*.453f,p-y*.466f+x*.453f,r*.18f,Ink);
                Line(p-y*.44f-x*.33f,p-y*.44f+x*.33f,r*.069f,Gold);
            }
            Oval(p,x*.635f,y*.604f,Ink,true);
            Oval(p,x*.548f,y*.518f,Cherry,true);
            Oval(p+y*.081f,x*.527f,y*.428f,body,true);
            Oval(p+y*.318f-x*.116f,x*.26f,y*.081f,highlight);
            Line(p-x*.508f-y*.22f,p+x*.508f-y*.22f,r*.094f,Ink);
            for (int i=-1; i<=1; i+=2)
            {
                var rivet=p+x*(i*.429f)-y*.102f;
                Dot(rivet,r*.055f,Ink);
                Dot(rivet+V(0,r*.01f),r*.022f,Silver);
            }
            if (heavy)
            {
                // Hazard-striped armor rail and a slotted roof vent.
                Line(p-x*.43f-y*.41f,p+x*.43f-y*.41f,r*.205f,Ink);
                Line(p-x*.35f+y*.495f,p+x*.35f+y*.495f,r*.178f,Ink);
                for (int i=-2;i<=2;i++)
                {
                    var a=p+i*.15f*x;
                    Line(a-.036f*x-y*.46f,a+.036f*x-y*.34f,r*.075f,Gold);
                    Line(a+y*.47f,a+y*.53f,r*.086f,Silver);
                }
            }

            // The optic and barrels follow the target independently of the bank.
            int barrels = heavy ? 2 : 1;
            for (int j=0; j<barrels; j++)
            {
                var mount=p + cross*((j-.5f*(barrels-1))*.296f);
                var tip=mount+aim*(.94f-.14f*e.kick);
                Line(mount,tip,r*.24f,Ink);
                Line(mount,tip-aim*.08f,r*.118f,Silver);
                Line(tip-aim*.162f,tip,r*.305f,Ink);
                Line(tip-aim*.112f,tip-aim*.061f,r*.219f,Gun);
            }
            var eye = p+aim*.125f;
            Oval(eye,x*.378f,y*.378f,Ink,true);
            Oval(eye,x*.293f,y*.293f,Gun,true);
            Oval(eye,x*.21f,y*.21f,C(0xff1036),true);
            Dot(eye+aim*.036f,.129f*r,Gold);
            Dot(eye+aim*.044f,.075f*r,White);
            Dot(eye-.105f*x+.128f*y,.035f*r,White);
            if (e.charge>0)
            {
                var muzzle=p+aim*.947f;
                float z=e.charge;
                Dot(muzzle,r*(.18f+.42f*z),C(0xff0076,.31f*z));
                Dot(muzzle,r*(.072f+.196f*z),Pink);
                Dot(muzzle,r*(.05f+.114f*z),White);
                for (int i=0; i<4; i++)
                {
                    var axis=Unit(4*clock+i*PI*.5f)*r;
                    var u=muzzle+axis*(.89f-.63f*z);
                    Line(u,u+axis*.22f,r*.044f,C(0xffefed,z));
                }
            }
        }

        void LateUpdate()
        {
            if (fleet.Count+countShots+countBits==0)
            {
                if (mesh.vertexCount!=0) mesh.Clear();
                return;
            }
            verts.Clear(); tris.Clear(); tint.Clear();
            for (int i=0;i<countBits;i++)
            {
                var b=bits[i];
                float f=b.age/b.life;
                float radius=b.scale;
                if (b.kind==0) Line(b.p,b.p-b.v*.043f,radius*(1-f),Gold);
                if (b.kind==1)
                {
                    var a = Unit(b.age*19+i)*radius*(1-f*.63f);
                    Line(b.p-a,b.p+a,radius,Ink);
                    Line(b.p-a*.7f,b.p+a*.7f,radius*.55f,(i&1)==0 ? Red : Silver);
                }
                if (b.kind==2) Dot(b.p,radius*(.51f+f),C(0x362c3c,(1-f)*.72f));
                if (b.kind==3)
                {
                    radius *= 1-f*f;
                    Dot(b.p,radius*1.1f,C(0xff5013,.58f*(1-f)));
                    Dot(b.p,radius*.82f,Gold);
                    Dot(b.p,radius*.64f,White);
                }
            }
            foreach (var e in fleet)
            {
                outlining=true;
                DrawDrone(e);
                outlining=false;
                DrawDrone(e);
            }
            for(int i=0;i<countShots;i++)
            {
                var s=shots[i];
                if (s.bomb)
                {
                    Dot(s.p,.425f,C(0xff0060,.25f));
                    Dot(s.p,.278f,Ink);
                    Dot(s.p,.235f,Pink);
                    Dot(s.p,.13f+.061f*Sin(clock*26),White);
                    for (int k=0;k<4;k++) Dot(s.p+Unit(clock*8+k*PI*.5f)*.314f,.059f,White);
                }
                else
                {
                    var x=s.dir; var y=Side(x);
                    Oval(s.p,x*.355f,y*.208f,C(0xff0c76,.31f));
                    Oval(s.p,x*.251f,y*.134f,Pink);
                    Oval(s.p,x*.179f,y*.073f,White);
                }
            }
            mesh.Clear(false);
            mesh.SetVertices(verts);
            mesh.SetColors(tint);
            mesh.SetTriangles(tris,0);
        }
    }
}
