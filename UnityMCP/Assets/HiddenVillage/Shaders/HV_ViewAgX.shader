Shader "Hidden Village/AgX" {
 Properties { _AgX("Blender 5.3 AgX sRGB",3D)=""{} }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" }
  Pass {
   Name "HV AgX"
   ZTest Always ZWrite Off Cull Off
   HLSLPROGRAM
   #pragma target 4.5
   #pragma vertex Vert
   #pragma fragment AgXView
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
   TEXTURE2D_X(_HV_WaterGuide);
   // Source Compositing Nodetree. The second depth ramp has a zero mix factor in the master.
   float3 HVMist(float3 color,float3 ray,float d){
    float mist=pow(saturate((d-120)/1880),.78);
    float height=GetCameraPositionWS().y+ray.y*d;
    float weight=lerp(.435,.295,saturate((height+290)/430))*mist;
    return lerp(color,float3(.275,.397,.550),d<6400?weight:0);
   }
   float3 HVComposite(float2 uv,float3 rgb){
    float4 guide=SAMPLE_TEXTURE2D_X_LOD(_HV_WaterGuide,sampler_PointClamp,uv,0);
    float z=SampleSceneDepth(uv);
    #if UNITY_REVERSED_Z
    if(z<=0&&guide.a<=0)return rgb;
    #else
    if(z>=1&&guide.a<=0)return rgb;
    z=lerp(UNITY_NEAR_CLIP_VALUE,1,z);
    #endif
    float3 ray=ComputeWorldSpacePosition(uv,z,UNITY_MATRIX_I_VP)-GetCameraPositionWS();
    float d=length(ray);ray=SafeNormalize(ray);
    [branch] if(guide.a<=0)return HVMist(rgb,ray,d);
    // Nine samples over the original four-pixel radius, weighted by the normal guide.
    float3 sum=HVMist(rgb,ray,guide.a)*4;
    float weight=4;
    const float2 taps[8]={float2(1,1),float2(1,-1),float2(-1,1),float2(-1,-1),float2(4,0),float2(-4,0),float2(0,4),float2(0,-4)};
    [unroll] for(int j=0;j<8;j++){
     float2 at=uv+taps[j]/_ScaledScreenParams.xy;
     float4 n=SAMPLE_TEXTURE2D_X_LOD(_HV_WaterGuide,sampler_PointClamp,at,0);
     float3 delta=n.xyz-guide.xyz;
     float w=(j<4?2:1)*saturate(1-dot(delta,delta)/(.043333333*.043333333));
     w*=n.a>0&&abs(n.a-guide.a)<max(.8,guide.a*.08)?1:0;
     float3 other=SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,at,0).rgb;
     sum+=HVMist(other,ray,n.a)*w;weight+=w;
    }
    return lerp(HVMist(rgb,ray,d),sum/weight,saturate(length(guide.xyz)));
   }
   TEXTURE3D(_AgX);
   float3 HVFetch(int3 k){return _AgX.Load(int4(k,0)).rgb;}
   // Respect the tetrahedral interpolation specified by Blender's OCIO view.
   float3 HVAgX(float3 logCode) {
    float3 c=saturate(logCode)*56;int3 k=min((int3)c,55);float3 f=c-k;
    int3 x=int3(1,0,0),y=int3(0,1,0),z=int3(0,0,1);
    int3 top=f.x>=f.y?(f.x>=f.z?x:z):(f.y>=f.z?y:z);
    int3 low=f.x<f.y?(f.x<f.z?x:z):(f.y<f.z?y:z);
    float hi=max(f.x,max(f.y,f.z)),lo=min(f.x,min(f.y,f.z));
    float mid=f.x+f.y+f.z-hi-lo;
    return HVFetch(k)*(1-hi)+HVFetch(k+top)*(hi-mid)+HVFetch(k+1-low)*(mid-lo)+HVFetch(k+1)*lo;
   }
   float _HV_ExposureEV,_HV_Upscaling;
   half4 AgXView(Varyings i):SV_Target {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float4 sampleColor=SAMPLE_TEXTURE2D_X(_BlitTexture,sampler_LinearClamp,i.texcoord);
    sampleColor.rgb=HVComposite(i.texcoord,sampleColor.rgb)*exp2(_HV_ExposureEV);
    // Lift the toe before the display transform without moving middle grey or white.
    float luminance=dot(sampleColor.rgb,float3(.2126,.7152,.0722));
    sampleColor.rgb*=1+.39*(1-smoothstep(.01,.20,luminance));
    float3x3 toEGamut=float3x3(.559371133,.304783347,.135845560,.076220705,.787971770,.135807466,.065526712,.164546755,.769926502);
    float3 e=mul(toEGamut,max(0,sampleColor.rgb));
    float3 lut=HVAgX((log2(max(e,1e-8))+12.47393)/24.9999988117);
    // The LUT outputs Rec.1886 encoded values. Unity converts the final linear buffer to sRGB.
    // EASU reconstructs gamma-2 colour. Its output is squared once before native-resolution RCAS.
    return half4(pow(max(0,lut),_HV_Upscaling>0?1.2:2.4),sampleColor.a);
   }
   ENDHLSL
  }
  Pass {
   Name "HV EASU"
   ZTest Always ZWrite Off Cull Off
   HLSLPROGRAM
   #pragma target 4.5
   #pragma vertex Vert
   #pragma fragment HVEASU
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
   #define FSR_INPUT_TEXTURE _BlitTexture
   #define FSR_INPUT_SAMPLER sampler_LinearClamp
   #include "Packages/com.unity.render-pipelines.core/Runtime/PostProcessing/Shaders/FSRCommon.hlsl"
   half4 HVEASU(Varyings i):SV_Target {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    real3 color=ApplyEASU((uint2)i.positionCS.xy);
    return half4(color*color,1);
   }
   ENDHLSL
  }
  Pass {
   Name "HV RCAS"
   ZTest Always ZWrite Off Cull Off
   HLSLPROGRAM
   #pragma target 4.5
   #pragma vertex Vert
   #pragma fragment HVRCAS
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
   #define FSR_INPUT_TEXTURE _BlitTexture
   #define FSR_INPUT_SAMPLER sampler_LinearClamp
   #include "Packages/com.unity.render-pipelines.core/Runtime/PostProcessing/Shaders/FSRCommon.hlsl"
   half4 HVRCAS(Varyings i):SV_Target {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    real3 color=ApplyRCAS((uint2)i.positionCS.xy);
    return half4(color,1);
   }
   ENDHLSL
  }
 }
}
