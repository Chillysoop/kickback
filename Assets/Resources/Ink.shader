Shader "Kickback/Ink" {
Properties { _MainTex ("Illustration",2D) = "white" {} _Scroll ("Scroll", Vector)=(0,0,0,0) }
SubShader {
 Tags {"Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
 Pass {
  Tags {"LightMode"="Universal2D"}
  ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
  HLSLPROGRAM
  #pragma vertex vert
  #pragma fragment frag
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  struct v2f {float4 p:SV_POSITION; float2 uv:TEXCOORD0; half4 c:COLOR;};
  v2f vert(float3 pos:POSITION,float2 uv:TEXCOORD0, half4 c:COLOR){
   v2f o; o.p=TransformObjectToHClip(pos); o.uv=uv; o.c=c; return o;
  }
  sampler2D _MainTex;
  float4 _Scroll;
  half4 frag(v2f i):SV_Target {
    if(_Scroll.z<.5) return tex2D(_MainTex,i.uv)*i.c;
    float2 uv=i.uv+_Scroll.xy;
    float2 a=float2(frac(uv.x*.86),uv.y);
    float2 b=float2(frac(uv.x*.86+.5),uv.y+.025);
    float3 sky=lerp(tex2D(_MainTex,a).rgb,tex2D(_MainTex,b).rgb,smoothstep(.345,.49,abs(a.x-.5)));
    sky=lerp(sky,float3(.71,.845,.838),.255);
    sky=lerp(sky,float3(.94,.691,.493),.18*smoothstep(.43,1,_Scroll.w));
    return half4(sky,1);
  }
  ENDHLSL
 }
}
}
