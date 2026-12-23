Shader "Journey/Traveller"
{
    Properties {
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [HideInInspector] _Cull("Cull", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/HiddenVillage/Shaders/HVIrradiance.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            float4 _HV_Immersion;
            struct V { float3 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct F { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; float3 normal : TEXCOORD1; float3 world : TEXCOORD2; };
            F Vert(V v) {
                F o;
                float3 world = TransformObjectToWorld(v.vertex);
                o.vertex = TransformWorldToHClip(world);
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.world = world;
                o.uv = v.uv;
                return o;
            }
            half4 Frag(F i) : SV_Target {
                half3 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                half3 n = normalize(i.normal);
                half3 v = GetWorldSpaceNormalizeViewDir(i.world);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world), i.world, half4(1,1,1,1));
                float2 canyon=HVCanyonLight(i.world+n*2.5);
                half key=saturate(dot(n,sun.direction))*HVSunVisibility(sun,i.world,0,canyon.y);
                half3 ambient=HVAmbient(n,0,HVCaveLight(i.world+n*.65,n)*canyon.x,sun.direction);
                half contact=HVContact(i.world,n,sun.direction);
                half3 light=ambient*(1-.2*contact)+sun.color*key*(1-.68*contact);
                half rim = pow(1.0 - saturate(abs(dot(n, v))), 3.2);
                half3 edge = lerp(half3(0.17,0.46,0.51),half3(0.66,0.40,0.17),key);
                // A rough fabric still reflects a little sky light, including on the darkest threads.
                half3 result = (base + edge * rim * .48) * light + ambient * .026;
                result=lerp(result,result*half3(.49,.88,1.12)+half3(.009,.049,.054),_HV_Immersion.z);
                return half4(result,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
