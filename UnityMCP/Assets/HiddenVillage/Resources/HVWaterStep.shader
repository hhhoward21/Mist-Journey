Shader "Hidden Village/Water Step" {
 Properties { _State ("Previous heights", 2D)="black"{} }
SubShader {
  Pass {
   ZWrite Off ZTest Always Cull Off
   HLSLPROGRAM
   #pragma target 4.5
   #pragma vertex Vert
   #pragma fragment Step
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   Texture2D<float2> _State;
   float4 _Grid, _Boat, _Sources[32];
   float _Count;
   struct Input { float4 pos:POSITION; };
   float4 Vert(Input i):SV_POSITION { return TransformObjectToHClip(i.pos.xyz); }
   float2 LoadWave(int2 p){
    if(any(p<0)||any(p>=256))return 0;
    return _State.Load(int3(p,0));
   }
   float2 Step(float4 screen:SV_POSITION):SV_Target {
    int2 pixel=(int2)screen.xy;
    int2 p=pixel+(int2)_Grid.zw;
    float2 h=LoadWave(p);
    float lap=LoadWave(p+int2(-1,0)).x+LoadWave(p+int2(1,0)).x
             +LoadWave(p+int2(0,-1)).x+LoadWave(p+int2(0,1)).x-4*h.x;
    // World cell = 9.375 cm, fixed dt = 1/60, c = 2.5 m/s.
    float next=h.x+.981*(h.x-h.y)+.19753*lap;
    float2 world=(pixel-127.5)*.09375+_Grid.xy;
    [loop]for(int i=0;i<(int)_Count;i++){
     float4 src=_Sources[i];
     float2 offset=world-src.xy;
     float r2=dot(offset,offset)*src.w;
     // Compact displaced volume: centre trough with a compensating rim.
     if(r2<7)next+=src.z*(r2-1)*exp(-r2);
    }
    float speed=length(_Boat.zw);
    if(speed>.35){
     float2 d=world-_Boat.xy;
     float u=dot(d,_Boat.zw)/speed;
     float r2=(dot(d,d)+u*u)*11;
     if(r2<8)next+=.061*saturate(speed*.19)*u*exp(-r2);
    }
    float edge=1-smoothstep(107,127,max(abs(pixel.x-127.5),abs(pixel.y-127.5)));
    return float2(clamp(next,-.15,.15),h.x)*edge;
   }
   ENDHLSL
  }
 }
}
