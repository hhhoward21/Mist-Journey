Shader "Hidden Village/Forest dust and fall mist" {
 Properties {
  _Mist ("Water plume atlas", 2D)="black"{}
  _Dust ("Light mote", 2D)="black"{}
 }
 SubShader {
  Tags {"RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+12"}
  Pass {
   Cull Off
   ZWrite Off
   Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma target 4.5
   #pragma multi_compile_instancing
   #pragma instancing_options forcemaxcount:256
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_Dust); SAMPLER(sampler_Dust);
   TEXTURE2D(_Mist); SAMPLER(sampler_Mist);
   struct Input { float3 pos:POSITION; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
   struct Output {float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 life:TEXCOORD1;};
   float _HV_Dusk;
   Output Vert(Input v) {
    UNITY_SETUP_INSTANCE_ID(v);
    Output o;
    float3 p=TransformObjectToWorld(float3(0,0,0));
    float size=GetObjectToWorldMatrix()._m00;
    float seed=frac(dot(p,float3(.741,.317,.531)));
    float time=_Time.y*(.17+seed*.06)+seed*8;
    float age=frac(time);
    bool mist=size>1;
    float fade=sin(age*PI);
    if(size>.2&&!mist){
     float3 ray=SafeNormalize(_MainLightPosition.xyz);
     float3 view=SafeNormalize(p-_WorldSpaceCameraPos);
     float3 side=SafeNormalize(cross(ray,view));
     float alignment=smoothstep(.23,.95,dot(ray,view));
     float strength=alignment*smoothstep(3,8,distance(p,_WorldSpaceCameraPos))*saturate(ray.y*2);
     p+=ray*v.pos.y*(13+7*seed)+side*v.pos.x*(1.1+seed)*(.87-v.pos.y*.47);
     o.pos=TransformWorldToHClip(p);
     o.uv=v.uv;
     o.life=float3(strength,seed,2);
     return o;
    }
    if(mist){
     p+=float3(1.32*age*sign(seed-.5)+.29*sin(time*3),.13+age*1.26,.45*sin(time*4)+age*(seed*2-1));
     size*=.38+age*.69;
     fade*=1-smoothstep(48,65,distance(p,_WorldSpaceCameraPos));
    }else{
     p+=float3(.42*cos(time*2.4),.16*sin(time*4.4),.35*sin(time*3.2));
     float range=distance(p,_WorldSpaceCameraPos);
     float pixels=2*range/max(1,_ScaledScreenParams.y*abs(UNITY_MATRIX_P._m11));
     size=clamp(size,pixels*(4.65+seed*2.8),pixels*8.9);
     float against=dot(SafeNormalize(p-_WorldSpaceCameraPos),_MainLightPosition.xyz);
     fade*=.71+.61*smoothstep(.08,.92,against);
     fade*=smoothstep(1.2,3.5,range)*(1-smoothstep(14,21,range));
    }
    float2 card=v.pos.xy*size;
    if (mist) card.y*=.68;
    p+=mul((float3x3)UNITY_MATRIX_I_V,float3(card,0));
    o.pos=TransformWorldToHClip(p);
    o.uv=v.uv;
    o.life=float3(fade,age,mist?1:0);
    return o;
   }
   half4 Frag(Output i):SV_Target {
    float2 radius=i.uv*2-1;
    float edge=1-smoothstep(.46,1,dot(radius,radius));
    if(i.life.z>1.5){
     float taper=exp2(-4*radius.y*radius.y);
     float air=exp2(-6*radius.x*radius.x)+.31*exp2(-95*(radius.x-.31)*(radius.x-.31));
     return half4(1,.776,.455,.057*air*taper*i.life.x*(1-saturate(_HV_Dusk)));
    }
    if(i.life.z>.5) {
     // The source contains 64 black-backed luminance frames, starting at top left.
     float frame=min(floor(i.life.y*64),63);
     float2 uv=(float2(fmod(frame,8),7-floor(frame/8))+i.uv)/8;
     half mask=SAMPLE_TEXTURE2D(_Mist,sampler_Mist,uv).r;
     return half4(.68,.80,.86,saturate(mask*1.65)*edge*i.life.x*smoothstep(.12,.34,i.uv.y));
    }
    half a=SAMPLE_TEXTURE2D(_Dust,sampler_Dust,i.uv).a;
    float halo=exp2(-6.5*dot(radius,radius));
    return half4(1.92,1.32,.48,saturate((a*.86+.31*halo)*edge*i.life.x)*(1-saturate(_HV_Dusk)));
   }
   ENDHLSL
  }
 }
}
