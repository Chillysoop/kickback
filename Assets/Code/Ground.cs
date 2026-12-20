using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Kickback
{
    // A world-space scalar field is shared by the GPU, the player and projectile sweeps.
    // Density stores the exact CSG history. A separately re-distanced field supplies
    // metre-scale capsule clearance even in corners where two excavations overlap.
    public sealed class Ground
    {
        public const int Length=360, Bottom=-14, Top=30, Rate=16;
        public const float Bed=-12f, H=1f/Rate;
        readonly int W,N,left,ceiling,Columns;
        public bool Vertical {get;}
        const float Band=1.32f;
        const int Tile=128;
        readonly float[] raw,field,original;
        readonly bool[] dirty;
        readonly float[] block=new float[Tile*Tile];
        Texture2D stamp, map;
        bool touched;
        public float Limit=Length;
        public int Revision {get;private set;}
        public int CutHistory {get;private set;}
        public Ground(bool vertical=false)
        {
            Vertical=vertical;
            left=vertical?324:0;ceiling=vertical?282:Top;
            W=(Length-left)*Rate+1;N=(ceiling-Bottom)*Rate+1;
            Columns=(W+Tile-1)/Tile;
            dirty=new bool[Columns*((N+Tile-1)/Tile)];
            raw=new float[W*N];field=new float[W*N];original=new float[W*N];
            Array.Fill(raw, 4f);
            Layout.Build(this);
            if(vertical)SkyRoute.Build(this);
            Array.Copy(raw,original,raw.Length);
            Restore(0,0,W-1,N-1);
        }

        // Preserve the destroyed launch site when switching from the long
        // horizontal field to the narrow vertical one, without a giant square map.
        public void LaunchFrom(Ground source)
        {
            if(Revision!=0||hasLaunchSite)
            {
                Array.Copy(original,raw,raw.Length);
                Restore(0,0,W-1,N-1);
                Revision=CutHistory=0;hasLaunchSite=false;
                if(source==null&&map)UploadAll();
            }
            if(source==null)return;
            for(int j=0;j<(12-Bottom)*Rate;j++)
                Array.Copy(source.raw, j*source.W+left*Rate, raw,j*W,W);
            Restore(0,0,W-1,(14-Bottom)*Rate);
            hasLaunchSite=true;
            if(map)UploadAll();
        }
        bool hasLaunchSite;

        // Angle-warped ellipses for jagged ledges and fragmented meteors.
        internal void Boulder(float x,float y,float rx,float ry,float slope=0)
        {
            float span=rx*1.23f, high=ry*1.23f+Abs(slope*span);
            int minX=Max(0,FloorToInt((x-left-span-1)*Rate)),maxX=Min(W-1,CeilToInt((x-left+span+1)*Rate));
            int minY=Max(0,FloorToInt((y-Bottom-high-1)*Rate)),maxY=Min(N-1,CeilToInt((y-Bottom+high+1)*Rate));
            for(int i=minX;i<=maxX;i++)
            for(int j=minY;j<=maxY;j++)
            {
                float dx=left+i*H-x;
                float u=dx/rx,v=(Bottom+j*H-y-dx*slope)/ry;
                float a=Atan2(v,u), noise=.078f*Cos(5*a+y)+.044f*Sin(8*a+x)+.021f*Cos(13*a-y);
                int k=j*W+i;
                raw[k]=Min(raw[k],(Sqrt(u*u+v*v)-1+noise)*Min(rx,ry));
            }
        }

        // x,y control points on a shared smooth profile. Courses with an underside
        // have a tapered, naturally broken lower contour.
        internal void Ridge(float thick, params float[] knots)
        {
            int a=Max(0,FloorToInt((knots[0]-left)*Rate)-24), b=Min(W-1,CeilToInt((knots[^2]-left)*Rate)+24);
            int k=0;
            for(int i=a;i<=b;i++)
            {
                float x=left+i*H;
                while(k<knots.Length-4 && x>knots[k+2]) k+=2;
                float t=InverseLerp(knots[k],knots[k+2],x);
                float y=Lerp(knots[k+1],knots[k+3],t*t*(3f-2f*t));
                float edge=Min(x-knots[0],knots[^2]-x);
                float breakup=.14f*Sin(x*2.94f)+.09f*Sin(x*5.32f+2)+.27f*Sin(x*1.17f+4)
                    +.17f*(PingPong(x*2.1f+.16f*Sin(x*7),1)-.5f)+.055f*Sin(x*11.24f);
                float depth=thick>0 ? Max(.15f,thick+breakup)*Lerp(.075f,1,SmoothStep(0,1,edge/Min(3.75f,thick*1.35f))) : 80;
                float ease=Clamp01(edge/1.4f);
                if(thick>0)y-=.21f*(1-ease)*(1-ease);
                int low=Max(0,FloorToInt((y-depth-Bottom)*Rate)-24);
                int high=Min(N-1,CeilToInt((y-Bottom)*Rate)+24);
                for(int j=low;j<=high;j++)
                {
                    float v=j*H+Bottom-y;
                    int m=j*W+i;
                    float wall=thick>0?-edge:-edge+Min(1.75f,Max(0,-v)*.26f)*(.64f+.075f*Sin(v*3.2f)+.09f*Sin(v*1.15f));
                    raw[m]=Min(raw[m],Max(wall,Max(v,-depth-v)));
                }
            }
        }

        public void Reset()
        {
            if(Revision==0&&!hasLaunchSite)return;
            hasLaunchSite=false;
            Array.Copy(original,raw,raw.Length);
            Restore(0,0,W-1,N-1);
            if(map) UploadAll();
            Revision=CutHistory=0;
        }
        public void Cut(Vector2 center,float radius)
        {
            float x=(center.x-left)*Rate,y=(center.y-Bottom)*Rate,r=radius*Rate;
            int x0=Max(0,FloorToInt(x-r)-2), x1=Min(W-1,CeilToInt(x+r)+2);
            int y0=Max(0,FloorToInt(y-r)-2), y1=Min(N-1,CeilToInt(y+r)+2);
            bool changed=false;
            for(int j=y0;j<=y1;j++)
            for(int i=x0;i<=x1;i++)
            {
                int id=j*W+i;
                float delta=radius-H*Sqrt((i-x)*(i-x)+(j-y)*(j-y));
                if(delta>raw[id]) {raw[id]=delta;changed=true;}
            }
            if(!changed)return;
            unchecked
            {
                CutHistory=CutHistory*31+RoundToInt(center.x*1024);
                CutHistory=CutHistory*31+RoundToInt(center.y*1024);
                CutHistory=CutHistory*31+RoundToInt(radius*1024);
            }
            const int pad=25;
            x0=Max(0,x0-pad);x1=Min(W-1,x1+pad);
            y0=Max(0,y0-pad);y1=Min(N-1,y1+pad);
            Restore(x0,y0,x1,y1);
            for(int j=y0/Tile;j<=y1/Tile;j++)
            for(int i=x0/Tile;i<=x1/Tile;i++) dirty[j*Columns+i]=true;
            touched=true;
            Revision++;
        }

        // Seed at fractional zero-crossings. Preserve values on the local outer
        // border, beyond the distance band. Four causal fast sweeps solve |grad d|=1.
        void Restore(int x0,int y0,int x1,int y1)
        {
            for(int j=y0;j<=y1;j++)
            for(int i=x0;i<=x1;i++)
            {
                int k=j*W+i;
                if((i==x0 && x0>0)||(i==x1 && x1<W-1)||(j==y0 && y0>0)||(j==y1 && y1<N-1))
                {field[k]=Abs(field[k]);continue;}
                float v=raw[k];
                if(v==0) {field[k]=0;continue;}
                int l=i>0?k-1:k, r=i<W-1?k+1:k, d=j>0?k-W:k,u=j<N-1?k+W:k;
                float vx=v>0?Min(raw[l],raw[r]):Max(raw[l],raw[r]);
                float vy=v>0?Min(raw[d],raw[u]):Max(raw[d],raw[u]);
                float ax=v*vx<=0 ? Abs(v-vx):0, ay=v*vy<=0 ? Abs(v-vy):0;
                field[k]=ax+ay>0 ? H*Abs(v)/Sqrt(ax*ax+ay*ay):Band;
            }
            Sweep(x0,y0,x1,y1,1,1); Sweep(x1,y1,x0,y0,-1,-1);
            Sweep(x0,y1,x1,y0,1,-1); Sweep(x1,y0,x0,y1,-1,1);
            for(int j=y0;j<=y1;j++)
            for(int k=j*W+x0;k<=j*W+x1;k++) if(raw[k]<0)field[k]=-field[k];
        }
        void Sweep(int x0,int y0,int x1,int y1,int dx,int dy)
        {
            for(int j=y0;j!=y1+dy;j+=dy)
            for(int i=x0;i!=x1+dx;i+=dx)
            {
                int k=j*W+i;
                float a=i==x0?Band:field[k-dx], b=j==y0?Band:field[k-dy*W];
                float m=Min(a,b);
                if(field[k]<=m) continue;
                float z=Abs(a-b);
                float candidate=z>=H?m+H:.5f*(a+b+Sqrt(2*H*H-z*z));
                if(candidate<field[k])field[k]=candidate;
            }
        }

        public float Distance(Vector2 p)
        {
            float bounds=Min(Min(p.x-left,Limit-p.x),Min(p.y-Bed,ceiling-p.y));
            if(bounds<=0) return bounds;
            float sx=(p.x-left)*Rate, sy=(p.y-Bottom)*Rate;
            int x=Min((int)sx,W-2),y=Min((int)sy,N-2),k=y*W+x;
            float t=sx-x;
            float a=field[k]+(field[k+1]-field[k])*t;
            float b=field[k+W]+(field[k+W+1]-field[k+W])*t;
            return Min(bounds,a+(b-a)*(sy-y));
        }
        public Vector2 Gradient(Vector2 p)
        {
            Vector2 a=new Vector2(H,0),b=new Vector2(0,H);
            return new Vector2(Distance(p+a)-Distance(p-a),Distance(p+b)-Distance(p-b)).normalized;
        }
        public bool Ray(Vector2 origin,Vector2 direction,float length,float radius,out Vector2 hit)
        {
            float travel=0;
            for(;;)
            {
                hit=origin+travel*direction;
                float d=Distance(hit)-radius;
                if(d<=.0015f) return true;
                if(travel>=length)return false;
                travel=Min(length,travel+Max(.002f,.73f*d));
            }
        }

        public Texture2D CreateTexture()
        {
            map=new Texture2D(W,N,TextureFormat.RFloat,false,true){wrapMode=TextureWrapMode.Clamp,name="Live terrain"};
            stamp=new Texture2D(Tile,Tile,TextureFormat.RFloat,false,true);
            UploadAll();
            return map;
        }
        void UploadAll()
        {
            map.SetPixelData(field,0);map.Apply(false);
            touched=false; Array.Clear(dirty,0,dirty.Length);
        }
        public void Flush()
        {
            if(!touched)return;
            for(int k=0;k<dirty.Length;k++)
            {
                if(!dirty[k]) continue;
                int x=k%Columns*Tile, y=k/Columns*Tile;
                int w=Min(Tile,W-x),h=Min(Tile,N-y);
                for(int j=0;j<h;j++) Array.Copy(field,(y+j)*W+x,block,j*Tile,w);
                stamp.SetPixelData(block,0);stamp.Apply(false);
                Graphics.CopyTexture(stamp,0,0,0,0,w,h,map,0,0,x,y);
                dirty[k]=false;
            }
            touched=false;
        }
        public void Dispose(){UnityEngine.Object.Destroy(stamp);UnityEngine.Object.Destroy(map);}
    }
}
