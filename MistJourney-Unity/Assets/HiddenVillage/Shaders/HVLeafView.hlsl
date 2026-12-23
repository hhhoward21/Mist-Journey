#include "HVSurfaceCommon.hlsl"
// Only the camera passes clear leaves that intersect the eye or the view of Aaron.
// The normal caster pass keeps the tree's shadow in place.
void HVLeafSight(HVOut i){
 float3 eye=GetCameraPositionWS();
 float3 focus=_HV_AaronFoot.xyz+float3(0,1.25,0)-eye;
 float3 p=i.world-eye;
 float s=dot(focus,focus);
 [branch] if(_HV_AaronFoot.w>0&&s<64&&dot(p,p)<s+2){
  float t=saturate(dot(p,focus)/max(.01,s));
  float3 offset=p-t*focus;
  float radius=lerp(1.55,.40,t);
  float alpha=smoothstep(.70,1.05,dot(offset,offset)/(radius*radius));
  clip(alpha-(.001+.998*frac(52.982*frac(dot(floor(i.clipPos.xy),float2(.06711056,.00583715))))));
 }
}
#if defined(HV_FORWARD)
half4 HVLeafLit(HVOut i,FRONT_FACE_TYPE front:FRONT_FACE_SEMANTIC):SV_Target{
 HVLeafSight(i);
 return HVLit(i,front);
}
#else
half4 HVLeafDepth(HVOut i):SV_Target{
 HVLeafSight(i);
 return HVDepth(i);
}
#endif
