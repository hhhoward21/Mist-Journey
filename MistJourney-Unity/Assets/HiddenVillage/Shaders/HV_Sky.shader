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
   float _HV_Rain, _HV_Dusk;
   float4 _HV_Immersion;
   #include "HVSkyColor.hlsl"
   struct SkyOut { float4 pos:SV_POSITION;float3 ray:TEXCOORD0; };
   SkyOut SkyVert(float3 p:POSITION){
    SkyOut o;o.ray=p;o.pos=TransformObjectToHClip(p);return o;
   }
   half4 SkyFrag(SkyOut i):SV_Target{
    float3 ray=normalize(i.ray);
    float3 sky=HVSkyColor(ray);
    // Use the shadow caster itself so that the disc cannot drift from the light.
    float3 delta=ray-normalize(_MainLightPosition.xyz);
    float d2=dot(delta,delta);
    float edge=max(fwidth(d2),.000006);
    float disc=1-smoothstep(.00016-edge,.00016+edge,d2);
    float glow=1.65/(1+850*d2)+lerp(.28,.052,_HV_Dusk)/(1+13*d2);
    float clear=1-smoothstep(.02,.82,_HV_Rain);
    sky+=clear*lerp(float3(1,.82,.51),float3(1,.47,.105),_HV_Dusk)*(disc*24+glow);
    return half4(lerp(sky,float3(.014,.145,.19),_HV_Immersion.z),1);
   }
   ENDHLSL
  }
 }
}
