using UnityEngine;
using static Kickback.Art;
using static UnityEngine.Mathf;

namespace Kickback
{
    // Four 65 m flights. Leave the staging altitude between legs clear for
    // aerial combat and for checkpoint restarts. All solids use the live field.
    public static class SkyRoute
    {
        public static void Build(Ground g)
        {
            void Rock(float offset,float y,float w,float h,float tilt=0)=>g.Boulder(342+offset,y,w,h,tilt);
            // Shoulders of the launch canyon, a split chimney and a roof.
            Rock(-18,24,8,16,.41f);Rock(18,23,7,14,-.35f);
            Rock(-1,20,6,1.23f,-.15f);Rock(13,28,9,2,.23f);
            Rock(-18,40,5,16,-.56f);Rock(18,42,5,13,.17f);
            Rock(-8,34,9,2.05f,.13f);Rock(4,42,5,2,-.3f);
            Rock(-12,51,9,2.3f,-.22f);Rock(13,53,9,2.8f,.3f);
            Rock(-1,59,6,1.07f,.13f);
            // Snow cornices breaking away from the mountain.
            Rock(-17,80,6,7,-.35f);Rock(17,80,6,7,.55f);
            Rock(-5,83,7,1.7f,-.25f);Rock(11,88,8,2.5f,.31f);
            Rock(-14,93,5,4.7f);Rock(-1,96,5,1.25f,-.22f);
            Rock(-13,103,10,1.4f,.12f);Rock(10,107,9,1.5f,-.15f);
            Rock(-4,113,3,2.3f);Rock(-15,120,5,3.5f);
            Rock(3,123,9,1.4f,.11f);Rock(16,118,2.2f,4);
            // First debris field. Alternating safe routes around pairs of rocks.
            Rock(1,149,5,2.2f,.25f);Rock(-14,147,4,4);Rock(13,153,3,3);
            Rock(-7,155,4,2,-.3f);Rock(-14,161,5,3.4f);
            Rock(4,161,6,2,.17f);Rock(14,166,4,3);
            Rock(-2,170,2.8f,4.5f);Rock(-12,174,5,3);
            Rock(11,179,8,2.3f,.27f);Rock(-7,184,5,3.6f);
            Rock(2,190,4.7f,1.2f,-.23f);Rock(15,191,3,3.4f);
            // Shattered ring. Rifle chips the thin seams, rockets open shortcuts.
            Rock(-10,215,8,2.6f,.11f);Rock(9,212,5,2.8f);
            Rock(3,220,6.4f,1.5f,.25f);Rock(14,225,4.8f,4);
            Rock(-13,224,4,4.2f);Rock(-3,228,3,2.4f);
            Rock(6,233,3.7f,4);Rock(-8,236,7,1.45f,-.25f);
            Rock(15,242,6,3.2f);Rock(-1,243,5,2.4f,.32f);
            Rock(-13,248,5,3);Rock(6,251,7,1.2f,-.17f);
            for(int i=0;i<32;i++)
            {
                float y=(i<16?146:211)+(i%16)*2.63f;
                float x=Sin(i*4.51f)*15;
                if(Abs(x)>3.8f)Rock(x,y,.56f+.44f*Sin(i*3.75f),.52f+.18f*Cos(i*5));
            }
        }
    }

    sealed class SkyArt
    {
        readonly Material stone;
        readonly MeshRenderer belt,vista;
        readonly Lines air=new("Vapour and orbital dust",-10);
        static Vector2 V(float x,float y)=>new(x,y);
        public SkyArt(Ground g)
        {
            stone=new Material(Resources.Load<Shader>("Canyon")){mainTexture=Resources.Load<Texture2D>("Strata")};
            stone.SetTexture("_Map",g.CreateTexture());stone.SetFloat("_OriginX",324);
            belt=Sprite("Canyon to orbit",6,stone,new Rect(0,0,1,1),36,296);
            belt.transform.position=V(342,-14);
            vista=Sprite("Atmosphere",-18,Material(Resources.Load<Texture2D>("Vista")),new Rect(0,0,1,1),36.2f,90.5f);
        }
        public void Hide(){belt.enabled=vista.enabled=false;air.Draw();}
        public void Dispose()=>Object.Destroy(stone);
        public void Render(float meters,float t)
        {
            belt.enabled=vista.enabled=true;
            float y=7+meters;
            vista.transform.position=V(342,y-10.18f-69.9f*(meters/260));
            // Multi-speed star field. The stronger points wink against the near plane.
            float night=InverseLerp(94,177,meters);
            if(night>0) for(int i=0;i<172;i++)
            {
                float fade=(.64f+.36f*Sin(i*17+t*1.6f))*night;
                Vector2 p=V(324+Repeat(i*27.1286f+7*Sin(i*72),36),
                    y-11+Repeat(i*14.7815f-meters*(.37f+.113f*(i%5))+Cos(i*41)*5,22));
                var color=C(0xd7f8ff,(byte)(213*fade));
                if(i%14==0)
                {
                    air.Dot(p,.27f,C(0x83cdff,(byte)(134*fade)),1,true);
                    air.Line(p-V(.12f,0),p+V(.12f,0),.019f,color);
                    air.Line(p-V(0,.16f),p+V(0,.16f),.022f,color);
                }
                air.Dot(p,.016f+.008f*(i%4),color);
            }
            if(meters<137)
            {
                for(int i=0;i<24;i++)
                {
                    Vector2 p=V(322+Repeat(i*18.227f+t*.81f,40),y-14+Repeat(i*12.342f-meters*.59f,28));
                    air.Dot(p,1.8f+i%5,C(0xfff7f2,(byte)(63*InverseLerp(137,82,meters))),.08f+.04f*(i%3),true);
                }
            }
            if(meters>124)
            {
                // A distant scattering of cold, dark rock with lit edges.
                for(int i=0;i<32;i++)
                {
                    Vector2 p=V(323+Repeat(i*17.72f+Sin(i)*8,38),y-12+Repeat(i*13.32f-meters*.61f,24));
                    float s=.1f+.09f*(i%5),a=t*.16f*(i%3-1)+i*15;
                    byte alpha=(byte)(140*InverseLerp(124,170,meters)*InverseLerp(264,213,meters));
                    var u=V(Cos(a),Sin(a))*s;var v=V(-u.y,u.x);
                    air.Dot(p,s,C(0x292548,alpha),.75f);
                    air.Dot(p+u*.43f,s*.61f,C(0x332854,alpha),.92f);
                    air.Line(p-u*.6f+v*.53f,p+u*.35f+v*.69f,s*.19f,C(0x766696,alpha));
                }
            }
            air.Draw();
        }
    }
}
