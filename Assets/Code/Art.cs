using System.Collections.Generic;
using UnityEngine;
namespace Kickback
{
    public static class Art
    {
        static readonly List<Material> live=new();
        static readonly List<Mesh> geo=new();
        public static Material Material(Texture tex)
        {
            var m=new Material(Resources.Load<Shader>("Ink")){mainTexture=tex};
            live.Add(m);
            return m;
        }
        public static void Dispose()
        {
            foreach(var m in live) if(m)Object.Destroy(m);
            foreach(var m in geo) if(m)Object.Destroy(m);
            live.Clear();geo.Clear();
        }
        public static MeshRenderer Mesh(string name,int order,Material mat,out Mesh mesh)
        {
            var o=new GameObject(name);
            mesh=new Mesh{name=name};
            geo.Add(mesh);
            o.AddComponent<MeshFilter>().sharedMesh=mesh;
            var mr=o.AddComponent<MeshRenderer>();
            mr.sharedMaterial=mat;
            mr.sortingOrder=order;
            mr.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows=false;
            return mr;
        }
        public static MeshRenderer Sprite(string name,int order,Material mat,Rect uv,float width,float height)
        {
            var r=Mesh(name,order,mat,out Mesh m);
            float h=width*.5f;
            m.vertices=new Vector3[]{new(-h,0),new(-h,height),new(h,height),new(h,0)};
            m.uv=new Vector2[]{uv.min,new(uv.xMin,uv.yMax), uv.max,new(uv.xMax,uv.yMin)};
            m.colors=new[]{Color.white,Color.white,Color.white,Color.white};
            m.triangles=new[]{0,1,2,0,2,3};
            return r;
        }
        public static Color32 C(int rgb, byte alpha=255)=>new((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,alpha);
    }

    // Procedural ironwork and illuminated scenery. One mesh per pass.
    public class Lines
    {
        readonly Mesh m;
        readonly List<Vector3> v=new(8192);
        readonly List<int> ix=new(16384);
        readonly List<Color32> c=new(8192);
        public Lines(string name,int order)
        {
            Art.Mesh(name,order,Art.Material(Texture2D.whiteTexture),out m);
            m.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            m.MarkDynamic();
        }
        public void Draw()
        {
            m.Clear();m.SetVertices(v);m.SetColors(c);m.SetTriangles(ix,0);
            v.Clear();c.Clear();ix.Clear();
        }
        public void Line(Vector2 a,Vector2 b,float width,Color32 tint)
        {
            Vector2 n=new Vector2(a.y-b.y,b.x-a.x).normalized*(width*.5f);
            int k=v.Count;
            v.Add(a+n);v.Add(b+n);v.Add(b-n);v.Add(a-n);
            for(int i=0;i<4;i++)c.Add(tint);
            ix.Add(k);ix.Add(k+1);ix.Add(k+2);ix.Add(k);ix.Add(k+2);ix.Add(k+3);
        }
        public void Dot(Vector2 center,float r,Color32 tint,float yRatio=1,bool glow=false)
        {
            int k=v.Count;
            v.Add(center);c.Add(tint);
            if(glow)tint.a=0;
            const int sides=20;
            for(int i=0;i<sides;i++)
            {
                float a=2*Mathf.PI*i/sides;
                v.Add(center+new Vector2(Mathf.Cos(a),yRatio*Mathf.Sin(a))*r);
                c.Add(tint);ix.Add(k);ix.Add(k+i+1);ix.Add(k+1+(i+1)%sides);
            }
        }
    }
}
