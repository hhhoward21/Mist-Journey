Shader "Hidden Village/Droplets" {
 Properties { _Color ("Mist", Color)=(.74,.89,1,.7) }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" "RenderType"="Transparent" }
  Pass {
   Tags { "LightMode"="UniversalForwardOnly" }
   Cull Off
   ZWrite Off
   Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma target 4.5
   #pragma multi_compile_instancing
   #pragma instancing_options forcemaxcount:256
   #pragma vertex DropVert
   #pragma fragment DropFrag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   CBUFFER_START(UnityPerMaterial)
    float4 _Color;
   CBUFFER_END
   struct Input { float3 pos:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
   struct Output { float4 pos:SV_POSITION;float2 uv:TEXCOORD0; };
   Output DropVert(Input i){
    UNITY_SETUP_INSTANCE_ID(i);
    Output o;o.uv=i.pos.xy;o.pos=TransformObjectToHClip(i.pos);return o;
   }
   half4 DropFrag(Output i):SV_Target {
    float a=saturate(1-dot(i.uv,i.uv));return half4(_Color.rgb,_Color.a*a*a);
   }
   ENDHLSL
  }
 }
}
