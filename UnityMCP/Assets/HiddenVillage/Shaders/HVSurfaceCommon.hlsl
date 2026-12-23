#ifndef HV_SURFACE_COMMON_INCLUDED
#define HV_SURFACE_COMMON_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#if defined(HV_WATER)
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
#endif
CBUFFER_START(UnityPerMaterial)
float4 _Layers,_Finish,_SourceEmission,_LayerInput,_LayerRange,_LayerTint0,_LayerTint1;
float4 _BaseColor, _Tint, _AxisScale, _GroundBounds, _Response, _Maps, _Flags;
float4 _Plant, _Water, _Shallow, _Deep;
float4 _AWSoak, _AWSoil, _AWTile, _HVLeafPass, _HVLeafRamp;
#if defined(HV_LIT)
float4 _B2Contact;
float _SourceAlpha;
#endif
#if defined(HV_WATER)
float4 _AW_A,_AW_B,_AW_C,_AW_Modes,_AW_Strength,_AW_Crest,_AW_Emission,_AW_Optical;
float _AW_SourceLayer,_WeirMist;
float4 _Fountain;
#endif
float _Cutoff, _A2C;
CBUFFER_END
float _HV_StandingWater, _HV_GlobalWetness, _HV_Rain, _HV_Flow, _HV_UseA2C;
float _HV_RainAge, _HV_RainResidual, _HV_CompactDetail;
float4 _HV_WindParams;
float4 _HV_StemBase,_HV_StemAxis,_HV_AaronFoot,_HV_AaronTrail;
// Scene Light disk fills use world-space positions and source radii. Work is
// restricted to nearby disks, per vertex, outside the shadow and depth passes.
float _HV_AreaCount;
float4 _HV_AreaCentres[9],_HV_AreaAxes[9],_HV_AreaColours[9];
float4 _HV_Waves,_HV_Glints,_HV_WaterFX,_HV_Puddles,_HV_Dream,_HV_Horizon;
#include "HVIrradiance.hlsl"
float _HV_RenderShadows;
Light HVDaylight(float3 p){
 Light sun=GetMainLight();
 [branch]if(_HV_RenderShadows>.5)sun.shadowAttenuation=MainLightRealtimeShadow(TransformWorldToShadowCoord(p));
 return sun;
}
float3 HVAreaFill(float3 world,float3 n){
 float3 result=0;
 [loop] for(int j=0;j<(int)_HV_AreaCount;j++){
  float4 a=_HV_AreaCentres[j],b=_HV_AreaAxes[j];
  float3 v=a.xyz-world;
  float d2=max(.0001,dot(v,v));
  float weight=saturate(1-d2*b.w);
  [branch] if(weight<=0)continue;
  v*=rsqrt(d2);
  float incident=saturate(dot(v,n));
  float emission=saturate(dot(-v,b.xyz));
  result+=_HV_AreaColours[j].rgb*(incident*emission*weight*weight/(d2+a.w));
 }
 return result;
}
float4 _HV_Immersion;
#include "HVWaterColumn.hlsl"
#include "HVSkyColor.hlsl"
// Use the gameplay camera's horizontal distance so that looking down on a
// valley keeps the ground below it. The skyline uses its own distant LOD.
float HVHorizonFade(float3 position){
 if(_HV_Horizon.y<=0)return 0;
 return smoothstep(_HV_Horizon.x,_HV_Horizon.y,distance(position.xz,GetCameraPositionWS().xz));
}
float3 _LightDirection;
TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
TEXTURE2D(_DetailNormal); SAMPLER(sampler_DetailNormal);
TEXTURE2D(_RoughMap); SAMPLER(sampler_RoughMap);
TEXTURE2D(_HeightMap); SAMPLER(sampler_HeightMap);
TEXTURE2D(_GroundMap); SAMPLER(sampler_GroundMap);
TEXTURE2D(_SoilMap); SAMPLER(sampler_SoilMap);
TEXTURE2D(_TrackMap); TEXTURE2D(_ClearMap); TEXTURE2D(_GravelMap);
TEXTURE2D(_GravelHeight); TEXTURE2D(_GravelRough); TEXTURE2D(_BarkA); TEXTURE2D(_BarkB);
TEXTURE2D(_RoadMap); SAMPLER(sampler_RoadMap);
#if defined(UNITY_INSTANCING_ENABLED)
 UNITY_INSTANCING_BUFFER_START(HVBatch)
  UNITY_DEFINE_INSTANCED_PROP(float4, _HV_InstanceTintArray)
 UNITY_INSTANCING_BUFFER_END(HVBatch)
#endif
struct HVVertex {
 float3 pos:POSITION;float3 normal:NORMAL;float4 tangent:TANGENT;float4 color:COLOR;
 float2 uv:TEXCOORD0;float2 uv1:TEXCOORD1;float2 uv2:TEXCOORD2;
 float2 uv3:TEXCOORD3;float2 uv4:TEXCOORD4;float2 aw:TEXCOORD5;float4 blade:TEXCOORD6;
 float4 hydro:TEXCOORD7;
 UNITY_VERTEX_INPUT_INSTANCE_ID
};
struct HVOut {
 UNITY_VERTEX_INPUT_INSTANCE_ID
 float4 clipPos:SV_POSITION;
 float4 tint:TEXCOORD0;float3 world:TEXCOORD1;float3 normalWS:TEXCOORD2;
 float4 uv:TEXCOORD3;float4 masks:TEXCOORD4;float4 tanFog:TEXCOORD5;
 float3 localP:TEXCOORD6;float3 localN:TEXCOORD7;float2 groundUV:TEXCOORD8;
 float3 areaFill:TEXCOORD10;
 float4 finishAxis:TEXCOORD11;float4 finishData:TEXCOORD12;
 float2 plantData:TEXCOORD13;
 #if defined(HV_WATER)
 float4 hydro:TEXCOORD9;
 #endif
};
float2 HVGround(float3 p){return (-p.xz-_GroundBounds.xy)*_GroundBounds.zw;}
HVOut HVVert(HVVertex v){
 UNITY_SETUP_INSTANCE_ID(v);
 HVOut o=(HVOut)0;
 UNITY_TRANSFER_INSTANCE_ID(v,o);
 float4 tint=_Tint;
 #if defined(UNITY_INSTANCING_ENABLED)
 tint=UNITY_ACCESS_INSTANCED_PROP(HVBatch,_HV_InstanceTintArray);
 #endif
 float3 p=TransformObjectToWorld(v.pos);float3 n=TransformObjectToWorldNormal(v.normal);
 #if defined(HV_LIT)
 if(_Response.w==-1&&_SourceEmission.a>0){
  // A solid ember narrows and flickers above the supporting cup.
  float h=saturate(v.pos.y+.5);
  float sway=sin(_Time.y*7.1+p.x+2*p.z)+.43*sin(_Time.y*13.6+p.z);
  float2 centre=TransformObjectToWorld(float3(0,0,0)).xz;
  p.xz=lerp(centre,p.xz,1-.71*h*h)+h*h*float2(.027,-.012)*sway;
  p.y+=h*.036*sway;
 }
 #endif
 o.groundUV=HVGround(p);o.localP=v.pos;o.localN=v.normal;
 if(_Finish.y==1||_Finish.y==4||_Finish.y==6)tint.rgb=lerp(1,tint.rgb,saturate(_Finish.w*tint.a));
 if(_Finish.y==4)o.tint=float4(v.hydro.rgb*tint.rgb,1);
 else o.tint=float4(v.color.rgb*_BaseColor.rgb*tint.rgb,1);
 #if defined(HV_LIT)
 // B3 plain rocks read the prototype's Color attribute, not the scatterer's secondary tint.
 if(_Response.w>7.5)o.tint.rgb=v.color.rgb;
 #endif
 float weight=0,flex=.55,ph=0;
 // The B3 channel manifest is checked per mesh. Other UV3/4 semantics stay untouched.
 o.plantData=_Plant.w<-.5?saturate(float2(v.uv3.y,v.uv4.x)):float2(0,0);
 #if defined(HV_FOLIAGE) || defined(HV_MEADOW)
 if(_Plant.x>.5&&_Plant.x<1.5){
  float lockRoot=saturate(v.uv3.x);
  weight=lockRoot>=.9999?0:saturate(v.uv1.x)*(1-lockRoot);
  ph=v.uv1.y*6.283185;flex=lerp(.22,1,saturate(v.uv2.x+v.uv2.y*.4));
  flex*=lerp(.72,1.0,o.plantData.x);
 }else if(_Plant.x>=1.5&&_Plant.x<2.5){
  weight=smoothstep(.03,1,saturate((v.pos.y-_Plant.y)/max(.001,_Plant.z)));
 }else if(_Plant.x>=2.5){
  weight=saturate(v.blade.x)*saturate(v.blade.y);flex=.85;
 }
 #if defined(HV_FOLIAGE) && defined(UNITY_INSTANCING_ENABLED)
 // A short moving contact span approximates spring recovery at the stem tips.
 if(_HV_AaronFoot.w>.5 && _HV_StemBase.w>0){
  float3 root=TransformObjectToWorld(_HV_StemBase.xyz);
  float3 ax=TransformObjectToWorldDir(_HV_StemAxis.xyz,true);
  float2 span=_HV_AaronFoot.xz-_HV_AaronTrail.xz;
  float along=saturate(dot(root.xz-_HV_AaronTrail.xz,span)/max(.0001,dot(span,span)));
  float3 contact=lerp(_HV_AaronTrail.xyz,_HV_AaronFoot.xyz,along);
  float2 delta=root.xz-contact.xz;
  [branch] if(dot(delta,delta)<4.67){
   float scaleXZ=max(length(TransformObjectToWorldDir(float3(1,0,0),false)),length(TransformObjectToWorldDir(float3(0,0,1),false)));
   float radius=.36+min(_HV_StemBase.w*scaleXZ,1.8);
   float touch=(1-smoothstep(0,radius,length(delta)))*(1-smoothstep(.45,1.6,abs(contact.y-root.y)));
   float3 away=float3(delta.x,.001,delta.y);
   float3 tangent=away-ax*dot(ax,away);
   float tip=_Plant.w<-.5?saturate(v.uv2.x+.24*v.uv2.y)*(1-saturate(v.uv3.x)):saturate(weight);
   float relative=_Plant.w<-.5?o.plantData.x:saturate(dot(p-root,ax)/max(.01,_Plant.z));
   float bend=touch*tip*relative*saturate(_HV_StemAxis.w)*lerp(.28,1,along);
   p+=(tangent*rsqrt(max(1e-5,dot(tangent,tangent)))-ax*bend*.28)*bend*min(.43,radius*.44);
  }
 }
 #endif
 #if defined(HV_MEADOW)
  #if !defined(HV_SHADOW)
  if(_A2C<.5){
   // The signed cross-edge comes from the real strip, including vertices shared by UV seams.
   float3 span=TransformObjectToWorldDir(v.hydro.xyz,false);
   float depth=max(0,-TransformWorldToView(p).z);
   float pixel=2*depth/max(1,_ScaledScreenParams.y*abs(UNITY_MATRIX_P._m11));
   float3 inView=mul((float3x3)UNITY_MATRIX_V,span);
   float extra=clamp(1.23*pixel-length(inView.xy),0,.032)*smoothstep(4,13,depth);
   p+=SafeNormalize(span)*(.5*extra);
  }
  #endif
  // Treat both sides of each narrow blade as one sunlit canopy.
  n=SafeNormalize(float3(0,1,0)+n*.075);
 #endif
 if(weight>0){
  float2 wind=_HV_WindParams.xy;
  float t=_Time.y*_HV_WindParams.w+dot(p.xz,float2(.32,.21))+ph;
  float wave=sin(t)+.38*sin(t*1.81+.39*p.y)+.18*sin(t*3.27);
  #if defined(HV_MEADOW)
  // Keep the original shear direction, continuous across neighbouring roots and cell borders.
  float sourceTime=_Time.y-dot(p.xz,float2(.43,.22));
  p.x-=(.16*sin(sourceTime)+.045*sin(sourceTime*1.67))*max(0,v.pos.y)*weight;
  #else
  p.xz+=wind*(_HV_WindParams.z*weight*flex*wave*min(.36,.052*max(.35,_Plant.z)));
  #endif
 }
 #if defined(HV_MEADOW)
 if(_HV_AaronFoot.w>.5){
  float3 root=TransformObjectToWorld(float3(0,0,0));
  float2 away=p.xz-_HV_AaronFoot.xz;
  // Deflect stems between the shoes without flattening a patch in front of the camera.
  float2 sight=GetCameraPositionWS().xz-_HV_AaronFoot.xz;
  sight*=rsqrt(max(.0001,dot(sight,sight)));
  float2 clearance=away-sight*clamp(dot(sight,away),0,.12);
  float press=(1-smoothstep(.105,.246,length(clearance)))*(1-smoothstep(.20,.55,abs(root.y-_HV_AaronFoot.y)));
  float blade=max(0,p.y-root.y);
  p.xz+=away*rsqrt(max(.0001,dot(away,away)))*min(.118,blade)*press;
  p.y-=blade*press*.96;
 }
 #endif
 #endif
 #if defined(HV_WATER)
 // Clear the calcite ridges only between a weir's lip and its plunge pool.
 if(_AW_SourceLayer==24){
  float3 up=n.y<0?-n:n;
  // The source fall weight is zero on two sloping lips. Keep the film
  // separated from the calcite there as well as on the steeper drops.
  float glide=max(saturate(v.hydro.x/.16),smoothstep(.075,.26,length(up.xz)))*(1-smoothstep(.62,.95,v.hydro.y));
  p.y+=.011+.059*glide;
  p+=up*(.014+.056*glide);
 }
 #if defined(UNITY_INSTANCING_ENABLED)
 // O2257 also supplies the village springs. Only the fountain beads follow its plume.
 if(_Fountain.w<0){
  float3 center=TransformObjectToWorld(float3(0,0,0));
  float3 bead=center-_Fountain.xyz;
  if(dot(bead,bead)<9){
   float h=.11+.49*max(.01,bead.y);
   float age=frac(_Time.y*_HV_Flow*sqrt(9.81/(8*h))+dot(bead,float3(13.4,18.4,2.6)));
   float rise=4*age*(1-age);
   p=_Fountain.xyz+(p-center)*(.22*rise);
   p.y+=h*rise;
   p.xz+=bead.xz*(.36+.96*age);
  }
 }
 #endif
 #endif
 o.world=p;o.normalWS=n;
 #if !defined(HV_SHADOW) && !defined(HV_DEPTH)
 o.areaFill=HVAreaFill(p,n);
 #endif
 #if defined(HV_SHADOW)
 #if defined(HV_LIT)
 // The two-sided canal strip is wound downwards. Bias its shadow into the bank.
 if(_Layers.w<-.5 && dot(n,_LightDirection)<0)n=-n;
 #endif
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
 o.finishAxis=v.blade;o.finishData=v.hydro;
 #if defined(HV_LIT)
 if(_SourceAlpha>0)o.finishAxis.a=v.color.a;
 #endif
 o.masks=float4(saturate(v.aw)*(_Finish.x>0?float2(1,_Flags.y):_Flags.xy),weight,_Plant.w<-.5?v.uv4.y:v.blade.z);
 o.uv=float4(v.uv,v.uv1);
 #if defined(HV_WATER)
 o.finishAxis=v.color;
 o.hydro=saturate(v.hydro)*_Response.z;
 o.finishData.x=v.uv2.x;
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
float2 HVHash(float2 p){
 // Adjacent Voronoi cells must agree on shared sites even far from the origin.
 uint2 id=asuint(int2(p));
 uint v=id.x*0x9e3779b9u+id.y*0x85ebca6bu+0x27d4eb2du;
 v=(v^(v>>16))*0x7feb352du;
 v=(v^(v>>15))*0x846ca68bu;
 v^=v>>16;
 return float2(v&65535u,v>>16)*(1.0/65536.0);
}
// AW_RainSurface. Resolve the closest cell across tile seams.
float HVRainRing(float2 metres,out float2 delta){
 delta=0;
 float life=max(.05,_HV_WaterFX.w);
 float ring=0;
 [branch] if(_HV_Rain>.001){
  // A live crest ends within .407 cells. Only the nearest four cells can reach it.
  float2 grid=metres*1.34,cell=floor(grid-.5),offset=grid-cell;
  float best=8,seed=0;
  [unroll]for(uint k=0u;k<4u;k++){
   float2 stepCell=float2(k%2u,k/2u);
   float2 site=HVHash(cell+stepCell);
   float2 d=offset-stepCell-site;
   float dist=dot(d,d);
   if(dist<best){best=dist;delta=d;seed=site.y;}
  }
  float phase=frac(_Time.y/life+seed);
  float strength=max(_HV_Rain,_HV_RainAge<phase*life?_HV_RainResidual:0.);
  float edge=1-smoothstep(.002,.024,abs(sqrt(best)-.44*phase));
  ring=edge*smoothstep(.01,.12,phase)*(1-smoothstep(.12,.87,phase))*strength;
 }
 return ring;
}
float2 HVNoise(float2 uv){
 float2 p=floor(uv),f=frac(uv);f=f*f*(3-2*f);
 return lerp(lerp(HVHash(p),HVHash(p+float2(1,0)),f.x),
             lerp(HVHash(p+float2(0,1)),HVHash(p+1),f.x),f.y);
}
#if defined(HV_LIT)
// B4 Stone shares the exported pigments and metre-scale grain across bridge chunks.
float3 HVStone(float3 pos,float3 pigment){
 float2 uv=pos.xz+float2(.37,.86)*pos.y;
 float grain=HVNoise(uv*1.15).x+.46*HVNoise(uv*1.45).y;
 float fine=HVNoise(uv*14).x+.5*HVNoise(uv*38).y;
 float3 stone=lerp(pigment,pigment.rrr,.39);
 return stone*(.78+.19*grain+.11*fine);
}
#endif
// The soil and the blades share the same broad changes in colour and the same 4K map.
float3 HVGrassField(float3 field,float2 p){
 float2 broad=HVNoise(p*.055);
 float light=saturate((field.g-.075)*3.45+.31*broad.x+.12*HVNoise(p*.235).y);
 float3 grass=lerp(float3(.033,.193,.066),float3(.161,.438,.089),light);
 grass*=lerp(float3(.66,.91,1.4),float3(1.14,1.06,.77),broad.y);
 grass=lerp(grass,field,.12);
 float farGrass=smoothstep(34,105,distance(GetCameraPositionWS().xz,p));
 float luma=dot(grass,float3(.2126,.7152,.0722));
 float grain=HVNoise(p*1.13).x-.5;
 float2 straw=HVNoise(p*4.35+broad);
 grass*=float3(.88,.96,.85)+float3(.25,.12,.19)*straw.y;
 grass=lerp(grass,float3(.31,.275,.087),.20*smoothstep(.53,.86,straw.x+.36*grain));
 return lerp(grass,lerp(grass,luma.xxx,.13)*(.89+.24*grain),farGrass);
}
// Average the same world-space margin for grass blades and the ground under them.
float HVMeadowCoverage(float2 uv){
 float local=SAMPLE_TEXTURE2D(_ClearMap,sampler_LinearClamp,uv).r;
 float nearEdge=SAMPLE_TEXTURE2D_LOD(_ClearMap,sampler_LinearClamp,uv,2).r;
 float farEdge=SAMPLE_TEXTURE2D_LOD(_ClearMap,sampler_LinearClamp,uv,3).r;
 return .22*local+.46*nearEdge+.32*farEdge;
}
float3 HVVerge(float3 earth,float3 green,float grass){
 float3 straw=.43*earth+.32*green+float3(.078,.055,.012);
 return lerp(lerp(earth,green,grass),straw,2.25*grass*(1-grass));
}
// Original road and grass masks use a common 4K world-space extent.
bool HVInGround(HVOut i){return i.world.y>=-80&&all(i.groundUV>=0)&&all(i.groundUV<=1);}
float3 HVRoad(HVOut i) {
 if(!HVInGround(i))return 0;
 float road=SAMPLE_TEXTURE2D(_RoadMap,sampler_RoadMap,i.groundUV).r;
 float track=SAMPLE_TEXTURE2D(_TrackMap,sampler_RoadMap,i.groundUV).r;
 float clear=HVMeadowCoverage(i.groundUV);
 return float3(saturate(road+track),track,clear);
}
float HVSmoother(float x){x=saturate(x);return x*x*x*(x*(x*6-15)+10);}
float HVBankHeight(float3 p){
 float x=-p.x;
 return p.y-(-291+.009*(820+min(x,-150))+.004*max(0,x+150));
}
float HVBankMix(HVOut i){return (1-HVSmoother((HVBankHeight(i.world)-3)/14))*HVSmoother((i.normalWS.y-.24)/.44);}
float3 HVLoam(HVOut i,float3 terrain){
 float3 road=HVRoad(i);
 float3 soil=SAMPLE_TEXTURE2D(_SoilMap,sampler_SoilMap,-i.world.xz*.5).rgb;
 float3 gravel=SAMPLE_TEXTURE2D(_GravelMap,sampler_SoilMap,-i.world.xz/2.4).rgb;
 float2 tuft=HVNoise(i.world.xz*.46);
 float2 fine=HVNoise(i.world.xz*6.5+tuft);
 float3 field=terrain*lerp(float3(.62,.76,.94),float3(1.09,1.04,.81),tuft.x);
 field*=.78+.23*fine.y+.19*tuft.y;
 float3 path=lerp(soil,gravel,saturate(.23+.52*tuft.x-.41*road.y));
 // Break up both sides of the shoulder, leaving solid grass, bare soil and wheel ruts intact.
 float uneven=.24*(tuft.y-.5)+.16*(fine.x-.5);
 float grass=road.z+4*uneven*road.z*(1-road.z);
 float3 verge=HVVerge(field,HVGrassField(terrain,i.world.xz)*(.976+.048*fine.y),grass);
 float shoulder=HVInGround(i)?SAMPLE_TEXTURE2D_LOD(_RoadMap,sampler_LinearClamp,i.groundUV,2).r:0;
 float lane=road.x+.72*max(0,shoulder-road.x);
 lane-=4*uneven*lane*(1-lane)*(1-road.y);
 return lerp(verge,terrain*.33+path*.67,lane)*(1-.27*road.y);
}
// Only the aqueduct sandstone and three bark entries have box maps among the 368 lit finishes.
// The other finishes use a single UV albedo, without normal, height or roughness textures.
#if defined(HV_PLAIN_UV) || defined(HV_ARCH_STONE) || defined(HV_METAL) || defined(HV_WALL) || defined(HV_OAK) || defined(HV_ROOF)
 #define HV_FINISH_UV 1
 #define _Cutoff 0
 #define _Layers float4(0,0,0,0)
 #define _Maps float4(0,0,0,0)
 #define _Flags float4(0,0,0,0)
#endif
// These three opaque surfaces cover most of the frame in the grove or canyon.
// Keep their original equations. Fold unrelated texture branches and alpha tests out of the fragment variants.
#if defined(HV_LOAM) || defined(HV_SANDSTONE) || defined(HV_FIBRE)
 #define _Cutoff 0
 #define _SourceAlpha 0
 #if defined(HV_FIBRE)
  #define _Layers float4(0,0,0,0)
  #define _Maps float4(0,0,0,0)
  #define _Flags float4(0,0,1,0)
  // The binder supplies finish 30. Leave its selector uniform for the generated flow-control hint.
  #define _Response float4(.4,0,0,6)
 #else
  #define _Maps float4(0,1,1,0)
  #define _Finish float4(0,0,.29,1)
  #define _Response float4(.4,0,0,0)
  #if defined(HV_LOAM)
   #define _Layers float4(1,0,0,0)
   #define _Flags float4(1,0,2,0)
  #else
   #define _Layers float4(0,1,0,0)
   #define _Flags float4(1,0,1,0)
  #endif
 #endif
#endif
float4 HVAlbedo(HVOut i){
 float4 result=float4(1,1,1,1);
 #if defined(HV_FOLIAGE) || defined(HV_MEADOW)
 result=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv.xy);
 #else
 if(_Flags.z>1.5){
  float3 terrain=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.groundUV).rgb;
  result=float4(HVLoam(i,terrain),1);
 }else if(_Flags.z>.5){
  float3 w=HVWeights(_Flags.w>.5?i.localN:i.normalWS);
  float3 p=(_Flags.w>.5?i.localP:i.world)*_AxisScale.xyz;
  float4 c=HVBox(TEXTURE2D_ARGS(_BaseMap,sampler_BaseMap),p,w);
  float3 d=HVBox(TEXTURE2D_ARGS(_BaseMap,sampler_BaseMap),p*3.7,w).rgb;
  result=float4(lerp(c.rgb,d,.18),c.a);
  if(_Layers.y>.5) {
   float3 cliff=HVBox(TEXTURE2D_ARGS(_SoilMap,sampler_SoilMap),i.world*.2,w).rgb;
   float bank=HVBankMix(i);
   result.rgb=lerp(1,cliff,(1-bank)*.34)*lerp(1,c.rgb,bank*.45);
  }
  else if(_Response.w==6)result=c;
 }else result=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv.xy);
 if(_Layers.z>.5){
  float2 uv=i.uv.xy*float2(10.9,13.9);
  float3 a=SAMPLE_TEXTURE2D(_BarkA,sampler_BaseMap,i.uv.xy*float2(5,10)).rgb;
  float3 b=SAMPLE_TEXTURE2D(_BarkB,sampler_BaseMap,uv).rgb;
  float inv=1-SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv).r;
  float3 pigment=lerp(a,b,smoothstep(.21,.72,inv));
  result.rgb=max(0,lerp(dot(pigment,float3(.2126,.7152,.0722)).xxx,pigment,1.25))*.2;
 }
 #endif
 if(_Finish.y==1){
  float luma=dot(result.rgb,float3(.2126,.7152,.0722));
  float mapped=lerp(_LayerRange.z,_LayerRange.w,saturate((luma-_LayerRange.x)/max(.001,_LayerRange.y-_LayerRange.x)));
  result.rgb=lerp(1,mapped,_LayerInput.z).xxx;
 }else if(_Finish.y==2){
  result.rgb*=lerp(1,lerp(_LayerTint0.rgb,_LayerTint1.rgb,saturate(i.uv.y)),_LayerInput.z);
 }else if(_Finish.y==5 && _HVLeafPass.w<=0){
  result.rgb=lerp(dot(result.rgb,float3(.2126,.7152,.0722)).xxx,result.rgb,_LayerRange.x)*_LayerRange.y;
 }
 if(_Layers.w>.5)result.rgb*=lerp(1,SAMPLE_TEXTURE2D(_GroundMap,sampler_GroundMap,i.groundUV).rgb*2.1,.43);
 return result;
}
float HVAlpha(float a){
 if(_Cutoff<=0)return 1;
 #if !defined(HV_DEPTH) && !defined(HV_SHADOW)
 if(_A2C>.5&&_HV_UseA2C>.5){float coverage=saturate((a-_Cutoff)/max(fwidth(a),.001)+.5);clip(coverage-.001);return coverage;}
 #endif
 clip(a-_Cutoff);return 1;
}
half4 HVDepth(HVOut i):SV_Target{
 #if defined(HV_FOLIAGE)
 if(_Cutoff>0)clip(SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv.xy).a-_Cutoff);
 #elif !defined(HV_MEADOW)
 if(_Cutoff>0)clip(HVAlbedo(i).a-_Cutoff);
 #endif
 return 0;
}
#if (defined(HV_LIT) || defined(HV_FOLIAGE)) && !defined(HV_DEPTH) && !defined(HV_SHADOW)
 #if defined(HV_ARCH_STONE) || defined(HV_PLANTS) || defined(HV_METAL) || defined(HV_WALL) || defined(HV_OAK) || defined(HV_ROOF) || defined(HV_OAK_Z) || defined(HV_FIBRE) || defined(HV_AQUEDUCT)
  #define HV_HAS_FINISH 1
  #include "HVSourceFinishes.hlsl"
 #else
  #include "HVFinishNoise.hlsl"
 #endif
 #if defined(HV_SANDSTONE)
 // Same cell seeds as HVCells. Share the Y and Z hash across each row and stop
 // when even the second nearest seed cannot put an edge inside the sample width.
 float HVBankCell(float3 p,float width){
  uint3 k=asuint(int3(floor(p)))-1u;
  uint3 shifts=uint3(0u,19u,43u);
  uint3 cx=(k.x+shifts)*1597334677u,cy=(k.y+shifts)*3812015801u,cz=(k.z+shifts)*2798796415u;
  float3 u=frac(p),nearest=0;float best=4,second=4,edge=width;
  [unroll]for(uint sweep=0;sweep<2;sweep++){
   [loop]for(uint j=0;j<9;j++){
    uint y=j%3u,z=j/3u;
    uint3 yz=(cy+y*3812015801u)^(cz+z*2798796415u);
    [unroll]for(uint x=0;x<3;x++){
     uint3 h=yz^(cx+x*1597334677u);
     h=(h^(h>>16u))*2246822519u;
     float3 d=float3(x,y,z)-1+float3(h>>8u)*(1.0/16777216.0)-u;
     if(sweep==0){
      float d2=dot(d,d);
      second=min(second,max(best,d2));
      if(d2<best){best=d2;nearest=d;}
     }else{
      float3 delta=d-nearest;
      if(dot(delta,delta)>1e-8)edge=min(edge,dot((nearest+d)*.5,normalize(delta)));
     }
    }
   }
   float radius=sqrt(best)+2*width;
   if(sweep==0&&second>radius*radius+.00001)break;
  }
  return max(0,edge);
 }
 // Once a stone edge occupies less than a pixel, converge to its mean coverage.
 // A 131072-sample evaluation of the original cell field gives the two means.
 float HVBankEdges(float3 p,float width,float mean){
  float footprint=max(length(ddx(p)),length(ddy(p)));
  float blend=smoothstep(width*.68,width*1.95,footprint);
  float coverage=mean;
  [branch] if(blend<1)coverage=lerp(HVSmoother(HVBankCell(p,width)/width),mean,blend);
  return coverage;
 }
 #else
 #define HVBankCell(p,width) HVCells(p,1)
 #define HVBankEdges(p,width,mean) HVSmoother(HVCells(p,1)/width)
 #endif
 #define HV_FINISH 1
#endif
#if defined(HV_LIT)
float2 HVShoreMask(float2 column,float y,float wave){
 float h=y-column.x;
 float band=1-smoothstep(.05,.161+.019*wave,h);
 float trace=(1-smoothstep(.002,.028,abs(h-.006-.008*wave)))*smoothstep(-.01,0,h);
 return column.x>column.y+.015?float2(band,trace):0;
}
#endif
half4 HVLit(HVOut i,FRONT_FACE_TYPE front:FRONT_FACE_SEMANTIC):SV_Target{
 UNITY_SETUP_INSTANCE_ID(i);
 float4 texel=HVAlbedo(i);float coverage=HVAlpha(texel.a);
 #if defined(HV_LIT)
 if(_SourceAlpha>0)coverage=saturate(i.finishAxis.a*_SourceAlpha);
 #endif
 float3 n=SafeNormalize(i.normalWS)*IS_FRONT_VFACE(front,1.,-1.);
 #if defined(HV_LIT)
  if(_Layers.w<-.5)i.normalWS=n;
  if(_Response.w==-1&&_SourceEmission.a>0){
   float h=saturate(i.localP.y+.5);
   float core=smoothstep(.07,.94,abs(dot(n,SafeNormalize(GetCameraPositionWS()-i.world))));
   float glow=core*smoothstep(.12,.48,h)*(1-smoothstep(.54,.94,h));
   float3 flame=lerp(float3(.97,.079,.003),float3(1.56,.68,.026),glow);
   float edge=(.07+.86*core)*smoothstep(.02,.18,h)*(1-smoothstep(.69,1,h));
   return half4(MixFog(flame,i.tanFog.w),edge);
  }
 #endif
 float3 view=SafeNormalize(GetCameraPositionWS()-i.world);
 float2 uv=_Layers.z>.5?i.uv.xy*float2(10.9,13.9):i.uv.xy;
 if(_Maps.x>.5 && abs(i.tint.a)>.5){
  float3 t=SafeNormalize(i.tanFog.xyz);
  float3 tn=2*SAMPLE_TEXTURE2D(_DetailNormal,sampler_DetailNormal,uv).xyz-1;
  n=SafeNormalize(t*tn.x+cross(n,t)*i.tint.a*tn.y+n*max(.05,tn.z));
 }
 float rough=_Response.x;
 #if !defined(HV_FOLIAGE) && !defined(HV_MEADOW)
 float3 boxPos=(_Flags.w>.5?i.localP:i.world)*_AxisScale.xyz;
 float3 boxW=HVWeights(_Flags.w>.5?i.localN:n);
 if(_Flags.z>1.5)uv=-i.world.xz*.5;
 float3 cliffPos=_Layers.y>.5?i.world*.2:boxPos;
 #if defined(HV_SANDSTONE)
 // Decode the Y-up cliff map in the tangent axes of each triplanar projection.
 float3 uvRock=i.world*.115;
 float2 gx=2*SAMPLE_TEXTURE2D(_DetailNormal,sampler_DetailNormal,uvRock.zy).xy-1;
 float2 gy=2*SAMPLE_TEXTURE2D(_DetailNormal,sampler_DetailNormal,uvRock.xz).xy-1;
 float2 gz=2*SAMPLE_TEXTURE2D(_DetailNormal,sampler_DetailNormal,uvRock.xy).xy-1;
 float3 detailN=float3(0,gx.y,gx.x)*boxW.x+float3(gy.x,0,gy.y)*boxW.y+float3(gz,0)*boxW.z;
 n=SafeNormalize(n+.48*(detailN-n*dot(n,detailN))*(1-HVBankMix(i)));
 cliffPos=uvRock;
 #endif
 if(_Maps.y>.5){
  float r=(_Flags.z>.5&&_Flags.z<1.5)?HVBox(TEXTURE2D_ARGS(_RoughMap,sampler_RoughMap),cliffPos,boxW).r:SAMPLE_TEXTURE2D(_RoughMap,sampler_RoughMap,uv).r;
  if(_Layers.y>.5)rough=lerp(r,HVBox(TEXTURE2D_ARGS(_GravelRough,sampler_RoughMap),boxPos,boxW).r,HVBankMix(i));
  else rough=lerp(rough,r,.64);
 }
 if(_Maps.z>.5){
  float h=(_Flags.z>.5&&_Flags.z<1.5)?HVBox(TEXTURE2D_ARGS(_HeightMap,sampler_HeightMap),cliffPos,boxW).r:SAMPLE_TEXTURE2D(_HeightMap,sampler_HeightMap,uv).r;
  if(_Layers.y>.5)h=.54*lerp(h,HVBox(TEXTURE2D_ARGS(_GravelHeight,sampler_HeightMap),boxPos,boxW).r,HVBankMix(i));
  if(_Layers.x>.5){
   float3 road=HVRoad(i);
   float stones=SAMPLE_TEXTURE2D(_GravelHeight,sampler_HeightMap,-i.world.xz/2.4).r;
   h=lerp(h,stones,road.x*.65)-road.y*.55;
   float2 roots=HVNoise(i.world.xz*4.35+HVNoise(i.world.xz*.055));
   float straw=HVNoise(i.world.xz*13.2+roots*.17).x;
   h+=road.z*(1-road.x)*(.36*roots.x+.17*straw);
   rough=lerp(rough,.89,smoothstep(14,58,distance(i.world.xz,GetCameraPositionWS().xz))*road.z);
   rough=lerp(rough,.56,road.y);
  }
  float3 sx=ddx(i.world),sy=ddy(i.world),x=cross(sy,n),y=cross(n,sx);
  float det=dot(sx,x);float3 bump=(ddx(h)*x+ddy(h)*y)*sign(det);
  n=SafeNormalize(n-(_Layers.x>.5?.03128:_Layers.y>.5?.0832:.012)*bump/max(abs(det),.00005));
 }
 #endif
 float3 base=texel.rgb*i.tint.rgb;
 #if defined(HV_FINISH_UV)
 if(_Response.w==2||_Response.w==3){base=HVStone(i.world,i.tint.rgb);rough=.86;}
 #elif defined(HV_LIT)
 if(_Response.w>8.5){
  // West falls uses cliff-side luminance at two scales over the vertex pigment.
  float3 weights=float3(.2126,.7152,.0722);
  float a=dot(texel.rgb,weights);
  float b=dot(HVBox(TEXTURE2D_ARGS(_BaseMap,sampler_BaseMap),i.world/26.1,boxW).rgb,weights);
  float close=1-saturate((distance(i.world,GetCameraPositionWS())-140)/120);
  float grain=lerp(.58,1.48,saturate((a-.018)/.232));
  grain*=lerp(1,lerp(.45,1.55,saturate((b-.017)/.199)),.79*close);
  float strata=HVNoise(float2(dot(i.world.xz,float2(.2,.24)),i.world.y*2.7)).x;
  base=i.tint.rgb*lerp(1,grain,.86)*(.83+.32*strata);
  rough=.75+.17*strata;
 }else if(_Response.w>7.5||(_Response.w==6 && _Flags.z>.5)){
  #if defined(HV_LIT) && defined(HV_FINISH) && (!defined(HV_HAS_FINISH) || defined(HV_PLANTS) || defined(HV_FIBRE)) && !defined(HV_BASE_SURFACE) && !defined(HV_BANK)
  bool stone=_Response.w>7.5;
  float3 P=HVBlenderAxes(i.world),axis=stone?float3(1.3,1.3,3.1):float3(4.2,4.2,.5);
  float fibre=HVGrain(P*axis,3.3,5,.5,2,0),fine=HVGrain(P,41,3,.5,2,0);
  float coverageNoise=HVGrain(P,stone?2.8:.68,4,.5,2,0)+(stone?.22:.14)*i.normalWS.y;
  float moss=saturate(stone?(coverageNoise-.69)/.12:(coverageNoise-.638)/.127);
  float3 variation=lerp(float3(.28,.23,.19),float3(1.23,1.16,1.09),saturate((fibre-.36)/.22));
  float3 pigment=stone?i.tint.rgb:lerp(_BaseColor.rgb,texel.rgb,.29);
  base=pigment*lerp(1,variation,.84);
  if(!stone)base=max(base,float3(.069,.041,.022))*(.92+.17*fine);
  if(stone)base=lerp(base,float3(.52,.54,.404),saturate((HVGrain(P,9.4,2,.5,2,0)-.674)/.033));
  base=lerp(base,lerp(float3(.036,.062,.014),float3(.22,.278,.056),fine),moss);
  rough=.46+.51*fibre;
  HVRelief(i.world,n,.43*(stone?.027:.081)*(fibre+.28*fine));
  #endif
 }else if(_Layers.y>.5){
  #if defined(HV_LIT) && defined(HV_FINISH) && (defined(HV_AQUEDUCT) || defined(HV_SANDSTONE) || defined(HV_BANK))
  float3 P=HVBlenderAxes(i.world);
  float bank=HVBankMix(i),height=HVBankHeight(i.world),damp=1-HVSmoother((height-1.8)/.85);
  #if defined(HV_SANDSTONE)
  // Use the same world-space grain, rock colour, source relief and large fissures.
  // The high profile retains the full stack of small overlapping layers.
  [branch] if(_HV_CompactDetail>0 && bank==0){
   float3 q=P*.052;
   float3 warp=float3(HVCoherent(q,0),HVCoherent(q+.572,0),HVCoherent(q+1.196,0));
   float3 warped=P+warp*.72;
   float3 macroPos=float3(-warped.x,warped.z,-warped.y)/30.5;
   float3 macro=HVBox(TEXTURE2D_ARGS(_SoilMap,sampler_SoilMap),macroPos,boxW).rgb;
   float luma=.58+.9*HVSmoother((dot(macro,float3(.2126,.7152,.0722))-.018)/.232);
   float strata=.62*(.5+.29*HVCoherent(P*float3(.2,.24,2.7),0))+.38*.823;
   float crack=1-HVSmoother((HVBankCell(warped*float3(.049,.067,.081),.024)-.001)/.023);
   crack*=.2+.8*HVSmoother((.17+.29*HVCoherent(P*.317,0))/.27);
   float moss=.3*HVSmoother((i.normalWS.y-.65)/.27)*HVSmoother((.17+.29*HVCoherent(P*.14,0))/.37);
   float3 tint=lerp(i.tint.rgb*lerp(1,strata,.42),float3(.27,.25,.12),moss);
   base=tint*texel.rgb*lerp(1,luma*(1-.38*crack),.65)*float3(1.17,1.094,1.051)*lerp(1,float3(.39,.5,.44),damp);
   rough=lerp(.75+.13*lerp(.5,HVSmoother(rough),.55),.27,damp);
   HVRelief(i.world,n,.0832*strata+.5428*(HVBox(TEXTURE2D_ARGS(_HeightMap,sampler_HeightMap),macroPos,boxW).r-.31*crack));
  }else
  #endif
  {
  float noise=HVGrain(P,.14,4,.5,2,0),fine=HVGrain(P,9,2,.5,2,0);
  float strata=.62*HVGrain(P*float3(.2,.24,2.7),1,3.4,.5,2,0)
              +.38*HVBankEdges(P*float3(1.4,1.2,.18)*.7,.065,.823);
  float gravel=1;
  [branch] if(bank>0)gravel=lerp(HVBankEdges(P*18,.25,.45),HVBankEdges(P*4.5,.25,.45),
                                  .25+.6*HVSmoother((noise-.31)/.36));
  float moss=.3*HVSmoother((i.normalWS.y-.65)/.27)*HVSmoother((noise-.33)/.37);
  float3 tint=lerp(i.tint.rgb*lerp(1,strata,.42),float3(.27,.25,.12),moss)*lerp(1,gravel,bank*.32);
  float3 warp=float3(HVGrain(P,.052,4,.5,2,0),HVGrain(P+11,.052,4,.5,2,0),HVGrain(P+23,.052,4,.5,2,0));
  float3 warped=P+(warp-.5)*2.68,macroPos=float3(-warped.x,warped.z,-warped.y)/30.5;
  float3 macro=HVBox(TEXTURE2D_ARGS(_SoilMap,sampler_SoilMap),macroPos,boxW).rgb;
  float luma=.58+.9*HVSmoother((dot(macro,float3(.2126,.7152,.0722))-.018)/.232);
  float crack=(1-HVSmoother((HVBankCell(warped*float3(.049,.067,.081),.024)-.001)/.023))
             *(.2+.8*HVSmoother((HVGrain(P,.317,3,.56,2,0)-.33)/.27));
  base=tint*texel.rgb*lerp(1,luma*(1-.38*crack),.65)*float3(1.17,1.094,1.051)*lerp(1,float3(.39,.5,.44),damp);
  rough=lerp(lerp(.75+.13*fine,.75+.13*HVSmoother(rough),.55),.22+.05*HVSmoother(fine)+.08*HVSmoother(height/1.8),damp);
  float relief=.0832*(lerp(strata,gravel,bank)+.3*fine);
  relief+=.59*.92*(HVBox(TEXTURE2D_ARGS(_HeightMap,sampler_HeightMap),macroPos,boxW).r-.31*crack);
  if(_AxisScale.w>.5){
   float weather=HVGrain(P,3.6,5,.5,2,0);
   base=lerp(base,float3(.29,.32,.18),saturate((weather-.625)/.147));
   relief+=.31*.046*weather;
  }
  // Prevent broad relief cells and glossy crack highlights on the alluvial floor.
  float sand=bank*smoothstep(.54,.91,i.normalWS.y);
  float grade=dot(base,float3(.213,.715,.072));
  base=lerp(base,float3(.27,.163,.092)*(.4+grade*1.7+.4*fine),.87*sand);
  rough=lerp(rough,.815,.91*sand);
  HVRelief(i.world,n,lerp(relief,.014*gravel+.006*fine,sand));
  }
  #endif
 }else if(_Response.w>5.5){
  float2 p=i.world.xz*4.2+.34*HVNoise(i.world.xz*.82+i.world.y*.41);
  float axis=abs(n.x)/max(.04,abs(n.x)+abs(n.z));
  float y=i.world.y*.49;
  float ridges=lerp(HVNoise(float2(p.x,y)).x,HVNoise(float2(p.y,y)).x,axis);
  float furrow=1-smoothstep(.218,.49,ridges);
  float fine=HVNoise(3.7*p+i.world.y*.85).y;
  float relief=1-smoothstep(19,74,distance(GetCameraPositionWS(),i.world));
  float3 pigment=i.tint.rgb*texel.rgb;
  base=max(pigment,float3(.096,.054,.029))*(.87+.34*ridges-.42*furrow+.135*(fine-.5)*relief);
  #if defined(HV_FINISH)
  HVRelief(i.world,n,relief*(.026*ridges-.018*furrow+.005*fine));
  #endif
 }else if(_Response.w>4.5){
  float2 gravel=HVNoise(i.world.xz*1.9);
  base=lerp(i.tint.rgb,float3(.17,.175,.089),.47)*(.42+texel.rgb*3.7)*(.78+.37*gravel.x);
 }
 else if(_Response.w>1.5){base=HVStone(i.world,i.tint.rgb);rough=.86;}
 else if(_Response.w>.5){
  float2 rock=HVNoise(i.world.xz*.86+i.world.y*float2(.34,.76));
  float moss=smoothstep(.34,.84,n.y+rock.x*.44-.18);
  float3 tint=lerp(float3(.245,.215,.185),float3(.13,.195,.065),moss);
  base=lerp(tint,i.tint.rgb,.42)*clamp(texel.rgb*3.4+.38,.49,1.8)*(.78+.39*rock.y);
 }
 // Scanned stone work carries a local unit box. Convert all canyon scans to dry sandstone.
 if(_Response.w<-.5){
  if(_Response.w> -1.5){
   if(i.world.y< -80||(i.world.x>384&&i.world.x<=512&&i.world.z>=-640&&i.world.z< -512)){
    float grain=dot(base,float3(.213,.715,.072));
    float band=HVNoise(float2(i.world.x+i.world.z,i.world.y*3)).x;
    base=lerp(float3(.205,.119,.077),float3(.361,.245,.145),band)*clamp(.37+3.3*grain,.49,1.32);
    rough=.83+.11*band;
   }
   base*=lerp(.23,1,smoothstep(-.48,-.075,i.localP.y));
  }else{
   float grain=dot(base,float3(.213,.715,.072));
   float3 coords=i.world*.133;
   float2 gx=2*SAMPLE_TEXTURE2D(_DetailNormal,sampler_DetailNormal,coords.zy).xy-1;
   float2 gy=2*SAMPLE_TEXTURE2D(_DetailNormal,sampler_DetailNormal,coords.xz).xy-1;
   float2 gz=2*SAMPLE_TEXTURE2D(_DetailNormal,sampler_DetailNormal,coords.xy).xy-1;
   float3 ridges=float3(0,gx.y,gx.x)*boxW.x+float3(gy.x,0,gy.y)*boxW.y+float3(gz,0)*boxW.z;
   n=SafeNormalize(n+.44*(ridges-n*dot(ridges,n)));
   float crevice=smoothstep(.019,.12,grain);
   base*=.64+.36*crevice;
   if(_Response.w< -3.5){
    float3 slab=texel.rgb;
    base=slab*float3(.94,.88,.77)*(.71+.34*HVNoise(i.world.xz).x);
    rough=.89;
   }else if(_Response.w< -2.5){
   float2 fragments=HVNoise(i.world.xz*11.8);
   float2 facet=mul(float2x2(.83,.558,-.558,.83),i.world.xz)*.81+.12*HVNoise(i.world.xz*1.17);
   float3 rock=lerp(texel.rgb,SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,facet).rgb,smoothstep(.37,.84,abs(i.normalWS.y)));
   float2 gravel=2*SAMPLE_TEXTURE2D(_DetailNormal,sampler_DetailNormal,facet*3.37).xy-1;
   base=lerp(texel.rgb,rock,.64)*(.5+.21*fragments.x+.19*fragments.y);
   n=SafeNormalize(n+float3(gravel.x,0,gravel.y)*.385+float3(fragments.x-.5,0,fragments.y-.5)*.165);
   }
  }
 }
 // O1939's vertex blue rises from the meadow foot to the gravel crest and wet bank.
 [branch] if(_Layers.w<-.5){
  float3 field=SAMPLE_TEXTURE2D(_GroundMap,sampler_GroundMap,i.groundUV).rgb;
  float nearby=SAMPLE_TEXTURE2D_LOD(_ClearMap,sampler_LinearClamp,i.groundUV,4).r;
  float edge=i.tint.b+.003*(HVNoise(i.world.xz*1.9).x-.5);
  float blend=(1-smoothstep(.083,.097,edge))*smoothstep(.03,.17,nearby);
  // The levee has vertex colours but no albedo or height texture of its own.
  float slope=(1-smoothstep(.092,.119,edge))*smoothstep(.25,.72,n.y);
  float2 roots=HVNoise(i.world.xz*4.35+HVNoise(i.world.xz*.055));
  float2 straw=HVNoise(i.world.xz*19+roots*.17);
  float3 grass=HVGrassField(field,i.world.xz);
  base=lerp(base,lerp(base,grass,lerp(.68,.32,smoothstep(.085,.107,edge)))*(.72+.32*roots.y+.24*straw.y),slope);
  base=lerp(base,HVLoam(i,field),blend);
  float grit=dot(SAMPLE_TEXTURE2D(_GravelMap,sampler_SoilMap,i.world.xz*.52).rgb,float3(.213,.715,.072));
  base*=lerp(1,clamp(.78+1.16*grit,.81,1.15),smoothstep(.104,.145,edge));
  n=SafeNormalize(lerp(n,float3(0,1,0),blend));
  #if defined(HV_FINISH)
  HVRelief(i.world,n,slope*(.016*roots.x+.009*straw.x));
  #endif
  rough=lerp(rough,.72,blend);
 }
 #endif
 #if defined(HV_MEADOW)
 float3 field=SAMPLE_TEXTURE2D(_GroundMap,sampler_GroundMap,i.groundUV).rgb;
 float nearGrass=1-smoothstep(5,33,distance(GetCameraPositionWS(),i.world));
 float tip=smoothstep(.18,.98,saturate(i.finishAxis.x));
 float grass=HVMeadowCoverage(i.groundUV);
 float3 meadow=HVGrassField(field,i.world.xz);
 // Roots on the bare levee use the field above, even when the original terrain mask is empty.
 float bank=step(.00001,abs(GetObjectToWorldMatrix()._m10)+abs(GetObjectToWorldMatrix()._m12));
 grass=max(grass,.84*bank);
 float3 sward=HVVerge(field,meadow,grass);
 nearGrass*=lerp(.35,1,grass);
 float3 pigment=base;
 base=sward*(1+nearGrass*(tip*.20-.11));
 base+=nearGrass*(float3(.013,.016,.007)*tip+.04*(pigment-sward*.34));
 if(_A2C<.5)base=lerp(base,sward,.72*smoothstep(6,26,distance(GetCameraPositionWS(),i.world)));
 // Preserve real tree shadows without darkening each intersecting blade independently.
 n=SafeNormalize(float3(0,1,0)+n*.052);
 rough=.9;
 #endif
 if(i.plantData.y>0){
  float hold=i.plantData.y*(.12+.22*saturate(_HV_GlobalWetness))*saturate(.8+.2*n.y);
  base=lerp(base,base*float3(.70,1.12,.51),hold);
 }
 float wet=saturate(_HV_GlobalWetness)*(1-i.masks.x)*lerp(.82,1.,saturate(i.masks.w));
 #if defined(HV_FINISH) && !defined(HV_HAS_FINISH)
 [branch] if(_Finish.x<.5&&_LayerInput.x>0&&(_LayerInput.y>0||_Finish.y==3||_Finish.y==2)){
  float g=HVGrain(HVBlenderAxes(i.world),_LayerInput.x,_LayerInput.w,_LayerTint0.a,_LayerTint1.a,0);
  if(_Finish.y==3){
   float f=lerp(_LayerRange.z,_LayerRange.w,saturate((g-_LayerRange.x)/max(.001,_LayerRange.y-_LayerRange.x)));
   base=lerp(base,_LayerTint0.rgb,f);
  }
  if(_Finish.y==2)base*=.94+.12*g;
  float3 dx=ddx(i.world),dy=ddy(i.world),u=cross(dy,n),v=cross(n,dx);
  float det=dot(dx,u);
  n=SafeNormalize(n-min(.14,_LayerInput.y)*(ddx(g)*u+ddy(g)*v)*sign(det)/max(.00005,abs(det)));
 }
 #elif defined(HV_HAS_FINISH)
 HVFinish(i,base,rough,n);
 #endif
 #if defined(HV_LIT)
 #if !defined(HV_FINISH_UV) && !defined(HV_LOAM) && !defined(HV_BANK) && !defined(HV_SANDSTONE)
 if(_Response.w==6){
  // Finer vertical fissures follow the bark in metres, even on stretched trunk UVs.
  float2 stem=i.world.xz;
  float2 warp=HVNoise(stem*3.1+i.world.y*1.6)+.21*HVNoise(stem*15+i.world.y*3.2);
  float2 grainUV=stem*24+1.04*warp;
  float grain=lerp(HVNoise(float2(grainUV.x,i.world.y*3.1)).x,HVNoise(float2(grainUV.y,i.world.y*3.1)).y,abs(i.normalWS.x));
  float lens=1-smoothstep(.016,.059,max(length(ddx(i.world)),length(ddy(i.world))));
  float split=(1-smoothstep(.18,.39,grain))*lens;
  base=max(base,float3(.084,.051,.031))*(1+.36*(grain-.44)*lens-.39*split);
  #if defined(HV_FINISH)
   HVRelief(i.world,n,.006*grain*lens-.004*split);
  #endif
 }
 #endif
 if(_B2Contact.w>0){
  float contact=saturate(i.finishData.w);
  base*=lerp(1,_B2Contact.rgb,contact);
  rough=lerp(rough,_B2Contact.w,contact);
 }
 #endif
 // In the E2 graph AW4_Wet_* follows the material's pigment and relief group.
 // Loose sandstone retains a damp film after rain, not a continuous sky mirror.
 // Keep the bank contact band below independent of rain. The cave floor is sheltered.
 if(_Layers.y>.5&&i.world.y< -80){
  base*=1-.17*wet;
  rough=max(.64,rough-.07*wet);
 }else if(_Response.w== -3){
  wet=0;
 }else if(_AWSoak.x>.5){
  float exposure=saturate(1-i.masks.x);
  float film=saturate(_HV_GlobalWetness)*exposure;
  float water=saturate(_HV_StandingWater)*exposure;
  [branch] if(film>0 || water>0){
   float gain=_AWSoak.y,darken=_AWSoak.z,height=.5;
   #if defined(HV_LIT)
   if(_AWSoak.x==1){
    float soil=HVInGround(i)?smoothstep(.018,.64,SAMPLE_TEXTURE2D(_RoadMap,sampler_RoadMap,i.groundUV).r):0;
    height=HVBox(TEXTURE2D_ARGS(_HeightMap,sampler_HeightMap),i.world*.5,boxW).r;
    gain=lerp(_AWSoil.x,_AWSoil.y,soil);
    darken=lerp(_AWSoil.z,_AWSoil.w,soil);
   }
   #endif
   if(_AWSoak.x==6){
    float3 tile=float3(-i.world.x,i.world.z,i.world.y)*_AWTile.xyz;
    float streak=HVNoise(tile.xy+float2(0,tile.z+2*_Time.y)).x-.5;
    darken+=_AWTile.w*smoothstep(-.28,.38,streak);
   }
   base*=1-darken*film;
   rough=lerp(rough,_AWSoak.w,film);
   if(film>.02){
    float exposed=film*smoothstep(.08,.91,i.normalWS.y);
    rough=lerp(rough,.084,exposed*.92);
   }
   [branch] if(water>0 && gain>0 && i.normalWS.y>.936){
    float up=smoothstep(.936,.998,i.normalWS.y);
    float hollow=HVNoise(i.world.xz*.72).x+.22*HVNoise(i.world.xz*5.6).x;
    hollow+=.37*(1-height)+.57*_HV_Puddles.x*smoothstep(0,.8,water);
    float pool=saturate(gain*up*smoothstep(.52,.64,hollow)*smoothstep(0,.71,water)*min(1.,_HV_Puddles.x));
    float reflection=saturate(pool*_HV_Puddles.y);
    rough=lerp(rough,.038,reflection);
    float2 radial=0;
    float ring=0;
    [branch]if(_AWSoak.x!=1&&pool>.45&&rough<.103)
     ring=HVRainRing(i.world.xz,radial)*pool*exposure;
    base=lerp(base,float3(.61,.68,.72),.13*ring);
    n=SafeNormalize(lerp(n,i.normalWS,pool)+float3(radial.x,0,radial.y)*ring);
    rough=lerp(rough,.045,reflection);
   }
  }
 }else{
  if(_Finish.x<.5){base*=1-.29*wet;rough=clamp(rough*(1-.56*wet),.08,1);}
  #if defined(HV_LIT)
  float pool=saturate(_HV_StandingWater)*(1-i.masks.x)*smoothstep(.9,.995,n.y)*_HV_Puddles.x;
  if(pool>.002){
   float patch=HVNoise(i.world.xz*.77).x;
   pool*=smoothstep(.38,.8,patch);
   rough=lerp(rough,.075,pool);
   rough=lerp(rough,.045,pool*_HV_Puddles.y);
  }
  #endif
 }
 #if defined(HV_LIT)
 // O1340 is a continuous vertical lake revetment, including the exposed right bank.
 if(_Response.w==3){
  float weather=HVNoise(i.world.xz*.76+i.world.y*.29).x;
  float stone=dot(base,float3(.2126,.7152,.0722));
  float moss=(1-smoothstep(-5.28,-3.6,i.world.y))*(.22+.34*weather);
  base=lerp(stone*float3(.65,.72,.70),float3(.086,.128,.075),moss)*(.77+.32*weather);
 }
 // A calcite step can meet several pools. Interpolate the four wet marks, not their heights.
 bool cascadeBank=_Finish.x==6||(_Layers.y>.5&&i.world.y< -80&&abs(HVBankHeight(i.world))<1.7);
 // The original canal plane ends inside the ramp. Sample towards the channel,
 // past the dry edge cells, then interpolate wetness along the actual slope.
 bool levee=_Layers.w<-.5;
 float2 column=cascadeBank||levee?0:HVColumn(i.world.xz,i.world.y);
 [branch]if(!cascadeBank&&!levee&&column.x<=column.y+.015&&abs(i.normalWS.y)<.96&&_Plant.w>=0){
  float2 outward=SafeNormalize(float3(i.normalWS.xz,0)).xy*.43;
  column=HVColumn(i.world.xz+outward,i.world.y);
  if(column.x<=column.y+.015)column=HVColumn(i.world.xz-outward,i.world.y);
 }
 float shoreHeight=i.world.y-column.x;
 // The stone steps straddle cells whose shallowest contact has no depth entry.
 if(i.world.z>517&&i.world.z<648&&i.world.x> -305&&i.world.x< -222&&abs(i.world.y+5.4)<1.5){
  column=float2(-5.4,-9);shoreHeight=i.world.y+5.4;
 }
 [branch]if(cascadeBank||levee||(column.x>column.y+.015&&shoreHeight>=-1.55&&shoreHeight<.19)){
  float wave=HVNoise(i.world.xz*3.1+float2(_Time.y*.33,_Time.y*.14)).x*2-1;
  float2 mark=HVShoreMask(column,i.world.y,wave);
  [branch]if(cascadeBank||levee){
   float2 bankPoint=i.world.xz;
   if(levee)bankPoint+=1.08*SafeNormalize(float3(i.normalWS.xz,0)).xy;
   else if(_Finish.x==6)bankPoint+=.23*i.normalWS.xz;
   float2 grid=bankPoint*3-.5,uv=(floor(grid)+.5)/3,f=smoothstep(0,1,frac(grid));
   float2 dx=float2(1./3,0),dz=dx.yx;
   float y=i.world.y;
   mark=lerp(lerp(HVShoreMask(HVColumn(uv,y),y,wave),HVShoreMask(HVColumn(uv+dx,y),y,wave),f.x),
             lerp(HVShoreMask(HVColumn(uv+dz,y),y,wave),HVShoreMask(HVColumn(uv+dx+dz,y),y,wave),f.x),f.y);
  }
  base*=1-mark.x*((levee?.54:cascadeBank?.61:.55)+.041*wave);
  rough=lerp(rough,.137+.021*wave,mark.x);
  wet=max(wet,mark.x);
  base*=1-mark.y*.14;
 }
 #endif
 float3 samplePos=i.world+i.normalWS*.004;
 Light sun=HVDaylight(samplePos);
 float2 canyon=HVCanyonLight(i.world+i.normalWS*2.5);
 float3 radiance=sun.color*HVSunVisibility(sun,i.world,i.masks.y,canyon.y);
 float ndl=saturate(dot(n,sun.direction));
 float3 ambient=HVAmbient(n,i.masks.x,HVCaveLight(i.world+n*.65,n)*canyon.x,sun.direction);
 // Low reflected light under trees and outcrops. Keep the sunlit grass and water highlights intact.
 float shadowFill=1-smoothstep(.03,.62,ndl*dot(radiance,float3(.2126,.7152,.0722)));
 ambient+=shadowFill*float3(.071,.072,.073)*lerp(.64,1,saturate(n.y+.45));
 [branch] if(i.world.x>784&&i.world.x<851&&abs(i.world.z+31.91)<15&&i.world.y<20){
  float sideZ=sign(i.world.z+31.91);
  float3 lamp=float3(808.63+12*clamp(round((i.world.x-808.63)/12),0,2),6.06,-31.91+6.44*sideZ)-i.world;
  float3 alcove=i.world-float3(837.88,7.2,-31.91);
  float fade=smoothstep(784,801,i.world.x)*(1-smoothstep(12,15,abs(alcove.z)))*(1-smoothstep(16,20,i.world.y));
  #if defined(HV_LOAM)
  // The underside of the surface terrain intersects the vaulted chamber at the rear.
  float vaultInside=1-smoothstep(10,14,abs(alcove.z));
  base=lerp(base,.41*HVBox(TEXTURE2D_ARGS(_GravelMap,sampler_BaseMap),i.world*.22,HVWeights(n)).rgb,
            vaultInside*smoothstep(784,789,i.world.x)*(1-smoothstep(15,19,i.world.y)));
  #endif
  float3 keyLight=float3(835.2,8.65,-30.5)-i.world;
  float lambert=saturate(dot(n,SafeNormalize(keyLight)));
  float side=saturate(dot(n,SafeNormalize(lamp)));
  // Occlude rays whose intersection at cup height is inside the stone.
  float2 atCup=lamp.xz*(.33/max(.33,lamp.y))+float2(.07,sideZ*.27);
  float shield=smoothstep(.16,.37,lamp.y)*(1-smoothstep(.31,.62,length(atCup)));
  float3 localLight=float3(.061,.076,.103)+float3(2.41,1.067,.31)*(.25+.75*side)*(1-.98*shield)/(1+.43*dot(lamp,lamp))+
                    float3(1.29,.83,.49)*(.14+.86*lambert)/(1+.046*dot(keyLight,keyLight));
  float2 footOffset=max(0,abs(alcove.xz)-float2(1.75,3.35));
  float stoneShade=1-smoothstep(.05,1.24,length(footOffset));
  float pillar=1-smoothstep(.74,1.76,length(lamp.xz+float2(.25,1.36*sideZ)));
  float wall=smoothstep(7.73,9.75,abs(alcove.z));
  float contact=max(max(stoneShade,pillar),wall)*(1-smoothstep(4.06,4.64,i.world.y));
  float recess=HVCaveLight(i.world+n*.4,n);
  ambient=lerp(ambient,(.28+.34*recess)*ambient+localLight,fade)*(1-.68*contact*fade);
  base=lerp(base,dot(base,float3(.213,.715,.072)).xxx,fade*.46);
 }
 #if defined(HV_LIT) || defined(HV_FOLIAGE)
 float contactShadow=HVContact(i.world,i.normalWS,sun.direction);
 radiance*=1-.75*contactShadow;
 ambient*=1-lerp(.26,.57,saturate(_HV_Rain+step(i.world.y,-80)))*contactShadow;
 #endif
 float3 halfDir=SafeNormalize(sun.direction+view);
 float metal=saturate(_Response.y);
 float3 spec=lerp(.034,base,metal)*pow(saturate(dot(n,halfDir)),exp2(2+7*(1-rough)))*(1+wet*1.3);
 float3 color=_SourceEmission.rgb*_SourceEmission.a+base*(ambient+(ndl*radiance+i.areaFill)*(1-metal))+spec*radiance*ndl;
 #if defined(HV_LIT)
 [branch] if(_HV_Rain>.001&&_Response.w>=0&&i.normalWS.y>.14&&i.world.y> -80){
  // A thin water film reflects the sky even when overcast direct sunlight is weak.
  float shelter=smoothstep(.08,.58,i.masks.x);
  float flat=smoothstep(.14,.93,i.normalWS.y);
  float wetSurface=_HV_Rain*flat*(1-shelter)*lerp(.46,1,1-smoothstep(.3,.7,rough));
  float3 glossN=SafeNormalize(lerp(n,i.normalWS,.58));
  float angle=1-saturate(dot(glossN,view));
  float3 skyRay=reflect(-view,glossN);
  float sheen=wetSurface*(.041+.76*angle*angle*angle);
  color=lerp(color,HVSkyColor(skyRay)*.82,sheen);
 }
 #endif
 #if defined(HV_FOLIAGE) || defined(HV_MEADOW)
 float3 transmitted=base;
 float transmission=_Finish.z;
 if(_HVLeafPass.w>0){
  transmitted=_HVLeafPass.x<0?base:_HVLeafPass.rgb;
  transmission=_HVLeafPass.w;
  if(_HVLeafRamp.y>_HVLeafRamp.x){
   float luma=dot(texel.rgb,float3(.2126,.7152,.0722));
   transmission*=lerp(_HVLeafRamp.z,_HVLeafRamp.w,saturate((luma-_HVLeafRamp.x)/max(.0001,_HVLeafRamp.y-_HVLeafRamp.x)));
  }
 }
 color+=radiance*(transmitted*(saturate(dot(-n,sun.direction))*transmission)
                 +base*pow(saturate(dot(view,-sun.direction)),3)*(.32+.25*(1-ndl)));
 #endif
 #if defined(HV_MEADOW)
 float duskCover=_HV_Dusk*(1-smoothstep(.26,.96,sun.shadowAttenuation));
 color*=lerp(1,float3(.257,.466,.705),duskCover);
 #endif
 // Contact under the boots persists in full shade and falls off vertically on jumps and bridges.
 if(_HV_AaronFoot.w>.5){
  float3 feet=i.world-_HV_AaronFoot.xyz;
  float ao=(1-smoothstep(.04,.24,length(feet.xz)))*(1-smoothstep(.055,.23,abs(feet.y)));
  float lit=ndl*dot(radiance,float3(.213,.715,.072));
  float strength=.35*lerp(.44,1,sun.shadowAttenuation)*(1-.69*smoothstep(.26,1.08,lit));
  color*=1-strength*ao*saturate(n.y*2);
 }
 #if defined(HV_LOAM)
 // Ground the two oak uprights of the market sign, including under cloud cover.
 float2 post=i.world.xz-float2(-439.67,-37.53);
 float2 upright=float2(dot(post,float2(.985,-.174)),abs(dot(post,float2(.174,.985)))-.665);
 float footShadow=1-smoothstep(.055,.34,length(upright));
 color*=1-.54*footShadow*(1-smoothstep(.08,.27,abs(i.world.y-2.8)));
 #endif
 if(_HV_Immersion.z>0){
  float d=length(GetCameraPositionWS()-i.world);
  float deep=saturate(_HV_Immersion.y*.16);
  float3 haze=lerp(float3(.044,.30,.32),float3(.009,.094,.14),deep);
  float2 p=i.world.xz+i.world.y*float2(.16,.19);
  float2 ca=HVNoise(p*1.12+_Time.y*float2(.20,-.13));
  float caustic=1-smoothstep(.02,.12,abs(ca.x-ca.y));
  float3 lit=color*float3(.42,.89,1.06)+float3(.073,.22,.20)*caustic*saturate(n.y)*(.8-.4*deep);
  color=lerp(color,lerp(haze,lit,exp(-d*(.075+.05*deep))),_HV_Immersion.z);
 }
 float3 misted=MixFog(color,i.tanFog.w);
 if(_Plant.w>.5){
  float fade=HVHorizonFade(i.world);
  if(fade>0){
   float3 horizon=HVSkyColor(SafeNormalize(i.world-GetCameraPositionWS()));
   misted=lerp(misted,lerp(horizon,float3(.014,.145,.19),_HV_Immersion.z),fade);
  }
 }
 return half4(misted,coverage);
}
#ifdef HV_WATER
// Let the compiler fold the other 23 material graphs out of wide river surfaces.
#if defined(HV_RIVER)
#define HV_LAYER_ID 18.0
#elif defined(HV_LAKE)
#define HV_LAYER_ID 9.0
#elif defined(HV_RUNOFF)
#define HV_LAYER_ID 21.0
#endif
// Keep the specialised program and a valid uniform branch in the generated water graph.
#if defined(HV_LAYER_ID)
float HVLayerIndex(){return _AW_SourceLayer==HV_LAYER_ID?HV_LAYER_ID:0;}
#define _AW_SourceLayer HVLayerIndex()
#endif
#include "HVWaterInputs.hlsl"
#if defined(HV_LAYER_ID)
#undef _AW_SourceLayer
#define _AW_SourceLayer HV_LAYER_ID
#endif
TEXTURE2D(_HV_WaveField);
float4 _HV_WaveArea, _HV_SwimBow;
float HVWaveHeight(float2 uv){
 return SAMPLE_TEXTURE2D_LOD(_HV_WaveField,sampler_LinearClamp,uv,0).r;
}
float HVWake(float3 w,inout float2 slope,out float wake){
 wake=0;
 float2 d=w.xz-_HV_WaveArea.xy;
 float bound=max(abs(d.x),abs(d.y));
 if(_HV_WaveArea.w<.5||bound>=12||abs(w.y-_HV_WaveArea.z)>.56)return 0;
 float2 uv=.5+(d+.084*(HVNoise(w.xz*5.4).xy-.5))/24;
 float2 dx=float2(1./256,0),dy=dx.yx;
 float2 positive=float2(HVWaveHeight(uv+dx),HVWaveHeight(uv+dy));
 float2 negative=float2(HVWaveHeight(uv-dx),HVWaveHeight(uv-dy));
 float2 gradient=positive-negative;
 float edge=1-smoothstep(9.7,12,bound);
 // Differentiate the displacement in metres, including a little capillary breakup.
 float height=HVWaveHeight(uv);
 wake=edge*smoothstep(.0005,.008,abs(height)+.41*length(gradient));
 slope-=clamp(gradient*edge/(.32*max(.012,_Water.z)),-2.8,2.8);
 float curvature=4*height-dot(positive+negative,float2(1,1));
 float crest=smoothstep(.002,.017,height)*smoothstep(.001,.011,curvature);
 // Break each crest into centimetre-scale flecks inside slower patches.
 float2 foamUV=mul(float2x2(.84,.54,-.54,.84),w.xz)*15.7+float2(.72,-.53)*_Time.y;
 float2 knot=HVNoise(foamUV*.194);
 float fleck=HVNoise(foamUV+1.82*knot).x+.44*(HVNoise(foamUV*3.4+knot).y-.5);
 float bubbles=smoothstep(.59,.86,fleck)*smoothstep(.21,.65,knot.x);
 float breaking=.59*crest*bubbles+.019*smoothstep(.016,.05,length(gradient));
 // The head pushes a curved wave ahead of both shoulders. Keep the centre broken at the hand entries.
 float2 axis=_HV_SwimBow.zw;
 float2 relative=w.xz-_HV_SwimBow.xy;
 if(dot(axis,axis)>.5&&dot(relative,relative)<1.59){
  float lead=dot(relative,axis);
  float lateral=dot(relative,float2(axis.y,-axis.x));
  float across=abs(lateral);
  float radius=.73-1.68*lateral*lateral+.092*(knot.x-.5);
  float lip=(lead-radius)*7.4;
  float ridge=exp(-lip*lip)*(1-smoothstep(.36,.72,across));
  slope+=ridge*(1.23*axis+float2(axis.y,-axis.x)*lateral*3.1);
  breaking+=ridge*(.15+.74*smoothstep(.38,.8,fleck))*(.37+.63*knot.y);
 }
 return edge*saturate(breaking);
}
float4x4 _HV_LakeVP;
float _HV_LakeActive;
float4 _HV_Probe,_HV_ProbeExtent;
bool HVInPlane(float3 p){return all(abs(p-_HV_Probe.xyz)<=_HV_ProbeExtent.xyz);}
TEXTURE2D(_HV_LakeMirror); SAMPLER(sampler_HV_LakeMirror);
// Refracted light focuses where two irregular wave trains meet on the bed.
float HVLakeLight(float2 bottom,float t,float footprint){
 bottom+=.21*(HVNoise(bottom*1.57+float2(-.22,.14)*t)-.5);
 float2 a=mul(float2x2(.80,.60,-.60,.80),bottom)*float2(1.84,2.51);
 float2 b=mul(float2x2(.54,-.84,.84,.54),bottom)*float2(2.68,1.97);
 float lens=HVCoherent(float3(a+float2(.22,-.31)*t,.11*t),0)
           +.67*HVCoherent(float3(b+float2(-.28,.13)*t,.19*t),0);
 return smoothstep(.065,.59,lens)*(1-smoothstep(.065,.27,footprint));
}
// March toward reflected banks, falling back to sky beyond the captured view.
float3 HVReflection(float3 origin,float3 ray,float3 sky,float eyeDepth){
 if(ray.y<.025||eyeDepth>115)return sky;
 float3 pos=TransformWorldToView(origin);
 float3 dir=TransformWorldToViewDir(ray);
 float lo=0,hi=.32;
 [loop]for(int k=0;k<11;k++){
  float3 q=pos+dir*hi;
  if(q.z>-.08)break;
  float4 h=ComputeScreenPos(mul(UNITY_MATRIX_P,float4(q,1)));
  float2 uv=h.xy/h.w;
  if(any(uv<.002)||any(uv>.998))break;
  float z=LinearEyeDepth(SampleSceneDepth(uv),_ZBufferParams);
  if(z<=-q.z && z>eyeDepth+.06){
   [unroll]for(int j=0;j<4;j++){
    float mid=(hi+lo)*.5;
    q=pos+dir*mid;
    h=ComputeScreenPos(mul(UNITY_MATRIX_P,float4(q,1)));
    uv=h.xy/h.w;
    z=LinearEyeDepth(SampleSceneDepth(uv),_ZBufferParams);
    if(z<-q.z)hi=mid;else lo=mid;
   }
   float2 e=min(uv,1-uv);
   float hit=saturate(min(e.x,e.y)*13)*saturate((115-eyeDepth)/40);
   hit*=1-smoothstep(.26,.74+hi*.06,abs(z+q.z));
   return lerp(sky,SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture,sampler_CameraOpaqueTexture,UnityStereoTransformScreenSpaceTex(uv),0).rgb,hit);
  }
  lo=hi;hi=hi*1.55+.32;
 }
 return sky;
}
// AW4 wave groups use metric coordinates. Transfer the source frequency,
// velocity, wind/flow/fall driver, crest and style for each water material.
float2 HVWaveMetric(float4 measure,float mode,float2 world,float2 path,float altitude){
 float rate=mode<.5?_HV_Flow:mode<1.5?_HV_Waves.y:_HV_Waves.z;
 float2 coord=mode>.5&&mode<1.5?-world:path;
 if(mode>1.5&&_Water.x<-.5)coord=float2(dot(world,float2(.73,.68)),-altitude);
 coord.y+=_Time.y*rate*measure.w;
 return (coord*measure.xy+altitude*measure.z)*_HV_Waves.x;
}
float4 HVWaveLayer(float2 metric){
 float2 warp=HVNoise(metric*.62)-.5;
 return float4(warp,HVNoise((metric+warp*float2(.13,.23))*1.44)-.5);
}
// The collision atlas stores dry sentinels and separate water levels. Interpolate
// coverage, never the packed bytes or the height of a neighbouring channel.
float2 HVWaterCoverage(float2 p,float level,bool ribbon){
 float2 h=HVColumn(p,level);
 float wet=smoothstep(.005,.025,h.x-h.y);
 // Keep narrow banks intact, but hide a tributary submerged under a lake.
 if(ribbon){
  float exposed=1-wet*smoothstep(.045,.18,h.x-level)*(1-smoothstep(.03,.14,h.y-level));
  return exposed*float2(1,wet*max(0,h.x-h.y));
 }
 wet*=1-smoothstep(.19,.30,abs(h.x-level));
 return wet*float2(1,clamp(h.x-h.y,0,32));
}
float2 HVBasinCoverage(float3 w,bool ribbon){
 float2 q=w.xz*3-.5,f=frac(q),p=(floor(q)+.5)/3;
 float2 dx=float2(1./3,0),dz=dx.yx;
 return lerp(lerp(HVWaterCoverage(p,w.y,ribbon),HVWaterCoverage(p+dx,w.y,ribbon),f.x),
             lerp(HVWaterCoverage(p+dz,w.y,ribbon),HVWaterCoverage(p+dx+dz,w.y,ribbon),f.x),f.y);
}
float HVWaterThickness(float2 screen,float eyeDepth){
 float raw=SampleSceneDepth(screen);
 float depth=unity_OrthoParams.w<.5?LinearEyeDepth(raw,_ZBufferParams):LinearDepthToEyeDepth(raw);
 return max(0,depth-eyeDepth);
}
float3 HVWetEdge(float3 water,float3 bed,float wet,float lip,float shade){
 return lerp(water,bed*float3(.42,.51,.50),.62*wet)+lip*(.05+.11*shade)*float3(.79,.96,1);
}
// The E1 radial jets start on a 7.3 m circle and land on a 1.9 m circle.
float2 HVFountainRipples(float2 p,float time,float2 disturbance,inout float2 slope){
 float radius=length(p);
 float arc=floor(atan2(p.y,p.x+.000001)*1.9098593)*.52359878;
 float2 axis=float2(cos(arc),sin(arc));
 float jitter=disturbance.x*.105;
 float swell=sin(12*radius+disturbance.y*.96-time*8.4)*exp(-.29*radius);
 float light=swell*.27;
 float foam=.69*exp(-2.3*radius),churn=0;
 // Sum the two nearest impacts. Their crests overlap without an angular cut.
 [unroll] for(int j=0;j<2;j++){
  float2 delta=p-axis*1.9-HVJetLanding(axis,time);
  float2 swirl=HVNoise(p*6.47+float2(time*.87,time*1.42))-.5;
  delta+=swirl*.068+disturbance*.047+axis*(.31*dot(delta,axis));
  float r=length(delta),seed=dot(axis,float2(5,3));
  float pressure=.79+.21*sin(9*time+seed);
  float spread=(1-smoothstep(.12+.06*sin(seed),.79,r))*pressure;
  float feather=smoothstep(-.28,.21,swirl.x+.39*disturbance.x);
  float crest=(.32+.68*feather)*(sin(24*(r+jitter)-time*13.1+seed)+.48*sin(37*r-time*20+seed*3));
  float2 outlet=p-axis*7.30;
  float jet=length(outlet);
  float collar=sin(32*jet-time*13+seed)*exp(-3.6*jet);
  slope+=delta/max(.05,r)*crest*spread*3.6+outlet/max(.04,jet)*collar*3;
  light+=spread*crest*.26+collar*.49;
  foam+=exp(-4.45*r)*spread*(.36+.71*feather+.24*sin(time*4+seed))+.68*exp(-5*jet);
  churn+=exp(-2.8*r)*spread;
  axis=mul(float2x2(.866025,-.5,.5,.866025),axis);
 }
 slope+=p/max(.06,radius)*swell*1.7+disturbance*(5*churn+3*exp(-radius));
 float noise=HVNoise(16*p+disturbance*.8+time*float2(2.1,-2.4)).x;
 return float2(saturate(foam*(.11+1.74*noise)+.11*max(0,light)*smoothstep(.41,.78,noise)),light);
}
// The same lip supplies the descending strands and the impact foam. Keep its
// open channels continuous through the fall, independent of the overlapping sheets.
float HVFallChannel(float z,float t){
 float x=z+32.12;
 float width=1-smoothstep(4.62,5.48,abs(x+.10*sin(t*1.5)));
 float strand=x+.11*sin(x*2.3+t*.85);
 float channels=min(min(abs(strand+3.58)/.73,abs(strand+1.26)/1.06),
                    min(abs(strand-1.11)/.69,abs(strand-3.24)/1.14));
 float notch=HVNoise(float2(x*3.21,.18*t+12.31)).y;
 return width*(1-smoothstep(.44,1.22,channels+.22*(notch-.5)))*(.65+.35*notch);
}
half4 HVWater(HVOut i):SV_Target{
 float fade=1-HVHorizonFade(i.world);
 clip(fade-.001);
 float2 screen=GetNormalizedScreenSpaceUV(i.clipPos);
 bool outlet=_Response.w>1.5;
 #if defined(HV_LAKE)
 const bool lake=true;
 #else
 bool lake=_Response.w>.5&&(!outlet||i.world.z>496);
 #endif
 // The 4 m stream ribbon continues underneath the lake. Reject that portion
 // before evaluating bathymetry, the original material graph, or the mirror.
 if(_AW_SourceLayer==21&&i.world.z>496&&i.world.x< -576)clip(i.world.y+5.401);
 if(lake&&!outlet&&unity_OrthoParams.w<.5){
  // O1884 has long, thin triangles across tile cuts. Evaluate its flat plane
  // per ray so adjacent fragments share the same water coordinates.
  float2 clipXY=screen*2-1;
  #if UNITY_UV_STARTS_AT_TOP
  clipXY.y=-clipXY.y;
  #endif
  float3 ray=mul((float3x3)UNITY_MATRIX_I_V,mul(UNITY_MATRIX_I_P,float4(clipXY,.5,1)).xyz);
  float3 origin=GetCameraPositionWS();
  if(abs(ray.y)>1e-5)i.world=origin+ray*((-5.4-origin.y)/ray.y);
 }
 bool stream=_AW_SourceLayer==20||_AW_SourceLayer==21;
 bool canal=_AW_SourceLayer==2||_AW_SourceLayer==10;
 bool weir=_AW_SourceLayer==24;
 // Stream ribbons have exact banks. Cutting them to 33 cm collision cells
 // removes nearly half a narrow irrigation ditch at some bends.
 float2 basin=0;
 if(_Maps.w>.5&&!weir&&abs(i.normalWS.y)>.64){
  basin=HVBasinCoverage(i.world,stream||canal);
  fade*=smoothstep(.015,.53,basin.x);
 }
 float eyeDepth=-TransformWorldToView(i.world).z;
 float thickness=HVWaterThickness(screen,eyeDepth);
 float wetEdge=(1-smoothstep(.055,.35,thickness))*smoothstep(.45,.85,abs(i.normalWS.y));
 float edgeWave=HVNoise(i.world.xz*5.7+float2(_Time.y*.32,0)).y;
 float lip=wetEdge*(1-smoothstep(.016,.062,abs(thickness-.045-.06*edgeWave)))*smoothstep(.26,.8,edgeWave);
 fade*=lerp(smoothstep(0,.20,thickness),smoothstep(0,.029,thickness),wetEdge);
 [branch] if(_AW_SourceLayer==23||_AW_SourceLayer==8){
  // The lip, liquid core and submerged edge share the same unbroken lanes.
  float t=_Time.y*_HV_Flow;
  float phase=sqrt(max(0,(41.65-i.world.y)*.203874))-t;
  float z=i.world.z;
  float channel=HVFallChannel(z,t);
  clip(channel-.005);
  float drift=HVNoise(float2(z*1.47,phase*13.1)).y-.5;
  float2 thread=float2(z*2.15+.83*drift,phase*24.7);
  float2 curl=HVNoise(thread*.65)-.5;
  float core=HVNoise(thread+curl*1.13).x;
  float fibre=HVNoise(thread*float2(5.74,2.36)+1.61*curl).y;
  float spray=HVNoise(thread*float2(11.6,6.97)+3.17*curl).x;
  float body=smoothstep(.23,.79,.56*core+.33*fibre+.11*spray);
  float2 offset=float2(curl.x+.42*(fibre-.5),curl.y*.8+.44*(core-.5));
  float3 behind=SampleSceneColor(saturate(screen+offset*float2(.038,.066)));
  Light daylight=HVDaylight(i.world);
  float3 air=HVAmbient(float3(0,1,0),i.masks.x,1,daylight.direction);
  float3 spume=float3(.67,.81,.90)*(.71+air+.16*daylight.color*daylight.shadowAttenuation);
  float foot=1-smoothstep(4.12,4.75,i.world.y+.48*curl.x+.23*spray);
  float blendWhite=saturate(.08+.82*body+.19*foot+.26*(fibre-.5));
  float3 film=lerp(behind*float3(.89,.978,1),spume,blendWhite);
  // The wet footprint is continuous. Air pockets modulate the thin edges
  // as each descending packet of water stretches, without adding new lanes.
  float packet=HVNoise(float2(z*1.31+drift*.61,phase*8.16)).y;
  float thicknessMask=smoothstep(.24,.91,packet+.59*channel+.16*core);
  float coverage=channel*lerp(.25,.98,thicknessMask)*saturate(.88+.38*(spray-.5)+.12*foot);
  coverage*=smoothstep(3.87,4.44,i.world.y+curl.y*.51+.20*spray);
  if(_AW_SourceLayer==8)coverage*=.27*body;
  return half4(MixFog(film,i.tanFog.w),fade*coverage);
 }
 float3 face=SafeNormalize(i.normalWS);
 if(weir&&face.y<0)face=-face;
 float fall=saturate(max(i.hydro.x,_Water.w)*(1-.85*abs(face.y))+(1-smoothstep(.35,.88,abs(face.y)))*.75);
 if(weir)fall=max(fall,.62*smoothstep(.05,.46,i.hydro.x));
 float2 p=i.world.xz;
 float2 path=_Water.x<-.5?p:_Water.x>.5?i.uv.zw:i.uv.xy;
 path.y+=i.finishData.x;
  // UV0 follows the weir cross-sections. The secondary flow map jumps
  // between UV islands on gentle lips. Downhill travel follows height loss.
  if(weir)path=float2(i.uv.x,.53*i.uv.y-1.35*i.world.y);
 // Use the planar UV mapping for the lake to keep tile boundaries continuous.
 float2 lakeUV=(float2(-p.x,p.y)-float2(208.5216,496.91))/float2(442.4054,264.4096);
 float3 lakeBed=0;
 if(lake)lakeBed=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,lakeUV).rgb;
 HVWaterChannels authored=HVOriginalWater(i,path,lakeBed);
 bool mineral=_AW_SourceLayer==11;
 bool river=_AW_SourceLayer==18;
 bool cascade=_AW_SourceLayer==19;
 float opacity=saturate(authored.opacity);
 // The mouth of the creek passes below the lake plane. It must stop contributing
 // even where no depth tile exists and at grazing angles along its two edges.
 if(_AW_SourceLayer==21&&p.y>496&&p.x< -576)fade*=smoothstep(-5.401,-5.21,i.world.y);
 if(river)opacity=lerp(opacity,1,.86);
 if(weir)opacity=lerp(.84,.98,opacity);
 if(cascade)opacity=lerp(opacity,.46*i.finishAxis.a,smoothstep(.12,.58,fwidth(opacity)));
 fade*=opacity;
 clip(fade-.001);
 float time=_Time.y*_HV_Flow*_Water.y*lerp(1,_HV_Waves.z,fall);
 float4 waves=HVWaveLayer(HVWaveMetric(_AW_A,_AW_Modes.x,p,path,i.world.y));
 float3 blend=float3(1,0,0);
 if(_AW_Modes.w>1.5){
  float b=outlet?smoothstep(514.5,519,p.y):_AW_Modes.x>1.5?1-smoothstep(.1,.8,fall):saturate(i.hydro.w);
  blend.xy=float2(1-b,b);
  if(_AW_Modes.w>2.5){
   float c=saturate(i.hydro.z);
   blend=float3(blend.xy*(1-c),c);
  }
  // Path length and world position have different origins. Mix the wave
  // samples so changing flow weights cannot stretch coordinates into stripes.
  waves=waves*blend.x+HVWaveLayer(HVWaveMetric(_AW_B,_AW_Modes.y,p,path,i.world.y))*blend.y;
  if(_AW_Modes.w>2.5)waves+=HVWaveLayer(HVWaveMetric(_AW_C,_AW_Modes.z,p,path,i.world.y))*blend.z;
 }
 float style=dot(_AW_Strength.xyz,blend);
 float2 warp=waves.xy,big=waves.zw;
 float2 windUV=mul(float2x2(.923,.385,-.385,.923),p);
 float2 crossWave=HVNoise(windUV*float2(1.93,4.85)+warp*.65+float2(.37,-.56)*time)-.5;
 float2 run=big+.31*crossWave;
 float detail=1-smoothstep(19,70,eyeDepth);
 float2 micro=HVNoise(windUV.yx*float2(11.8,5.4)+big*1.3+float2(.72,.88)*time)-.5;
 float2 slope=(run*(1.35+1.4*style)+.6*micro*detail)*(1+.48*i.hydro.z);
 float wind=dot(1-abs(_AW_Modes.xyz-1),blend);
 float windPressure=(.58+.43*HVNoise(-p*.127).x)*_HV_Waves.y;
 slope=lerp(slope,(run+warp*.48+micro*.15*detail)*windPressure*(.64+style),wind);
 float2 ripples=(crossWave+micro*(.46*detail))*windPressure*(1-fall);
 slope+=ripples*1.8;
 if(river){
  // Avoid stretched UVs across coarse river fans at bends.
  slope=lerp(warp*1.32+crossWave*1.42+micro*.44,slope,.19+.41*smoothstep(.56,.98,i.hydro.z));
 }
 float whitecap=smoothstep(.27,.65,run.x)*smoothstep(-.32,.23,warp.x)*dot(_AW_Crest.xyz,blend);
 float2 delta;
 float ripple=HVRainRing(p,delta)*(1-i.masks.x);
 slope+=delta*ripple*7;
 float wake;
 ripple+=HVWake(i.world,slope,wake);
 float2 fountain=0;
 if(_Fountain.w==1)fountain=HVFountainRipples(p-_Fountain.xz,_Time.y*_HV_Flow,run,slope);
 float2 tilt=slope*_Water.z*1.45+ripples*lerp(.062,.19,wind);
 float3 n=SafeNormalize(lerp(float3(0,1,0),face,fall)+float3(tilt.x,0,tilt.y));
 float3 du=ddx(i.world),dv=ddy(i.world),u=cross(dv,n),v=cross(n,du);
 float area=dot(du,u);
 float3 gradient=(ddx(authored.relief)*u+ddy(authored.relief)*v)*sign(area)/max(1e-6,abs(area));
 float reliefLimit=river?0:cascade?.054:lake?.067:.118;
 n=SafeNormalize(n-gradient*min(1.,reliefLimit/max(.0001,length(gradient))));
 float3 eye=SafeNormalize(GetCameraPositionWS()-i.world);if(dot(n,eye)<0)n=-n;
 if(eye.y<0&&_HV_Immersion.z>0){
  float window=smoothstep(.61,.74,-eye.y+.052*slope.y);
  float gleam=smoothstep(.62,.98,big.x+crossWave.y+.25);
  float3 below=lerp(float3(.013,.16,.195),float3(.25,.70,.71),window);
  below+=gleam*float3(.15,.24,.19);
  return half4(below,(.93-.46*window)*fade);
 }
 Light sun=HVDaylight(i.world);
 float2 canyon=HVCanyonLight(i.world);
 float shade=HVSunVisibility(sun,i.world,i.masks.y,canyon.y);
 if(_Fountain.w==1)shade=lerp(.67,1,shade);
 float3 ambient=HVAmbient(float3(0,1,0),i.masks.x,canyon.x,sun.direction);
 float3 illumination=.29*ambient+shade*sun.color*.81;
 if(river)illumination=.88*ambient+shade*sun.color*float3(.47,.57,.51);
 float3 lightOutput=min(.55,authored.emission*authored.power)*((mineral||river||lake)?0:.08)*(.10+.90*shade)*canyon.x;
 float fres=.024+.78*pow(1-saturate(dot(eye,n)),4.9);
 float3 reflection=reflect(-eye,n);
 float sparkle=pow(saturate(dot(reflection,sun.direction)),lerp(250,48,saturate(authored.roughness*4)))*shade*_HV_Glints.x*2.5;
 float2 border=min(screen,1-screen);
 float2 refracted=screen+clamp(slope,-2.5,2.5)*(.004+.008*wake)*saturate(thickness*2+.42*wetEdge)*detail*smoothstep(0,.04,min(border.x,border.y));
 if(LinearEyeDepth(SampleSceneDepth(refracted),_ZBufferParams)<=eyeDepth)refracted=screen;
 float3 bed=SampleSceneColor(refracted);
 float vertical=min(32,thickness*max(.04,abs(eye.y))/max(.1,dot(eye,UNITY_MATRIX_V[2].xyz)));
 // O1990 crosses the submerged O1939 bank just before it meets the lake at -5.4 m.
 // Both surfaces must use local water depth here, not the depth at the distant end of the ray.
 float inletBlend=0;
 if(lake||_AW_SourceLayer==21){
  // O1990 and its channel bed run from the bridge to the drowned toe at z=538.28.
  float along=saturate((p.y-503)/35.28);
  float2 bedAxis=lerp(float2(-594,503),float2(-588.51,538.28),along);
  inletBlend=1-smoothstep(5.21,10.95,distance(p,bedAxis));
 }
 if((lake||inletBlend>0)&&basin.x>.01){
  float depth=basin.y/basin.x;
  float bottom=lerp(smoothstep(.46,1.91,vertical),smoothstep(.026,.18,vertical),inletBlend)*smoothstep(.03,.45,basin.x);
  if(!lake)bottom*=inletBlend;
  vertical=lerp(vertical,depth,bottom);
  float3 grit=float3(.15,.191,.163)*(.79+.33*HVNoise(p*8.6+warp*.4).x);
  float3 localBed=lake?lerp(lakeBed,grit,.62):grit*float3(.7,.82,.92);
  float distant=smoothstep(.93,2.45,vertical);
   bed=lerp(bed,localBed*illumination,bottom*lerp(.13,.84,distant));
   if(lake&&inletBlend>0){
    float luma=dot(bed,float3(.213,.715,.072));
    float3 gravel=lerp(luma*float3(.74,1.01,.97),grit*illumination,.61);
    float rubble=HVNoise(p*1.34+.27*warp).y;
    float3 pebbles=grit*(.79+.47*rubble)*illumination;
    bed=lerp(bed,lerp(gravel,pebbles,.82),inletBlend*smoothstep(.02,.16,vertical));
   }
   // Where two channels overlap, never display the submersed strip as surf.
   lip*=1-inletBlend;wetEdge*=1-inletBlend;
  if(!lake){
   fade=lerp(fade,smoothstep(.015,.53,basin.x),bottom);
   // Soften the last 80 cm of the 4 m ribbon only where it overlaps the lake.
   float bank=abs(path.x)+.12*run.x+.065*crossWave.y;
   float coverage=(1-smoothstep(1.12,1.95,bank))*smoothstep(-5.40,-5.14,i.world.y);
   fade*=lerp(1,coverage,inletBlend);
  }
 }
 float3 through=refract(-eye,n,1./1.333);
 float opticalPath=vertical/max(.28,abs(through.y));
 float3 white=float3(.82,.94,.95)*illumination;
 if(lake){
  float3 pigment=lerp(float3(.021,.187,.18),saturate(authored.pigment),.18);
  float3 transmission=exp(-opticalPath*float3(1.15,.47,.51)*lerp(.24,1,smoothstep(.46,2.7,vertical)));
  float3 clearWater=lerp(pigment*illumination,bed*float3(.82,.99,.96),transmission);
  // Preserve stair edges close to the surface, then fade the treads with depth.
  float visibleBed=(1-inletBlend)*(1-smoothstep(.18,1.46,vertical));
  clearWater=lerp(clearWater,bed*float3(.84,.97,.91),visibleBed*.64);
  float dist=distance(GetCameraPositionWS(),i.world);
  float facing=saturate(dot(eye,n));
  float gloss=authored.roughness;
  float3 mirror=HVSkyColor(reflection);
  if(_HV_LakeActive>.5&&(_HV_LakeActive<1.5||HVInPlane(i.world))){
   float4 projected=mul(_HV_LakeVP,float4(i.world,1));
   float2 uv=projected.xy/max(.001,projected.w)*.5+.5;
   uv+=clamp(float2(slope.x,slope.y*1.7),-1.8,1.8)*lerp(.0016,.009,detail);
   float mip=clamp(.26+gloss*4+dist*.002,.41,1.36)+inletBlend*1.75;
   float2 edgeDistance=min(uv,1-uv);
   float visibility=smoothstep(0,.045,min(edgeDistance.x,edgeDistance.y));
   if(projected.w>0&&visibility>0)mirror=lerp(mirror,SAMPLE_TEXTURE2D_LOD(_HV_LakeMirror,sampler_HV_LakeMirror,uv,mip).rgb,visibility);
  }
  float reflectivity=(.035+.90*pow(1-facing,5))*(1-visibleBed*.62)+wake*(.013+.069*saturate(.5+.5*dot(n.xz,eye.xz)*6));
  mirror*=lerp(float3(.54,.73,.84),1,smoothstep(14,60,dist));
  float footprint=dist/(900*max(.075,abs(eye.y)));
  float2 bottom=p+through.xz*opticalPath;
  float sunlight=shade*canyon.x*(1-smoothstep(.01,.95,_HV_Rain)*.76);
  float shallow=smoothstep(.08,.35,vertical)*(1-smoothstep(2.35,3.2,vertical))*exp(-.54*vertical);
  float light=0;
  [branch] if(shallow*sunlight>.001)light=HVLakeLight(bottom,_Time.y*_HV_Flow,footprint);
  clearWater+=light*sunlight*shallow*float3(.046,.074,.059)*(.5+.5*transmission);
  clearWater*=1-wake*.084;
  float reflectedWeight=saturate(reflectivity*_HV_Waves.w)*(1-.71*wake);
  // Preserve the reflected bridge but soften the change of depth at the inlet.
  reflectedWeight*=1-inletBlend*(1-smoothstep(.27,1.6,vertical))*.68;
  float3 water=lerp(clearWater,mirror,reflectedWeight)+.09*i.areaFill;
  float nearGlint=lerp(.27,.12,wake)*min(1.12,sparkle);
  water+=sun.color*lerp(nearGlint,.65*sparkle,smoothstep(5,18,dist))+lightOutput;
  float fallFoam=saturate(fall*.65+i.hydro.y*.64+i.hydro.w*.34)*(1-inletBlend);
  water=lerp(water,white,saturate(ripple*.74+fallFoam*(.55+run.x)));
  water=HVWetEdge(water,bed,wetEdge,lip,shade);
  return half4(MixFog(water,ComputeFogFactor(TransformWorldToHClip(i.world).z)),fade);
 }
 float3 sky=HVSkyColor(reflection)*(.41+.25*shade)*(1-.8*i.masks.y)*canyon.x;
 float3 reflected=sky;
 // A valid planar probe completely replaces the screen-space reflection.
 [branch]if(!weir&&fall<=.35&&_Shallow.a<=.5){
  float4 projected=mul(_HV_LakeVP,float4(i.world,1));
  float2 uv=projected.xy/max(.001,projected.w)*.5+.5+slope*.012;
  [branch]if(_HV_LakeActive>1.5&&HVInPlane(i.world)&&projected.w>0&&all(saturate(uv)==uv))
   reflected=SAMPLE_TEXTURE2D_LOD(_HV_LakeMirror,sampler_HV_LakeMirror,uv,1.4).rgb;
  else if(!river)reflected=HVReflection(i.world,reflection,sky,eyeDepth);
 }
 // Beer-Lambert extinction along the refracted ray. Air behind a curtain isn't water.
 float sheet=smoothstep(.35,.85,fall);
 float depth=lerp(opticalPath,.09,sheet);
 float3 extinction=mineral?float3(3.84,1.04,.77):river?float3(2.83,.95,1.31):float3(1.68,.72,.79);
 float3 transmit=exp(-depth*extinction*lerp(.16,1,smoothstep(.6,2.5,vertical)));
 if(mineral||river){
  float shallow=1-smoothstep(.28,1.88,vertical);
  transmit=lerp(transmit,exp(-depth*extinction*(mineral?.062:.084)),shallow);
  fres*=lerp(1,.42,shallow);
  sparkle*=river?.13:.41;
 }
 float3 pigment=mineral?float3(.012,.29,.34):river?float3(.008,.193,.132):
                stream||canal?float3(.026,.214,.197):lerp(_Deep.rgb,saturate(authored.pigment),.24);
 float3 floorColor=bed;
 if(_Fountain.w==1){
  float2 grain=HVNoise(p*6.3+.21*run);
  floorColor=lerp(bed,float3(.176,.229,.201)*(.74+.31*grain.x+.19*grain.y),.57);
  transmit=lerp(transmit,.67,.74);
 }
 if(river){
  float grains=HVNoise(p*5.1+warp*.38).x;
  floorColor=lerp(bed,float3(.37,.262,.161)*illumination*(.75+.45*grains),.30*(1-smoothstep(.55,1.4,vertical)));
 }
 if(mineral){
  float caustic=HVLakeLight(p+through.xz*opticalPath,time,eyeDepth/(900*max(.075,abs(eye.y))));
  floorColor=lerp(bed,float3(.64,.57,.433)*illumination,.13)+shade*caustic*.069;
 }
 else if(stream||canal){
  float focus=HVLakeLight(p+through.xz*opticalPath,time,eyeDepth/(900*max(.075,abs(eye.y))));
  floorColor*=float3(.66,.95,1);
  floorColor+=float3(.071,.093,.081)*focus*shade*exp(-1.8*vertical)*(1-fall);
 }
 float3 tint=lerp(pigment,_Shallow.rgb,(river?.06:.18)*exp(-depth*1.7))*(1+.12*warp.x+.055*crossWave.y);
 float3 water=lerp(tint*illumination,floorColor*(.86+.14*shade),transmit);
 water=lerp(water*(1-.25*wake),reflected*(.28+.72*shade),saturate((fres+.36*wake)*_HV_Waves.w))+sun.color*sparkle*.91+.07*i.areaFill;
 water+=lightOutput;
 float2 curtain=float2(dot(p,float2(1.31,.91))+path.x*.5,i.world.y+time*3.2);
 float2 coord=curtain*float2(3.76,.32)+warp*.12;
 float mist=lerp(HVNoise(coord).x,.51,smoothstep(.35,1.32,length(fwidth(coord))));
 float froth=.46+.31*micro.x+.30*run.y+.25*crossWave.y+.21*warp.x;
 float aa=min(.4,.8*fwidth(froth));
 float lace=smoothstep(.42-aa,.71+aa,froth);
 float edge=1-smoothstep(.03,.24+.09*big.x,thickness);
 float turbulent=river?saturate(fall*2+i.hydro.y+edge*.78):mineral?saturate(fall*2):stream?.55:.28;
 float foam=saturate(_HV_WaterFX.x*turbulent*(edge*.61*lace+i.hydro.y*.58*lace+i.hydro.w*lace*.34+whitecap)
             +fall*(.15*_HV_WaterFX.z+_HV_WaterFX.y*smoothstep(.22,.9,mist))+.73*ripple);
 if(river){
  // The authored riffle mask follows the breaks in the bed, unlike the shoreline mask.
  float2 bedUV=mul(float2x2(.85,.527,-.527,.85),p)*3.64+float2(-time*.97,.36*time);
  float crest=HVNoise(bedUV+.52*run).x+.31*HVNoise(bedUV*2.4+warp).y-.155;
  float width=.04+.65*fwidth(crest);
  float rapid=smoothstep(.71,.94,i.hydro.z)*smoothstep(.63-width,.82+width,crest);
  float deepEnough=smoothstep(.48,1.26,vertical);
  foam=saturate(.72*ripple+deepEnough*(.36*foam+.53*rapid));
  float2 gritUV=p*8.37+warp*.61;
  float grains=HVNoise(gritUV).x+.38*(HVNoise(gritUV*3.16).y-.5);
  float3 sand=float3(.41,.267,.162)*illumination*(.64+.61*grains);
  water=lerp(water,lerp(bed,sand,.37)*float3(.80,.92,.9),.46*(1-deepEnough));
  white=float3(.63,.84,.79)*(1.09*ambient+shade*.69);
 }
 if(_Shallow.a>.5){
  if(_AW_SourceLayer==3&&p.x>773&&p.x<790&&abs(p.y+32.12)<28){
   float lobes=HVFallChannel(p.y,_Time.y*_HV_Flow);
   float dist=abs(p.x-(777.61+.147*(p.y+32.12))+.34*warp.x);
   float whitewater=smoothstep(.36,.81,lace+.21*run.y);
   float plume=1-smoothstep(4.22,4.65,i.world.y);
   float froth=lerp(.067,.64,plume)*(1-smoothstep(.48,1.91,dist))*(.62+.38*whitewater);
   return half4(MixFog(max(white,float3(.44,.55,.59)),i.tanFog.w),fade*froth*lobes);
  }
  float cover=cascade?.12+.38*mist:.12+.58*lace;
  if(_WeirMist>.5){
   float fleck=HVNoise(float2(p.x+p.y,i.world.y)*9+float2(.47,4.7)*_Time.y*_HV_Flow+warp*.48).y;
   cover*=.32*smoothstep(.63,.91,fleck);
  }
  return half4(MixFog(white+lightOutput,i.tanFog.w),cover*fade);
 }
 if(weir){
  // Follow the exported downstream distance around the lip and through the plunge.
  float2 flow=path*float2(3.04,1.25)-float2(0,time*2.45);
  float2 curl=HVNoise(flow*.55+HVNoise(p*.74)*.65)-.5;
  float strand=HVNoise(flow+curl*1.25+crossWave*.21).y;
  float bubbles=HVNoise(flow*float2(3.7,5.4)+curl*.91).x;
  float frothBand=smoothstep(.34,.82,.64*strand+.36*bubbles+.18*run.y);
  float foot=smoothstep(.24,.91,i.hydro.y);
  float current=max(smoothstep(.03,.26,i.hydro.x),smoothstep(.08,.40,length(face.xz)));
  float downhill=HVNoise(float2(path.x*4.26,-i.world.y*4.1-time*4.6)+curl*1.1).x;
  frothBand=lerp(frothBand,downhill,current*.54);
  float3 film=lerp(lerp(bed,float3(.046,.237,.223)*illumination,.63),white,.084+.57*frothBand+.17*foot);
  float3 shallowFilm=lerp(bed,sky,.19*saturate(fres));
  water=lerp(shallowFilm,film,current*(.66+.31*strand));
  foam=saturate((.18*foam+.55*foot)*(.14+1.04*strand));
  float rim=saturate(i.finishAxis.a*1.14);
  fade*=smoothstep(.02,.89,rim+rim*(1-rim)*(1.05*curl.x+.63*(strand-.5)));
  float channels=HVNoise(float2(path.x*1.47+.37*curl.x,path.y*.27-time*.19)).x;
  float runoff=smoothstep(.23,.71,channels+.16*i.hydro.x+.29*(strand-.5));
  fade*=lerp(.48+.41*strand,.56+.39*frothBand,current)*(.16+.84*runoff);
  return half4(MixFog(lerp(water,white,foam),i.tanFog.w),fade);
 }
 if(_AW_SourceLayer==13){
  float t=_Time.y*_HV_Flow;
  float splashLine=777.61+.147*(p.y+32.12);
  float lateral=p.y+32.12;
  float along=p.x-splashLine+.48*warp.x+.19*run.y;
  float spread=length(float2(along,min(min(abs(lateral+3.58),abs(lateral+1.26)),min(abs(lateral-1.11),abs(lateral-3.24)))));
  float channel=HVFallChannel(p.y,t);
  float churn=(1-smoothstep(.24,1.38,spread+run.y*.46))*(.11+.89*channel);
  float broken=HVNoise(p*4.64+float2(t*1.93,-t*1.38)+warp).x;
  float surf=smoothstep(.41,.84,broken+.33*cos(12.44*spread-7.2*t+2.1*run.x));
  float shore=1-smoothstep(4.74,6.1,abs(p.y+32.12)+.26*run.y);
  white=max(white,float3(.45,.56,.58));
  float wave=cos(6.79*spread-5.07*t+1.78*run.x+.59*sin(lateral));
  float breaker=smoothstep(.63,.98,wave)*smoothstep(.16,.78,broken+.44*run.y);
  float rings=(.18*surf+.82*breaker)*(1-smoothstep(1.06,4.7,spread));
  foam=max(foam,shore*saturate(churn*(.41+.93*broken)+rings*.93));
  water+=white*shore*(rings*.45+churn*.21);
 }
 foam*=1-inletBlend;
 water*=1+.23*fountain.y;
 foam=max(foam,fountain.x);
 water=lerp(water,white,foam*(1-.36*sheet*saturate(authored.transmission)));
 water=HVWetEdge(water,bed,wetEdge,lip,shade);
 water*=lerp(.27,1,HVCaveLight(i.world,0));
 fade*=lerp(1,_HV_WaterFX.z,sheet);
 return half4(MixFog(water,i.tanFog.w),fade*saturate(.982-.18*fall));
}
#endif
#endif
