using System.Collections.Generic;
using UnityEngine;
using static Kickback.Art;
using static UnityEngine.Mathf;

namespace Kickback
{
    // Scenery is on the far side of the playable plane, except for red drums.
    public sealed class Yard
    {
        Ground g;
        readonly Material atlas, canyon,back;
        readonly Transform sky;
        readonly MeshRenderer rock;
        public void Ascend(Ground next){g=next;rock.enabled=!next.Vertical;}
        readonly Lines foreground=new("Beacons",11), steel=new("Pipework",3);
        readonly List<Prop> gear=new();
        readonly List<Prop> drums=new();
        readonly List<Vector2> rails=new(),lights=new(),pads=new();
        readonly List<Vector2> fittings=new();
        readonly Rect[] pics={
            new(51,109,520,347),new(735,8,419,445),new(135,509,370,313),
            new(719,491,444,332),new(57,873,553,351),new(811,878,256,351)
        };
        class Prop
        {
            public Transform body;
            public Vector2 p,start;
            public bool dead;
            public float fall;
            public Vector2 Center => p+new Vector2(0,.59f);
        }
        readonly float[] padTimer=new float[4];
        static Vector2 V(float x,float y)=>new(x,y);
        public Yard(Ground ground)
        {
            g=ground;
            back=Material(Resources.Load<Texture2D>("Horizon"));
            sky=Sprite("Gas works",-20,back,new Rect(0,0,1,1),1,1).transform;
            canyon=new Material(Resources.Load<Shader>("Canyon")){mainTexture=Resources.Load<Texture2D>("Strata")};
            canyon.SetTexture("_Map",g.CreateTexture());
            rock=Sprite("Redline",6,canyon,new Rect(0,0,1,1),Ground.Length,Ground.Top-Ground.Bottom);
            rock.transform.position=V(Ground.Length*.5f,Ground.Bottom);
            atlas=Material(Resources.Load<Texture2D>("Works"));
            // Lift stations, cargo and fuel drums along the refinery.
            Add(4,2.85f,6.8f,3.1f);Add(0,5.2f,11,2.82f);Add(3,8.2f,11,2.03f);Add(0,11.9f,3,2.9f);Add(2,24.7f,.4f,1.57f);
            Add(4,3,-5,3.2f);Add(0,29,-5.2f,2.8f);Add(1,33.2f,10.2f,3.35f);Add(2,30.6f,10.2f,1.65f);
            Add(2,39,2.3f,1.85f);Add(4,52,-.7f,3);Add(0,55,11.3f,3.4f);
            Add(3,62,-6,2.5f);Add(1,70,3.7f,4.9f);Add(2,78,13.3f,1.8f);
            Add(3,84,1,1.9f);Add(4,93,7.7f,3);Add(2,92,-7,1.9f);
            Add(0,108,3,3.1f);Add(1,111,12,4.3f);Add(4,126,8.6f,2.85f);
            Add(2,130,-6,1.95f);Add(0,141,-.6f,3.3f);Add(3,150,10,2.7f);
            Add(1,161,-.7f,4.5f);Add(0,178,14,3.1f);Add(4,180,4.8f,3.7f);
            Add(2,191,8.1f,1.5f);Add(3,199,1,2);Add(1,214,4.2f,4.3f);
            Add(3,222,12,2.1f);Add(4,236,5.6f,2.5f);Add(0,244,-5,2.8f);
            Add(1,252,-.2f,4.2f);Add(2,259,8.4f,2.2f);Add(0,273,6.4f,3.5f);
            Add(4,287,12,3.2f);Add(3,294,5.8f,2.3f);Add(2,309,1.4f,1.8f);
            Add(1,312,10.4f,4);Add(4,328,2.3f,3);Add(3,333,-5.1f,2.1f);
            Add(0,342,3,2.8f);Add(1,355,1.8f,3.8f);
            float[] fuel={18,3, 26,.4f, 34.6f,2.3f, 41,2.3f, 54,-.7f, 57,11.3f, 67,3.7f, 80,1, 91,7.7f, 104,3, 119,1, 132,4, 144,-.6f, 151.9f,10, 164,-.7f, 182,4.8f, 195,8.1f, 201,1, 212,4.2f, 225,12, 238,5.6f, 256,-.2f, 271,6.4f, 286,12, 298,5.8f, 307,1.4f, 314,10.4f, 331,2.3f, 340,3, 351,1.8f};
            for(int i=0;i<fuel.Length;i+=2)Add(5,fuel[i],fuel[i+1],.91f);
            for(int i=0;i<Layout.Names.Length;i++)
            {
                float x=36*i+8;
                Shelf(x,3);Shelf(x+8,6);Shelf(x+21,12);
                Shelf(x+4,17);Shelf(x+14,-3);Shelf(x+26,5);
                Pipe(36*i+1,-8.2f);Pipe(36*i+25,-9.7f);
            }
            foreach(float x in new float[]{1.1f,35.1f,69,111,149,180,216,251,290,329,355})Tower(x);
            foreach(float x in new float[]{10.6f,40,71,116,144,183,219,252,289,325,357})
            {
                if(g.Ray(V(x,7.4f),Vector2.down,11,0,out var contact))
                    fittings.Add(contact-V(0,.87f));
            }
            lights.Add(V(7.5f,10.26f)); lights.Add(V(24.65f,-.45f)); lights.Add(V(32.6f,1.22f));
            foreach(float x in new float[]{20,45,63,103,137,169,201,228,265,300,335})
                if(g.Distance(V(x,-2.7f))>.15f && g.Ray(V(x,-2.7f),Vector2.down,8,0,out var p)&&g.Gradient(p).y>.94f)pads.Add(p);
            pads.Add(V(38,2.3f));pads.Add(V(94,-2));pads.Add(V(145,-.6f));
            pads.Add(V(198,1));pads.Add(V(255,-.2f));pads.Add(V(310.9f,1.4f));pads.Add(V(345,2.86f));
            steel.Draw();
        }

        void Add(int type,float x,float y,float w)
        {
            Rect f=pics[type];
            Rect uv=new Rect(f.x/1254,1-f.yMax/1254,f.width/1254,f.height/1254);
            var o=Sprite(type==5?"Fuel":"Plant",type==5?8:4,atlas,uv,w,w*f.height/f.width);
            if(g.Ray(V(x,y+.65f),Vector2.down,2,0,out var p))y=p.y;
            var a=new Prop{body=o.transform,start=V(x,y-.09f)};
            a.body.position=a.p=a.start;
            gear.Add(a); if(type==5)drums.Add(a);
        }
        void Shelf(float x,float from)
        {
            if(!g.Ray(V(x,from),Vector2.down,5,0,out var p)||p.y>from-.4f)return;
            if(g.Distance(p+V(0,-.45f))>-.22f)return;
            rails.Add(p);lights.Add(p+V(.25f,-.72f));
        }
        void Pipe(float x,float y)
        {
            Vector2 a=V(x-5,y),b=V(x+19,y);
            steel.Line(a,b,.59f,C(0x301e1d));steel.Line(a,b,.5f,C(0x883529));
            steel.Line(a+V(0,.09f),b+V(0,.09f),.18f,C(0xca5740));
            steel.Line(a+V(0,.12f),b+V(0,.12f),.036f,C(0xffb463));
            for(int j=1;j<24;j+=4)
            {
                Vector2 t=a+V(j,0);steel.Line(t-V(0,.36f),t+V(0,.36f),.38f,C(0x373036));
                steel.Line(t-V(0,.27f),t+V(0,.29f),.28f,C(0x886355));
                steel.Dot(t+V(0,.16f),.065f,C(0xffce91));
            }
        }
        void Tower(float x)
        {
            var p=V(x,-12);
            if(!g.Ray(V(x,22),Vector2.down,30,0,out var q))return;
            int brown=0x563933, dark=0x372525;
            for(float y=-12;y<q.y-1.4f;y+=1.4f)
            {
                steel.Line(V(x-.48f,y),V(x+.48f,y+1.4f),.15f,C(dark));
                steel.Line(V(x+.48f,y),V(x-.48f,y+1.4f),.1f,C(brown));
                steel.Line(V(x-.54f,y),V(x+.54f,y),.075f,C(dark));
            }
            for(int i=-1;i<=1;i+=2)
            {
                float a=x+i*.53f;
                steel.Line(V(a,-12),V(a,q.y-.25f),.25f,C(dark));
                steel.Line(V(a-.06f,-12),V(a-.06f,q.y-.25f),.06f,C(0xab755b));
            }
            steel.Line(V(x+.96f,-12),V(x+.96f,q.y-.32f),.41f,C(0x62241e));
            steel.Line(V(x+.91f,-12),V(x+.91f,q.y-.32f),.16f,C(0xbd5533));
            steel.Line(V(x+.86f,-12),V(x+.86f,q.y-.32f),.04f,C(0xff9659));
            for(float j=-11;j<q.y-1;j+=2.7f)
                steel.Line(V(x+.7f,j),V(x+1.2f,j),.16f,C(0x453336));
        }

        public void Restore()
        {
            System.Array.Clear(padTimer,0,4);
            foreach(var a in gear){a.dead=false;a.body.gameObject.SetActive(true);a.body.position=a.p=a.start;a.fall=0;}
        }
        public float Query(Vector2 p,Vector2 dir,float length,float r)
        {
            foreach(var a in drums)
            {
                if(a.dead) continue;
                Vector2 delta=a.Center-p;
                float along=Vector2.Dot(dir,delta),side=delta.x*dir.y-delta.y*dir.x;
                float square=(r+.47f)*(r+.47f)-side*side;
                if(square<0 || along<-.46f-r) continue;
                float root=Sqrt(square);
                if(along+root>=0) length=Min(length,Max(0,along-root));
            }
            return length;
        }
        public void Strike(Vector2 p,float radius,Motor m,Arsenal a)
        {
            foreach(var b in drums)
                if(!b.dead && (b.Center-p).magnitude<.5f+radius)
                {
                    b.dead=true;b.body.gameObject.SetActive(false);a.Blast(g,m,b.Center);
                }
        }
        bool Intact(Vector2 p)=>g.Distance(p-V(0,.12f))<0;
        public void Step(Motor m,float dt)
        {
            foreach(var a in gear)
            {
                if(a.dead||a.p.x>=g.Limit-.08f)continue;
                float gap=g.Distance(a.p+V(0,.065f));
                if(gap<.008f){a.fall=0;continue;}
                a.fall+=dt*24;
                a.p.y-=Min(gap,a.fall*dt);
                a.body.position=a.p;
            }
            Bounce(m,dt,0);
        }
        public void Bounce(Motor m,float dt,int id)
        {
            padTimer[id]-=dt;
            if(m.Grounded&&padTimer[id]<=0)
            foreach(var p in pads)
                if(Abs(m.Pos.x-p.x)<.93f&&Abs(m.Pos.y-p.y-.68f)<.33f&&Intact(p))
                {m.Kick(V(3,29));padTimer[id]=.32f;break;}
        }

        public void Render(Vector2 cam,Vector2 view,float t,Motor m,bool gate)
        {
            float h=view.y*1.09f;
            float w=Max(h*2,view.x*1.15f);
            sky.localScale=new Vector3(w,h,1);
            sky.position=V(cam.x,cam.y-h*.5f);
            // Move UVs instead of the backdrop edges to keep even ultrawide displays covered.
            back.SetVector("_Scroll",new Vector4(cam.x*.0035f,(cam.y-5)*.007f,1,cam.x/Ground.Length));
            var f=foreground;
            // Staggered bleed valves, weld sparks and a warning lamp over the yard.
            foreach(var a in gear)
            {
                if(a.dead || Abs(a.p.x-cam.x)>view.x*.6f)continue;
                if(a.body.name=="Fuel")continue;
                if(a.start.x==33.2f||a.start.x==70||a.start.x==111||a.start.x==161||
                   a.start.x==214||a.start.x==252||a.start.x==312||a.start.x==355)
                {
                    Vector2 vent=a.p+V(-.71f,3.31f);
                    for(int k=0;k<17;k++)
                    {
                        float u=Repeat(.38f*t+.059f*k,1);
                        var q=vent+V(2.3f*u*u+.16f*Sin(k*14+u*4)*u,3.7f*u);
                        f.Dot(q,.19f+.8f*u,C(0xfff4de,(byte)(92*(1-u))),1.3f,true);
                    }
                }
            }
            if(cam.x<53)
            {
                var lamp=V(35.1f,9.03f);
                if(Intact(lamp))
                {
                    f.Dot(lamp,.11f,C(0xff470d));
                    f.Dot(lamp,.59f,C(0xff4521,(byte)(115+105*Sin(t*4))),1,true);
                }
                if(Intact(V(27.8f,9.5f)) && Sin(t*2.3f)>.2f)
                {
                    var joint=V(27.8f,8.44f);
                    f.Dot(joint,.45f,C(0xffdc67,159),1,true);
                    for(int j=0;j<13;j++)
                    {
                        float a=Repeat(t*1.32f+.147f*j,1);
                        Vector2 v=V(Sin(j*85)*1.6f,.81f-3*a);
                        Vector2 p=joint+v*a;
                        f.Line(p,p+v*.055f,.023f,C(0xffb12d,(byte)(255*(1-a))));
                        f.Dot(p,.032f,C(0xffffac,(byte)(255*(1-a))));
                    }
                }
            }
            foreach(var p in fittings)
            {
                if(Abs(cam.x-p.x)>view.x*.58f+3||g.Distance(p)>-.56f)continue;
                var a=p-V(1.55f,0);var b=p+V(1.55f,0);
                if(g.Distance(a)>-.32f||g.Distance(b)>-.32f)continue;
                // Splice plates over load-bearing sections, lost if rock is chipped away.
                var c=p-V(0,.98f);
                if(g.Distance(c)<-.25f)
                {
                    f.Line(a+V(.28f,0),c,.24f,C(0x362328));
                    f.Line(a+V(.28f,0),c,.155f,C(0x765342));
                    f.Line(p,c,.28f,C(0x352327)); f.Line(p,c,.17f,C(0x765342));
                    f.Dot(c,.108f,C(0x25191b)); f.Dot(c,.064f,C(0xc79c70));
                }
                f.Line(a-V(.04f,.04f),b+V(.04f,-.04f),.39f,C(0x261718));
                f.Line(a,b,.304f,C(0x715042));f.Line(a+V(0,.112f),b+V(0,.112f),.036f,C(0xb9916e));
                for(int i=0;i<5;i++)
                {
                    var q=a+V(.186f+i*.68f,0);
                    f.Dot(q,.084f,C(0x26191b));f.Dot(q+V(0,.015f),.052f,C(0xb39779));
                    f.Dot(q+V(0,.04f),.024f,C(0xffd295));
                }
            }
            foreach(var p in rails)
            {
                if(Abs(cam.x-p.x)>view.x*.56f+2||!Intact(p)||
                    (Abs(g.Distance(p+Vector2.right))>.15f&&Abs(g.Distance(p-Vector2.right))>.15f))continue;
                for(int j=0;j<3;j++)
                {
                    float x=p.x-1+j;
                    Vector2 a=V(x,p.y-.02f),b=V(x,p.y+.39f);
                    if(g.Distance(a)<-.1f||g.Distance(a)>.17f)continue;
                    f.Line(a,b,.076f,C(0x8f420e));f.Line(a+V(.01f,0),b,.042f,C(0xffc335));
                    if(j<2&&Abs(g.Distance(a+Vector2.right))<.16f)
                    {
                        f.Line(b,b+Vector2.right,.082f,C(0xab4c0b));
                        f.Line(b+V(0,.025f),b+V(1,.025f),.055f,C(0xffdb4e));
                    }
                }
            }
            foreach(var p in lights)
            {
                if(Abs(cam.x-p.x)>view.x*.56f+2||g.Distance(p)>-.34f)continue;
                var d=V(.39f,0);
                f.Line(p-d,p+d,.21f,C(0x44220f));
                f.Dot(p,1.53f,C(0xff820b,144),.8f,true);
                f.Line(p-d*.85f,p+d*.85f,.12f,C(0xffac22));f.Line(p-d*.72f,p+d*.72f,.061f,C(0xfff1a0));
            }
            foreach(var p in pads)
            {
                if(Abs(cam.x-p.x)>view.x*.6f+2||!Intact(p)||g.Distance(p+V(0,.29f))<.17f)continue;
                f.Line(p-V(.95f,0),p+V(.95f,0),.4f,C(0x322625));
                f.Line(p-V(.86f,-.09f),p+V(.86f,.09f),.21f,C(0x70605a));
                for(float j=-.65f;j<=.67f;j+=.32f)f.Line(p+V(j,.03f),p+V(j+.14f,.19f),.145f,C(0xffab25));
                f.Line(p-V(.74f,-.22f),p+V(.74f,.22f),.055f,C(0x91fff9));
                for(int j=0;j<2;j++)
                {
                    float k=Repeat(t*1.6f+j*.5f,1);
                    var z=p+V(0,.57f+k*.68f);var c=C(0x00efff,(byte)(255*(1-k)));
                    f.Line(z-V(.25f,.17f),z,.085f,c);f.Line(z,z+V(.25f,-.17f),.085f,c);
                }
            }
            if(gate)
            {
                float x=g.Limit-.06f;
                f.Line(V(x,-12),V(x,30),.16f,C(0xff4439,55));
                f.Line(V(x,-12),V(x,30),.045f,C(0xff6545,182));
                for(int i=-12;i<30;i++)
                {
                    float y=i-Repeat(t*.72f,1);
                    f.Line(V(x,y),V(x,y+.47f),.071f,C(0xffe277));
                }
            }
            if(g.Ray(m.Pos,Vector2.down,2,0,out var floor))
                f.Dot(floor,.68f,C(0x331309,162),.18f,true);
            f.Draw();
        }
        public void Dispose(){Object.Destroy(canyon);}
    }
}
