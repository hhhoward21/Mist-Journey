Shader "HiddenVillage/B3Preview" {
 Properties {
 _MainTex("Pigment",2D)="white"{}
 _Tint("Instance tint",Color)=(1,1,1,1)
 _Gloss("Smoothness",Range(0,1))=0.25
 _Cutoff("Alpha cutoff",Range(0,1))=0.3
 [Toggle] _Weights("Wind / root lock / flutter",Float)=0
 }
 SubShader {
 Tags {"Queue"="AlphaTest" "RenderType"="TransparentCutout"}
 Cull Off
 CGPROGRAM
 #pragma surface surf Standard fullforwardshadows addshadow vertex:vert
 #pragma target 3.5
 struct Input { float2 uv_MainTex; float4 pigment; float3 weights; };
 sampler2D _MainTex;
 half _Gloss, _Cutoff, _Weights;
 half4 _Tint;
 void vert(inout appdata_full v,out Input o){
   UNITY_INITIALIZE_OUTPUT(Input,o);
   o.pigment=v.color;
   o.weights=float3(v.texcoord1.x,v.texcoord3.x,v.texcoord2.y);
 }
 void surf(Input IN,inout SurfaceOutputStandard o) {
   half4 c=tex2D(_MainTex,IN.uv_MainTex)*IN.pigment*_Tint;
   clip(c.a-_Cutoff);o.Albedo=lerp(c.rgb,IN.weights,_Weights);o.Smoothness=_Gloss;o.Alpha=1;
 }
 ENDCG
 }
 Fallback "Diffuse"
}
