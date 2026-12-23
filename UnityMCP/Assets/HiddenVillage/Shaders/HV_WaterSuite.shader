Shader "Hidden Village/WaterSuite"
{
 Properties {
  _BaseColor("Linear tint", Vector)=(1,1,1,1)
  _BaseMap("Color", 2D)="white"{}
  _DetailNormal("Detail normal", 2D)="bump"{}
  _RoughMap("Roughness", 2D)="white"{}
  _HeightMap("Height", 2D)="black"{}
  _GroundMap("Ground", 2D)="white"{}
  _SoilMap("Soil", 2D)="white"{}
  _RoadMap("Roads", 2D)="black"{}
  _Tint("Instance",Vector)=(1,1,1,1)
  _AxisScale("Axis scale",Vector)=(1,1,1,0)
  _GroundBounds("Ground bounds",Vector)=(0,0,1,1)
  _Plant("Wind, base Y, height",Vector)=(0,0,1,0)
  _Flags("Cover, shade, mapping, local",Vector)=(0,0,0,0)
  _Response("Roughness and metal",Vector)=(.6,0,0,0)
  _Maps("Normal, rough, height",Vector)=(0,0,0,0)
  _Water("Flow, speed, waves, fall",Vector)=(0,1,.034,0)
  _Fountain("Fountain origin and layer",Vector)=(0,0,0,0)
  _WeirMist("Spillway mist",Float)=0
  _AW_A("Primary wave metric and velocity",Vector)=(1,1,.065,-1)
  _AW_B("Secondary wave metric and velocity",Vector)=(1,1,.065,-1)
  _AW_C("Tertiary wave metric and velocity",Vector)=(1,1,.065,-1)
  _AW_Modes("Wind, current or fall",Vector)=(0,0,0,1)
  _AW_Strength("Wave strengths and pool light",Vector)=(.3,.3,.3,0)
  _AW_Crest("Crest strengths and roughness",Vector)=(.2,.2,.2,.1)
  _AW_Emission("Light colour and power",Vector)=(1,1,1,0)
  _AW_Optical("Source alpha and transmission",Vector)=(1,0,0,0)
  _AW_SourceLayer("E2 water optics inputs",Float)=0
  _Shallow("Shallows and foam",Vector)=(.12,.42,.37,0)
  _Deep("Deep water and extinction",Vector)=(.01,.07,.12,.3)
  _Cutoff("Cutoff",Range(0,1))=0
  [ToggleUI] _A2C("MSAA coverage",Float)=0
 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
  Cull Off
  Pass {
   Name "UniversalForwardOnly"
   Tags { "LightMode"="UniversalForwardOnly" }
   Blend SrcAlpha OneMinusSrcAlpha
   ZWrite Off
   HLSLPROGRAM
   #pragma target 4.5
   #pragma multi_compile_instancing
   #pragma instancing_options forcemaxcount:256
   #pragma vertex HVVert
   #pragma fragment HVWater
   #pragma multi_compile_local_fragment _ HV_RIVER HV_LAKE HV_RUNOFF
   // The village always uses EXP2 fog and cascaded daylight. Shadow state changes per camera.
   #define FOG_EXP2 1
   #define _MAIN_LIGHT_SHADOWS_CASCADE 1
   #define _SHADOWS_SOFT 1
   #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
   #define HV_WATER 1
   #define HV_FORWARD 1
   #include "HVSurfaceCommon.hlsl"
   ENDHLSL
  }
  Pass {
   Name "HVWaterSurfaceB2"
   Tags { "LightMode"="HVWaterSurfaceB2" }
   ZWrite Off
   ZTest LEqual
   HLSLPROGRAM
   #pragma target 4.5
   #pragma multi_compile_instancing
   #pragma instancing_options forcemaxcount:256
   #pragma vertex HVVert
   #pragma fragment HVGuide
   #define HV_WATER 1
   #define HV_FORWARD 1
   #include "HVSurfaceCommon.hlsl"
   half4 HVGuide(HVOut i):SV_Target {
    clip(.999-HVHorizonFade(i.world));
    float thickness=HVWaterThickness(GetNormalizedScreenSpaceUV(i.clipPos),-TransformWorldToView(i.world).z);
    clip(thickness-.015);
    return half4(SafeNormalize(i.normalWS)*smoothstep(0,.25,thickness),distance(GetCameraPositionWS(),i.world));
   }
   ENDHLSL
  }
 }
}
