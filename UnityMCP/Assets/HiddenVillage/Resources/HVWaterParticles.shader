Shader "Hidden Village/Water Particles" {
 Properties {
  _MainTex ("Sheet", 2D)="white"{}
  _NormalMap ("Normals", 2D)="bump"{}
  _Surface ("Water level", Float)=0
  _Style ("Normal / film / foam", Vector)=(0,0,0,0)
 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+14" "RenderType"="Transparent" }
  Pass {
   Tags { "LightMode"="UniversalForwardOnly" }
   Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma target 4.5
   #pragma vertex SprayVert
   #pragma fragment SprayFrag
   #define _MAIN_LIGHT_SHADOWS_CASCADE 1
   #define _SHADOWS_SOFT 1
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   #include "../Shaders/HVIrradiance.hlsl"
   TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
   TEXTURE2D(_NormalMap); SAMPLER(sampler_NormalMap);
   CBUFFER_START(UnityPerMaterial)
   float4 _Style;
   float _Surface;
   CBUFFER_END
   struct App {float4 vertex:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; half4 color:COLOR;};
   struct Varying {float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 world:TEXCOORD1; float3 normal:TEXCOORD2; half4 color:COLOR;};
   Varying SprayVert(App i){
    Varying o;
    o.world=TransformObjectToWorld(i.vertex.xyz);
    o.pos=TransformWorldToHClip(o.world);
    o.normal=TransformObjectToWorldNormal(i.normal);
    o.uv=i.uv;o.color=i.color;
    return o;
   }
   half4 SprayFrag(Varying i):SV_Target {
    clip(i.world.y-_Surface+.009);
    half4 sheet=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv);
    float alpha=sheet.a*i.color.a;
    float depth=LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.pos)),_ZBufferParams);
    alpha*=smoothstep(.006,_Style.y>.5?.073:.111,depth-i.pos.w);
    float2 tiles=(_Style.w==2||_Style.y>.5)?float2(4,8):_Style.w==0&&_Style.x>.5?7:1;
    float2 local=frac(i.uv*tiles);
    float2 margin=min(local,1-local);
    if(_Style.y>.5){
     float film=smoothstep(.034,.43,sheet.a+.075*sheet.g);
     alpha=film*i.color.a*smoothstep(.006,.073,depth-i.pos.w)*smoothstep(.002,.043,i.world.y-_Surface)*smoothstep(.01,.089,margin.y);
    }
    else alpha*=smoothstep(0,.122,min(margin.x,margin.y))*(1-smoothstep(.32,.53,length(local-.5)));
    if(_Style.w==1){
     // The supplied ripple is a solid circular normal map, not a foam mask.
     float radius=length(i.uv-.5)*2;
     float2 normalXZ=UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap,sampler_NormalMap,i.uv)).xy;
     float angle=atan2(i.uv.y-.5,i.uv.x-.5);
     float ragged=sin(11*angle+.62*sin(25*angle)+_Time.y*4);
     alpha*=smoothstep(.62,.79,radius+.05*ragged)*(1-smoothstep(.81,.97,radius))*saturate(length(normalXZ)*6)*(.66+.34*ragged);
    }else if(_Style.w==2){
     float2 uv=frac(i.uv*float2(4,8));
     alpha*=smoothstep(0,.28,min(uv.x,1-uv.x))*smoothstep(0,.14,uv.y)*smoothstep(.004,.091,i.world.y-_Surface);
    }else if(_Style.w==3){
     alpha*=smoothstep(0,.19,min(i.uv.x,1-i.uv.x))*smoothstep(0,.16,i.uv.y);
    }else if(_Style.w==4){
     alpha*=.23+.77*sqrt(sheet.g);
    }
    clip(alpha-.012);
    float3 v=SafeNormalize(GetCameraPositionWS()-i.world);
    float3 n=_Style.z>.5?float3(0,1,0):SafeNormalize(i.normal+v*.15);
    if(dot(n,v)<0)n=-n;
    if(_Style.x>.5){
     float3 m=UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap,sampler_NormalMap,i.uv));
     float3 axis=abs(n.y)>.94?float3(0,0,1):float3(0,1,0);
     float3 t=SafeNormalize(cross(axis,n));
     n=SafeNormalize(n*max(.38,m.z)+t*m.x+cross(n,t)*m.y);
    }
    Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
    float2 canyon=HVCanyonLight(i.world);
    float direct=HVSunVisibility(sun,i.world,0,canyon.y);
    float3 ambient=HVAmbient(n,0,canyon.x*HVCaveLight(i.world,n),sun.direction);
    float shine=pow(saturate(dot(n,SafeNormalize(v+sun.direction))),34);
    float rim=pow(1-saturate(dot(n,v)),3);
    float3 scattering=ambient+sun.color*direct*(.22+.53*saturate(dot(n,sun.direction))+.92*shine);
    float3 tint=lerp(float3(.55,.82,.90),float3(.88,.98,1),saturate(.25+rim+_Style.z));
    float3 color=tint*scattering*(.75+.25*sheet.g);
    if(_Style.y>.5){
     float caustic=pow(saturate(dot(n,SafeNormalize(v+sun.direction))),18);
     color=lerp(color,float3(.52,.81,.83)*(.61+ambient),.38)+(.31*rim+.48*caustic)*(.34+direct);
    }
    return half4(min(color,1.34),min(.9,alpha)*lerp(.91,.81+.18*rim,_Style.y));
   }
   ENDHLSL
  }
 }
}
