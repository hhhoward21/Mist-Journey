Shader "Journey/Traveller"
{
    Properties { [MainTexture] _BaseMap("Albedo", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            struct V { float3 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct F { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; float3 normal : TEXCOORD1; float3 view : TEXCOORD2; };
            F Vert(V v) {
                F o;
                float3 world = TransformObjectToWorld(v.vertex);
                o.vertex = TransformWorldToHClip(world);
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.view = GetWorldSpaceViewDir(world);
                o.uv = v.uv;
                return o;
            }
            half4 Frag(F i) : SV_Target {
                half3 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                half3 n = normalize(i.normal);
                half3 v = normalize(i.view);
                half key = smoothstep(-0.22, 0.8, dot(n, normalize(float3(-0.64, 0.8, -0.45))));
                half3 light = lerp(half3(0.68,0.79,0.94), half3(1.38,1.26,1.11), key);
                half rim = pow(1.0 - saturate(abs(dot(n, v))), 3.2);
                half3 edge = lerp(half3(0.66,0.40,0.17),half3(0.17,0.46,0.51),smoothstep(-0.55,0.4,n.x));
                half3 result = base*light + edge*(rim*0.82 + 0.035*saturate(n.y)) + half3(.004,.006,.008);
                return half4(result,1);
            }
            ENDHLSL
        }
    }
}
