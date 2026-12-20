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
        // The OS fallback font may be wider than Impact. Fit each readout
        // into its own metal recess instead of letting it overlap the next one.
        void Readout(float x,float y,string text,float width,int size,Color tint,Font face,bool centered=false)
        {
            type.font=face; type.fontSize=Max(1,RoundToInt(size*scale));
            float fit=type.CalcSize(new GUIContent(text)).x;
            if(fit>width*scale)size=Max(1,FloorToInt(size*width*scale/fit));
            Label(x+(centered?width*.5f:0),y,text,size,tint,face,centered);
        }
        void Lamp(float x,float y,float w,float h,Color c)
        {
            if(w<=0)return;
            Box(x,y,w,h,c);
            Box(x,y,w,Max(1,h*.19f),Color.Lerp(c,white,.36f));
            Box(x,y+h-1,w,1,Color.Lerp(c,ink,.37f));
        }
        void SquadUnit(float y,int slot,int armour)
        {
            var paint=SlotTint(slot);
            UnitPlate(teammate,0,y);
            Label(37,y+13,"P"+(slot+1),16,paint,strong,true);
            for(int i=0;i<6;i++)Lamp(52+i*13.5f,y+8,11,10,i<armour?paint:coal);
        }
        void Vitals(Color tint)
        {
            float y=sh-84;
            UnitPlate(vitals,0,y);
            Label(41,y+27,online?"P"+(net.Self+1):"P1",19,tint,strong);
            for(int i=0;i<6;i++)
                Lamp(69+i*18.3f,y+21,16,13,i<health?tint:coal);
            Label(41,y+52,"JET",15,white,strong);
            if(ascent)
            {
                for(int j=0;j<2;j++)
                {
                    Round(85+j*11,y+52,6,amber);
                    Round(85+j*11,y+52,3.5f,ink);
                }
                Readout(108,y+52,"UNLIMITED",64,13,amber,strong,true);
            }
            else
            {
                for(int i=0;i<10;i++)
                {
                    float x=69+11*i;
                    Box(x,y+47,9,10,coal);
                    Lamp(x,y+47,9*Clamp01(motor.Fuel*10-i),10,motor.Fuel>.24f?amber:red);
                }
            }
            for(int i=0;i<3;i++)
            {
                bool active=i==guns.Weapon;
                float x=194+i*88;
                UnitPlate(selector[i+(active?3:0)],x,y+12);
                Label(x+10,y+43,(i+1).ToString(),14,active?amber:silver,mono,true);
                float f=guns.Ready(i);
                Color color=f<.995f?cyan:active?amber:silver;
                Lamp(x+8,y+19,70*f,5,color);
                if(f<.995f)Box(x+8+69*f,y+18,2,7,white);
            }
        }
        void Navigation()
        {
            UnitPlate(location,0,0);
            Readout(41,35,ascent?"02   SKYWARD":"01   REFINERY",88,17,ink,strong,true);
            float distance=ascent?altitude:motor.Pos.x;
            int zone=Clamp(FloorToInt(motor.Pos.x/36),0,Layout.Names.Length-1);
            string name=ascent?(FlightZone=="SKYWARD"?"LIFT OFF":FlightZone):practice?"FREE PRACTICE":Layout.Names[zone];
            Readout(141,29,name,88,17,white,strong);
            Readout(232,29,$"{Max(0,FloorToInt(distance)):000}m",52,16,silver,mono,true);
            int count=ascent?4:10;
            float stride=139f/count;
            for(int i=0;i<count;i++)
            {
                float x=143+i*stride;
                Box(x,42,stride-1.5f,5,coal);
                Lamp(x,42,(stride-1.5f)*Clamp01(distance/(ascent?260:360)*count-i),5,amber);
            }
        }
        void Threats()
        {
            bool mothership=ascent&&mother!=null&&mother.Alive;
            bool fighting=mothership||(!ascent&&boss.Alive);
            bool open=Remaining==0;
            var col=open?cyan:red;
            if(fighting)
            {
                int phase=mothership?mother.Phase:boss.Phase;
                float fraction=mothership?mother.Health01:boss.Health01;
                float x=sw-428;
                UnitPlate(leader,x,0);
                Readout(x+25,35,(mothership?"MOTHERSHIP  ":"GUNSHIP  ")+phase,114,21,white,strong);
                Box(x+141,22,247,27,C(0x100c12));
                for(int i=0;i<24;i++)
                {
                    Box(x+145+i*10,25,8.5f,21,C(0x512230));
                    Lamp(x+145+i*10,25,8.5f*Clamp01(fraction*24-i),21,C(0xff3157));
                }
            }
            else if(!practice || ascent)
            {
                float x=sw-191;
                UnitPlate(patrol,x,0);
                if(!open)
                {
                    Round(x+37,35,11,col); Round(x+37,35,8,ink); Round(x+37,35,4,col);
                    Box(x+23,34,6,2,col);Box(x+45,34,6,2,col);
                    Box(x+36,21,2,6,col); Box(x+36,43,2,6,col);
                    Readout(x+54,35,"HOSTILES",65,19,white,strong);
                    Readout(x+129,35,$"{Remaining:00}",28,23,col,strong,true);
                }
                else
                {
                    if(ascent)
                    {
                        Bar(x+27,37,12,3,-45,cyan);Bar(x+35,29,12,3,45,cyan);
                        Bar(x+27,45,12,3,-45,cyan);Bar(x+35,37,12,3,45,cyan);
                    }
                    else {Chevron(x+28,35,cyan);Chevron(x+37,35,cyan);}
                    Readout(x+60,35,ascent?(flightWon?"ALL CLEAR":"CLIMB"):complete?"LIFT OFF":"PUSH RIGHT",95,20,white,strong);
                }
            }
            if(open||practice||flightLost||flightWon)return;
            Vector2 p=eye.WorldToViewportPoint(mothership?mother.Pos:Closest(motor.Pos));
            if(p.x<.025f||p.x>.975f||p.y<.055f||p.y>.945f)
            {
                var u=V((p.x-.5f)*sw,(.5f-p.y)*sh);
                var z=V(sw,sh)*.5f+u/Max(Abs(u.x)/(sw*.5f-28),Abs(u.y)/(sh*.5f-99));
                if(z.x<148 && Abs(z.y-sh*.5f)<122) z.x=146;
                if(online && z.x<170 && z.y>sh-204) z.x=170;
                Round(z.x,z.y,13,ink);Round(z.x,z.y,10,red);
                Bar(z.x,z.y,10,4,Atan2(u.y,u.x)*Rad2Deg,ink);
            }
        }
        void FlightWarning()
        {
            float low=sh*(1-eye.rect.yMin);
            float danger=Clamp01(1-(motor.Pos.y-BottomLine)/4.4f);
            if(danger<=0||flightWon||flightLost)return;
            float pulse=.82f+.18f*Sin(Time.unscaledTime*9);
            GUI.color=new Color(1,.11f,.025f,pulse*danger*.71f);
            GUI.DrawTexture(new Rect(0,low-71,sw,71),falloff);
            Box(0,low-4,sw,4,new Color(1,.45f,.08f,danger));
            for(int j=-1;j<=1;j++)
            {
                float x=sw*.5f+j*26,y=low-17-danger*6;
                var c=new Color(1,.91f,.64f,pulse*danger);
                Bar(x-8,y,12,3,-45,c);Bar(x,y-8,12,3,45,c);
            }
        }
        void FlightResult()
        {
            float x=sw*.5f,y=sh*.43f;
            Plate(x-192,y-51,384,102);
            Color color=flightWon?amber:red;
            for(int j=0;j<3;j++)
            {
                Bar(x-165+9*j,y+1,35,5,-65,color);
                Bar(x+134+9*j,y+1,35,5,-65,color);
            }
            Label(x,y-12,flightWon?"ORBIT CLEAR":"PILOT LOST",35,color,strong,true);
            string next=flightWon ? online?"ESC   +   ENTER     LEAVE SQUAD":"ESC     THEN MAIN MENU" :
                "RETRY IN  "+Max(1,CeilToInt(retryIn));
            Readout(x-167,y+25,next,334,17,white,mono,true);
        }
        void Edged(float x,float y,string text,int size,Color color,Font font)
        {
            float d=Max(1,1/scale);
            Label(x-d,y,text,size,Color.black,font,true);
            Label(x+d,y,text,size,Color.black,font,true);
            Label(x,y-d,text,size,Color.black,font,true);
            Label(x,y+d,text,size,Color.black,font,true);
            Label(x,y,text,size,color,font,true);
        }
        void Hints()
        {
            var rail=ascent?flightKeys:groundKeys;
            float y=sh*.5f-rail.height*.25f;
            // Keep the key names in place, but let the pilot and the aiming
            // point show through the metal when they cross the left edge.
            float Near(Vector2 screen) => Min(InverseLerp(208,122,screen.x/scale),
                InverseLerp(168,100,Abs(screen.y/scale-sh*.5f)));
            float fade=Max(Near(reticle),Near(eye.WorldToScreenPoint(renderPos)));
            GUI.color=new Color(1,1,1,1-.69f*fade);
            GUI.DrawTexture(new Rect(0,y,rail.width*.5f,rail.height*.5f),rail);
            void Row(string button,string action)
            {
                Label(33,y+25,button,15,amber,mono,true);
                Edged(88,y+25,action,15,white,strong);
                y+=26;
            }
            Row("A/D","MOVE");
            Row("SPACE",ascent?"HOVER":"JUMP");
            Row("RMB",ascent?"CLIMB":"JET");
            if(!ascent) Row("S","BRAKE");
            Row("LMB","FIRE");
            Row("1–3","GUNS");
            if(online)Row("ESC","LEAVE");else Row("F1","HELP");

            if(!ascent || altitude>=10 || paused || flightLost || flightWon)return;
            float x=sw*.5f;
            Box(x-207,73,414,56,C(0x10191f,229));
            Box(x-207,73,414,2,C(0xe7a041));
            Edged(x,92,"UNLIMITED JETPACK   /   DON’T FALL BELOW!",21,amber,strong);
            Label(x,115,"Release hover and thrust to drift down",15,white,body,true);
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
            if(ascent)
            {
                var rect=eye.rect;
                if(rect.xMin>0){Box(0,0,rect.xMin*sw,sh,ink);Box(rect.xMax*sw,0,rect.xMin*sw,sh,ink);}
                if(rect.yMin>0){Box(0,0,sw,rect.yMin*sh,ink);Box(0,rect.yMax*sh,sw,rect.yMin*sh,ink);}
            }
            if(hit>0)
            {
                Color hurt=C(0xff195d,(byte)(hit*450));
                Box(0,0,sw,10,hurt);Box(0,sh-10,sw,10,hurt);Box(0,0,10,sh,hurt);Box(sw-10,0,10,sh,hurt);
            }
            if(!vitals) BuildSwitchgear();
            Color own=online?SlotTint(net.Self):cyan;
            if(ascent) FlightWarning();
            Navigation();
            Threats();
            Vitals(own);
            Hints();
            if(ascent&&(flightLost||flightWon))
            {
                if(!paused&&!(online&&confirmExit))FlightResult();
                return;
            }
            if(!ascent&&motor.Fuel<.98f&&!motor.Grounded)
            {
                Vector2 p=eye.WorldToScreenPoint(renderPos);
                float ax=p.x/scale-17,ay=sh-p.y/scale+36;
                Box(ax,ay,34,5,ink);Box(ax+1,ay+1,32*motor.Fuel,3,amber);
            }
            if(clock>0&&!paused&&(!ascent||altitude>=10))
            {
                float width=Clamp(message.Length*11.5f+46,236,sw*.68f);
                Box((sw-width)*.5f,75,width,41,C(0x101920,236));
                Readout((sw-width)*.5f+12,95,message,width-24,21,amber,strong,true);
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
            Round(rx,ry,3.2f,ink);Round(rx,ry,1.72f,own);
        }

        void PauseMenu()
        {
            float x=(sw-730)*.5f,y=(sh-562)*.5f;
            Box(0,0,sw,sh,C(0x07131b,168)); Plate(x,y,730,562);
            Label(x+31,y+45,"KICKBACK",38,amber,strong);
            Label(x+217,y+46,ascent?"SKYWARD     /     PAUSED":"REDLINE REFINERY     /     PAUSED",22,white,body);
            Box(x+29,y+82,671,2,C(0x687378));
            string[] rows={"A  D|Run","SPACE  /  W|Jump · hold for height","RMB  /  SHIFT|Jetpack · land to refill","S|Brake / fast fall","MOUSE  /  LMB|Aim / shoot","1  2  3  /  WHEEL|Select weapon","T  /  R|Checkpoint / restart","F3|Movement readout","M  /  F11|Audio / fullscreen"};
            if(ascent)
            {
                rows[0]="A  D|Steer";
                rows[1]="SPACE|Hold to hover";
                rows[2]="RMB  /  SHIFT|Climb · infinite fuel";
                rows[3]="RELEASE BOTH|Drift down";
                rows[6]="R|Restart ascent";
            }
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
            if(Button(right,y+489,143,"RESTART"))RestartLevel();
            if(Button(right+151,y+489,140,"MAIN MENU"))ShowMenu();
        }
    }
}
