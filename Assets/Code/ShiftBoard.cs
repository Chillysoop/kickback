using UnityEngine;
using static UnityEngine.Mathf;
using static Kickback.Art;

namespace Kickback
{
    public sealed partial class Playground
    {
        Texture2D shiftSign, lobbySign, shiftDark, shiftHot;
        readonly float[] shiftLight = { 1,0,0,0,0 };
        static readonly string[] shiftNames = { "START RUN", "ONLINE CO-OP", "FREE PRACTICE", "QUIT" };
        static readonly int[] shiftAction = { 0,3,1,2 };
        int shiftChoice, shiftLatch=-1;
        Vector2 shiftPointer;
        int panelState;
        string roomAddress="", roomPin="", roomHint="";
        string copiedAddress="";
        GUIStyle addressStyle;
        const string AddressControl = "RedlineHostAddress", PinControl="RedlineInvite";

        void FreeShiftMenu()
        {
            if (shiftSign) Destroy(shiftSign);
            if (lobbySign) Destroy(lobbySign);
            if (shiftDark) Destroy(shiftDark);
            if (shiftHot) Destroy(shiftHot);
        }

        void ShiftMenu() => ShiftPanel(false);
        void LobbyMenu() => ShiftPanel(true);

        // Offer an address on the host's own network, with no public IP lookup.
        // Guests on a different route can still enter an address by hand.
        void CopyInvite()
        {
            string address=null;
            int best=-1;
            try
            {
                foreach(var card in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
                {
                    if(card.OperationalStatus!=System.Net.NetworkInformation.OperationalStatus.Up)continue;
                    var props=card.GetIPProperties();
                    string name=(card.Name+" "+card.Description).ToLowerInvariant();
                    bool mesh=name.Contains("tailscale")||name.Contains("zerotier");
                    foreach(var entry in props.UnicastAddresses)
                    {
                        byte[] a=entry.Address.GetAddressBytes();
                        if(a.Length!=4 || a[0]==127 || a[0]==0 || a[0]==169)continue;
                        bool lan=a[0]==10 || (a[0]==192&&a[1]==168) || (a[0]==172&&a[1]>=16&&a[1]<=31);
                        if(!mesh && !lan)continue;
                        int score=mesh?3:props.GatewayAddresses.Count>0?2:1;
                        if(score<=best)continue;
                        best=score;address=entry.Address.ToString();
                    }
                }
            }
            catch(System.Exception){address=null;}
            if(address==null){copiedAddress="Share your address and PIN manually.";return;}
            GUIUtility.systemCopyBuffer=address+"#"+net.Pin;
            copiedAddress=(best==3?"VPN ":"LAN ")+address+" + PIN copied";
        }
        bool ParseInvite(string invite)
        {
            invite=invite.Trim();
            int split=invite.LastIndexOf('#');
            if(split<1 || split+5!=invite.Length)return false;
            for(int i=split+1;i<invite.Length;i++)if(invite[i]<'0'||invite[i]>'9')return false;
            roomAddress=invite.Substring(0,split);roomPin=invite.Substring(split+1);
            return true;
        }

        enum Board { Home, Direct, Host, Client }
        static Rect SwitchRect(Board board,int id)
        {
            if (board==Board.Home) return new Rect(40,274+55*id,420,49);
            if (id==4) return new Rect(40,440,420,49);
            if (board==Board.Host && id==0) return new Rect(40,378,420,51);
            if (board==Board.Host && id==3) return new Rect(327,339,133,34);
            if (board!=Board.Direct) return default;
            if (id==0) return new Rect(40,245,420,52);
            if (id==1) return new Rect(40,341,216,51);
            return id==2 ? new Rect(264,341,80,51) : new Rect(352,341,108,51);
        }

        void UseSwitch(Board board,int id)
        {
            shiftLatch=-1;
            Event.current.Use();
            GUI.FocusControl(null);
            if(board==Board.Home) ChooseShift(shiftAction[id]);
            else if(id==4) LeaveRoom();
            else if(board==Board.Host && id==3)CopyInvite();
            else if(board==Board.Host && id==0 && net!=null && (net.Mask&14)!=0) StartRoom();
            else if(board==Board.Direct)
            {
                roomHint="";
                if (id==0) HostRoom();
                else if (string.IsNullOrWhiteSpace(roomAddress))
                {
                    roomHint="Enter the host's IP or hostname.";
                    shiftChoice=1; GUI.FocusControl(AddressControl);
                }
                else if (roomPin.Length!=4)
                {
                    roomHint="Enter the host's four-digit PIN.";
                    shiftChoice=2; GUI.FocusControl(PinControl);
                }
                else JoinRoom(roomAddress.Trim(),roomPin);
            }
        }

        void ShiftPanel(bool online)
        {
            // The mounting brackets follow the height of the upper shelf.
            float s = Min(sw/1536f,sh/864f);
            float left = sw*.023f, top = sh*.203f;
            var e=Event.current;
            var board=!online ? Board.Home : net==null ? Board.Direct : net.IsHost ? Board.Host : Board.Client;
            bool readyToRun=board==Board.Host && (net.Mask&14)!=0;
            bool IsField(int id) => board==Board.Direct && (id==1 || id==2);
            bool editing=board==Board.Direct && (GUI.GetNameOfFocusedControl()==AddressControl
                || GUI.GetNameOfFocusedControl()==PinControl);
            int count=online?5:4;
            if (panelState!=(int)board)
            {
                panelState=(int)board;
                shiftChoice=board==Board.Home ? 1 : board==Board.Client ? 4 : 0;
                shiftLatch=-1;
                roomHint="";
                copiedAddress="";
                GUI.FocusControl(null);
                editing=false;
                for(int i=0;i<count;i++) shiftLight[i]=i==shiftChoice?1:0;
            }
            Vector2 mouse=Input.mousePosition;
            var local=V(mouse.x/scale-left,sh-mouse.y/scale-top)/s;
            int hover=-1;
            for(int i=0;i<count;i++)
                if (SwitchRect(board,i).Contains(local)) hover=i;
            if (board==Board.Host && !readyToRun && hover==0) hover=-1;
            if (mouse!=shiftPointer)
            {
                shiftPointer=mouse;
                if (hover>=0 && !editing && !IsField(hover)) shiftChoice=hover;
            }
            string focus=null;
            if (e.type==EventType.KeyDown)
            {
                KeyCode key=e.keyCode;
                if (online && key==KeyCode.Escape) {UseSwitch(board,4);return;}
                if (key==KeyCode.Return || key==KeyCode.KeypadEnter || (!editing && key==KeyCode.Space))
                {
                    UseSwitch(board,editing ? 1 : shiftChoice);
                    return;
                }
                int step=key==KeyCode.Tab ? (e.shift ? -1 : 1) :
                    key==KeyCode.UpArrow || (!editing && key==KeyCode.W) ? -1 :
                    key==KeyCode.DownArrow || (!editing && key==KeyCode.S) ? 1 : 0;
                if (step!=0)
                {
                    do shiftChoice=(shiftChoice+step+count)%count;
                    while(SwitchRect(board,shiftChoice).width<1);
                    shiftLatch=-1;
                    if(IsField(shiftChoice)) focus=shiftChoice==1 ? AddressControl : PinControl;
                    GUI.FocusControl(null);
                    e.Use();
                }
            }
            if (e.type==EventType.MouseDown && e.button==0 && hover>=0)
            {
                shiftChoice=hover;
                if (!IsField(hover))
                {
                    GUI.FocusControl(null);
                    shiftLatch=hover;
                    e.Use();return;
                }
            }
            if (e.type==EventType.MouseUp && e.button==0 && shiftLatch>=0)
            {
                bool accept=shiftLatch==hover;
                shiftLatch=-1;
                if (accept) UseSwitch(board,hover); else e.Use();
                return;
            }
            if (e.type!=EventType.Repaint && board!=Board.Direct) return;
            if (!shiftDark)
            {
                shiftDark=ShiftPaint.Key(false);
                shiftHot=ShiftPaint.Key(true);
            }
            if (online && !lobbySign) lobbySign=ShiftPaint.Sign(true);
            if (!online && !shiftSign) shiftSign=ShiftPaint.Sign(false);

            void Print(float x,float y,string text,Font font,int size,float width,Color color)
            {
                float pixels=s*scale;
                type.font=font;
                type.fontSize=Max(1,RoundToInt(size*pixels));
                var word=new GUIContent(text);
                float fit=type.CalcSize(word).x;
                if (fit>width*pixels) type.fontSize=Max(1,FloorToInt(type.fontSize*width*pixels/fit));
                type.alignment=TextAnchor.MiddleLeft;
                type.normal.textColor=color;
                GUI.color=Color.white;
                var mat=GUI.matrix; GUI.matrix=Matrix4x4.identity;
                GUI.Label(new Rect(RoundToInt((left+x*s)*scale),RoundToInt((top+(y-29)*s)*scale),
                    width*pixels+2,58*pixels),word,type);
                GUI.matrix=mat;
            }

            var old=GUI.matrix;
            GUI.matrix=old*Matrix4x4.TRS(new Vector3(left,top,0),Quaternion.identity,new Vector3(s,s,1));
            GUI.color=Color.white;
            GUI.DrawTexture(new Rect(0,0,500,556),online ? lobbySign : shiftSign);
            if (board==Board.Direct)
            {
                // Always issue the field first, including non-paint events, so
                // focus, selection and clipboard input have a stable control ID.
                if(addressStyle==null)
                {
                    addressStyle=new GUIStyle(GUIStyle.none){font=mono,alignment=TextAnchor.MiddleLeft,
                        clipping=TextClipping.Clip,wordWrap=false};
                    addressStyle.normal.textColor=addressStyle.focused.textColor=
                        addressStyle.hover.textColor=addressStyle.active.textColor=white;
                }
                string Field(int id,string name,string value)
                {
                    var rect=SwitchRect(board,id);
                    bool active=GUI.GetNameOfFocusedControl()==name;
                    Box(rect.x,rect.y,rect.width,rect.height,active ? cyan : (Color)C(0x657477));
                    Box(rect.x+1.5f,rect.y+1.5f,rect.width-3,rect.height-3,C(0x101b20));
                    float pixels=s*scale;
                    addressStyle.fontSize=Max(1,RoundToInt((id==1?17:21)*pixels));
                    var field=new Rect((left+(rect.x+11)*s)*scale,(top+(rect.y+3)*s)*scale,
                        (rect.width-22)*pixels,(rect.height-6)*pixels);
                    var mat=GUI.matrix; GUI.matrix=Matrix4x4.identity;
                    GUI.color=Color.white;
                    GUI.SetNextControlName(name);
                    var result=GUI.TextField(field,value,id==1?255:4,addressStyle);
                    GUI.matrix=mat;
                    if(id==2)
                        for(int i=result.Length-1;i>=0;i--)
                            if(result[i]<'0' || result[i]>'9')result=result.Remove(i,1);
                    if(value!=result){roomHint="";netError="";}
                    return result;
                }
                var address=Field(1,AddressControl,roomAddress);
                if(address!=roomAddress && ParseInvite(address))
                {
                    GUI.FocusControl(null);shiftChoice=3;
                }
                else roomAddress=address;
                roomPin=Field(2,PinControl,roomPin);
                if(focus!=null)GUI.FocusControl(focus);
                if(e.type!=EventType.Repaint){GUI.matrix=old;return;}
                if(GUI.GetNameOfFocusedControl()!=AddressControl && roomAddress.Length==0)
                    Print(52,367,"IP or hostname",mono,17,188,C(0x9aa8ae));
                if(GUI.GetNameOfFocusedControl()!=PinControl && roomPin.Length==0)
                    Print(278,367,"----",mono,21,55,C(0x9aa8ae));
            }
            Print(86,126,"REDLINE REFINERY",mono,18,200,C(0xc1c2b1));
            Print(323,126,"SHIFT 03",mono,17,91,C(0xcebaa0));
            Round(428,126,7,C(0x211d1b));
            float light=.65f+.18f*Sin(Time.unscaledTime*2.1f);
            Round(428,126,11,C(0xff9015,(byte)(55*light)));
            Round(428,126,4.5f,Color.Lerp(C(0xbe530a),amber,light));
            Round(427,125,2,C(0xffeb9b));
            if (online)
            {
                Print(42,189,"ONLINE CO-OP",strong,49,274,amber);
                Box(331,166,129,48,ink);
                Box(331,166,129,1,C(0x080d12));
                Print(345,190,board==Board.Host ? "PIN "+net.Pin:"TCP 47638",mono,19,105,board==Board.Host?cyan:silver);
                if(board==Board.Direct)
                {
                    Print(42,320,"ADDRESS OR INVITE",mono,17,210,silver);
                    Print(267,320,"PIN",mono,17,78,silver);
                }
                else
                {
                    int mask=net.Mask;
                    bool host=board==Board.Host;
                    Print(41,259,host?"Share an invite on your LAN or private VPN.":net.Connected?
                        "Connected. Waiting for the host.":"Connecting to the host...",body,20,416,white);
                    for(int j=0;j<4;j++)
                    {
                        bool occupied=(mask&(1<<j))!=0;
                        float x=40+107*j;
                        Color paint=occupied ? Pilot.SlotColor(j) : C(0x738085);
                        Box(x,284,98,51,C(0x142126));
                        Box(x,284,98,3,paint);
                        Print(x+9,311,"P"+(j+1),strong,21,34,paint);
                        string status=!occupied?"OPEN":net.Self==j?"YOU":j==0?"HOST":"IN";
                        Print(x+45,311,status,mono,14,48,occupied?white:silver);
                    }
                    string info=host ? readyToRun ? "Squad ready." : "Waiting for another pilot..." :
                        net.Connected ? "The run starts together." : "Checking the host address.";
                    Print(42,358,host&&copiedAddress!=""?copiedAddress:info,body,17,host?276:416,silver);
                }
                string warning=string.IsNullOrEmpty(roomHint)?netError:roomHint;
                if(!string.IsNullOrEmpty(warning))
                {
                    int line=board==Board.Host ? 358 : 415;
                    Box(39,line-16,422,32,C(0x322427));
                    Print(47,line,warning,body,17,407,C(0xffaf95));
                }
            }
            for(int i=0;i<count;i++)
            {
                var key=SwitchRect(board,i);
                if (key.width<=0 || IsField(i)) continue;
                bool disabled=board==Board.Host && i==0 && !readyToRun;
                bool pressed=shiftLatch==i && hover==i;
                bool lit=editing && hover>=0 && !IsField(hover) ? hover==i :
                    IsField(shiftChoice) ? i==3 : shiftChoice==i;
                float target=!disabled && lit ? 1 : 0;
                float k=shiftLight[i]=MoveTowards(shiftLight[i],target,Time.unscaledDeltaTime*10);
                if(pressed) key.y+=2;
                float mid=key.center.y-1;
                GUI.color=Color.white; GUI.DrawTexture(key,shiftDark);
                if(k>0)
                {
                    GUI.color=new Color(1,1,1,k);
                    GUI.DrawTexture(key,shiftHot);
                }
                Color icon=Color.Lerp(C(0xbec1b6),ink,k);
                Color text=Color.Lerp(white,ink,k);
                if (disabled)
                {
                    Box(key.x+3,key.y+3,key.width-6,key.height-6,C(0x0d171d,137));
                    icon=text=C(0x879091);
                }
                if (online && i==3)
                {
                    if(board==Board.Host)Print(343,mid,"COPY INVITE",strong,19,110,text);
                    else Print(376,mid,"JOIN",strong,24,78,text);
                    continue;
                }
                if (online && i==4)
                {
                    Bar(73,mid,11,4,-45,icon); Bar(73,mid,11,4,45,icon);
                    Bar(82,mid,11,4,-45,icon); Bar(82,mid,11,4,45,icon);
                }
                else if(i==0)
                {
                    Chevron(71,mid,icon,1.35f); Chevron(81,mid,icon,1.35f);
                }
                else if(i==1)
                {
                    Bar(70,mid+7,13,3,-56,icon);Bar(92,mid+7,13,3,-124,icon);
                    Bar(70,mid+7,22,3,0,icon);
                    Round(70,mid+7,4.5f,icon);Round(92,mid+7,4.5f,icon);Round(81,mid-9,5,icon);
                }
                else if(i==2)
                {
                    Round(81,mid,10,icon);
                    Round(81,mid,7,Color.Lerp(C(0x303c40),C(0xf6aa21),k));
                    Round(81,mid,2.4f,icon);
                    for (int n=0;n<4;n++)
                    {
                        var u=V(Cos(n*PI*.5f),Sin(n*PI*.5f));
                        Bar(81+7*u.x,mid+7*u.y,7,2.5f,n*90,icon);
                    }
                }
                else
                {
                    for(int j=0;j<20;j++)
                    {
                        float a=-.86f+j*.243f;
                        Bar(81+Cos(a)*10,mid+Sin(a)*10,3.25f,3.2f,a*Rad2Deg+97,icon);
                    }
                    Box(79,mid-13,4,13,icon);
                }
                string caption=!online ? shiftNames[i] : i==4 ? board==Board.Direct?"BACK":"CANCEL" :
                    board==Board.Host ? "BEGIN RUN" : "HOST GAME";
                Print(122+4*k,mid,caption,strong,25,230,text);
                for(int j=0;j<3;j++) Bar(400+j*10,mid+8,19,5,-62,Color.Lerp(C(0x1e292c),C(0x9c5913),k));
            }
            GUI.matrix=old;
            GUI.color=Color.white;
        }

        // The enamel, bevels and cut stencils are baked once at 2x. The
        // switch faces share a pair of textures and retain live typesetting.
        sealed class ShiftPaint
        {
            readonly int w,h;
            readonly Color32[] px;
            readonly float[] edges=new float[48];
            uint seed=321465;
            ShiftPaint(int width,int height)
            {
                w=width*2;h=height*2;px=new Color32[w*h];
            }
            int Rand(int n)
            {
                seed^=seed<<13; seed^=seed>>17; seed^=seed<<5;
                return (int)(seed%(uint)n);
            }
            static Color32 Tint(int rgb) => new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
            void Poly(int top,int bottom,params float[] p)
            {
                float y1=h,y2=0;
                for(int i=1;i<p.Length;i+=2) {y1=Min(y1,p[i]); y2=Max(y2,p[i]);}
                var a=Tint(top); var b=Tint(bottom);
                int end=Min(h,CeilToInt(y2*2));
                for(int y=Max(0,FloorToInt(y1*2));y<end;y++)
                {
                    float t=.5f*y+.25f;
                    int n=0;
                    for(int i=0,j=p.Length-2;i<p.Length;j=i,i+=2)
                    {
                        if ((p[i+1]>t)==(p[j+1]>t))continue;
                        float x=p[i]+(t-p[i+1])*(p[j]-p[i])/(p[j+1]-p[i+1]);
                        int k=n++;
                        while(k>0&&edges[k-1]>x){edges[k]=edges[k-1];k--;}
                        edges[k]=x;
                    }
                    var color=Color32.Lerp(a,b,InverseLerp(y1,y2,t));
                    int row=(h-1-y)*w;
                    for(int j=0;j+1<n;j+=2)
                    {
                        int x2=Min(w,RoundToInt(2*edges[j+1]));
                        for(int x=Max(0,RoundToInt(2*edges[j]));x<x2;x++) px[row+x]=color;
                    }
                }
            }
            void Cut(float x,float y,float width,float height,float radius,int a,int b)
            {
                float z=x+width,d=y+height;
                Poly(a,b,x+radius,y,z-radius,y,z,y+radius,z,d-radius,z-radius,d,x+radius,d,x,d-radius,x,y+radius);
            }
            void Band(float x,float y,float width,float height,int c) => Cut(x,y,width,height,0,c,c);
            void Screw(float x,float y,float r)
            {
                void Hex(float s,float dy,int a,int b)=>
                    Poly(a,b,x-s,y+dy,x-s*.54f,y+dy-s*.87f,x+s*.54f,y+dy-s*.87f,x+s,y+dy,
                        x+s*.54f,y+dy+s*.87f,x-s*.54f,y+dy+s*.87f);
                Hex(r+2,1,0x15100e,0x716153); Hex(r+1,0,0x151719,0x141419);
                Hex(r,-.5f,0xd9bea0,0x514537); Hex(.71f*r,-.5f,0x6a6156,0xaaa18e);
                Poly(0x18191c,0x1f1612,x-.52f*r,y+.22f*r,x+.38f*r,y-.45f*r,
                    x+.49f*r,y-.24f*r,x-.37f*r,y+.44f*r);
            }
            void Mount(float x)
            {
                Cut(x-36,3,72,25,5,0x1a1717,0x211c1b);
                Cut(x-34,5,68,20,4,0xa08468,0x382d29);
                Band(x-29,6,58,1,0xe9cf99);
                Screw(x-24,15,5); Screw(x+24,15,5);
                Cut(x-9,8,18,29,4,0x272220,0x1b1613);
                Cut(x-7,9,14,24,3,0x9d8f78,0x514339);
                Screw(x,17,5);
                for(int i=0;i<4;i++)
                {
                    float y=26+20*i;
                    Cut(x-8,y,16,23,5,0x15181c,0x121217);
                    Cut(x-6,y+1,12,20,4,0xb5a08d,0x493d32);
                    Cut(x-3,y+4,6,13,2,0x141415,0x111217);
                    Cut(x-4,y-4,8,14,2,0x20191b,0x2c221b);
                    Band(x-2,y-3,4,11,0x685549);
                    Band(x-2,y-2,1,7,0xc4af96);
                    Band(x-6,y+6,1,8,0xbab6a1);
                }
                Cut(x-15,81,30,26,8,0x322c2b,0x141418);
                Cut(x-12,83,24,24,6,0xaa9882,0x28211d);
            }

            void Title(float offset,int top,int bottom)
            {
                float x=42;
                const int gap=5;
                void Glyph(params float[] shape)
                {
                    for(int i=0;i<shape.Length;i+=2)
                    {
                        shape[i]+=x+(78-shape[i+1])*.145f;
                        shape[i+1]+=157+offset;
                    }
                    Poly(top,bottom,shape);
                }
                void K()
                {
                    Glyph(0,0,18,0,18,29,31,0,50,0,31,38,50,78,30,78,18,49,18,78,0,78);
                    x+=50+gap;
                }
                void Curve()
                {
                    Glyph(9,0,39,0,48,9,48,29,30,29,30,16,18,16,18,62,30,62,30,48,48,48,
                        48,69,39,78,9,78,0,69,0,9);
                    x+=48+gap;
                }
                K(); Glyph(0,0,19,0,19,78,0,78);x+=19+gap;
                Curve(); K();
                Glyph(0,0,40,0,49,9,49,32,42,39,50,46,50,69,41,78,0,78,
                    0,62,31,62,31,46,17,46,17,62,0,62,0,16,17,16,17,31,31,31,31,16,0,16);
                x+=50+gap;
                Glyph(0,78,12,0,42,0,54,78,36,78,34,61,20,61,18,78);
                int old=top; int old2=bottom;
                top=0x1e1d1a;bottom=0x322f2a;
                Glyph(22,46,26,15,28,15,32,46);
                top=old;bottom=old2;
                x+=54+gap;
                Curve(); K();
            }

            public static Texture2D Sign(bool online)
            {
                var p=new ShiftPaint(500,556);
                p.Mount(128);p.Mount(303);
                p.Cut(8,96,488,457,25,0x231918,0x211917);
                p.Cut(5,90,490,457,25,0x241e1b,0x171516);
                p.Cut(8,93,484,451,24,0xdbc6a2,0x695039);
                p.Cut(9,95,482,448,23,0x857563,0x443632);
                p.Cut(14,100,472,438,19,0x241f1c,0xb09a7b);
                p.Cut(16,102,468,434,18,0x182125,0x222021);
                p.Cut(19,105,462,428,17,0x394346,0x152026);
                p.Band(31,94,438,1,0xffdd9d);
                p.Band(32,145,436,1,0x1b2426);
                p.Band(32,146,436,1,0x505759);
                // Painted three-blade turbine stamp in the nameplate.
                for(int j=0;j<3;j++)
                {
                    float a=j*2.0944f-1.57f;
                    Vector2 u=V(Cos(a),Sin(a)),v=V(-u.y,u.x),o=V(64,126);
                    Vector2 c=o+u*14;
                    p.Poly(0xe1d3b9,0xb09d87,o.x+u.x*3,o.y+u.y*3,
                        c.x-v.x*2,c.y-v.y*2,c.x+v.x*3,c.y+v.y*3,o.x+v.x*4,o.y+v.y*4);
                }
                if(!online)
                {
                    p.Title(8,0x151515,0x0e1517);
                    p.Title(5,0xac4816,0x7b370f);
                    p.Title(-1.5f,0xffefae,0xe9b440);
                    p.Title(0,0xffd44e,0xf79418);
                    for(int i=0;i<4;i++)p.Cut(37,271+i*55,426,55,9,0x101518,0x4b5050);
                }
                p.Cut(39,online?229:258,422,5,2,0x121919,0x556064);
                p.Band(54,503,392,21,0x0f171b);
                for(int i=0;i<16;i++)
                {
                    int x=56+i*24;
                    p.Poly(0xe9a331,0xaa621c,x,522,x+10,505,x+22,505,x+12,522);
                }
                p.Band(54,524,392,1,0x515353);
                foreach(float x in new[]{31f,469f})
                {
                    p.Screw(x,122,8);p.Screw(x,514,8);
                    p.Screw(x<250?27:473,258,5);
                }
                for(int i=0;i<42;i++)
                {
                    int x=28+p.Rand(440),y=98+p.Rand(433);
                    int length=p.Rand(13)+2;
                    p.Poly(0x776448,0x483a36,x,y,x+length,y-2,x+3,y+.5f);
                }
                return p.Bake("Redline shift board");
            }

            public static Texture2D Key(bool hot)
            {
                var p=new ShiftPaint(420,62);
                p.Cut(0,0,420,62,8,0x171819,0x0a1216);
                p.Cut(2,2,416,58,7,hot?0xffeb99:0x899390,hot?0x8e4010:0x303133);
                p.Cut(3,4,414,51,6,hot?0xffcd49:0x424f52,hot?0xf49214:0x29353b);
                int low=hot?0xc87817:0x182024,high=hot?0xffcc5e:0x586365;
                p.Band(63,11,1,37,low);p.Band(64,11,1,37,high);
                p.Band(9,55,402,1,low);
                return p.Bake(hot?"Active switch":"Standby switch");
            }

            Texture2D Bake(string name)
            {
                for(int i=0;i<px.Length;i++)
                {
                    Color32 c=px[i];
                    if(c.a==0) continue;
                    int shade=Rand(13)-6;
                    if(Rand(240)==0)shade-=Rand(75);
                    px[i]=new Color32((byte)Clamp(c.r+shade,0,255),(byte)Clamp(c.g+shade,0,255),
                        (byte)Clamp(c.b+shade,0,255),255);
                }
                var texture=new Texture2D(w,h,TextureFormat.RGBA32,true) {
                    name=name,filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp
                };
                texture.SetPixels32(px); texture.Apply(true,true);
                return texture;
            }
        }
    }
}
