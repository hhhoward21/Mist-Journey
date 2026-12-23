Shader "Hidden Village/Diagnostic" {
 Properties {
  _BaseColor ("Base", Vector) = (1,1,1,1)
  _Tint ("Source tint", Vector) = (1,1,1,1)
  _BaseMap ("Direct image", 2D) = "white" {}
  _Clip ("Preview cutoff", Range(0,1)) = 0
 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
  Pass {
   Tags { "LightMode"="SRPDefaultUnlit" }
   Cull Off ZWrite On
   HLSLPROGRAM
   #pragma target 3.5
   #pragma multi_compile_instancing
   #pragma instancing_options forcemaxcount:256
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   CBUFFER_START(UnityPerMaterial)
    float4 _BaseColor;
    float4 _Tint;
    float _Clip;
   CBUFFER_END
   #if defined(UNITY_INSTANCING_ENABLED)
    UNITY_INSTANCING_BUFFER_START(HVBatch)
     UNITY_DEFINE_INSTANCED_PROP(float4, _HV_InstanceTintArray)
    UNITY_INSTANCING_BUFFER_END(HVBatch)
   #endif
   TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
   struct Input {float3 pos:POSITION;float3 normal:NORMAL;float2 uv:TEXCOORD0;float4 color:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
   struct Output {float4 pos:SV_POSITION;float3 normal:TEXCOORD1;float2 uv:TEXCOORD0;float3 color:COLOR;};
   Output vert(Input v){
    UNITY_SETUP_INSTANCE_ID(v);
    Output o;
    float4 tint=_Tint;
    #if defined(UNITY_INSTANCING_ENABLED)
     tint=UNITY_ACCESS_INSTANCED_PROP(HVBatch,_HV_InstanceTintArray);
    #endif
    o.pos=TransformObjectToHClip(v.pos);o.normal=TransformObjectToWorldNormal(v.normal);
    o.uv=v.uv;o.color=v.color.rgb*_BaseColor.rgb*tint.rgb;return o;
   }
   half4 frag(Output i):SV_Target {
    half4 texel=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv);
    clip(texel.a-_Clip);
    float shade=.42+.58*abs(dot(SafeNormalize(i.normal),normalize(float3(.53,.83,-.28))));
    return half4(i.color*texel.rgb*shade,1);
   }
   ENDHLSL
  }
 }
}
