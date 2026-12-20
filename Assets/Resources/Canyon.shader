Shader "Kickback/Canyon" {
Properties { _MainTex ("Strata",2D)="white" {} _Map ("Contour",2D)="white" {} }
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
  float heightAt(float2 p) {return tex2D(_Map,(float2(p.x,p.y+14)*16+.5)*abs(_Map_TexelSize.xy)).r;}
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
