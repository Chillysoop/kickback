Shader "Kickback/Canyon" {
Properties { _MainTex ("Strata",2D)="white" {} _Map ("Contour",2D)="white" {} _OriginX ("Origin",Float)=0 }
SubShader {
 Tags {"Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
 Pass {
  Tags {"LightMode"="Universal2D"}
  ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
  HLSLPROGRAM
  #pragma vertex vert
  #pragma fragment frag
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  struct v2f {float4 p:SV_POSITION; float2 xy:TEXCOORD0;};
  v2f vert(float3 pos:POSITION){
   v2f o; o.p=TransformObjectToHClip(pos); o.xy=TransformObjectToWorld(pos).xy;return o;
  }
  sampler2D _MainTex, _Map;
  float4 _Map_TexelSize;
  float _OriginX;
  float heightAt(float2 p) {return tex2D(_Map,(float2(p.x-_OriginX,p.y+14)*16+.5)*abs(_Map_TexelSize.xy)).r;}
  half4 frag(v2f i):SV_Target {
    float2 p=i.xy;
    float h=heightAt(p);
    float d=-min(h,p.y+12);
    float aa=clamp(fwidth(d)*.6,.005,.04);
    clip(d+aa);
    float2 stepV=float2(.065,0);
    float2 n=float2(heightAt(p+stepV)-heightAt(p-stepV),heightAt(p+stepV.yx)-heightAt(p-stepV.yx))/.13;
    float up=saturate(n.y*1.3);
    float2 uv=p/float2(17,15);
    uv.y+=.012*sin(p.x*1.15)+.049*sin(p.x*.4+p.y*.35);
    float3 rock=tex2D(_MainTex,uv).rgb;
    float3 fine=tex2D(_MainTex,uv*2.63).rgb;
    rock=rock*.83+fine*.17;
    float light=up*.66+saturate(-n.x)*.26;
    float3 dark=float3(.065,.044,.06);
    float3 c=rock*float3(.72,.91,.95)+dark;
    c*=.79+.25*smoothstep(0,1,d)+light*.36;
    c+=float3(.28,.12,.029)*light*saturate(1-d*1.04);
    c*=.73+.27*smoothstep(-10,1,p.y);
    float band=d-(rock.r-.4)*.06;
    float rim=.03+max(up,.16)*.126;
    c=lerp(c,c*.71,.7*(1-smoothstep(.02,.09,abs(band-rim-.02))));
    float3 amber=lerp(float3(.42,.16,.065),float3(1,.58,.11),saturate(light*1.7));
    amber+=float3(.16,.23,.26)*(1-smoothstep(0,.105,d))*up;
    c=lerp(c,amber,1-smoothstep(rim-aa,rim+aa,band));
    c=lerp(c,float3(.185,.085,.059),.68*(1-up)*(1-smoothstep(.04,.075,d)));
    if(p.y>23) {
      float winter=smoothstep(23,73,p.y);
      float orbit=smoothstep(101,156,p.y);
      float ice=smoothstep(.12,.83,up+.28-d*.53+rock.r*.4);
      float mineral=saturate(rock.r*1.43+fine.g*.76+.04);
      float3 stone=lerp(float3(.115,.114,.26),float3(.64,.68,.85),mineral);
      stone*=.68+light*.42;
      float3 snow=lerp(stone,float3(.96,.97,1),ice);
      float3 space=lerp(float3(.126,.102,.185),float3(.69,.57,.68),mineral);
      space*=.58+light*.83;
      float2 grid=p*float2(1.03,1.12);
      float2 cell=floor(grid);
      float2 q=frac(grid)-.5;
      float r=frac(sin(dot(cell,float2(13.384,71.527)))*20133.1);
      float2 offset=frac(sin(float2(dot(cell,float2(8.71,21.21)),dot(cell,float2(79.11,2.53))))*13354.75);
      q+=(offset-.5)*.47;
      float dist=length(q*float2(.98,1.22))-(.055+.17*offset.x*offset.y);
      float pit=smoothstep(.59,.96,r)*smoothstep(.15,.6,d);
      space*=1-.42*pit*(1-smoothstep(-.08,0,dist));
      space+=float3(.31,.25,.21)*pit*(1-smoothstep(0,.055,abs(dist)))*saturate(.4-q.y*4);
      float3 edge=lerp(float3(.24,.22,.39),float3(1,.76,.54),saturate(light*1.39));
      edge+=float3(.26,.41,.62)*saturate(n.x)*.7;
      space=lerp(space,edge,1-smoothstep(.036,.102,band));
      snow=lerp(snow,lerp(float3(.19,.22,.33),float3(1,.94,.82),up),1-smoothstep(.023,.079,band));
      c=lerp(c,lerp(snow,space,orbit),winter);
    }
    if(p.y< -11.992) {
      c=lerp(float3(.078,.103,.14),float3(.29,.33,.35),saturate((p.y+12.46)*2.1));
      if(p.y> -12.24) c=frac((p.x-p.y)*1.3)<.52?float3(.85,.49,.07):float3(.13,.118,.105);
    }
    return half4(c,smoothstep(-aa,aa,d));
  }
  ENDHLSL
 }
}
}
