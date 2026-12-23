#ifndef HV_IRRADIANCE_INCLUDED
#define HV_IRRADIANCE_INCLUDED
float _HV_Dusk;
// Three 96-slice local volumes, followed by two 192-slice canyon volumes.
TEXTURE3D(_HV_CaveSky);
float2 HVCanyonLight(float3 p){
 float3 q=(p.zyx-float3(-706,-304,-992))/float3(240,336,1824);
 float2 light=1;
 [branch]if(all(q>0)&&all(q<1)){
  float3 rim=min(q,1-q);
  q.z=(288+clamp(q.z*192,.5,191.5))/672.;
  float sky=SAMPLE_TEXTURE3D_LOD(_HV_CaveSky,sampler_LinearClamp,q,0).r;
  q.z+=192./672.;
  float sun=SAMPLE_TEXTURE3D_LOD(_HV_CaveSky,sampler_LinearClamp,q,0).r;
  light=1-float2(.76*sky,sun)*smoothstep(0,.028,min(rim.x,min(rim.y,rim.z)));
 }
 return light;
}
float HVCaveLight(float3 p,float3 n){
 bool spring=p.x>0,overhang=spring&&p.z< -500;
 float3 q=overhang?(p-float3(544,-42,-604))/float3(144,48,96)
                  :(p-(spring?float3(767,-1,-72):float3(-235,0,-742)))/float3(96,48,96);
 float light=1;
 [branch]if(all(q>0)&&all(q<1)){
  float3 rim=min(q,1-q);
  q.z=(clamp(q.z,.0053,.9947)+(overhang?2:spring?0:1))/7.;
  float cover=SAMPLE_TEXTURE3D_LOD(_HV_CaveSky,sampler_LinearClamp,q,0).r;
  // The open canyon still receives bounce from the opposite rock face.
  if(overhang)light=1-.76*cover*smoothstep(0,.06,min(rim.x,min(rim.y,rim.z)));
  else{
   // The waterfall grotto opens west. Only surfaces facing the opening receive its bounce.
   float portal=spring?saturate(dot(n,float3(-.94,.29,.16))):0;
   light=1-(.78-.31*portal)*smoothstep(.32,1,cover);
  }
 }
 return light;
}
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
// Sky light stays cool. A sun-facing vertical surface catches warmer stone and earth bounce.
float3 HVAmbient(float3 n,float shelter,float sky,float3 sun){
 float3 w=n*n;
 float3 east=float3(.20,.28,.37),west=float3(.33,.40,.51);
 float3 fill=w.x*(n.x>0?east:west)+w.z*(n.z>0?west:east)
            +w.y*(n.y>0?float3(.34,.43,.60):float3(.066,.054,.043));
 float bounce=saturate(dot(n.xz,sun.xz)*1.65+.14)*(1-saturate(n.y));
 float visibility=max(.10,sky*(1-.51*saturate(shelter)));
 return (fill+float3(.238,.133,.057)*bounce)*visibility*lerp(1,float3(.46,.48,.79),_HV_Dusk);
}
// The camera's prepass contains the opaque receivers, including alpha-tested leaves and the traveller.
float HVContact(float3 world,float3 normal,float3 sun){
 float4 p=TransformWorldToHClip(world+normal*.009);
 float occlusion=0;
 [branch]if(p.w>.4&&p.w<=28&&unity_OrthoParams.w<=.5){
  float4 ray=mul(UNITY_MATRIX_VP,float4(sun,0));
  const float stepLength[5]={.04,.083,.15,.24,.38};
  [unroll]for(int k=0;k<5;k++){
   float4 samplePos=ComputeScreenPos(p+ray*stepLength[k]);
   float2 uv=samplePos.xy/samplePos.w;
   float gap=samplePos.w-LinearEyeDepth(SampleSceneDepth(uv),_ZBufferParams);
   float hit=smoothstep(.008+.0009*p.w,.024+.0014*p.w,gap)*(1-smoothstep(.11,.22,gap));
   if(all(saturate(uv)==uv))occlusion=max(occlusion,hit*(1-.11*k));
  }
  occlusion*=(1-smoothstep(16,28,p.w));
 }
 return occlusion;
}
float HVSunVisibility(Light sun,float3 p,float shade,float canyon){
 // Under the high rim even a single leak between shadow-caster tiles
 // paints a sharp line parallel to the sun across the bed and water.
 // A fully occluded directional volume rejects only that direct beam.
 float rim=smoothstep(.018,.27,canyon);
 float farMask=(1-.55*saturate(shade))*lerp(.32,1,canyon);
 return rim*sun.distanceAttenuation*sun.shadowAttenuation*lerp(1,farMask,GetMainLightShadowFade(p));
}
#endif
