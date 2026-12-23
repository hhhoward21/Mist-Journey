Shader "Hidden Village/Sky" {
 SubShader {
  Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
  Cull Off ZWrite Off
  Pass {
   HLSLPROGRAM
   #define HV_SKY 1
   #pragma target 4.5
   #pragma vertex SkyVert
   #pragma fragment SkyFrag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   float _HV_Rain;
   #include "HVSkyColor.hlsl"
   struct SkyOut { float4 pos:SV_POSITION;float3 ray:TEXCOORD0; };
   SkyOut SkyVert(float3 p:POSITION){
    SkyOut o;o.ray=p;o.pos=TransformObjectToHClip(p);return o;
   }
   half4 SkyFrag(SkyOut i):SV_Target{
    float3 ray=normalize(i.ray);
    Light sun=GetMainLight();
    float dotSun=saturate(dot(ray,sun.direction));
    float halo=.21*pow(dotSun,44)+.48*pow(dotSun,730)+smoothstep(.99989,.99996,dotSun);
    return half4(HVSkyColor(ray)+halo*sun.color*(1-saturate(_HV_Rain)),1);
   }
   ENDHLSL
  }
 }
}
