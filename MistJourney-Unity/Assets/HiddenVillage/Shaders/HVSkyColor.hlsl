#ifndef HV_SKY_COLOR_INCLUDED
#define HV_SKY_COLOR_INCLUDED
TEXTURE2D(_HV_Panorama); SAMPLER(sampler_HV_Panorama);
float3 HVSkyColor(float3 ray){
 // Cycles equirectangular world, looking along Blender +Y at the centre.
 float2 uv=float2(atan2(-ray.x,-ray.z)*INV_TWO_PI,asin(clamp(ray.y,-1,1))*INV_PI)+.5;
 float3 sky=SAMPLE_TEXTURE2D_LOD(_HV_Panorama,sampler_HV_Panorama,uv,0).rgb;
 float grey=dot(sky,float3(.213,.715,.072));
 // Keep the photographed silhouette. Only recover cloud contrast above the ridgeline.
 float air=smoothstep(.31,.55,sky.r)*smoothstep(.002,.052,ray.y);
 air=max(air,smoothstep(.092,.208,ray.y));
 float clouds=smoothstep(.023,.235,sky.r-max(.296,.64-.83*ray.y*ray.y))*smoothstep(.164,.34,ray.y);
 float3 blue=lerp(float3(.205,.526,1.02),float3(.036,.266,.96),smoothstep(.025,.55,ray.y));
 // Retain the overlapping ridge silhouettes at shallow viewing angles,
 // including the oblique camera beneath the lake surface.
 float3 ridge=sky*lerp(.55,1.05,smoothstep(.092,.483,grey));
 float3 day=lerp(lerp(sky,ridge,smoothstep(-.026,.024,ray.y)),blue+clouds*float3(.93,.86,.61),air);
 float dusk=saturate(_HV_Dusk);
 float glow=pow(saturate(dot(ray,normalize(_MainLightPosition.xyz))),24)*(1-smoothstep(.218,.445,ray.y));
 float3 evening=lerp(float3(1.31,.474,.11),float3(.204,.15,.39),smoothstep(.044,.25,ray.y));
 evening=lerp(evening,float3(.032,.048,.191),smoothstep(.14,.386,ray.y));
 evening+=float3(1,.39,.086)*(glow*.85+clouds*.17);
 float3 lit=lerp(day,lerp(sky*float3(.42,.41,.64),evening,air),dusk);
 return lerp(lit,grey*float3(.54,.65,.76)*lerp(1,.58,dusk),saturate(_HV_Rain));
}
#endif
