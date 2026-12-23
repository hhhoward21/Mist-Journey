#ifndef HV_SURFACE_COMMON_INCLUDED
#define HV_SURFACE_COMMON_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#if defined(HV_WATER)
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
#endif
CBUFFER_START(UnityPerMaterial)
float4 _BaseColor, _Tint, _AxisScale, _GroundBounds, _Response, _Maps, _Flags;
float4 _Plant, _Water, _Shallow, _Deep;
float _Cutoff, _A2C;
CBUFFER_END
float _HV_GlobalWetness, _HV_Rain, _HV_Flow, _HV_UseA2C;
float4 _HV_WindParams;
#include "HVSkyColor.hlsl"
float3 _LightDirection;
TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
TEXTURE2D(_DetailNormal); SAMPLER(sampler_DetailNormal);
TEXTURE2D(_RoughMap); SAMPLER(sampler_RoughMap);
TEXTURE2D(_HeightMap); SAMPLER(sampler_HeightMap);
TEXTURE2D(_GroundMap); SAMPLER(sampler_GroundMap);
TEXTURE2D(_SoilMap); SAMPLER(sampler_SoilMap);
TEXTURE2D(_RoadMap); SAMPLER(sampler_RoadMap);
#if defined(UNITY_INSTANCING_ENABLED)
 UNITY_INSTANCING_BUFFER_START(HVBatch)
  UNITY_DEFINE_INSTANCED_PROP(float4, _HV_InstanceTintArray)
 UNITY_INSTANCING_BUFFER_END(HVBatch)
#endif
struct HVVertex {
 float3 pos:POSITION;float3 normal:NORMAL;float4 tangent:TANGENT;float4 color:COLOR;
 float2 uv:TEXCOORD0;float2 uv1:TEXCOORD1;float2 uv2:TEXCOORD2;
 float2 uv3:TEXCOORD3;float2 uv4:TEXCOORD4;float2 aw:TEXCOORD5;float3 blade:TEXCOORD6;
 #if defined(HV_WATER)
 float4 hydro:TEXCOORD7;
 #endif
 UNITY_VERTEX_INPUT_INSTANCE_ID
};
struct HVOut {
 float4 clipPos:SV_POSITION;
 float4 tint:TEXCOORD0;float3 world:TEXCOORD1;float3 normalWS:TEXCOORD2;
 float4 uv:TEXCOORD3;float4 masks:TEXCOORD4;float4 tanFog:TEXCOORD5;
 float3 localP:TEXCOORD6;float3 localN:TEXCOORD7;float2 groundUV:TEXCOORD8;
 #if defined(HV_WATER)
 float4 hydro:TEXCOORD9;
 #endif
};
float2 HVGround(float3 p){return (-p.xz-_GroundBounds.xy)*_GroundBounds.zw;}
HVOut HVVert(HVVertex v){
 UNITY_SETUP_INSTANCE_ID(v);
 HVOut o=(HVOut)0;
 float4 tint=_Tint;
 #if defined(UNITY_INSTANCING_ENABLED)
 tint=UNITY_ACCESS_INSTANCED_PROP(HVBatch,_HV_InstanceTintArray);
 #endif
 float3 p=TransformObjectToWorld(v.pos);float3 n=TransformObjectToWorldNormal(v.normal);
 o.groundUV=HVGround(p);o.localP=v.pos;o.localN=v.normal;
 o.tint=float4(v.color.rgb*_BaseColor.rgb*tint.rgb,1);
 float weight=0,flex=.55,ph=0;
 #if defined(HV_FOLIAGE) || defined(HV_MEADOW)
 if(_Plant.x>.5&&_Plant.x<1.5){
  float lockRoot=saturate(v.uv3.x);
  weight=lockRoot>=.9999?0:saturate(v.uv1.x)*(1-lockRoot);
  ph=v.uv1.y*6.283185;flex=lerp(.22,1,saturate(v.uv2.x+v.uv2.y*.4));
 }else if(_Plant.x>=1.5&&_Plant.x<2.5){
  weight=smoothstep(.03,1,saturate((v.pos.y-_Plant.y)/max(.001,_Plant.z)));
 }else if(_Plant.x>=2.5){
  weight=saturate(v.blade.x)*saturate(v.blade.y);flex=.85;
 }
 #if defined(HV_MEADOW)
 o.groundUV=HVGround(TransformObjectToWorld(float3(0,0,0)));
 #endif
 if(weight>0){
  float2 wind=_HV_WindParams.xy;
  float t=_Time.y*_HV_WindParams.w+dot(p.xz,float2(.32,.21))+ph;
  float wave=sin(t)+.38*sin(t*1.81+.39*p.y)+.18*sin(t*3.27);
  p.xz+=wind*(_HV_WindParams.z*weight*flex*wave*min(.36,.052*max(.35,_Plant.z)));
 }
 #endif
 o.world=p;o.normalWS=n;
 #if defined(HV_SHADOW)
 float3 bias=ApplyShadowBias(p,n,_LightDirection);
 o.clipPos=TransformWorldToHClip(bias);
 #if UNITY_REVERSED_Z
 o.clipPos.z=min(o.clipPos.z,o.clipPos.w*UNITY_NEAR_CLIP_VALUE);
 #else
 o.clipPos.z=max(o.clipPos.z,o.clipPos.w*UNITY_NEAR_CLIP_VALUE);
 #endif
 #else
 o.clipPos=TransformWorldToHClip(p);
 #endif
 o.tanFog=float4(TransformObjectToWorldDir(v.tangent.xyz,false),ComputeFogFactor(o.clipPos.z));
 o.masks=float4(saturate(v.aw)*_Flags.xy,weight,_Plant.x==1?v.uv4.y:v.blade.z);
 o.uv=float4(v.uv,v.uv1);
 #if defined(HV_WATER)
 o.hydro=saturate(v.hydro)*_Response.z;
 #endif
 o.tint.a=v.tangent.w*GetOddNegativeScale();
 return o;
}
float3 HVWeights(float3 n){
 float3 p=pow(max(abs(n),.0001),4);return p/max(.00001,p.x+p.y+p.z);
}
float4 HVBox(TEXTURE2D_PARAM(img,smp),float3 p,float3 w){
 return SAMPLE_TEXTURE2D(img,smp,p.zy)*w.x+SAMPLE_TEXTURE2D(img,smp,p.xz)*w.y+SAMPLE_TEXTURE2D(img,smp,p.xy)*w.z;
}
float4 HVAlbedo(HVOut i){
 if(_Flags.z>1.5){
  float3 terrain=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.groundUV).rgb;
  float road=SAMPLE_TEXTURE2D(_RoadMap,sampler_RoadMap,i.groundUV).r;
  float3 soil=SAMPLE_TEXTURE2D(_SoilMap,sampler_SoilMap,i.world.xz*.42).rgb;
  return float4(lerp(terrain,terrain*.55+soil*.45,saturate(road)),1);
 }
 if(_Flags.z>.5){
  float3 w=HVWeights(_Flags.w>.5?i.localN:i.normalWS);
  float3 p=(_Flags.w>.5?i.localP:i.world)*_AxisScale.xyz;
  float4 c=HVBox(TEXTURE2D_ARGS(_BaseMap,sampler_BaseMap),p,w);
  float3 d=HVBox(TEXTURE2D_ARGS(_BaseMap,sampler_BaseMap),p*3.7,w).rgb;
  return float4(lerp(c.rgb,d,.18),c.a);
 }
 return SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv.xy);
}
float HVAlpha(float a){
 if(_Cutoff<=0)return 1;
 #if !defined(HV_DEPTH) && !defined(HV_SHADOW)
 if(_A2C>.5&&_HV_UseA2C>.5){float coverage=saturate((a-_Cutoff)/max(fwidth(a),.001)+.5);clip(coverage-.001);return coverage;}
 #endif
 clip(a-_Cutoff);return 1;
}
half4 HVDepth(HVOut i):SV_Target{
 if(_Cutoff>0)clip(HVAlbedo(i).a-_Cutoff);
 return 0;
}
half4 HVLit(HVOut i,FRONT_FACE_TYPE front:FRONT_FACE_SEMANTIC):SV_Target{
 float4 texel=HVAlbedo(i);float coverage=HVAlpha(texel.a);
 float3 n=SafeNormalize(i.normalWS)*IS_FRONT_VFACE(front,1.,-1.);
 float3 view=SafeNormalize(GetCameraPositionWS()-i.world);
 float2 uv=i.uv.xy;
 if(_Maps.x>.5 && abs(i.tint.a)>.5){
  float3 t=SafeNormalize(i.tanFog.xyz);
  float3 tn=2*SAMPLE_TEXTURE2D(_DetailNormal,sampler_DetailNormal,uv).xyz-1;
  n=SafeNormalize(t*tn.x+cross(n,t)*i.tint.a*tn.y+n*max(.05,tn.z));
 }
 float rough=_Response.x;
 float3 boxPos=(_Flags.w>.5?i.localP:i.world)*_AxisScale.xyz;
 float3 boxW=HVWeights(_Flags.w>.5?i.localN:n);
 if(_Flags.z>1.5)uv=i.world.xz*.42;
 if(_Maps.y>.5){
  float r=(_Flags.z>.5&&_Flags.z<1.5)?HVBox(TEXTURE2D_ARGS(_RoughMap,sampler_RoughMap),boxPos,boxW).r:SAMPLE_TEXTURE2D(_RoughMap,sampler_RoughMap,uv).r;
  rough=lerp(rough,r,.64);
 }
 if(_Maps.z>.5){
  float h=(_Flags.z>.5&&_Flags.z<1.5)?HVBox(TEXTURE2D_ARGS(_HeightMap,sampler_HeightMap),boxPos,boxW).r:SAMPLE_TEXTURE2D(_HeightMap,sampler_HeightMap,uv).r;
  float3 sx=ddx(i.world),sy=ddy(i.world),x=cross(sy,n),y=cross(n,sx);
  float det=dot(sx,x);float3 bump=(ddx(h)*x+ddy(h)*y)*sign(det);
  n=SafeNormalize(n-.012*bump/max(abs(det),.00005));
 }
 float3 base=texel.rgb*i.tint.rgb;
 #if defined(HV_MEADOW)
 base=lerp(SAMPLE_TEXTURE2D(_GroundMap,sampler_GroundMap,i.groundUV).rgb,base,smoothstep(0,.46,i.masks.z)*.67+.33);
 #endif
 float wet=saturate(_HV_GlobalWetness)*(1-i.masks.x)*lerp(.82,1.,saturate(i.masks.w));
 base*=1-.29*wet;rough=clamp(rough*(1-.56*wet),.08,1);
 Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
 float3 radiance=sun.color*sun.shadowAttenuation*sun.distanceAttenuation*(1-i.masks.y*.83);
 float ndl=saturate(dot(n,sun.direction));
 float3 ambient=max(.11,SampleSH(n));float3 halfDir=SafeNormalize(sun.direction+view);
 float metal=saturate(_Response.y);
 float3 spec=lerp(.034,base,metal)*pow(saturate(dot(n,halfDir)),exp2(2+7*(1-rough)))*(1+wet*1.3);
 float3 color=base*(ambient+ndl*radiance*(1-metal))+spec*radiance*ndl;
 #if defined(HV_FOLIAGE) || defined(HV_MEADOW)
 color+=radiance*base*pow(saturate(dot(view,-sun.direction)),3)*(.32+.25*(1-ndl));
 #endif
 return half4(MixFog(color,i.tanFog.w),coverage);
}
#ifdef HV_WATER
half4 HVWater(HVOut i):SV_Target{
 float2 screen=GetNormalizedScreenSpaceUV(i.clipPos);
 float depth=LinearEyeDepth(SampleSceneDepth(screen),_ZBufferParams);
 float thickness=max(0,depth+TransformWorldToView(i.world).z);
 float2 q=_Water.x<-.5?i.world.xz:_Water.x>.5?i.uv.zw:i.uv.xy;
 float time=_Time.y*_HV_Flow*_Water.y;
 float2 a=q*float2(1.84,2.27)+time*float2(.78,-1.06);
 float2 b=q.yx*float2(5.18,3.49)+time*float2(-1.48,-.61);
 float2 slope=sin(a+cos(a.yx*1.73))+.43*cos(b+sin(b.yx));
 float2 grid=i.world.xz*2.7;
 float seed=frac(sin(dot(floor(grid),float2(17.13,42.43)))*4671.348);
 float ring=frac(_Time.y*1.32+seed);
 float2 delta=frac(grid)-.5;
 float ripple=exp(-1800*pow(abs(length(delta)-ring*.47),2))*(1-ring)*_HV_Rain*(1-i.masks.x);
 slope*=1+.85*i.hydro.z;
 slope+=delta*ripple*4;
 float3 n=SafeNormalize(i.normalWS+float3(slope.x,0,slope.y)*_Water.z);
 float3 eye=SafeNormalize(GetCameraPositionWS()-i.world);if(dot(n,eye)<0)n=-n;
 Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
 float shade=(1-i.masks.y*.91)*sun.shadowAttenuation*sun.distanceAttenuation;
 float fres=.036+.88*pow(1-saturate(dot(eye,n)),5);
 float3 reflection=reflect(-eye,n);
 float3 sky=HVSkyColor(reflection);
 float sparkle=pow(saturate(dot(reflection,sun.direction)),95)*shade;
 float3 bed=SampleSceneColor(saturate(screen+slope*.0018*saturate(thickness)));
 float absorb=1-exp(-min(thickness,80)*_Deep.a);
 float3 water=lerp(_Shallow.rgb,_Deep.rgb,absorb);
 water*=lerp(float3(1,1,1),clamp(i.tint.rgb,.45,1.35),.17);
 water=lerp(bed,water*(.51+.49*shade),.24+.69*absorb);
 water=lerp(water,sky*(.42+.58*shade),fres)+sun.color*sparkle*.67;
 float edge=(1-smoothstep(.025,.29,thickness))*saturate(.58+.25*slope.x+.25*slope.y);
 float curtain=smoothstep(.34,1.,.5+.3*sin(33*q.x+sin(q.y*5+time*4))+.21*cos(13*q.x+time+q.y));
 float foam=saturate(edge+.75*i.hydro.y+.35*i.hydro.w+curtain*max(i.hydro.x,_Water.w)*.68+_Shallow.a*(.6+.25*slope.y)+ripple*.38);
 water=lerp(water,float3(.79,.92,.95)*(.62+.38*shade),foam);
 return half4(MixFog(water,i.tanFog.w),saturate(.77+absorb*.18+foam*.16-.26*_Water.w));
}
#endif
#endif
