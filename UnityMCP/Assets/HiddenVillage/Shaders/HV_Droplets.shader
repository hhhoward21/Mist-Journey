Shader "Hidden Village/Droplets" {
 Properties {
  _Color ("Linear tint", Vector)=(.74,.89,1,.7)
  _BaseMap ("Reflection", 2D)="white"{}
  _Cull("Cull",Float)=0
  _CurtainSpray("Falling water spray",Float)=0
  _Fountain("Fountain origin and layer",Vector)=(0,0,0,0)
  _FX("Source effect",Vector)=(0,0,0,0)
  _FXA("Source A",Vector)=(0,0,0,0)
  _FXB("Source B",Vector)=(0,0,0,0)
  _FXC("Source C",Vector)=(0,0,0,0)
  _FXTone0("Ramp 0",Vector)=(0,0,0,0)
  _FXTone1("Ramp 1",Vector)=(0,0,0,.35)
  _FXTone2("Ramp 2",Vector)=(0,0,0,.65)
  _FXTone3("Ramp 3",Vector)=(0,0,0,1)
 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" "RenderType"="Transparent" }
  Pass {
   Tags { "LightMode"="UniversalForwardOnly" }
   Cull [_Cull]
   ZWrite Off
   Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma target 4.5
   #pragma multi_compile_instancing
   #pragma multi_compile_fog
   #pragma instancing_options forcemaxcount:256
   #pragma vertex DropVert
   #pragma fragment DropFrag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #define _MAIN_LIGHT_SHADOWS_CASCADE 1
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
   #include "HVWaterColumn.hlsl"
   TEXTURE2D(_BaseMap);SAMPLER(sampler_BaseMap);
   CBUFFER_START(UnityPerMaterial)
    float _CurtainSpray;
    float4 _Fountain;
    float4 _Color,_FX,_FXA,_FXB,_FXC,_FXTone0,_FXTone1,_FXTone2,_FXTone3;
   CBUFFER_END
   float4 _HV_Waves,_HV_WaterFX,_HV_WindParams;
   float _HV_Flow,_HV_LakeActive;
   float _HV_RenderShadows;
   struct Input { float3 pos:POSITION;float3 normal:NORMAL;float2 uv:TEXCOORD0;float3 impact:TEXCOORD1;float4 color:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
   struct Output { float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float3 impact:TEXCOORD1;float fog:TEXCOORD2;float3 local:TEXCOORD3;float3 eye:TEXCOORD4;float4 color:COLOR; };
   float HVFade(float a,float b,float x){return saturate((x-a)/max(.00001,b-a));}
   float HVRing(float3 ramp,float t){return HVFade(ramp.x,ramp.y,t)*(1-HVFade(ramp.y,ramp.z,t));}
   float HVRand(float2 p){float3 r=frac(p.xyx*float3(.1031,.103,.0973));r+=dot(r,r.yzx+33.33);return frac((r.x+r.y)*r.z);}
   float HVSpume(float2 p){
    float2 q=floor(p),f=frac(p);f=f*f*(3-2*f);
    return lerp(lerp(HVRand(q),HVRand(q+float2(1,0)),f.x),lerp(HVRand(q+float2(0,1)),HVRand(q+1),f.x),f.y);
   }
   float HVBand(float2 uv,float4 mapping,float seconds){
    float2 p=uv*mapping.xy+float2(0,mapping.z*seconds);return (HVSpume(p)+.46*HVSpume(p*2)+.2116*HVSpume(p*4))/1.6716;
   }
   Output DropVert(Input i){
    UNITY_SETUP_INSTANCE_ID(i);
    Output o;o.uv=(_FX.x<.5||(_FX.x>3.5&&_FX.x<5.5))?i.pos.xy:i.uv;o.impact=i.impact;o.color=i.color;
    o.local=_FX.x>5.5?TransformObjectToWorld(i.pos):i.pos;o.eye=TransformWorldToObject(GetCameraPositionWS())-i.pos;
    float3 p=TransformObjectToWorld(i.pos);
    if(_Fountain.w>0){
     float3 q=p-_Fountain.xyz;
     float t=_Time.y*_HV_Flow;
     float3 n=TransformObjectToWorldNormal(i.normal);
     if(_Fountain.w==5){
      // Twelve inward jets. Recover flight time along each of the three E1 parabolas.
      float2 centre=q.xz-.085*n.xz;
      float arc=round(atan2(centre.y,centre.x)*1.9098593)*.52359878;
      float u=saturate((7.30-length(centre))/5.4);
      float travel=u*sqrt(8*(4.6-.86*cos(3*arc))/9.81);
      float phase=travel-t+5*cos(arc)+3*sin(arc);
      float2 across=float2(-sin(arc),cos(arc));
      float breakup=smoothstep(.32,1,u);
      float surge=sin(phase*12)+.61*sin(phase*23)+.25*sin(phase*33);
      // The source nozzle ends 18 cm above the pool. Sink both ends through it.
      q.y-=.244*(1-smoothstep(0,.14,u))+.07*smoothstep(.90,1,u);
      float2 axis=float2(cos(arc),sin(arc));
      float pressure=sin(phase*2.8+arc);
      q.y+=u*(1-u)*(.41*pressure+.016*surge);
      q+=n*(-.028+.017*sin(u*3.14)+(.007+.016*breakup)*surge);
      q.xz+=across*((.008+.034*breakup)*sin(phase*12)+.008*surge);
      q.xz+=HVJetLanding(axis,t)*u*u;
      o.uv=float2(dot(n.xz,across),phase);
      o.color.a=u;
     }else if(_Fountain.w==2||_Fountain.w==3){
      float rise=2.02*(1-sqrt(saturate(1-q.y*.05)))-t;
      float spread=smoothstep(.1,11,q.y);
      float2 jet=q.xz;
      q.xz*=.22+.26*spread+1.48*smoothstep(9,19,q.y)+(.062+.17*spread)*sin(rise*14+jet.x*3);
      q.xz+=(.035+.22*spread)*float2(sin(rise*18+jet.y*7),cos(rise*22+jet.x*7));
      q.y+=sin(rise*9+dot(jet,float2(4,8)))*spread*.45;
      o.uv=float2(q.x+q.z,rise);
     }else if(_Fountain.w==4){
      q.xz*=.91+.12*sin(3*q.x+t)+.079*cos(6*q.z-t*2);
     }else if(_Fountain.w==7){
      n=SafeNormalize(TransformObjectToWorldDir(i.pos));
      float2 centre=TransformObjectToWorld(float3(0,0,0)).xz-_Fountain.xz;
      float radius=length(centre);
      float nearHit=1-smoothstep(.28,.75,abs(radius-1.9)+max(0,q.y-.55));
      q.xz+=HVJetLanding(centre/max(.001,radius),t)*nearHit;
     }else if(_Fountain.w>=8){
      float3 centre=TransformObjectToWorld(float3(0,0,0))-_Fountain.xyz;
      if(_Fountain.w==8)q.xz+=HVJetLanding(centre.xz/1.9,t);
      float frame=floor(frac(t*2.73+HVRand(centre.xz))*21+3);
      o.uv=(i.uv+float2(fmod(frame,4),7-floor(frame/4)))/float2(4,8);
     }
     if(_Fountain.w==2||_Fountain.w==7){
      // The high plume drifts farther with the wind as it loses vertical speed.
      float loft=saturate(q.y/20);
      q.xz+=_HV_WindParams.xy*_HV_WindParams.z*loft*loft*(1.76+.43*sin(t*2.1-loft*6));
     }
     p=q+_Fountain.xyz;
     o.local=q;o.eye=GetCameraPositionWS()-p;o.impact=_Fountain.w==6?i.impact:n;
    }
    o.pos=TransformWorldToHClip(p);o.fog=ComputeFogFactor(o.pos.z);return o;
   }
   half4 FountainFlow(Output i,float time){
    float3 p=i.local,eye=SafeNormalize(i.eye),n=SafeNormalize(i.impact);
    float3 world=p+_Fountain.xyz;
    float shade=_HV_RenderShadows>.5?MainLightRealtimeShadow(TransformWorldToShadowCoord(world)):1;
    float3 light=.22+shade*GetMainLight().color*.79;
    float3 foam=light*float3(.60,.85,.93);
    float rim=1-saturate(abs(dot(n,eye)));
    float alpha;
    float3 c=foam;
    if(_Fountain.w>=8){
     half4 sheet=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv);
     float2 cell=frac(i.uv*float2(4,8));
     alpha=.91*sheet.a*smoothstep(.009,.064,p.y)*smoothstep(.025,.148,min(cell.y,1-cell.y));
     if(_Fountain.w==9){
      c=max(c,float3(.56,.71,.77));
      alpha=sqrt(alpha)*smoothstep(.03,.23,p.y);
     }
     c*=.72+.38*rim+.5*sheet.g;
    }else if(_Fountain.w==7){
     float glint=pow(saturate(dot(reflect(-eye,n),GetMainLight().direction)),20);
     c*=.7+rim*.9+glint*2;
     alpha=(.50+.27*rim+.32*glint)*smoothstep(0,.39,1-rim);
    }else if(_Fountain.w==5||_Fountain.w==2){
     bool arc=_Fountain.w==5;
     float breakup=arc?smoothstep(.39,.87,i.color.a):smoothstep(1.8,18,p.y);
     float2 uv=i.uv*(arc?float2(2.7,17):float2(8.6,31));
     uv.x+=sin(uv.y*1.7+uv.x)*.37;
     float grain=HVSpume(uv+HVSpume(uv.yx*.73)*.6);
     float thread=HVSpume(uv*float2(2.3,3.2)+.71*grain);
     float beads=.52*grain+.48*thread;
     float footprint=length(fwidth(uv));
     float coverage=smoothstep(.24+.14*breakup,.56+.16*breakup,beads);
     float clumps=HVSpume(i.uv*float2(1.2,6.4)+.27*grain);
     coverage=lerp(coverage,.56-.22*breakup,smoothstep(.49,1.8,footprint));
     coverage*=lerp(.09+.98*smoothstep(.21,.63,clumps),.67,smoothstep(.45,1.3,footprint*.27));
     float3 wave=SafeNormalize(n+float3(grain-.5,thread-.5,.1-beads*.2)*.65);
     float gleam=pow(saturate(dot(reflect(-eye,wave),GetMainLight().direction)),26);
     float2 screen=GetNormalizedScreenSpaceUV(i.pos);
     float3 through=SampleSceneColor(saturate(screen+wave.xy*.011))*float3(.69,.86,.91);
     float froth=saturate(.13+.29*rim+.67*breakup*coverage+.73*smoothstep(.42,.79,beads));
     c=lerp(through,foam,froth)+light*(gleam*.81+smoothstep(.58,.89,thread)*.49);
     alpha=.08*(1-breakup)+coverage*(.58+.16*rim+.17*beads);
     if(arc){
      float droplets=smoothstep(.425,.678,thread*.39+.61*clumps);
       float gaps=HVSpume(float2(i.uv.y*19.6,i.uv.x*.82+3.4));
       alpha*=lerp(1,smoothstep(.16,.45,gaps),smoothstep(.55,.95,i.color.a));
      alpha*=(.08+.92*smoothstep(.05,.71,1-rim))*lerp(1,.035+1.33*droplets,breakup);
      c=lerp(c,float3(.35,.56,.61)*light,.21+.20*breakup);
     }else alpha*=.30*(1-smoothstep(16,20.5,p.y))*(.12+.88*smoothstep(.24,.63,grain));
    }else{
     // The old ring cards now carry only short-lived foam. Waves are in the pool's normal.
     float noise=HVSpume(p.xz*12+float2(1.4,-1.1)*time+HVSpume(p.xz*5-time));
     if(_Fountain.w==3){
      float drift=HVSpume(float2((p.x+p.z)*18,p.y*8+time*9));
      alpha=.094*smoothstep(.48,.92,drift)*smoothstep(.25,.77,noise)*(1-smoothstep(.42,1.28,p.y));
     }else if(_Fountain.w==4)alpha=.054*smoothstep(.46,.82,noise);
     else{
      float age=frac(time*i.impact.x+i.impact.y);
      float radius=length(i.uv)+.18*(noise-.5);
      alpha=.14*smoothstep(.49,.76,noise)*(1-smoothstep(.07,.32,radius))*(1-age);
     }
    }
    return half4(MixFog(c,i.fog),saturate(alpha));
   }
   half4 DropFrag(Output i):SV_Target {
    float seconds=_Time.y*_HV_Flow;
    [branch]if(_Fountain.w>0)return FountainFlow(i,seconds);
    float a=abs(dot(SafeNormalize(i.local),SafeNormalize(i.eye)));a*=a;float4 c=_Color;
    if(_FX.x>6.5){
     // E1 camera cards supply distant reflections outside the live mirror.
     clip(.5-abs(_HV_LakeActive));
     float3 facing=SafeNormalize(GetCameraPositionWS()-i.local);
     clip(facing.y);
     bool bridge=_FX.x>7.5;
     float align=bridge?-facing.x:facing.x;
     float weight=smoothstep(.38,.86,align)*(1-smoothstep(.06,.24,facing.y));
     clip(weight-.001);
     float2 column=HVColumn(i.local.xz);
     clip(column.x-column.y-.03);
     clip(.30-abs(column.x-i.local.y));
     // Original UVs project from fixed viewpoints. Project the reflected
     // view ray onto the bridge or chapel instead, using their E1 bounds.
     float2 delta=i.local.xz-(bridge?float2(-264.46,586.07):float2(-503,661));
     float horizontal=max(.001,length(facing.xz));
     float2 dir=facing.xz/horizontal;
     float rise=dot(delta,dir)*facing.y/horizontal;
     float side=dot(delta,float2(dir.y,-dir.x));
     float2 uv=bridge?float2(.5+side/122,.5+rise/87):float2(.51+side/86,.57+rise/53);
     weight*=smoothstep(0,.6,rise);
     weight*=bridge?1-smoothstep(30,68,length(delta)):1-smoothstep(37,48,length(delta));
     if(bridge)weight*=smoothstep(0,.14,min(i.uv.x,1-i.uv.x));
     clip(min(uv,1-uv));
     c=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,saturate(uv));
     c.a*=weight;
     if(bridge)c*=i.color;
     float outlet=i.local.z-518.04718;
     c.a*=1-(1-HVFade(4.6,13,abs(i.local.x+287)))*(1-HVFade(8.1,19.8,outlet))*HVFade(-5,-1,outlet);
    }else if(_FX.x>5.5){
     c=i.color*float4(.1247718,.23074,.1946178,.34);
    }else if(_FX.x>4.5){
     c.rgb*=lerp(float3(.87,.42,.49),1,saturate(i.local.y+.6));
    }else if(_FX.x<.5)c.a*=a*a;
    else if(_FX.x<1.5){
     float age=frac(seconds*i.impact.x+i.impact.y)/max(.001,i.impact.z*_HV_WaterFX.w);
     float radius=length(i.uv)-age+_FX.y;
     c.a*=(HVRing(_FXA.xyz,radius)+_FX.z*HVRing(_FXB.xyz,radius))*HVFade(_FXC.x,_FXC.y,age)*(1-HVFade(_FXC.z,_FXC.w,age));
    }else if(_FX.x<2.5){
     float t=seconds*_HV_Waves.z;
     float2 uv=i.uv*float2(1,.42);
     float footprint=max(length(fwidth(uv*_FXA.xy)),length(fwidth(uv*_FXB.xy)));
     float band=lerp(HVBand(uv,_FXA,t)+_FX.y*(HVBand(uv,_FXB,t)-_FX.z),.48,smoothstep(.32,1.15,footprint));
     c.rgb=lerp(_FXTone0.rgb,_FXTone1.rgb,HVFade(_FXTone0.a,_FXTone1.a,band));
     c.rgb=lerp(c.rgb,_FXTone2.rgb,HVFade(_FXTone1.a,_FXTone2.a,band));
     c.rgb=lerp(c.rgb,_FXTone3.rgb,HVFade(_FXTone2.a,_FXTone3.a,band))*_FX.w;
     c.a=lerp(_FXC.z,_FXC.w,HVFade(_FXC.x,_FXC.y,band))*_HV_WaterFX.z;
    }else if(_FX.x<3.5){
     float2 q=i.uv-.5;
     c.a*=saturate(1-_FX.z*dot(q,q))*(.5+.5*HVBand(i.uv*_FX.y,_FXA,seconds))*_HV_WaterFX.y;
    }else{
     float f0=(_FX.y-1)/(_FX.y+1);f0*=f0;
     float fresnel=f0+(1-f0)*pow(1-sqrt(a),5);
     c.rgb+=_FXA.rgb*(_FX.w+_FX.z*fresnel)*(1-_FXB.x);
     c.a=(c.a+_FXA.a*fresnel)*smoothstep(0,.33,a);
     if(_CurtainSpray>.5){
      float footprint=max(length(fwidth(i.local)),.001);
      c.a*=.56*(1-smoothstep(.12,.61,footprint))*(1-smoothstep(19,57,i.pos.w)*.9);
     }
    }
    return half4(MixFog(c.rgb,i.fog),saturate(c.a));
   }
   ENDHLSL
  }
 }
}
