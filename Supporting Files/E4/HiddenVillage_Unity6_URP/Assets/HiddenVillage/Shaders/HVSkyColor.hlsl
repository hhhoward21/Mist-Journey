#ifndef HV_SKY_COLOR_INCLUDED
#define HV_SKY_COLOR_INCLUDED
float3 HVSkyColor(float3 ray){
 float rise=pow(saturate(ray.y),.56);
 float3 clear=lerp(float3(.53,.69,.79),float3(.07,.255,.56),rise);
 float3 cloudy=lerp(float3(.32,.4,.48),float3(.12,.16,.23),rise);
 return lerp(clear,cloudy,saturate(_HV_Rain));
}
#endif
