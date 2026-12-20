using UnityEngine;
using static UnityEngine.Mathf;
using static Kickback.Art;
namespace Kickback
{
    public sealed partial class Playground
    {
        GUIStyle type;
        Font strong,body,mono;
        Texture2D circle;
        bool shakes=true;
        readonly string[] gunsText={"ASSAULT RIFLE","SHOTGUN","ROCKET LAUNCHER"};
        static readonly Color ink=C(0x101920),coal=C(0x222d33),white=C(0xfbf6e4),silver=C(0xb9c7c9),
            amber=C(0xffb123),cyan=C(0x24f6fa),red=C(0xff4f52);
        float scale,sw,sh;
        void SetupHud()
        {
            strong=Font.CreateDynamicFontFromOSFont(new[]{"Impact","Bahnschrift","Arial"},32);
            body=Font.CreateDynamicFontFromOSFont(new[]{"Arial","Bahnschrift"},26);
            mono=Font.CreateDynamicFontFromOSFont(new[]{"Consolas","Courier New"},24);
            circle=new Texture2D(32,32,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            for(int i=0;i<32;i++)for(int j=0;j<32;j++)circle.SetPixel(i,j,new Color(1,1,1,Clamp01(15.5f-(V(i,j)-V(15.5f,15.5f)).magnitude)));
            circle.Apply();
        }
        void Box(float x,float y,float w,float h,Color tint)
        {
            if(w<=0||h<=0)return;
            GUI.color=tint;GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture);
        }
        void Round(float x,float y,float r,Color tint)
        {
            GUI.color=tint;GUI.DrawTexture(new Rect(x-r,y-r,r*2,r*2),circle);
        }
        void Bar(float x,float y,float w,float h,float angle,Color c)
        {
            var mat=GUI.matrix;
            GUI.matrix=mat*Matrix4x4.TRS(new Vector3(x,y,0),Quaternion.Euler(0,0,angle),Vector3.one);
            Box(0,-h*.5f,w,h,c); GUI.matrix=mat;
        }
        void Label(float x,float y,string value,int size,Color color,Font font,bool center=false)
        {
            type.fontSize=RoundToInt(size*scale);type.font=font;
            type.alignment=center?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft;
            type.normal.textColor=color;
            var mat=GUI.matrix;
            GUI.matrix=Matrix4x4.identity; GUI.color=Color.white;
            float w=Max(700,Screen.width);
            GUI.Label(new Rect(RoundToInt(x*scale)-(center?w*.5f:0),RoundToInt(y*scale)-40,w,80),value,type);
            GUI.matrix=mat;
        }
        void Bolt(float x,float y)
        {
            Round(x,y,4,C(0x070c10));Round(x,y-.6f,2.8f,C(0x98a1a1));Bar(x-1.6f,y+1,4,1,-43,ink);
        }
        void Plate(float x,float y,float w,float h)
        {
            Box(x+3,y+4,w,h,C(0x181416,112));Box(x,y,w,h,C(0x171412));
            Box(x+1,y+1,w-2,h-2,C(0x877a67));Box(x+2,y+2,w-4,h-4,C(0x3a474c));
            Box(x+4,y+4,w-8,h-8,ink);Box(x+5,y+6,w-10,h*.41f,C(0x263239));
            Box(x+3,y+2,w-6,1,C(0xc3c0aa));Box(x+3,y+h-3,w-6,1,C(0x806d60));
            Bolt(x+8,y+8);Bolt(x+w-8,y+h-8);
        }
        void Chevron(float x,float y,Color tint,float d=1)
        {
            Bar(x,y-6*d,9*d,4*d,45,tint);Bar(x,y+6*d,9*d,4*d,-45,tint);
        }
        void Weapon(float x,float y)
        {
            int id=guns.Weapon;
            if(id==2)
            {
                Box(x,y-7,69,14,silver);Box(x+1,y-9,6,18,white);Box(x+8,y-4,60,3,white);
                Box(x+12,y-8,5,16,coal);Box(x+53,y-8,6,16,coal);Box(x+59,y-9,13,18,amber);
                Box(x+35,y-14,13,6,white);Bar(x+46,y+5,14,6,102,white);
            }
            else
            {
                Box(x,y-3,18,10,silver);Box(x,y-5,4,15,white);
                Box(x+14,y-5,30,10,white);Box(x+42,y-4,29,4,white);
                Box(x+69,y-6,5,7,silver);Bar(x+23,y+1,14,6,113,silver);
                if(id==0)
                {
                    Bar(x+34,y+1,15,9,74,white);Box(x+23,y-10,16,4,silver);Box(x+39,y-4,18,6,silver);
                }
                else {Box(x+32,y+1,36,3,silver);Box(x+40,y,19,7,amber);}
            }
        }
        void OnGUI()
        {
            if(!eye||!circle)return;
            type??=new GUIStyle(GUI.skin.label){padding=new RectOffset(),wordWrap=false,clipping=TextClipping.Overflow};
            scale=Clamp(Min(Screen.width/1536f,Screen.height/864f),.58f,2.7f);
            sw=Screen.width/scale;sh=Screen.height/scale;
            GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            if(lobby)LobbyMenu();
            else if(menu)ShiftMenu();
            else
            {
                if(Event.current.type==EventType.Repaint) DrawHUD();
                if(online)SquadHud();
                else if(paused)PauseMenu();
            }
            GUI.color=Color.white;
            GUI.matrix=Matrix4x4.identity;
        }
        void DrawHUD()
        {
            if(hit>0)
            {
                Color hurt=C(0xff195d,(byte)(hit*450));
                Box(0,0,sw,10,hurt);Box(0,sh-10,sw,10,hurt);Box(0,0,10,sh,hurt);Box(sw-10,0,10,sh,hurt);
            }
            // The nameplate and kilometer strip are a single continuous journey marker.
            int zone=Clamp(FloorToInt(motor.Pos.x/36),0,9);
            Plate(19,18,335,61);
            Box(32,28,126,40,amber);
            for(int i=0;i<3;i++)Bar(34+i*6,42,15,3,-68,ink);
            Label(53,48,"KICKBACK",23,ink,strong);
            Label(172,39,practice?"FREE PRACTICE":Layout.Names[zone],18,white,strong);
            Label(301,40,$"{FloorToInt(motor.Pos.x):000}m",15,silver,mono);
            Box(172,57,166,6,C(0x414d53));Box(172,57,166*Clamp01(motor.Pos.x/360f),6,amber);
            for(int j=1;j<10;j++)Box(172+j*16.6f,57,2,6,ink);

            if(boss.Alive)
            {
                float x=sw-475;
                Plate(x,18,455,58);
                Label(x+19,47,"GUNSHIP  "+boss.Phase,20,white,strong);
                for(int i=0;i<24;i++)
                {
                    float fill=Clamp01(boss.Health01*24-i);
                    Box(x+126+i*13,37,11,19,C(0x592530));
                    Box(x+126+i*13,37,11*fill,19,C(0xff3157));
                    Box(x+126+i*13,38,11*fill,5,C(0xff8391));
                }
            }
            else if(!practice)
            {
                float bx=sw-218;
                Plate(bx,18,198,61);
                bool go=Remaining==0;
                var col=go?cyan:red;
                if(!go)
                {
                    Box(bx+18,42,29,11,col);Box(bx+24,36,17,23,col);
                    Round(bx+32,47,8,ink);Round(bx+32,47,4,col);
                    Box(bx+15,32,4,12,col);Box(bx+46,32,4,12,col);
                }
                else {Chevron(bx+22,48,col);Chevron(bx+33,48,col);}
                Label(bx+61,48,complete?"ALL CLEAR":go?"PUSH RIGHT":"HOSTILES",21,white,strong);
                if(!go)Label(bx+148,48,$"{Remaining:00}",27,col,strong);
                if(!go)
                {
                    Vector2 p=eye.WorldToViewportPoint(Closest(motor.Pos));
                    if(p.x<.025f||p.x>.975f||p.y<.055f||p.y>.945f)
                    {
                        var u=V((p.x-.5f)*sw,(.5f-p.y)*sh);
                        var z=V(sw,sh)*.5f+u/Max(Abs(u.x)/(sw*.5f-33),Abs(u.y)/(sh*.5f-95));
                        Round(z.x,z.y,14,ink);Round(z.x,z.y,11,col);
                        Bar(z.x,z.y,9,4,Atan2(u.y,u.x)*Rad2Deg,ink);
                    }
                }
            }
            float y=sh-103;
            Plate(19,y,416,85);
            Label(38,y+26,online?"P"+(net.Self+1):"P1",23,online?SlotTint(net.Self):cyan,strong);
            for(int i=0;i<6;i++)
            {
                var c=health>i?(online?SlotTint(net.Self):cyan):coal;
                Box(73+i*19,y+18,16,16,c);Box(73+i*19,y+18,16,3,Color.Lerp(c,white,.38f));
            }
            Label(38,y+57,"JET",18,white,strong);
            Box(73,y+50,111,12,C(0x404444));
            Box(73,y+50,111*motor.Fuel,12,motor.Fuel>.24f?amber:red);
            for(int j=1;j<10;j++)Box(73+j*11.1f,y+50,2,12,ink);
            Box(199,y+12,2,60,C(0x445054));
            Weapon(217,y+40);
            Box(217,y+65,75,3,coal);Box(217,y+65,75*(1-guns.Cooldown/guns.Cycle),3,amber);
            Label(305,y+29,gunsText[guns.Weapon],guns.Weapon==2?16:18,white,strong);
            for(int i=0;i<3;i++)
            {
                bool on=guns.Weapon==i; Box(305+32*i,y+47,26,21,on?amber:coal);
                Label(318+32*i,y+57,(i+1).ToString(),16,on?ink:silver,mono,true);
            }
            if(helpTime>0&&sw>1125)
            {
                float x=sw-656;
                Box(x,sh-61,636,40,C(0x0b151d,227));
                void Bind(float left,string key,string action,float gap)
                {
                    Label(x+left,sh-41,key,16,amber,mono);
                    Label(x+left+gap,sh-41,action,16,white,body);
                }
                Bind(16,"A/D","Move",35); Bind(113,"SPACE","Jump",54);
                Bind(232,"RMB","Jet",36); Bind(315,"LMB","Fire",36);
                Bind(403,"1-3","Guns",36);
                if(online)Bind(509,"ESC","Leave",36);else Bind(509,"F1","Controls",26);
            }
            else
            {
                Box(sw-164,sh-58,144,36,C(0x101920,228));
                Label(sw-151,sh-40,online?"ESC    LEAVE":"F1    CONTROLS",17,white,body);
            }
            if(motor.Fuel<.98f&&!motor.Grounded)
            {
                Vector2 p=eye.WorldToScreenPoint(renderPos);
                float ax=p.x/scale-17,ay=sh-p.y/scale+36;
                Box(ax,ay,34,5,ink);Box(ax+1,ay+1,32*motor.Fuel,3,amber);
            }
            if(clock>0&&!paused)
            {
                Box(sw*.5f-151,99,302,44,C(0x101920,236));
                Label(sw*.5f,121,message,22,amber,strong,true);
            }
            if(stats&&!paused)
            {
                Box(21,96,275,82,C(0x0e151b,235));
                Label(34,117,$"VX {motor.Vel.x,6:F2}   VY {motor.Vel.y,6:F2}",18,white,mono);
                Label(34,140,$"X  {motor.Pos.x,6:F2}   Y  {motor.Pos.y,6:F2}",18,white,mono);
                Label(34,162,$"{(motor.Jetting?"THRUST":motor.Grounded?"GROUND":"AIR"),-8}   120 Hz   {1/Max(.001f,Time.smoothDeltaTime):0} FPS",16,cyan,mono);
            }
            if(paused)return;
            float rx=reticle.x/scale,ry=sh-reticle.y/scale;
            for(int i=0;i<4;i++)
            {
                float r=6+guns.Flash*4;
                Color inner=flash>0?red:white;
                if(i<2)
                {
                    float x=rx+(i==0?r:-r-10);
                    Box(x,ry-2,10,4,ink);Box(x+1,ry-1,8,2,inner);
                }
                else
                {
                    float by=ry+(i==2?r:-r-10);
                    Box(rx-2,by,4,10,ink);Box(rx-1,by+1,2,8,inner);
                }
            }
            Round(rx,ry,3.2f,ink);Round(rx,ry,1.72f,cyan);
        }

        void PauseMenu()
        {
            float x=(sw-730)*.5f,y=(sh-562)*.5f;
            Box(0,0,sw,sh,C(0x07131b,168)); Plate(x,y,730,562);
            Label(x+31,y+45,"KICKBACK",38,amber,strong);
            Label(x+217,y+46,"REDLINE REFINERY     /     PAUSED",22,white,body);
            Box(x+29,y+82,671,2,C(0x687378));
            string[] rows={"A  D|Run","SPACE  /  W|Jump · hold for height","RMB  /  SHIFT|Jetpack · land to refill","S|Brake / fast fall","MOUSE  /  LMB|Aim / shoot","1  2  3  /  WHEEL|Select weapon","T  /  R|Checkpoint / restart","F3|Movement readout","M  /  F11|Audio / fullscreen"};
            int k=0;
            foreach(string row in rows)
            {
                var cell=row.Split('|');
                Label(x+30,y+118+k*34,cell[0],16,amber,mono);Label(x+172,y+118+k*34,cell[1],16,white,body);k++;
            }
            float right=x+386;
            Label(right,y+118,"MOVEMENT TUNING",21,cyan,strong);
            void Slider(float off,string caption,ref float value,float min,float max)
            {
                Label(right,y+off,caption,17,white,body);Label(right+242,y+off,value.ToString("F1"),17,amber,mono);
                GUI.color=Color.white;
                value=GUI.HorizontalSlider(new Rect(right,y+off+15,291,22),value,min,max);
            }
            Slider(155,"Run speed",ref motor.Speed,6,18);
            Slider(207,"Air control",ref motor.AirControl,5,70);
            Slider(259,"Jump height",ref motor.JumpHeight,2,6);
            Slider(311,"Jet climb speed",ref motor.ClimbSpeed,7,18);
            Slider(363,"Gravity",ref motor.Gravity,20,55);
            bool Button(float left,float top,float width,string caption,bool main=false)
            {
                Rect r=new Rect(left,top,width,39);
                bool hover=r.Contains(Event.current.mousePosition);
                Box(left,top,width,39,hover?cyan:main?amber:C(0x35464e));
                Label(left+width*.5f,top+19,caption,17,hover||main?ink:white,body,true);
                GUI.color=Color.white;
                return GUI.Button(r,"",GUIStyle.none);
            }
            if(Button(x+31,y+425,304,practice?"F4   START COMBAT RUN":"F4   START FREE PRACTICE")){practice=!practice;Begin();}
            if(Button(right,y+425,143,shakes?"SHAKE   ON":"SHAKE   OFF"))shakes=!shakes;
            if(Button(right+151,y+425,140,"DEFAULTS"))
            {
                var m=new Motor();
                motor.Speed=m.Speed;motor.JumpHeight=m.JumpHeight;motor.AirControl=m.AirControl;
                motor.Gravity=m.Gravity;motor.ClimbSpeed=m.ClimbSpeed;
            }
            if(Button(x+31,y+489,304,"ESC     RESUME",true))SetPause(false);
            if(Button(right,y+489,143,"RESTART"))Begin();
            if(Button(right+151,y+489,140,"MAIN MENU"))ShowMenu();
        }
    }
}
