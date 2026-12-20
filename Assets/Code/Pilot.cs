using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Kickback
{
    // All poses are constructed in a facing-right frame, then reflected at write time.
    // Only the presentation changes. The motor owns the capsule in every pose.
    public sealed class Pilot : MonoBehaviour
    {
        // Palette is instance-local. Reflections, shadows and the floating tag
        // all come from the same suit, while weapons and exhaust stay neutral.
        static readonly (Color32 main,Color32 rim,Color32 shade,Color32 dark)[] suits = {
            (RGB(0x10e7ef),RGB(0xabfff7),RGB(0x0094a9),RGB(0x006579)),
            (RGB(0xffb52b),RGB(0xffec99),RGB(0xe27511),RGB(0x9b420f)),
            (RGB(0xbbf431),RGB(0xedffa2),RGB(0x76b827),RGB(0x366c1a)),
            (RGB(0xc784ff),RGB(0xf1d0ff),RGB(0x8943cb),RGB(0x54288d))
        };
        int slot;
        public void SetSlot(int playerSlot) => slot=Clamp(playerSlot,0,3);
        public static Color32 SlotColor(int playerSlot) => suits[Clamp(playerSlot,0,3)].main;
        Color32 Suit => suits[slot].main;
        Color32 Glint => suits[slot].rim;
        Color32 Shade => suits[slot].shade;
        Color32 Deep => suits[slot].dark;
        static readonly Color32 Ink = RGB(0x071725), Steel = RGB(0x5f7681),
            Dark = RGB(0x26313c), Shine = RGB(0xc6d9dc), Gold = RGB(0xffc332),
            Heat = RGB(0xe95015), White = RGB(0xf9ffff);
        static Color32 RGB(int code) => new Color32((byte)(code>>16), (byte)(code>>8), (byte)code, 255);
        static Vector2 P(float x, float y) => new Vector2(x,y);
        static Vector2 Up(Vector2 v) => P(-v.y,v.x);

        const int Sides = 32;
        static readonly Vector2[] ring = MakeRing();
        static Vector2[] MakeRing()
        {
            var r = new Vector2[Sides];
            for (int i=0; i<Sides; i++) r[i] = P(Cos(i*2*PI/Sides),Sin(i*2*PI/Sides));
            return r;
        }

        readonly List<Vector3> vertices = new List<Vector3>(4096);
        readonly List<Color32> colors = new List<Color32>(4096);
        readonly List<int> indices = new List<int>(12288);
        Mesh mesh;
        Transform model;
        int facing = 1;
        float cycle, press, running, airborne, lean, impact;
        Vector2 gx, gy, gun;

        void Awake()
        {
            mesh = new Mesh { name="Pilot silhouette" };
            mesh.MarkDynamic();
            model = new GameObject("Pilot artwork").transform;
            model.SetParent(transform,false);
            model.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = model.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = Art.Material(Texture2D.whiteTexture);
            r.sortingOrder = 18;
        }

        void OnDestroy()
        {
            if (mesh) Destroy(mesh);
            if (model) Destroy(model.gameObject);
        }

        void Vertex(Vector2 v, Color32 c)
        {
            vertices.Add(new Vector3(v.x*facing, v.y, 0));
            colors.Add(c);
        }

        void Triangle(int a, int b, int c, bool clockwise)
        {
            if ((facing < 0) == clockwise) (b,c) = (c,b);
            indices.Add(a); indices.Add(b); indices.Add(c);
        }

        void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 tint)
        {
            int k = vertices.Count;
            Vertex(a,tint); Vertex(b,tint); Vertex(c,tint); Vertex(d,tint);
            bool cw = Vector2.Dot(Up(b-a),c-a)<0;
            Triangle(k,k+1,k+2,cw);
            Triangle(k,k+2,k+3,cw);
        }

        void Disc(Vector2 p, float r, Color32 c, float aspect = 1)
        {
            int stride = r>=.16f ? 1 : (r>=.065f ? 2 : 4);
            int k = vertices.Count;
            for (int i=0; i<Sides; i+=stride)
            {
                Vertex(p+P(ring[i].x,ring[i].y*aspect)*r,c);
                int j = i/stride;
                if (j>1) Triangle(k,k+j-1,k+j,false);
            }
        }

        void Line(Vector2 a, Vector2 b, float width, Color32 c, bool cap=false)
        {
            var side = Up((b-a).normalized)*(width*.5f);
            Quad(a-side,b-side,b+side,a+side,c);
            if (!cap) return;
            Disc(a,width*.5f,c); Disc(b,width*.5f,c);
        }

        // Two-bone IK. Offsetting the midpoint bends the limb without stretching
        // it on the short side of an incline or while the rider tucks into a jump.
        static Vector2 Joint(Vector2 a, Vector2 b, float length, float side)
        {
            var v = b-a;
            var bend = Sqrt(Max(.0001f,length*length - .25f*v.sqrMagnitude));
            return (a+b)*.5f + Up(v.normalized)*bend*side;
        }

        void Limb(Vector2 a, Vector2 b, Vector2 c, float w, bool front)
        {
            Line(a,b,w,Ink,true); Line(b,c,w*.9f,Ink,true);
            Color32 paint = front ? Suit : Shade;
            Line(a,b,w*.55f,paint,true); Line(b,c,w*.47f,paint,true);
            if (front) Line(a+P(0,.023f),b+P(0,.023f),.017f,Glint);
        }

        void Leg(Vector2 hip, Vector2 normal, float phase, Vector2 velocity, bool near)
        {
            // The support portion of the stride advances by distance travelled.
            // Its duration and reach correspond to the 2.4 m gait in Pose.
            const float duty = .31f;
            float t = Repeat(phase,1);
            float swing = Clamp01((t-duty)/(1-duty));
            float step = t<duty ? Lerp(.372f,-.372f,t/duty) : SmoothStep(-.372f,.372f,swing);
            float lift = Sin(PI*swing)*.205f*running;
            var along = P(normal.y,-normal.x);
            var reach = Lerp((near ? -.18f : .175f)*(1+press*.52f),step,running);
            var stance = P(0,-.36f) + normal*(-.232f+lift) + reach*along;

            var kneeUp = Clamp(velocity.y/15,-1,1);
            var trail = Clamp(velocity.x/18,-1,1);
            var tuck = near ? P(-.27f, -.46f+.075f*kneeUp) : P(.14f,-.38f-.09f*kneeUp);
            tuck.x -= .18f*trail;
            var ankle = Vector2.Lerp(stance,tuck,airborne);
            var knee = Joint(hip,ankle,.286f,1);
            Limb(hip,knee,ankle,.164f,near);
            var shoe = Vector2.Lerp(along, P(1,-.34f),airborne).normalized;
            var sole = ankle - Up(shoe)*.026f;
            Line(sole-shoe*.025f,sole+shoe*.112f,.134f,Ink,true);
            Line(sole,sole+shoe*.087f,.058f,near ? Shade : Deep,true);
            Line(sole+Up(shoe)*.016f,sole+shoe*.083f+Up(shoe)*.016f,.026f,near ? Glint : Suit);
        }

        void Pack(Vector2 p, bool firing, Vector2 velocity, float time)
        {
            var axis = P(.12f,1).normalized;
            var bottom = p-.165f*axis;
            if (firing)
            {
                var tail = P(-.155f-velocity.x*.013f,-1).normalized;
                var side = Up(tail);
                for (int i=0; i<2; i++)
                {
                    var a = bottom + P(i*.113f-.055f,-.065f);
                    var b = a + tail*(.54f+.08f*Sin(73*time+i*2.7f));
                    Quad(a-side*.083f,a+side*.083f,b+.009f*side,b-.009f*side,Heat);
                    var tip = b-tail*.108f;
                    Quad(a-side*.065f,a+side*.065f,tip+.005f*side,tip-.005f*side,Gold);
                    Line(a,a+.207f*tail,.059f,White,true);
                }
            }
            Line(bottom,p+.159f*axis,.263f,Ink,true);
            Line(bottom-.017f*axis,p+.151f*axis,.196f,Dark,true);
            Line(bottom+.065f*axis,p+.15f*axis,.153f,Steel,true);
            Line(p+P(-.073f,-.019f),p+P(-.057f,.15f),.024f,Shine);
            Line(p+P(-.084f,.06f),p+P(.067f,.041f),.066f,Ink);
            Disc(p+P(-.037f,.05f),.03f,Gold);
            Line(bottom+P(-.113f,0),bottom+P(.105f,-.022f),.055f,Ink);
            Line(bottom+P(-.075f,.041f),bottom+P(.081f,.025f),.03f,firing ? Gold : Steel);
        }

        void Helmet(Vector2 head, Vector2 look)
        {
            Disc(head,.269f,Ink);
            Disc(head,.229f,Shade);
            Disc(head+P(.009f,.025f),.204f,Suit);
            Disc(head+P(-.035f,.101f),.146f,Glint,.77f);
            Disc(head+P(-.011f,.051f),.167f,Suit,.83f);
            var eye = head + P(.076f,.00f) + look*.049f;
            var forward = P(1, look.y*.27f).normalized;
            var a = eye-forward*.102f;
            var b = eye+forward*.091f;
            Line(head-P(.226f,0),a,.041f,Deep);
            Line(a,b,.164f,Ink,true);
            Line(a+P(.004f,.016f),b,.096f,Dark,true);
            Line(a+P(.01f,.031f),b+P(-.004f,.024f),.032f,Steel,true);
            Disc(b+P(-.008f,.007f),.025f,White,1.33f);
            Disc(head+P(-.137f,.125f),.032f,White,.85f);
        }

        Vector2 G(float x, float y) => gun + gx*x + gy*y;
        void Block(float x1, float y1, float x2, float y2, Color32 c)
        {
            Quad(G(x1,y1),G(x2,y1),G(x2,y2),G(x1,y2),c);
        }

        void Weapon(int type)
        {
            Line(G(.28f,-.03f),G(.225f,-.205f),.116f,Ink,true);
            if (type == 2)
            {
                // The launch tube has a wide lip, sight and striped breech.
                Block(-.034f,-.139f,.955f,.139f,Ink);
                Block(.012f,-.098f,.862f,.10f,RGB(0x536342));
                Block(.016f,.005f,.871f,.089f,RGB(0x9da665));
                Block(.017f,.062f,.873f,.085f,RGB(0xddda90));
                Block(-.055f,-.172f,.083f,.171f,Ink);
                Block(-.019f,-.121f,.044f,.129f,Steel);
                Block(.142f,-.099f,.206f,.094f,Gold);
                Block(.244f,-.099f,.282f,.094f,Gold);
                Block(.33f,.101f,.534f,.193f,Ink);
                Block(.362f,.137f,.491f,.16f,Heat);
                Block(.84f,-.176f,.981f,.176f,Ink);
                Block(.875f,-.115f,.941f,.123f,Steel);
                Block(.877f,.029f,.944f,.107f,Shine);
                Block(.774f,-.09f,.818f,.088f,Heat);
            }
            else if (type == 1)
            {
                Block(.021f,-.085f,.968f,.099f,Ink);
                Block(.065f,-.041f,.39f,.047f,RGB(0x9a4727));
                Block(.357f,-.007f,.963f,.061f,Steel);
                Block(.371f,.035f,.95f,.066f,Shine);
                Block(.394f,-.118f,.878f,-.015f,Ink);
                Block(.565f,-.081f,.86f,-.044f,Steel);
                Block(.454f,-.152f,.779f,.002f,Ink);
                Block(.486f,-.12f,.746f,-.024f,Heat);
                for(int i=0; i<4; i++) Block(.525f+i*.055f,-.095f,.553f+i*.055f,-.024f,Gold);
                Block(.926f,-.077f,.989f,.103f,Ink);
                Block(.847f,.081f,.904f,.137f,Heat);
            }
            else
            {
                Line(G(.408f,-.056f),G(.465f,-.23f),.143f,Ink);
                Line(G(.412f,-.073f),G(.46f,-.198f),.075f,Steel);
                Block(.036f,-.098f,.321f,.087f,Ink);
                Block(.067f,-.049f,.245f,.044f,Steel);
                Block(.225f,-.083f,.997f,.071f,Ink);
                Block(.264f,-.036f,.767f,.042f,Dark);
                Block(.321f,.034f,.731f,.07f,Shine);
                Block(.747f,-.016f,.943f,.021f,Steel);
                Block(.34f,.067f,.51f,.134f,Ink);
                Block(.944f,-.063f,.979f,.058f,Steel);
                Block(.358f,-.026f,.438f,.015f,Gold);
                for(int i=0; i<3; i++) Block(.535f+i*.062f,-.024f,.563f+i*.062f,.016f,Steel);
                Block(.842f,.039f,.892f,.116f,Ink);
            }
        }

        public void Pose(Motor motor, Vector2 position, Vector2 aim, int weapon, float flash, bool brake, float time, float dt)
        {
            if (Abs(aim.x)>.035f) facing = aim.x>0 ? 1 : -1;
            model.position = position;
            vertices.Clear(); colors.Clear(); indices.Clear();
            var v = P(motor.Vel.x*facing,motor.Vel.y);
            var n = motor.Grounded ? P(motor.Normal.x*facing,motor.Normal.y) : Vector2.up;
            if (n.y<.1f) n = Vector2.up;
            var speed = Vector2.Dot(v,P(n.y,-n.x));
            if (motor.Grounded) cycle = Repeat(cycle+dt*speed/2.4f,1);
            running = MoveTowards(running,Clamp01(Abs(speed)/5f),dt*11);
            airborne = MoveTowards(airborne,motor.Grounded ? 0 : 1,dt*(motor.Grounded ? 23 : 12));
            press = MoveTowards(press,brake && motor.Grounded ? 1 : 0,dt*10);
            lean = Lerp(lean,Clamp(motor.Vel.x/11,-1,1),1-Exp(-dt*16));
            impact = Max(flash,impact*Exp(-dt*20));
            float bob = (.02f*Sin(4*PI*cycle-1.4f)*running*(1-airborne))
                      + .008f*Sin(time*4.2f) - .1f*press;
            gx = aim.sqrMagnitude>.001f ? P(aim.x*facing,aim.y).normalized : Vector2.right;
            gy = Up(gx);
            var anchor = P(0,.12f);
            gun = anchor - gx*(impact*(weapon==0 ? .045f : .091f));
            float incline = lean*facing*.106f - impact*.04f;
            var hip = P(-n.x*.115f,-.119f+bob);
            var shoulder = P(incline*.62f-.027f,.108f+bob);
            var head = P(.018f+incline-.137f*press,.411f+bob+.042f*press);
            head.x = Lerp(head.x,-.312f,Max(0,gx.y)*Max(0,gx.y));
            var pack = shoulder+P(-.243f,-.018f);

            Leg(hip,n,cycle,v,false);
            Pack(pack,motor.Jetting,v,time);
            var fore = G(.558f,weapon==0 ? -.084f : -.134f);
            Limb(shoulder,Joint(shoulder,fore,.295f,-1),fore,.134f,false);
            Line(hip,shoulder,.241f,Ink,true);
            Line(hip,shoulder,.159f,Suit,true);
            Line(hip+P(-.071f,.016f),hip+P(.091f,.016f),.086f,Ink,true);
            Line(shoulder,head,.172f,Ink,true);
            Line(shoulder,head,.095f,Shade,true);
            Leg(hip,n,cycle+.5f,v,true);
            Helmet(head,gx);
            Weapon(weapon);
            Disc(fore,.073f,Ink);
            Disc(fore,.043f,Shade);
            var grip = G(.246f,-.107f);
            Limb(shoulder,Joint(shoulder,grip,.222f,-1),grip,.146f,true);
            Disc(grip,.076f,Ink);
            Disc(grip,.045f,Suit);

            var tag = P(0,.879f+.025f*Sin(time*4)+.35f*Pow(Max(0,gx.y),6));
            Quad(tag+P(-.013f,0),tag+P(.013f,0),tag+P(.215f,.322f),tag+P(-.215f,.322f),Ink);
            Quad(tag+P(-.01f,.083f),tag+P(.01f,.083f),tag+P(.132f,.274f),tag+P(-.132f,.274f),Suit);
            Line(tag+P(-.119f,.257f),tag+P(.119f,.257f),.032f,Glint);
            mesh.Clear(false);
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices,0,false);
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(3.6f,3.6f,1));
        }
    }
}
