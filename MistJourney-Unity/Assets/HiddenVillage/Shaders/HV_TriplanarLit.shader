Shader "Hidden Village/TriplanarLit"
{
 Properties {
  _BaseColor("Linear tint", Vector)=(1,1,1,1)
  [HideInInspector] _SourceAlpha("Source opacity",Float)=0
  [HideInInspector] _SrcBlend("Source blend",Float)=1
  [HideInInspector] _DstBlend("Destination blend",Float)=0
  [HideInInspector] _ZWrite("Depth write",Float)=1
  _BaseMap("Color", 2D)="white"{}
  _DetailNormal("Detail normal", 2D)="bump"{}
  _RoughMap("Roughness", 2D)="white"{}
  _HeightMap("Height", 2D)="black"{}
  _GroundMap("Ground", 2D)="white"{}
  _SoilMap("Soil", 2D)="white"{}
  _RoadMap("Roads", 2D)="black"{}
  _TrackMap("Wheel tracks", 2D)="black"{}
  _ClearMap("Meadow clearance", 2D)="black"{}
  _GravelMap("Gravel", 2D)="white"{}
  _GravelHeight("Gravel displacement", 2D)="black"{}
  _GravelRough("Gravel roughness", 2D)="white"{}
  _BarkA("Bark pigment", 2D)="white"{}
  _BarkB("Bark grain", 2D)="white"{}
  _Finish("E2 finish", Vector)=(0,0,0,0)
  _AWSoak("AW4 surface response", Vector)=(0,0,0,0)
  _B2Contact("B2 wet tint and roughness", Vector)=(0,0,0,0)
  _AWSoil("AW4 road coefficients", Vector)=(0,0,0,0)
  _AWTile("AW4 tile coordinates", Vector)=(0,0,0,0)
  _HVLeafPass("Leaf transmission", Vector)=(0,0,0,0)
  _HVLeafRamp("Leaf transmission ramp", Vector)=(0,0,0,0)
  _LayerRange("Luminance remap",Vector)=(0,1,1,1)
  _LayerInput("Grain, depth, mix and detail",Vector)=(0,0,0,0)
  _LayerTint0("Low color",Vector)=(1,1,1,.5)
  _LayerTint1("High color",Vector)=(1,1,1,2)
  _SourceEmission("Source Emission",Vector)=(0,0,0,0)
  _Layers("Road, sandstone, bark, ground tint",Vector)=(0,0,0,0)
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
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
  Cull Off
  Pass {
   Name "UniversalForwardOnly"
   Tags { "LightMode"="UniversalForwardOnly" }
   Blend [_SrcBlend] [_DstBlend]
   ZWrite [_ZWrite]
   AlphaToMask [_A2C]
   HLSLPROGRAM
   #pragma target 4.5
   #pragma multi_compile_instancing
   #pragma instancing_options forcemaxcount:256
   #pragma vertex HVVert
   #pragma fragment HVLit
   #pragma multi_compile_local_fragment _ HV_BASE_SURFACE HV_PLAIN_UV HV_BANK HV_LOAM HV_SANDSTONE HV_FIBRE HV_AQUEDUCT HV_ARCH_STONE HV_PLANTS HV_METAL HV_WALL HV_OAK HV_ROOF
   // The village always uses EXP2 fog and cascaded daylight. Shadow state changes per camera.
   #define FOG_EXP2 1
   #define _MAIN_LIGHT_SHADOWS_CASCADE 1
   #define _SHADOWS_SOFT 1
   #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
   #define HV_LIT 1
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
   #define HV_LIT 1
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
   #define HV_LIT 1
   #define HV_DEPTH 1
   #include "HVSurfaceCommon.hlsl"
   ENDHLSL
  }
 }
}
