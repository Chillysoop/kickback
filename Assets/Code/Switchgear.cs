using UnityEngine;
using static UnityEngine.Mathf;

namespace Kickback
{
    public sealed partial class Playground
    {
        // The same paint and metalwork as the suspended menu. Bake all static
        // parts once, leaving only the readouts and status lamps live.
        sealed partial class ShiftPaint
        {
            void Chips(int x,int y,int width,int height,int amount)
            {
                for(int i=0;i<amount;i++)
                {
                    int a=x+Rand(width-6),b=y+Rand(height);
                    int n=1+Rand(6);
                    Poly(0x38211b,0x915535,a,b,a+n,b-1,a+2,b+1);
                    if(i%5==0)Band(a+1,b+.5f,n,.5f,0xac875e);
                }
            }
            void Hazard(int x,int y,int width)
            {
                Band(x,y,width,6,0x201d17);
                for(int z=x;z<x+width-9;z+=12)
                    Poly(0xffc034,0xb56615,z,y+6,z+4,y,z+10,y,z+6,y+6);
                Chips(x,y+2,width,4,width/6);
            }
            public static Texture2D Housing(int width,int height,bool floor,bool right=false)
            {
                var p=new ShiftPaint(width,height);
                int y=floor?2:8, h=height-10;
                // Braided supply leads and brass ferrules reach the frame.
                for(int i=-1;i<=1;i++)
                {
                    int x=right ? width-26 : 0;
                    float b=y+h*.5f+10*i;
                    p.Band(x,b-4,26,8,0x1e1716);
                    p.Cut(x,b-3,24,5,0,i==-1?0xd95727:i==0?0x54616a:0xb98530,0x331b18);
                    p.Band(x,b-2,24,1,i==0?0x889293:0xff945b);
                    p.Cut(right?width-13:5,b-4,8,8,1,0xb39979,0x423126);
                }
                int x0=right?2:14,w=width-16;
                for (int i=0;i<2;i++)
                {
                    int x=i==0?x0+20:x0+w-47;
                    int b=floor?height-13:0;
                    p.Cut(x,b,30,15,0,0x110e0d,0x201715);
                    p.Cut(x+2,b,26,15,0,0xb19475,0x52473b);
                    p.Band(x+5,b,20,15,0x312e2a);
                    p.Band(x+6,b,2,15,0x675442);
                    p.Band(x+21,b,2,15,0x76604c);
                }
                int cut=Min(14,h/4);
                p.Cut(x0,y,w,h,cut,0x36201b,0x191311);
                p.Cut(x0+2,y+2,w-4,h-5,cut-1,0xdfbe92,0x87624c);
                p.Cut(x0+3,y+3,w-6,h-7,cut-1,0x756457,0x302826);
                p.Cut(x0+5,y+5,w-10,h-10,cut-2,0x120f0d,0xb09472);
                p.Cut(x0+6,y+6,w-12,h-13,cut-2,0x344045,0x161b20);
                p.Cut(x0+12,y+9,w-24,h-20,cut*.45f,0x252c2f,0x11191f);
                p.Chips(x0+16,y+3,w-32,4,w/9);
                p.Chips(x0+16,y+h-7,w-32,4,w/12);
                p.Chips(x0+12,y+12,w-24,h-22,w/12);
                p.Hazard(x0+w/2-32,floor?y+h-9:y+2,64);
                foreach(int x in new[]{x0+11,x0+w-12})
                {
                    p.Screw(x,y+11,4);p.Screw(x,y+h-12,4);
                }
                if(floor && width>400)
                {
                    p.Cut(37,16,145,23,4,0x0c0f10,0x344045);
                    p.Cut(37,42,145,20,3,0x0c0f10,0x344045);
                    p.Band(67,19,112,17,0x05090d);
                    p.Band(67,45,112,14,0x05090d);
                    p.Band(186,15,2,47,0x060b0e);
                    p.Band(188,15,1,47,0x72614c);
                }
                else if(!floor&&!right)
                {
                    p.Cut(37,21,96,29,4,0xffcc4e,0xdd831a);
                    p.Chips(38,22,94,26,23);
                    p.Band(141,40,width-166,9,0x0c1011);
                }
                return p.Bake("Rail-mounted instrument");
            }

            // Distinct cutaway silhouettes. A second, inset profile defines
            // the negative spaces in the stocks, pump, tube and magazine.
            public static Texture2D Switch(int id,bool selected)
            {
                var p=new ShiftPaint(86,53);
                int light=selected?0xffcb55:0xb1bec1, dim=selected?0xf09418:0x59666a;
                const int dark=0x11191d;
                p.Cut(0,0,86,53,5,0x080b0f,0x514940);
                p.Cut(1,1,84,50,5,selected?light:0x617074,selected?dim:0x3a3937);
                p.Cut(3,3,80,46,3,selected?0x4a3421:0x252c2e,0x0e1316);
                p.Band(7,6,72,7,0x060908);
                p.Band(18,18,1,25,0x485052);
                if (id==0)
                {
                    p.Poly(light,light,21,23,31,23,34,25,40,25,40,21,51,21,51,25,65,25,
                        65,27,75,27,75,25,79,25,79,32,75,32,75,30,65,30,65,33,
                        52,33,56,42,48,43,45,34,41,34,38,43,32,42,35,32,30,32,21,37);
                    p.Poly(dark,dark,23,25,29,25,33,28,33,30,29,30,23,34);
                    p.Band(36,27,27,4,dark);p.Band(42,22,7,2,dark);
                    p.Poly(dark,dark,47,33,50,33,53,40,50,41);
                    for(int i=0;i<3;i++)p.Band(52+4*i,27,2,3,dim);
                }
                else if(id==1)
                {
                    p.Poly(light,light,21,32,34,25,72,25,72,23,75,23,75,25,80,25,80,30,
                        74,30,74,34,68,34,68,37,48,37,48,34,37,34,21,42);
                    p.Poly(dark,dark,23,33,34,27,43,27,43,32,36,32,23,39);
                    p.Band(45,27,33,1.5f,dark); p.Band(49,31,23,1.4f,dark);
                    for(int i=0;i<5;i++)p.Band(50+i*3.5f,33,1.5f,3,dark);
                }
                else
                {
                    p.Poly(light,light,21,23,31,23,31,25,43,25,43,20,56,20,56,25,69,25,69,22,
                        79,22,79,38,69,38,69,36,58,36,58,42,53,42,53,36,44,36,
                        40,43,34,43,37,36,31,36,31,38,21,38);
                    p.Band(23,25,6,11,dark);p.Band(31,27,38,7,dark);
                    p.Band(71,24,6,12,dark);p.Band(45,22,9,3,dark);
                    p.Band(35,27,3,7,dim);p.Band(40,27,1.5f,7,dim);p.Band(65,27,2,7,dim);
                }
                return p.Bake("Weapon selector");
            }

            public static Texture2D Legend(int rows)
            {
                int h=rows*26+26;
                var p=new ShiftPaint(128,h);
                p.Cut(-5,5,130,h-10,10,0x161513,0x100f10);
                p.Cut(-5,7,128,h-15,9,0x957b61,0x594938);
                p.Cut(-5,9,126,h-19,8,0x344047,0x181e24);
                p.Band(1,10,4,h-21,0x101619);
                p.Band(2,10,1,h-21,0xb16a32);
                p.Hazard(15,5,43);p.Hazard(15,h-13,43);
                p.Screw(110,12,3);p.Screw(110,h-13,3);
                for(int i=0;i<rows;i++)
                {
                    int top=15+26*i;
                    p.Cut(8,top,50,22,3,0x0b1217,0x5d5449);
                    p.Cut(9,top+1,48,19,2,0x142027,0x0d161b);
                    if (i>0)p.Band(62,top-3,52,1,0x161c20);
                }
                p.Chips(65,16,52,h-32,11);
                return p.Bake("Control legend");
            }
            public static Texture2D Teammate()
            {
                var p=new ShiftPaint(151,29);
                p.Cut(0,6,27,5,0,0xc65619,0x150c0b);
                p.Cut(0,16,27,5,0,0xd9a54f,0x100b0a);
                p.Cut(11,0,139,28,5,0x130f0d,0x151310);
                p.Cut(12,1,137,25,5,0x92775a,0x5b4436);
                p.Cut(14,2,133,22,4,0x2b343b,0x101a20);
                p.Screw(20,12,3);p.Screw(141,12,3);
                p.Band(50,6,83,14,0x0b1013);
                return p.Bake("Squad badge");
            }
        }
        Texture2D vitals,location,patrol,leader,groundKeys,flightKeys,teammate,falloff;
        readonly Texture2D[] selector=new Texture2D[6];
        void BuildSwitchgear()
        {
            vitals=ShiftPaint.Housing(480,84,true);
            location=ShiftPaint.Housing(307,64,false);
            patrol=ShiftPaint.Housing(191,64,false,true);
            leader=ShiftPaint.Housing(428,64,false,true);
            groundKeys=ShiftPaint.Legend(7);
            flightKeys=ShiftPaint.Legend(6);
            teammate=ShiftPaint.Teammate();
            for(int i=0;i<6;i++) selector[i]=ShiftPaint.Switch(i%3,i>=3);
            falloff=new Texture2D(1,64,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            for(int y=0;y<64;y++)falloff.SetPixel(0,y,new Color(1,1,1,Pow(1-y/63f,2)));
            falloff.Apply(false,true);
        }
        void FreeHud()
        {
            foreach(var t in selector) if(t)Destroy(t);
            foreach(var t in new[]{vitals,location,patrol,leader,groundKeys,flightKeys,teammate,falloff,circle})if(t)Destroy(t);
        }
        void UnitPlate(Texture2D t,float x,float y)
        {
            GUI.color=Color.white; GUI.DrawTexture(new Rect(x,y,t.width*.5f,t.height*.5f),t);
        }
    }
}
