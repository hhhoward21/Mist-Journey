Shader "Hidden Village/FoliageWind"
{
 Properties {
  _BaseColor("Linear tint", Color)=(1,1,1,1)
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
  _Shallow("Shallows and foam",Vector)=(.12,.42,.37,0)
  _Deep("Deep water and extinction",Vector)=(.01,.07,.12,.3)
  _Cutoff("Cutoff",Range(0,1))=0
  [ToggleUI] _A2C("MSAA coverage",Float)=0
 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
  Cull Off
  Pass {
   Name "UniversalForwardOnly"
   Tags { "LightMode"="UniversalForwardOnly" }
   ZWrite On
   AlphaToMask [_A2C]
   HLSLPROGRAM
   #pragma target 4.5
   #pragma multi_compile_instancing
   #pragma instancing_options forcemaxcount:256
   #pragma vertex HVVert
   #pragma fragment HVLit
   #pragma multi_compile_fog
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
   #pragma multi_compile_fragment _ _SHADOWS_SOFT
   #pragma multi_compile _ _FORWARD_PLUS
   #define HV_FOLIAGE 1
   #define HV_FORWARD 1
   #include "HVSurfaceCommon.hlsl"
   ENDHLSL
  }
  Pass {
   Name "ShadowCaster"
   Tags { "LightMode"="ShadowCaster" }
   ColorMask 0
   ZWrite On
   HLSLPROGRAM
   #pragma target 4.5
   #pragma multi_compile_instancing
   #pragma instancing_options forcemaxcount:256
   #pragma vertex HVVert
   #pragma fragment HVDepth
   #define HV_FOLIAGE 1
   #define HV_SHADOW 1
   #include "HVSurfaceCommon.hlsl"
   ENDHLSL
  }
  Pass {
   Name "DepthOnly"
   Tags { "LightMode"="DepthOnly" }
   ColorMask 0
   ZWrite On
   HLSLPROGRAM
   #pragma target 4.5
   #pragma multi_compile_instancing
   #pragma instancing_options forcemaxcount:256
   #pragma vertex HVVert
   #pragma fragment HVDepth
   #define HV_FOLIAGE 1
   #define HV_DEPTH 1
   #include "HVSurfaceCommon.hlsl"
   ENDHLSL
  }
 }
}
