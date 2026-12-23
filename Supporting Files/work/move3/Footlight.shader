Shader "Journey/Footlight"
{
    Properties { _Lift("Lift",Range(0,1))=0 _Motion("Speed",Range(0,1))=0 _Travel("Travel",Float)=0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Lift, _Motion, _Travel;
            CBUFFER_END
            struct F {float4 position : SV_POSITION; float2 uv : TEXCOORD0;};
            F Vert(float3 p:POSITION, float2 uv:TEXCOORD0) {
                F o; o.position=TransformObjectToHClip(p); o.uv=uv*2.0-1.0; return o;
            }
            half4 Frag(F f) : SV_Target {
                float2 p = f.uv * float2(1.0, 4.0);
                float r = length(p);
                float blur = max(fwidth(r),0.0001);
                float glow = exp(-6.8*r*r) * (1.0 - smoothstep(.7,1,r));
                float contact = exp(-42.0 * dot(p*float2(1,1.8),p*float2(1,1.8)));
                float circle = 1.0-smoothstep(0,blur*1.5,abs(r-.50));
                float second = 1.0-smoothstep(0,blur*1.6,abs(r-.525));
                float arc = smoothstep(.69,.8,abs(p.x)/max(.01,r));
                float rimLine = circle*.34 + second*arc*.50;
                // Two lines of markers fixed to the stage, not to the moving player.
                float z = (p.y + _Travel)*1.375;
                float along = abs(frac(z*2.0+.5)-.5)*.5;
                float major = 1.0 - step(.25,abs(frac(z*.5+.5)-.5)*2);
                float side = abs(abs(p.x)-.62);
                float dist = side/(.028+.038*major) + along/(.052+.064*major);
                float mark = (1.0-smoothstep(.45,1.3,dist)) * (1.0-smoothstep(.85,3.45,abs(p.y))) * _Motion;

                float3 light = float3(.036,.079,.083)*glow*(1.0-.96*contact);
                light += float3(.30,.22,.117)*rimLine + lerp(float3(.07,.27,.24),float3(.38,.25,.10),major)*mark;
                return half4(light,(.9-.4*_Lift));
            }
            ENDHLSL
        }
    }
}

