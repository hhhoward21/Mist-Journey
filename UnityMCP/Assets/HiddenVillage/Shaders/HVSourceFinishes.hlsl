#include "HVFinishNoise.hlsl"
void HVFinish(HVOut i,inout float3 pigment,inout float roughness,inout float3 n){
 float3 P=HVBlenderAxes(i.world),L=HVBlenderAxes(i.localP),N=HVBlenderAxes(n);
 float relief=0;
#if defined(HV_ARCH_STONE) || defined(HV_AQUEDUCT)
 // A|B4 - Aqueduct
 [branch] if(_Finish.x==1.0){
  float v0=1.0 - i.masks.x;
  float v1=N.z;
  float v2=lerp(0.0,1.0,smoothstep(0,1,((v1) - (0.12))/((0.89999998) - (0.12))));
  float v3=0.75999999 * v2;
  float v4=0.23999999 + v3;
  float v5=v0 * v4;
  float v6=_HV_GlobalWetness * v5;
  float3 v7=P * float3(3.3,3.3,0.38);
  float v8=HVGrain(v7,1.45,3.0,0.5,2.0,0.23999999);
  float v9=lerp(0.0,1.0,smoothstep(0,1,((v8) - (0.66000003))/((0.80000001) - (0.66000003))));
  float v10=0.16 * v9;
  float v11=lerp(0.0,1.0,smoothstep(0,1,((v8) - (0.47999999))/((0.72000003) - (0.47999999))));
  float v12=HVGrain(P,1.15,3.0,0.5,2.0,0.0);
  float v13=lerp(0.0,1.0,smoothstep(0,1,((v12) - (0.38))/((0.67000002) - (0.38))));
  float v14=v11 * v13;
  float3 v15=P * float3(1.0,1.0,0.51999998);
  float v16=HVGrain(v15,14.0,2.0,0.5,2.0,0.28999999);
  float3 v17=lerp(pigment,(pigment*float3(0.70999998,0.70999998,0.70999998)),saturate(1.0));
  float3 v18=lerp(pigment,(pigment*float3(1.21,1.21,1.21)),saturate(1.0));
  float3 v19=lerp(v17,v18,saturate(v12));
  float3 v20=lerp(v19,(v19*float3(0.79000002,0.79000002,0.79000002)),saturate(1.0));
  float3 v21=lerp(v19,(v19*float3(1.1799999,1.1799999,1.1799999)),saturate(1.0));
  float3 v22=lerp(v20,v21,saturate(v16));
  float3 v23=lerp(v22,(v22*float3(0.52999997,0.63999999,0.38999999)),saturate(v14));
  float3 v24=lerp(v23,float3(0.63999999,0.59500003,0.47499999),saturate(v10));
  float3 v25=lerp(v24,(v24*float3(0.64999998,0.64999998,0.64999998)),saturate(v6));
  float v26=-0.17 * v14;
  float v27=0.82999998 + v26;
  float v28=0.88 * v27;
  float v29=0.12 * roughness;
  float v30=v28 + v29;
  float v31=-0.22 * v6;
  float v32=v30 + v31;
  float v33=0.60000002 * v16;
  float v34=HVGrain(P,38.0,2.0,0.5,2.0,0.0);
  float v35=0.40000001 * v34;
  float v36=v33 + v35;
  float v37=v36*0.01176;
  pigment=v25;roughness=v32;relief=v37;
 }
#endif
#if defined(HV_PLANTS)
 // A|B4 - Bamboo
 [branch] if(_Finish.x==2.0){
  float v0=1.0 - i.masks.x;
  float v1=N.z;
  float v2=lerp(0.0,1.0,smoothstep(0,1,((v1) - (0.12))/((0.89999998) - (0.12))));
  float v3=0.75999999 * v2;
  float v4=0.23999999 + v3;
  float v5=v0 * v4;
  float v6=_HV_GlobalWetness * v5;
  float3 v7=P * float3(1.0,1.0,0.115);
  float v8=HVGrain(v7,11.0,3.0,0.5,2.0,0.38);
  float v9=lerp(0.0,1.0,smoothstep(0,1,((v8) - (0.28999999))/((0.69) - (0.28999999))));
  float3 v10=lerp(pigment,(pigment*float3(0.57999998,0.57999998,0.57999998)),saturate(1.0));
  float3 v11=lerp(pigment,(pigment*float3(1.3200001,1.3200001,1.3200001)),saturate(1.0));
  float3 v12=lerp(v10,v11,saturate(v9));
  float3 v13=lerp(v12,(v12*float3(0.64999998,0.64999998,0.64999998)),saturate(v6));
  float v14=0.88 * 0.74000001;
  float v15=0.12 * roughness;
  float v16=v14 + v15;
  float v17=-0.22 * v6;
  float v18=v16 + v17;
  float v19=0.76999998 * v9;
  float v20=HVGrain(P,38.0,2.0,0.5,2.0,0.0);
  float v21=0.23 * v20;
  float v22=v19 + v21;
  float v23=v22*0.0046199998;
  pigment=v13;roughness=v18;relief=v23;
 }
#endif
#if defined(HV_PLANTS)
 // A|B4 - Bark
 [branch] if(_Finish.x==3.0){
  float v0=1.0 - i.masks.x;
  float v1=N.z;
  float v2=lerp(0.0,1.0,smoothstep(0,1,((v1) - (0.12))/((0.89999998) - (0.12))));
  float v3=0.75999999 * v2;
  float v4=0.23999999 + v3;
  float v5=v0 * v4;
  float v6=_HV_GlobalWetness * v5;
  float v7=P.z;
  float v8=lerp(0.0,1.0,smoothstep(0,1,((v7) - (6.8000002))/((3.3) - (6.8000002))));
  float v9=HVGrain(P,1.15,3.0,0.5,2.0,0.0);
  float v10=lerp(0.0,1.0,smoothstep(0,1,((v9) - (0.49000001))/((0.69999999) - (0.49000001))));
  float v11=0.68000001 * v2;
  float v12=0.22 + v11;
  float v13=v10 * v12;
  float v14=dot(P,i.finishAxis.xyz);
  float3 v15=float3(v14,v14,v14);
  float3 v16=i.finishAxis.xyz * v15;
  float3 v17=P - v16;
  float3 v18=P * float3(0.075000003,0.075000003,0.075000003);
  float3 v19=v17 + v18;
  float v20=HVGrain(v19,2.6500001,3.0,0.5,2.0,0.38);
  float v21=lerp(0.0,1.0,smoothstep(0,1,((v20) - (0.28999999))/((0.69) - (0.28999999))));
  float3 v22=lerp(pigment,(pigment*float3(0.57999998,0.57999998,0.57999998)),saturate(1.0));
  float3 v23=lerp(pigment,(pigment*float3(1.3200001,1.3200001,1.3200001)),saturate(1.0));
  float3 v24=lerp(v22,v23,saturate(v21));
  float3 v25=lerp(v24,(v24*float3(0.57999998,0.74000001,0.38999999)),saturate(v13));
  float3 v26=lerp(v25,(v25*float3(0.67000002,0.67000002,0.67000002)),saturate(v8));
  float3 v27=lerp(v26,(v26*float3(0.64999998,0.64999998,0.64999998)),saturate(v6));
  float v28=0.88 * 0.86000001;
  float v29=0.12 * roughness;
  float v30=v28 + v29;
  float v31=-0.22 * v6;
  float v32=v30 + v31;
  float v33=0.76999998 * v21;
  float v34=HVGrain(P,38.0,2.0,0.5,2.0,0.0);
  float v35=0.23 * v34;
  float v36=v33 + v35;
  float v37=v36*0.028979998;
  pigment=v27;roughness=v32;relief=v37;
 }
#endif
#if defined(HV_ARCH_STONE)
 // A|B4 - Block
 [branch] if(_Finish.x==4.0){
  float v0=1.0 - i.masks.x;
  float v1=N.z;
  float v2=lerp(0.0,1.0,smoothstep(0,1,((v1) - (0.12))/((0.89999998) - (0.12))));
  float v3=0.75999999 * v2;
  float v4=0.23999999 + v3;
  float v5=v0 * v4;
  float v6=_HV_GlobalWetness * v5;
  float v7=P.x;
  float v8=N.x;
  float v9=abs(v8);
  float v10=lerp(0.0,1.0,smoothstep(0,1,((v9) - (0.40000001))/((0.69999999) - (0.40000001))));
  float v11=1.0 - v10;
  float v12=v7 * v11;
  float v13=P.y;
  float v14=v13 * v10;
  float v15=v12 + v14;
  float v16=P.z;
  float3 v17=float3(v15,v16,0.0);
  float v18=HVBrick(v17*1.0,1.04,0.41999999,0.012,0.0089999996);
  float v19=1.0 - v2;
  float v20=v18 * v19;
  float3 v21=P * float3(1.0,1.0,0.51999998);
  float v22=HVGrain(v21,14.0,2.0,0.5,2.0,0.28999999);
  float v23=HVGrain(P,1.15,3.0,0.5,2.0,0.0);
  float3 v24=lerp(pigment,(pigment*float3(0.70999998,0.70999998,0.70999998)),saturate(1.0));
  float3 v25=lerp(pigment,(pigment*float3(1.21,1.21,1.21)),saturate(1.0));
  float3 v26=lerp(v24,v25,saturate(v23));
  float3 v27=lerp(v26,(v26*float3(0.79000002,0.79000002,0.79000002)),saturate(1.0));
  float3 v28=lerp(v26,(v26*float3(1.1799999,1.1799999,1.1799999)),saturate(1.0));
  float3 v29=lerp(v27,v28,saturate(v22));
  float3 v30=lerp(v29,(v29*float3(0.51999998,0.51999998,0.51999998)),saturate(v20));
  float3 v31=lerp(v30,(v30*float3(0.64999998,0.64999998,0.64999998)),saturate(v6));
  float v32=0.88 * 0.76999998;
  float v33=0.12 * roughness;
  float v34=v32 + v33;
  float v35=-0.22 * v6;
  float v36=v34 + v35;
  float v37=0.60000002 * v22;
  float v38=HVGrain(P,38.0,2.0,0.5,2.0,0.0);
  float v39=0.40000001 * v38;
  float v40=v37 + v39;
  float v41=0.40000001 * v40;
  float v42=1.0 - v20;
  float v43=0.60000002 * v42;
  float v44=v41 + v43;
  float v45=v44*0.0071400002;
  pigment=v31;roughness=v36;relief=v45;
 }
#endif
#if defined(HV_METAL)
 // A|B4 - Bronze
 [branch] if(_Finish.x==5.0){
  float v0=1.0 - i.masks.x;
  float v1=N.z;
  float v2=lerp(0.0,1.0,smoothstep(0,1,((v1) - (0.12))/((0.89999998) - (0.12))));
  float v3=0.75999999 * v2;
  float v4=0.23999999 + v3;
  float v5=v0 * v4;
  float v6=_HV_GlobalWetness * v5;
  float v7=HVGrain(P,7.0,3.0,0.5,2.0,0.36000001);
  float v8=lerp(0.0,1.0,smoothstep(0,1,((v7) - (0.50999999))/((0.74000001) - (0.50999999))));
  float v9=1.0 - v2;
  float v10=v8 * v9;
  float v11=v10 * 0.31;
  float3 v12=lerp(pigment,float3(0.31,0.69,0.55000001),saturate(v11));
  float3 v13=lerp(v12,(v12*float3(0.64999998,0.64999998,0.64999998)),saturate(v6));
  float v14=0.23 * v8;
  float v15=0.37 + v14;
  float v16=0.88 * v15;
  float v17=0.12 * roughness;
  float v18=v16 + v17;
  float v19=-0.22 * v6;
  float v20=v18 + v19;
  float v21=HVGrain(P,38.0,2.0,0.5,2.0,0.0);
  float v22=v21*0.0025199999;
  pigment=v13;roughness=v20;relief=v22;
 }
#endif
#if defined(HV_ARCH_STONE)
 // A|B4 - Calcite
 [branch] if(_Finish.x==6.0){
  float v0=1.0 - i.masks.x;
  float v1=N.z;
  float v2=lerp(0.0,1.0,smoothstep(0,1,((v1) - (0.12))/((0.89999998) - (0.12))));
  float v3=0.75999999 * v2;
  float v4=0.23999999 + v3;
  float v5=v0 * v4;
  float v6=_HV_GlobalWetness * v5;
  float3 v7=P * float3(3.3,3.3,0.38);
  float v8=HVGrain(v7,1.45,3.0,0.5,2.0,0.23999999);
  float v9=lerp(0.0,1.0,smoothstep(0,1,((v8) - (0.47999999))/((0.72000003) - (0.47999999))));
  float v10=P.z;
  float v11=31.0 * v10;
  float v12=HVGrain(P,1.15,3.0,0.5,2.0,0.0);
  float v13=v12 * 6.5;
  float v14=v11 + v13;
  float v15=sin(v14);
  float v16=0.5 * v15;
  float v17=0.5 + v16;
  float3 v18=lerp(pigment,float3(0.77999997,0.66900003,0.46000001),saturate(0.38));
  float3 v19=lerp(v18,(v18*float3(0.89999998,0.89999998,0.89999998)),saturate(1.0));
  float3 v20=lerp(v18,(v18*float3(1.0700001,1.0700001,1.0700001)),saturate(1.0));
  float3 v21=lerp(v19,v20,saturate(v17));
  float3 v22=lerp(v21,(v21*float3(0.69,0.74000001,0.72000003)),saturate(v9));
  float3 v23=lerp(v22,(v22*float3(0.64999998,0.64999998,0.64999998)),saturate(v6));
  float v24=lerp(0.0,1.0,smoothstep(0,1,((i.finishData.w) - (0.039999999))/((0.81999999) - (0.039999999))));
  float v25=v2 * v24;
  float v26=-0.49000001 * v25;
  float v27=0.81 + v26;
  float v28=0.88 * v27;
  float v29=0.12 * roughness;
  float v30=v28 + v29;
  float v31=-0.22 * v6;
  float v32=v30 + v31;
  float v33=0.37 * v17;
  float v34=HVGrain(P,38.0,2.0,0.5,2.0,0.0);
  float v35=0.63 * v34;
  float v36=v33 + v35;
  float v37=v36*0.0096599997;
  pigment=v23;roughness=v32;relief=v37;
 }
#endif
#if defined(HV_ROOF)
 // A|B4 - Ceramic
 [branch] if(_Finish.x==7.0){
  float v0=1.0 - i.masks.x;
  float v1=N.z;
  float v2=lerp(0.0,1.0,smoothstep(0,1,((v1) - (0.12))/((0.89999998) - (0.12))));
  float v3=0.75999999 * v2;
  float v4=0.23999999 + v3;
  float v5=v0 * v4;
  float v6=_HV_GlobalWetness * v5;
  float v7=HVGrain(P,1.15,3.0,0.5,2.0,0.0);
  float3 v8=lerp(pigment,(pigment*float3(0.77999997,0.77999997,0.77999997)),saturate(1.0));
  float3 v9=lerp(pigment,(pigment*float3(1.1799999,1.1799999,1.1799999)),saturate(1.0));
  float3 v10=lerp(v8,v9,saturate(v7));
  float3 v11=lerp(v10,(v10*float3(0.63,0.63,0.63)),saturate(0.0));
  float3 v12=lerp(v11,(v11*float3(0.68000001,0.68000001,0.68000001)),saturate(v6));
  float v13=0.2 * v7;
  float v14=0.55000001 + v13;
  float v15=0.88 * v14;
  float v16=0.12 * roughness;
  float v17=v15 + v16;
  float v18=-0.22 * v6;
  float v19=v17 + v18;
  float v20=HVGrain(P,38.0,2.0,0.5,2.0,0.0);
  float v21=v20*0.0050399999;
  pigment=v12;roughness=v19;relief=v21;
 }
#endif
#if defined(HV_WALL)
 // A|B4 - Daub
 [branch] if(_Finish.x==8.0){
  float v0=1.0 - i.masks.x;
  float v1=N.z;
  float v2=lerp(0.0,1.0,smoothstep(0,1,((v1) - (0.12))/((0.89999998) - (0.12))));
  float v3=0.75999999 * v2;
  float v4=0.23999999 + v3;
  float v5=v0 * v4;
  float v6=_HV_GlobalWetness * v5;
  float v7=HVGrain(P,38.0,2.0,0.5,2.0,0.0);
  float v8=v7 * 0.5;
  float v9=P.z;
  float v10=v9 * 5.4000001;
  float v11=HVGrain(P,1.15,3.0,0.5,2.0,0.0);
  float v12=v11 * 0.30000001;
  float v13=v10 + v12;
  float v14=frac(v13);
  float v15=0.5 * v14;
  float v16=v8 + v15;
  float3 v17=P * float3(3.3,3.3,0.38);
  float v18=HVGrain(v17,1.45,3.0,0.5,2.0,0.23999999);
  float v19=lerp(0.0,1.0,smoothstep(0,1,((v18) - (0.44999999))/((0.69999999) - (0.44999999))));
  float v20=0.13 * v19;
  float v21=lerp(0.0,1.0,smoothstep(0,1,((i.finishAxis.w) - (0.63))/((0.0099999998) - (0.63))));
  float v22=lerp(0.0,1.0,smoothstep(0,1,((v11) - (0.20999999))/((0.63999999) - (0.20999999))));
  float v23=v21 * v22;
  float3 v24=lerp(pigment,(pigment*float3(0.89999998,0.89999998,0.89999998)),saturate(1.0));
  float3 v25=lerp(pigment,(pigment*float3(1.08,1.08,1.08)),saturate(1.0));
  float3 v26=lerp(v24,v25,saturate(v11));
  float3 v27=lerp(v26,(v26*float3(0.60000002,0.49000001,0.36000001)),saturate(v23));
  float3 v28=lerp(v27,(v27*float3(0.72000003,0.72000003,0.72000003)),saturate(v20));
  float3 v29=lerp(v28,(v28*float3(0.83999997,0.83999997,0.83999997)),saturate(1.0));
  float3 v30=lerp(v28,(v28*float3(1.15,1.15,1.15)),saturate(1.0));
  float3 v31=lerp(v29,v30,saturate(v16));
  float3 v32=lerp(v31,(v31*float3(0.51999998,0.51999998,0.51999998)),saturate(v6));
  float v33=0.88 * 0.83999997;
  float v34=0.12 * roughness;
  float v35=v33 + v34;
  float v36=-0.22 * v6;
  float v37=v35 + v36;
  float v38=v16*0.0092399997;
  pigment=v32;roughness=v37;relief=v38;
 }
#endif
#if defined(HV_WALL)
 // A|B4 - Earth
 [branch] if(_Finish.x==9.0){
  float v0=1.0 - i.masks.x;
  float v1=N.z;
  float v2=lerp(0.0,1.0,smoothstep(0,1,((v1) - (0.12))/((0.89999998) - (0.12))));
  float v3=0.75999999 * v2;
  float v4=0.23999999 + v3;
  float v5=v0 * v4;
  float v6=_HV_GlobalWetness * v5;
  float v7=HVGrain(P,38.0,2.0,0.5,2.0,0.0);
  float v8=v7 * 0.5;
  float v9=P.z;
  float v10=v9 * 5.4000001;
  float v11=HVGrain(P,1.15,3.0,0.5,2.0,0.0);
  float v12=v11 * 0.30000001;
  float v13=v10 + v12;
  float v14=frac(v13);
  float v15=0.5 * v14;
  float v16=v8 + v15;
  float3 v17=P * float3(3.3,3.3,0.38);
  float v18=HVGrain(v17,1.45,3.0,0.5,2.0,0.23999999);
  float v19=lerp(0.0,1.0,smoothstep(0,1,((v18) - (0.44999999))/((0.69999999) - (0.44999999))));
  float v20=0.13 * v19;
  float3 v21=lerp(pigment,(pigment*float3(0.89999998,0.89999998,0.89999998)),saturate(1.0));
  float3 v22=lerp(pigment,(pigment*float3(1.08,1.08,1.08)),saturate(1.0));
  float3 v23=lerp(v21,v22,saturate(v11));
  float3 v24=lerp(v23,(v23*float3(0.60000002,0.49000001,0.36000001)),saturate(0.0));
  float3 v25=lerp(v24,(v24*float3(0.72000003,0.72000003,0.72000003)),saturate(v20));
  float3 v26=lerp(v25,(v25*float3(0.83999997,0.83999997,0.83999997)),saturate(1.0));
  float3 v27=lerp(v25,(v25*float3(1.15,1.15,1.15)),saturate(1.0));
  float3 v28=lerp(v26,v27,saturate(v16));
  float3 v29=lerp(v28,(v28*float3(0.51999998,0.51999998,0.51999998)),saturate(v6));
  float v30=0.88 * 0.83999997;
  float v31=0.12 * roughness;
  float v32=v30 + v31;
  float v33=-0.22 * v6;
  float v34=v32 + v33;
  float v35=v16*0.0092399997;
  pigment=v29;roughness=v34;relief=v35;
 }
#endif
#if defined(HV_WALL)
 // A|B4 - Floor
 [branch] if(_Finish.x==10.0){
  float v0=1.0 - i.masks.x;
  float v1=N.z;
  float v2=lerp(0.0,1.0,smoothstep(0,1,((v1) - (0.12))/((0.89999998) - (0.12))));
  float v3=0.75999999 * v2;
  float v4=0.23999999 + v3;
  float v5=v0 * v4;
  float v6=_HV_GlobalWetness * v5;
  float v7=P.x;
  float v8=v7 + -180.0;
  float v9=abs(v8);
  float v10=lerp(0.0,1.0,smoothstep(0,1,((v9) - (1.95))/((0.30000001) - (1.95))));
  float3 v11=P * float3(3.3,3.3,0.38);
  float v12=HVGrain(v11,1.45,3.0,0.5,2.0,0.23999999);
  float v13=lerp(0.0,1.0,smoothstep(0,1,((v12) - (0.66000003))/((0.80000001) - (0.66000003))));
  float v14=0.16 * v13;
  float v15=lerp(0.0,1.0,smoothstep(0,1,((v12) - (0.47999999))/((0.72000003) - (0.47999999))));
  float v16=HVGrain(P,1.15,3.0,0.5,2.0,0.0);
  float v17=lerp(0.0,1.0,smoothstep(0,1,((v16) - (0.38))/((0.67000002) - (0.38))));
  float v18=v15 * v17;
  float3 v19=P * float3(1.0,1.0,0.51999998);
  float v20=HVGrain(v19,14.0,2.0,0.5,2.0,0.28999999);
  float3 v21=lerp(pigment,(pigment*float3(0.70999998,0.70999998,0.70999998)),saturate(1.0));
  float3 v22=lerp(pigment,(pigment*float3(1.21,1.21,1.21)),saturate(1.0));
  float3 v23=lerp(v21,v22,saturate(v16));
  float3 v24=lerp(v23,(v23*float3(0.79000002,0.79000002,0.79000002)),saturate(1.0));
  float3 v25=lerp(v23,(v23*float3(1.1799999,1.1799999,1.1799999)),saturate(1.0));
  float3 v26=lerp(v24,v25,saturate(v20));
  float3 v27=lerp(v26,(v26*float3(0.52999997,0.63999999,0.38999999)),saturate(v18));
  float3 v28=lerp(v27,float3(0.63999999,0.59500003,0.47499999),saturate(v14));
  float3 v29=lerp(v28,(v28*float3(0.88999999,0.88999999,0.88999999)),saturate(v10));
  float3 v30=lerp(v29,(v29*float3(0.64999998,0.64999998,0.64999998)),saturate(v6));
  float v31=-0.28999999 * v10;
  float v32=0.81 + v31;
  float v33=0.88 * v32;
  float v34=0.12 * roughness;
  float v35=v33 + v34;
  float v36=-0.22 * v6;
  float v37=v35 + v36;
  float v38=0.60000002 * v20;
  float v39=HVGrain(P,38.0,2.0,0.5,2.0,0.0);
  float v40=0.40000001 * v39;
  float v41=v38 + v40;
  float v42=v41*0.0050399999;
  pigment=v30;roughness=v37;relief=v42;
 }
#endif
#if defined(HV_METAL)
 // A|B4 - Glass
 [branch] if(_Finish.x==11.0){
  float v0=1.0 - i.masks.x;
  float v1=N.z;
  float v2=lerp(0.0,1.0,smoothstep(0,1,((v1) - (0.12))/((0.89999998) - (0.12))));
  float v3=0.75999999 * v2;
  float v4=0.23999999 + v3;
  float v5=v0 * v4;
  float v6=_HV_GlobalWetness * v5;
  float3 v7=lerp(pigment,(pigment*float3(0.91000003,0.91000003,0.91000003)),saturate(v6));
  float v8=HVGrain(P,1.15,3.0,0.5,2.0,0.0);
  float v9=0.12 * v8;
  float v10=0.13 + v9;
  float v11=0.88 * v10;
  float v12=0.12 * roughness;
  float v13=v11 + v12;
  float v14=-0.22 * v6;
  float v15=v13 + v14;
  float v16=v8*0.00042000001;
  pigment=v7;roughness=v15;relief=v16;
 }
#endif
#if defined(HV_PLANTS)
 // A|B4 - Hemp
 [branch] if(_Finish.x==12.0){
  float v0=1.0 - i.masks.x;
  float v1=N.z;
  float v2=lerp(0.0,1.0,smoothstep(0,1,((v1) - (0.12))/((0.89999998) - (0.12))));
  float v3=0.75999999 * v2;
  float v4=0.23999999 + v3;
  float v5=v0 * v4;
  float v6=_HV_GlobalWetness * v5;
  float3 v7=P * float3(1.0,1.0,0.115);
  float v8=HVGrain(v7,11.0,3.0,0.5,2.0,0.38);
  float v9=lerp(0.0,1.0,smoothstep(0,1,((v8) - (0.28999999))/((0.69) - (0.28999999))));
  float3 v10=lerp(pigment,(pigment*float3(0.57999998,0.57999998,0.57999998)),saturate(1.0));
  float3 v11=lerp(pigment,(pigment*float3(1.3200001,1.3200001,1.3200001)),saturate(1.0));
  float3 v12=lerp(v10,v11,saturate(v9));
  float3 v13=lerp(v12,(v12*float3(0.64999998,0.64999998,0.64999998)),saturate(v6));
  float v14=0.88 * 0.74000001;
  float v15=0.12 * roughness;
  float v16=v14 + v15;
  float v17=-0.22 * v6;
  float v18=v16 + v17;
  float v19=0.76999998 * v9;
  float v20=HVGrain(P,38.0,2.0,0.5,2.0,0.0);
  float v21=0.23 * v20;
  float v22=v19 + v21;
  float v23=v22*0.0046199998;
  pigment=v13;roughness=v18;relief=v23;
 }
#endif
#if defined(HV_METAL)
 // A|B4 - Iron
 [branch] if(_Finish.x==13.0){
  float v0=1.0 - i.masks.x;
  float v1=N.z;
  float v2=lerp(0.0,1.0,smoothstep(0,1,((v1) - (0.12))/((0.89999998) - (0.12))));
  float v3=0.75999999 * v2;
  float v4=0.23999999 + v3;
  float v5=v0 * v4;
  float v6=_HV_GlobalWetness * v5;
  float v7=HVGrain(P,7.0,3.0,0.5,2.0,0.36000001);
  float v8=lerp(0.0,1.0,smoothstep(0,1,((v7) - (0.50999999))/((0.74000001) - (0.50999999))));
  float v9=1.0 - v2;
  float v10=v8 * v9;
  float v11=v10 * 0.31;
  float3 v12=lerp(pigment,float3(0.44999999,0.162,0.057),saturate(v11));
  float3 v13=lerp(v12,(v12*float3(0.64999998,0.64999998,0.64999998)),saturate(v6));
  float v14=0.23 * v8;
  float v15=0.50999999 + v14;
  float v16=0.88 * v15;
  float v17=0.12 * roughness;
  float v18=v16 + v17;
  float v19=-0.22 * v6;
  float v20=v18 + v19;
  float v21=HVGrain(P,38.0,2.0,0.5,2.0,0.0);
  float v22=v21*0.0025199999;
  pigment=v13;roughness=v20;relief=v22;
 }
#endif
#if defined(HV_OAK)
 // A|B4 - Joined oak
 [branch] if(_Finish.x==14.0){
  float v0=1.0 - i.masks.x;
  float v1=N.z;
  float v2=lerp(0.0,1.0,smoothstep(0,1,((v1) - (0.12))/((0.89999998) - (0.12))));
  float v3=0.75999999 * v2;
  float v4=0.23999999 + v3;
  float v5=v0 * v4;
  float v6=_HV_GlobalWetness * v5;
  float v7=dot(P,i.finishAxis.xyz);
  float3 v8=float3(v7,v7,v7);
  float3 v9=i.finishAxis.xyz * v8;
  float3 v10=P - v9;
  float3 v11=P * float3(0.075000003,0.075000003,0.075000003);
  float3 v12=v10 + v11;
  float v13=HVGrain(v12,11.0,3.0,0.5,2.0,0.38);
  float v14=lerp(0.0,1.0,smoothstep(0,1,((v13) - (0.28999999))/((0.69) - (0.28999999))));
  float3 v15=lerp(pigment,(pigment*float3(0.57999998,0.57999998,0.57999998)),saturate(1.0));
  float3 v16=lerp(pigment,(pigment*float3(1.3200001,1.3200001,1.3200001)),saturate(1.0));
  float3 v17=lerp(v15,v16,saturate(v14));
  float3 v18=lerp(v17,(v17*float3(0.64999998,0.64999998,0.64999998)),saturate(v6));
  float v19=0.88 * 0.74000001;
  float v20=0.12 * roughness;
  float v21=v19 + v20;
  float v22=-0.22 * v6;
  float v23=v21 + v22;
  float v24=0.76999998 * v14;
  float v25=HVGrain(P,38.0,2.0,0.5,2.0,0.0);
  float v26=0.23 * v25;
  float v27=v24 + v26;
  float v28=v27*0.0046199998;
  pigment=v18;roughness=v23;relief=v28;
 }
#endif
#if defined(HV_METAL)
 // A|B4 - Lacquer
 [branch] if(_Finish.x==15.0){
  float v0=1.0 - i.masks.x;
  float v1=N.z;
  float v2=lerp(0.0,1.0,smoothstep(0,1,((v1) - (0.12))/((0.89999998) - (0.12))));
  float v3=0.75999999 * v2;
  float v4=0.23999999 + v3;
  float v5=v0 * v4;
  float v6=_HV_GlobalWetness * v5;
  float3 v7=P * float3(1.0,1.0,0.115);
  float v8=HVGrain(v7,11.0,3.0,0.5,2.0,0.38);
  float v9=lerp(0.0,1.0,smoothstep(0,1,((v8) - (0.28999999))/((0.69) - (0.28999999))));
  float3 v10=lerp(pigment,(pigment*float3(0.57999998,0.57999998,0.57999998)),saturate(1.0));
  float3 v11=lerp(pigment,(pigment*float3(1.3200001,1.3200001,1.3200001)),saturate(1.0));
  float3 v12=lerp(v10,v11,saturate(v9));
  float3 v13=lerp(v12,(v12*float3(0.64999998,0.64999998,0.64999998)),saturate(v6));
  float v14=0.88 * 0.47999999;
  float v15=0.12 * roughness;
  float v16=v14 + v15;
  float v17=-0.22 * v6;
  float v18=v16 + v17;
  float v19=0.76999998 * v9;
  float v20=HVGrain(P,38.0,2.0,0.5,2.0,0.0);
  float v21=0.23 * v20;
  float v22=v19 + v21;
  float v23=v22*0.00168;
  pigment=v13;roughness=v18;relief=v23;
 }
#endif
#if defined(HV_WALL)
 // A|B4 - Lime
 [branch] if(_Finish.x==16.0){
  float v0=1.0 - i.masks.x;
  float v1=N.z;
  float v2=lerp(0.0,1.0,smoothstep(0,1,((v1) - (0.12))/((0.89999998) - (0.12))));
  float v3=0.75999999 * v2;
  float v4=0.23999999 + v3;
  float v5=v0 * v4;
  float v6=_HV_GlobalWetness * v5;
  float v7=L.z;
  float v8=lerp(0.0,1.0,smoothstep(0,1,((v7) - (0.47))/((0.079999998) - (0.47))));
  float v9=v6 * v8;
  float3 v10=P * float3(3.3,3.3,0.38);
  float v11=HVGrain(v10,1.45,3.0,0.5,2.0,0.23999999);
  float v12=lerp(0.0,1.0,smoothstep(0,1,((v11) - (0.46000001))/((0.70999998) - (0.46000001))));
  float v13=lerp(0.0,1.0,smoothstep(0,1,((v7) - (0.20999999))/((-0.12) - (0.20999999))));
  float v14=v13 * 0.31;
  float v15=v12 * v14;
  float v16=v7 + 0.5;
  float3 v17=HVLocalVector(float3(0.0,0.0,1.0));
  float v18=length(v17);
  float v19=v16 * v18;
  float v20=lerp(0.0,1.0,smoothstep(0,1,((v19) - (0.63999999))/((0.029999999) - (0.63999999))));
  float v21=HVGrain(P,1.15,3.0,0.5,2.0,0.0);
  float v22=lerp(0.0,1.0,smoothstep(0,1,((v21) - (0.20999999))/((0.63) - (0.20999999))));
  float v23=v20 * v22;
  float3 v24=lerp(pigment,(pigment*float3(0.89999998,0.89999998,0.89999998)),saturate(1.0));
  float3 v25=lerp(pigment,(pigment*float3(1.08,1.08,1.08)),saturate(1.0));
  float3 v26=lerp(v24,v25,saturate(v21));
  float3 v27=lerp(v26,(v26*float3(0.60000002,0.49000001,0.36000001)),saturate(v23));
  float3 v28=lerp(v27,(v27*float3(0.72000003,0.72000003,0.72000003)),saturate(v15));
  float3 v29=lerp(v28,(v28*float3(0.51999998,0.51999998,0.51999998)),saturate(v9));
  float v30=0.88 * 0.83999997;
  float v31=0.12 * roughness;
  float v32=v30 + v31;
  float v33=-0.22 * v9;
  float v34=v32 + v33;
  float v35=HVGrain(P,38.0,2.0,0.5,2.0,0.0);
  float v36=v35*0.0033600001;
  pigment=v29;roughness=v34;relief=v36;
 }
#endif
#if defined(HV_WALL)
 // A|B4 - Lime local
 [branch] if(_Finish.x==17.0){
  float v0=1.0 - i.masks.x;
  float v1=N.z;
  float v2=lerp(0.0,1.0,smoothstep(0,1,((v1) - (0.12))/((0.89999998) - (0.12))));
  float v3=0.75999999 * v2;
  float v4=0.23999999 + v3;
  float v5=v0 * v4;
  float v6=_HV_GlobalWetness * v5;
  float3 v7=P * float3(3.3,3.3,0.38);
  float v8=HVGrain(v7,1.45,3.0,0.5,2.0,0.23999999);
  float v9=lerp(0.0,1.0,smoothstep(0,1,((v8) - (0.44999999))/((0.69999999) - (0.44999999))));
  float v10=0.13 * v9;
  float v11=HVGrain(P,1.15,3.0,0.5,2.0,0.0);
  float3 v12=lerp(pigment,(pigment*float3(0.89999998,0.89999998,0.89999998)),saturate(1.0));
  float3 v13=lerp(pigment,(pigment*float3(1.08,1.08,1.08)),saturate(1.0));
  float3 v14=lerp(v12,v13,saturate(v11));
  float3 v15=lerp(v14,(v14*float3(0.60000002,0.49000001,0.36000001)),saturate(0.0));
  float3 v16=lerp(v15,(v15*float3(0.72000003,0.72000003,0.72000003)),saturate(v10));
  float3 v17=lerp(v16,(v16*float3(0.51999998,0.51999998,0.51999998)),saturate(v6));
  float v18=0.88 * 0.83999997;
  float v19=0.12 * roughness;
  float v20=v18 + v19;
  float v21=-0.22 * v6;
  float v22=v20 + v21;
  float v23=HVGrain(P,38.0,2.0,0.5,2.0,0.0);
  float v24=v23*0.0033600001;
  pigment=v17;roughness=v22;relief=v24;
 }
#endif
#if defined(HV_OAK)
 // A|B4 - Oak X
 [branch] if(_Finish.x==18.0){
  float v0=1.0 - i.masks.x;
  float v1=N.z;
  float v2=lerp(0.0,1.0,smoothstep(0,1,((v1) - (0.12))/((0.89999998) - (0.12))));
  float v3=0.75999999 * v2;
  float v4=0.23999999 + v3;
  float v5=v0 * v4;
  float v6=_HV_GlobalWetness * v5;
  float v7=v6 * 0.51999998;
  float v8=L.x;
  float3 v9=HVLocalVector(float3(1.0,0.0,0.0));
  float v10=length(v9);
  float v11=v8 * v10;
  float3 v12=HVLocalVector(float3(0.0,1.0,0.0));
  float v13=length(v12);
  float v14=max(v10,v13);
  float3 v15=HVLocalVector(float3(0.0,0.0,1.0));
  float v16=length(v15);
  float v17=max(v14,v16);
  float v18=v17 - v10;
  float v19=lerp(0.0,1.0,smoothstep(0,1,((v18) - (0.0049999999))/((0.001) - (0.0049999999))));
  float v20=v19 * 0.92500001;
  float v21=1.0 - v20;
  float v22=v11 * v21;
  float v23=L.y;
  float v24=v23 * v13;
  float v25=v17 - v13;
  float v26=lerp(0.0,1.0,smoothstep(0,1,((v25) - (0.0049999999))/((0.001) - (0.0049999999))));
  float v27=v26 * 0.92500001;
  float v28=1.0 - v27;
  float v29=v24 * v28;
  float v30=L.z;
  float v31=v30 * v16;
  float v32=v17 - v16;
  float v33=lerp(0.0,1.0,smoothstep(0,1,((v32) - (0.0049999999))/((0.001) - (0.0049999999))));
  float v34=v33 * 0.92500001;
  float v35=1.0 - v34;
  float v36=v31 * v35;
  float3 v37=float3(v22,v29,v36);
  float v38=HVGrain(v37,11.0,3.0,0.5,2.0,0.38);
  float v39=lerp(0.0,1.0,smoothstep(0,1,((v38) - (0.28999999))/((0.69) - (0.28999999))));
  float3 v40=HVLocalVector(N);
  float v41=v40.x;
  float v42=v41 * v19;
  float v43=v40.y;
  float v44=v43 * v26;
  float v45=v42 + v44;
  float v46=v40.z;
  float v47=v46 * v33;
  float v48=v45 + v47;
  float v49=abs(v48);
  float v50=lerp(0.0,1.0,smoothstep(0,1,((v49) - (0.85000002))/((0.98000002) - (0.85000002))));
  float v51=1.0 - v50;
  float v52=v39 * v51;
  float v53=1.0 - v19;
  float v54=v11 * v11;
  float v55=v53 * v54;
  float v56=1.0 - v26;
  float v57=v24 * v24;
  float v58=v56 * v57;
  float v59=v55 + v58;
  float v60=1.0 - v33;
  float v61=v31 * v31;
  float v62=v60 * v61;
  float v63=v59 + v62;
  float v64=sqrt(max(0,v63));
  float v65=193.0 * v64;
  float v66=HVGrain(P,1.15,3.0,0.5,2.0,0.0);
  float v67=13.0 * v66;
  float v68=v65 + v67;
  float v69=sin(v68);
  float v70=0.5 * v69;
  float v71=0.5 + v70;
  float v72=v50 * v71;
  float v73=v52 + v72;
  float3 v74=lerp(pigment,(pigment*float3(0.57999998,0.57999998,0.57999998)),saturate(1.0));
  float3 v75=lerp(pigment,(pigment*float3(1.3200001,1.3200001,1.3200001)),saturate(1.0));
  float3 v76=lerp(v74,v75,saturate(v73));
  float3 v77=lerp(v76,(v76*float3(0.64999998,0.64999998,0.64999998)),saturate(v7));
  float v78=0.88 * 0.74000001;
  float v79=0.12 * roughness;
  float v80=v78 + v79;
  float v81=-0.22 * v7;
  float v82=v80 + v81;
  float v83=0.76999998 * v73;
  float v84=HVGrain(P,38.0,2.0,0.5,2.0,0.0);
  float v85=0.23 * v84;
  float v86=v83 + v85;
  float v87=v86*0.0046199998;
  pigment=v77;roughness=v82;relief=v87;
 }
#endif
#if defined(HV_OAK)
 // A|B4 - Oak Y
 [branch] if(_Finish.x==19.0){
  float v0=1.0 - i.masks.x;
  float v1=N.z;
  float v2=lerp(0.0,1.0,smoothstep(0,1,((v1) - (0.12))/((0.89999998) - (0.12))));
  float v3=0.75999999 * v2;
  float v4=0.23999999 + v3;
  float v5=v0 * v4;
  float v6=_HV_GlobalWetness * v5;
  float v7=v6 * 0.51999998;
  float v8=L.x;
  float3 v9=HVLocalVector(float3(1.0,0.0,0.0));
  float v10=length(v9);
  float v11=v8 * v10;
  float3 v12=HVLocalVector(float3(0.0,1.0,0.0));
  float v13=length(v12);
  float v14=max(v10,v13);
  float3 v15=HVLocalVector(float3(0.0,0.0,1.0));
  float v16=length(v15);
  float v17=max(v14,v16);
  float v18=v17 - v10;
  float v19=lerp(0.0,1.0,smoothstep(0,1,((v18) - (0.0049999999))/((0.001) - (0.0049999999))));
  float v20=v19 * 0.92500001;
  float v21=1.0 - v20;
  float v22=v11 * v21;
  float v23=L.y;
  float v24=v23 * v13;
  float v25=v17 - v13;
  float v26=lerp(0.0,1.0,smoothstep(0,1,((v25) - (0.0049999999))/((0.001) - (0.0049999999))));
  float v27=v26 * 0.92500001;
  float v28=1.0 - v27;
  float v29=v24 * v28;
  float v30=L.z;
  float v31=v30 * v16;
  float v32=v17 - v16;
  float v33=lerp(0.0,1.0,smoothstep(0,1,((v32) - (0.0049999999))/((0.001) - (0.0049999999))));
  float v34=v33 * 0.92500001;
  float v35=1.0 - v34;
  float v36=v31 * v35;
  float3 v37=float3(v22,v29,v36);
  float v38=HVGrain(v37,11.0,3.0,0.5,2.0,0.38);
  float v39=lerp(0.0,1.0,smoothstep(0,1,((v38) - (0.28999999))/((0.69) - (0.28999999))));
  float3 v40=HVLocalVector(N);
  float v41=v40.x;
  float v42=v41 * v19;
  float v43=v40.y;
  float v44=v43 * v26;
  float v45=v42 + v44;
  float v46=v40.z;
  float v47=v46 * v33;
  float v48=v45 + v47;
  float v49=abs(v48);
  float v50=lerp(0.0,1.0,smoothstep(0,1,((v49) - (0.85000002))/((0.98000002) - (0.85000002))));
  float v51=1.0 - v50;
  float v52=v39 * v51;
  float v53=1.0 - v19;
  float v54=v11 * v11;
  float v55=v53 * v54;
  float v56=1.0 - v26;
  float v57=v24 * v24;
  float v58=v56 * v57;
  float v59=v55 + v58;
  float v60=1.0 - v33;
  float v61=v31 * v31;
  float v62=v60 * v61;
  float v63=v59 + v62;
  float v64=sqrt(max(0,v63));
  float v65=193.0 * v64;
  float v66=HVGrain(P,1.15,3.0,0.5,2.0,0.0);
  float v67=13.0 * v66;
  float v68=v65 + v67;
  float v69=sin(v68);
  float v70=0.5 * v69;
  float v71=0.5 + v70;
  float v72=v50 * v71;
  float v73=v52 + v72;
  float3 v74=lerp(pigment,(pigment*float3(0.57999998,0.57999998,0.57999998)),saturate(1.0));
  float3 v75=lerp(pigment,(pigment*float3(1.3200001,1.3200001,1.3200001)),saturate(1.0));
  float3 v76=lerp(v74,v75,saturate(v73));
  float3 v77=lerp(v76,(v76*float3(0.64999998,0.64999998,0.64999998)),saturate(v7));
  float v78=0.88 * 0.74000001;
  float v79=0.12 * roughness;
  float v80=v78 + v79;
  float v81=-0.22 * v7;
  float v82=v80 + v81;
  float v83=0.76999998 * v73;
  float v84=HVGrain(P,38.0,2.0,0.5,2.0,0.0);
  float v85=0.23 * v84;
  float v86=v83 + v85;
  float v87=v86*0.0046199998;
  pigment=v77;roughness=v82;relief=v87;
 }
#endif
#if defined(HV_OAK) || defined(HV_OAK_Z)
 // A|B4 - Oak Z
 [branch] if(_Finish.x==20.0){
  float v0=1.0 - i.masks.x;
  float v1=N.z;
  float v2=lerp(0.0,1.0,smoothstep(0,1,((v1) - (0.12))/((0.89999998) - (0.12))));
  float v3=0.75999999 * v2;
  float v4=0.23999999 + v3;
  float v5=v0 * v4;
  float v6=_HV_GlobalWetness * v5;
  float v7=v6 * 0.51999998;
  float v8=L.x;
  float3 v9=HVLocalVector(float3(1.0,0.0,0.0));
  float v10=length(v9);
  float v11=v8 * v10;
  float3 v12=HVLocalVector(float3(0.0,1.0,0.0));
  float v13=length(v12);
  float v14=max(v10,v13);
  float3 v15=HVLocalVector(float3(0.0,0.0,1.0));
  float v16=length(v15);
  float v17=max(v14,v16);
  float v18=v17 - v10;
  float v19=lerp(0.0,1.0,smoothstep(0,1,((v18) - (0.0049999999))/((0.001) - (0.0049999999))));
  float v20=v19 * 0.92500001;
  float v21=1.0 - v20;
  float v22=v11 * v21;
  float v23=L.y;
  float v24=v23 * v13;
  float v25=v17 - v13;
  float v26=lerp(0.0,1.0,smoothstep(0,1,((v25) - (0.0049999999))/((0.001) - (0.0049999999))));
  float v27=v26 * 0.92500001;
  float v28=1.0 - v27;
  float v29=v24 * v28;
  float v30=L.z;
  float v31=v30 * v16;
  float v32=v17 - v16;
  float v33=lerp(0.0,1.0,smoothstep(0,1,((v32) - (0.0049999999))/((0.001) - (0.0049999999))));
  float v34=v33 * 0.92500001;
  float v35=1.0 - v34;
  float v36=v31 * v35;
  float3 v37=float3(v22,v29,v36);
  float v38=HVGrain(v37,11.0,3.0,0.5,2.0,0.38);
  float v39=lerp(0.0,1.0,smoothstep(0,1,((v38) - (0.28999999))/((0.69) - (0.28999999))));
  float3 v40=HVLocalVector(N);
  float v41=v40.x;
  float v42=v41 * v19;
  float v43=v40.y;
  float v44=v43 * v26;
  float v45=v42 + v44;
  float v46=v40.z;
  float v47=v46 * v33;
  float v48=v45 + v47;
  float v49=abs(v48);
  float v50=lerp(0.0,1.0,smoothstep(0,1,((v49) - (0.85000002))/((0.98000002) - (0.85000002))));
  float v51=1.0 - v50;
  float v52=v39 * v51;
  float v53=1.0 - v19;
  float v54=v11 * v11;
  float v55=v53 * v54;
  float v56=1.0 - v26;
  float v57=v24 * v24;
  float v58=v56 * v57;
  float v59=v55 + v58;
  float v60=1.0 - v33;
  float v61=v31 * v31;
  float v62=v60 * v61;
  float v63=v59 + v62;
  float v64=sqrt(max(0,v63));
  float v65=193.0 * v64;
  float v66=HVGrain(P,1.15,3.0,0.5,2.0,0.0);
  float v67=13.0 * v66;
  float v68=v65 + v67;
  float v69=sin(v68);
  float v70=0.5 * v69;
  float v71=0.5 + v70;
  float v72=v50 * v71;
  float v73=v52 + v72;
  float3 v74=lerp(pigment,(pigment*float3(0.57999998,0.57999998,0.57999998)),saturate(1.0));
  float3 v75=lerp(pigment,(pigment*float3(1.3200001,1.3200001,1.3200001)),saturate(1.0));
  float3 v76=lerp(v74,v75,saturate(v73));
  float3 v77=lerp(v76,(v76*float3(0.64999998,0.64999998,0.64999998)),saturate(v7));
  float v78=0.88 * 0.74000001;
  float v79=0.12 * roughness;
  float v80=v78 + v79;
  float v81=-0.22 * v7;
  float v82=v80 + v81;
  float v83=0.76999998 * v73;
  float v84=HVGrain(P,38.0,2.0,0.5,2.0,0.0);
  float v85=0.23 * v84;
  float v86=v83 + v85;
  float v87=v86*0.0046199998;
  pigment=v77;roughness=v82;relief=v87;
 }
#endif
#if defined(HV_ROOF)
 // A|B4 - Pantile
 [branch] if(_Finish.x==21.0){
  float v0=1.0 - i.masks.x;
  float v1=N.z;
  float v2=lerp(0.0,1.0,smoothstep(0,1,((v1) - (0.12))/((0.89999998) - (0.12))));
  float v3=0.75999999 * v2;
  float v4=0.23999999 + v3;
  float v5=v0 * v4;
  float v6=_HV_GlobalWetness * v5;
  float v7=L.y;
  float v8=abs(v7);
  float3 v9=HVLocalVector(float3(0.0,1.0,0.0));
  float v10=length(v9);
  float v11=v8 * v10;
  float v12=v11 * 2.45;
  float v13=HVGrain(P,1.15,3.0,0.5,2.0,0.0);
  float v14=v13 * 0.082999997;
  float v15=v12 + v14;
  float v16=frac(v15);
  float v17=lerp(0.0,1.0,smoothstep(0,1,((v16) - (0.83999997))/((1.0) - (0.83999997))));
  float v18=L.x;
  float3 v19=HVLocalVector(float3(1.0,0.0,0.0));
  float v20=length(v19);
  float v21=v18 * v20;
  float v22=v21 * 16.110001;
  float v23=cos(v22);
  float v24=0.5 * v23;
  float v25=0.5 + v24;
  float v26=pow(max(0,v25),3.0999999);
  float v27=1.0 - v26;
  float v28=v17 * v27;
  float3 v29=lerp(pigment,(pigment*float3(0.77999997,0.77999997,0.77999997)),saturate(1.0));
  float3 v30=lerp(pigment,(pigment*float3(1.1799999,1.1799999,1.1799999)),saturate(1.0));
  float3 v31=lerp(v29,v30,saturate(v13));
  float3 v32=lerp(v31,(v31*float3(0.63,0.63,0.63)),saturate(v28));
  float3 v33=lerp(v32,(v32*float3(0.68000001,0.68000001,0.68000001)),saturate(v6));
  float v34=0.2 * v13;
  float v35=0.55000001 + v34;
  float v36=0.88 * v35;
  float v37=0.12 * roughness;
  float v38=v36 + v37;
  float v39=-0.22 * v6;
  float v40=v38 + v39;
  float v41=0.67000002 * v26;
  float v42=0.23999999 * v16;
  float v43=HVGrain(P,38.0,2.0,0.5,2.0,0.0);
  float v44=0.090000004 * v43;
  float v45=v42 + v44;
  float v46=v41 + v45;
  float v47=v46*0.019319999;
  pigment=v33;roughness=v40;relief=v47;
 }
#endif
#if defined(HV_ROOF)
 // A|B4 - Radial
 [branch] if(_Finish.x==22.0){
  float v0=1.0 - i.masks.x;
  float v1=N.z;
  float v2=lerp(0.0,1.0,smoothstep(0,1,((v1) - (0.12))/((0.89999998) - (0.12))));
  float v3=0.75999999 * v2;
  float v4=0.23999999 + v3;
  float v5=v0 * v4;
  float v6=_HV_GlobalWetness * v5;
  float3 v7=P * float3(3.3,3.3,0.38);
  float v8=HVGrain(v7,1.45,3.0,0.5,2.0,0.23999999);
  float v9=lerp(0.0,1.0,smoothstep(0,1,((v8) - (0.66000003))/((0.80000001) - (0.66000003))));
  float v10=0.16 * v9;
  float v11=lerp(0.0,1.0,smoothstep(0,1,((v8) - (0.47999999))/((0.72000003) - (0.47999999))));
  float v12=HVGrain(P,1.15,3.0,0.5,2.0,0.0);
  float v13=lerp(0.0,1.0,smoothstep(0,1,((v12) - (0.38))/((0.67000002) - (0.38))));
  float v14=v11 * v13;
  float3 v15=P * float3(1.0,1.0,0.51999998);
  float v16=HVGrain(v15,14.0,2.0,0.5,2.0,0.28999999);
  float3 v17=lerp(pigment,(pigment*float3(0.70999998,0.70999998,0.70999998)),saturate(1.0));
  float3 v18=lerp(pigment,(pigment*float3(1.21,1.21,1.21)),saturate(1.0));
  float3 v19=lerp(v17,v18,saturate(v12));
  float3 v20=lerp(v19,(v19*float3(0.79000002,0.79000002,0.79000002)),saturate(1.0));
  float3 v21=lerp(v19,(v19*float3(1.1799999,1.1799999,1.1799999)),saturate(1.0));
  float3 v22=lerp(v20,v21,saturate(v16));
  float3 v23=lerp(v22,(v22*float3(0.52999997,0.63999999,0.38999999)),saturate(v14));
  float3 v24=lerp(v23,float3(0.63999999,0.59500003,0.47499999),saturate(v10));
  float3 v25=lerp(v24,(v24*float3(0.64999998,0.64999998,0.64999998)),saturate(v6));
  float v26=-0.17 * v14;
  float v27=0.82999998 + v26;
  float v28=0.88 * v27;
  float v29=0.12 * roughness;
  float v30=v28 + v29;
  float v31=-0.22 * v6;
  float v32=v30 + v31;
  float v33=0.60000002 * v16;
  float v34=HVGrain(P,38.0,2.0,0.5,2.0,0.0);
  float v35=0.40000001 * v34;
  float v36=v33 + v35;
  float v37=v36*0.01176;
  pigment=v25;roughness=v32;relief=v37;
 }
#endif
#if defined(HV_ARCH_STONE)
 // A|B4 - Ruin
 [branch] if(_Finish.x==23.0){
  float v0=1.0 - i.masks.x;
  float v1=N.z;
  float v2=lerp(0.0,1.0,smoothstep(0,1,((v1) - (0.12))/((0.89999998) - (0.12))));
  float v3=0.75999999 * v2;
  float v4=0.23999999 + v3;
  float v5=v0 * v4;
  float v6=_HV_GlobalWetness * v5;
  float3 v7=P * float3(3.3,3.3,0.38);
  float v8=HVGrain(v7,1.45,3.0,0.5,2.0,0.23999999);
  float v9=lerp(0.0,1.0,smoothstep(0,1,((v8) - (0.47999999))/((0.69) - (0.47999999))));
  float v10=P.z;
  float v11=lerp(0.0,1.0,smoothstep(0,1,((v10) - (10.0))/((2.0) - (10.0))));
  float v12=v9 * v11;
  float3 v13=float3(HVGrain(P,3.2,3.0,0.5,2.0,0.0),HVGrain(P+11,3.2,3.0,0.5,2.0,0.0),HVGrain(P+23,3.2,3.0,0.5,2.0,0.0));
  float3 v14=v13 * float3(0.23999999,0.23999999,0.23999999);
  float3 v15=P + v14;
  float v17=1-HVFilteredEdge(v15*0.73000002,.001,.014,.957);
  float v18=HVGrain(P,6.0,4.0,0.5,2.0,0.37);
  float v19=lerp(0.0,1.0,smoothstep(0,1,((v18) - (0.31999999))/((0.52999997) - (0.31999999))));
  float v20=v17 * v19;
  float v21=HVGrain(P,1.15,3.0,0.5,2.0,0.0);
  float v22=0.66000003 * v21;
  float v23=0.34 * v18;
  float v24=v22 + v23;
  float v25=lerp(0.0,1.0,smoothstep(0,1,((v24) - (0.50999999))/((0.63) - (0.50999999))));
  float v26=0.83999997 * v25;
  float3 v27=lerp(pigment,(pigment*float3(0.73000002,0.73000002,0.73000002)),saturate(1.0));
  float3 v28=lerp(pigment,(pigment*float3(1.21,1.21,1.21)),saturate(1.0));
  float3 v29=lerp(v27,v28,saturate(v21));
  float v31=HVFilteredEdge(P*31.0,.015,.2,.508);
  float3 v32=lerp(float3(0.082999997,0.071999997,0.059999999),float3(0.37400001,0.31400001,0.236),saturate(v31));
  float3 v33=lerp(v29,v32,saturate(v26));
  float3 v34=lerp(v33,(v33*float3(0.28999999,0.28999999,0.28999999)),saturate(v20));
  float3 v35=lerp(v34,(v34*float3(0.47999999,0.56999999,0.34999999)),saturate(v12));
  float3 v36=lerp(v35,(v35*float3(0.64999998,0.64999998,0.64999998)),saturate(v6));
  float v37=0.88 * 0.88;
  float v38=0.12 * roughness;
  float v39=v37 + v38;
  float v40=-0.22 * v6;
  float v41=v39 + v40;
  float v42=HVGrain(P,38.0,2.0,0.5,2.0,0.0);
  float v43=0.22 * v42;
  float v44=1.0 - v25;
  float v45=0.55000001 * v44;
  float v46=v43 + v45;
  float v47=0.31999999 * v31;
  float v48=-0.47 * v20;
  float v49=v47 + v48;
  float v50=v46 + v49;
  float v51=v50*0.0054400003;
  pigment=v36;roughness=v41;relief=v51;
 }
#endif
#if defined(HV_METAL)
 // A|B4 - Rust
 [branch] if(_Finish.x==24.0){
  float v0=1.0 - i.masks.x;
  float v1=N.z;
  float v2=lerp(0.0,1.0,smoothstep(0,1,((v1) - (0.12))/((0.89999998) - (0.12))));
  float v3=0.75999999 * v2;
  float v4=0.23999999 + v3;
  float v5=v0 * v4;
  float v6=_HV_GlobalWetness * v5;
  float v7=HVGrain(P,7.0,3.0,0.5,2.0,0.36000001);
  float v8=lerp(0.0,1.0,smoothstep(0,1,((v7) - (0.50999999))/((0.74000001) - (0.50999999))));
  float v9=1.0 - v2;
  float v10=v8 * v9;
  float v11=v10 * 0.75;
  float3 v12=lerp(pigment,float3(0.44999999,0.162,0.057),saturate(v11));
  float3 v13=lerp(v12,(v12*float3(0.64999998,0.64999998,0.64999998)),saturate(v6));
  float v14=0.23 * v8;
  float v15=0.50999999 + v14;
  float v16=0.88 * v15;
  float v17=0.12 * roughness;
  float v18=v16 + v17;
  float v19=-0.22 * v6;
  float v20=v18 + v19;
  float v21=HVGrain(P,38.0,2.0,0.5,2.0,0.0);
  float v22=v21*0.0025199999;
  pigment=v13;roughness=v20;relief=v22;
 }
#endif
#if defined(HV_ROOF)
 // A|B4 - Slate
 [branch] if(_Finish.x==25.0){
  float v0=1.0 - i.masks.x;
  float v1=N.z;
  float v2=lerp(0.0,1.0,smoothstep(0,1,((v1) - (0.12))/((0.89999998) - (0.12))));
  float v3=0.75999999 * v2;
  float v4=0.23999999 + v3;
  float v5=v0 * v4;
  float v6=_HV_GlobalWetness * v5;
  float v7=HVGrain(P,1.15,3.0,0.5,2.0,0.0);
  float3 v8=lerp(pigment,(pigment*float3(0.77999997,0.77999997,0.77999997)),saturate(1.0));
  float3 v9=lerp(pigment,(pigment*float3(1.1799999,1.1799999,1.1799999)),saturate(1.0));
  float3 v10=lerp(v8,v9,saturate(v7));
  float3 v11=lerp(v10,(v10*float3(0.63,0.63,0.63)),saturate(0.0));
  float3 v12=lerp(v11,(v11*float3(0.68000001,0.68000001,0.68000001)),saturate(v6));
  float v13=0.2 * v7;
  float v14=0.55000001 + v13;
  float v15=0.88 * v14;
  float v16=0.12 * roughness;
  float v17=v15 + v16;
  float v18=-0.22 * v6;
  float v19=v17 + v18;
  float v20=HVGrain(P,38.0,2.0,0.5,2.0,0.0);
  float v21=v20*0.0050399999;
  pigment=v12;roughness=v19;relief=v21;
 }
#endif
#if defined(HV_ARCH_STONE)
 // A|B4 - Stone
 [branch] if(_Finish.x==26.0){
  float v0=1.0 - i.masks.x;
  float v1=N.z;
  float v2=lerp(0.0,1.0,smoothstep(0,1,((v1) - (0.12))/((0.89999998) - (0.12))));
  float v3=0.75999999 * v2;
  float v4=0.23999999 + v3;
  float v5=v0 * v4;
  float v6=_HV_GlobalWetness * v5;
  float3 v7=P * float3(3.3,3.3,0.38);
  float v8=HVGrain(v7,1.45,3.0,0.5,2.0,0.23999999);
  float v9=lerp(0.0,1.0,smoothstep(0,1,((v8) - (0.66000003))/((0.80000001) - (0.66000003))));
  float v10=0.16 * v9;
  float v11=lerp(0.0,1.0,smoothstep(0,1,((v8) - (0.47999999))/((0.72000003) - (0.47999999))));
  float v12=HVGrain(P,1.15,3.0,0.5,2.0,0.0);
  float v13=lerp(0.0,1.0,smoothstep(0,1,((v12) - (0.38))/((0.67000002) - (0.38))));
  float v14=v11 * v13;
  float3 v15=P * float3(1.0,1.0,0.51999998);
  float v16=HVGrain(v15,14.0,2.0,0.5,2.0,0.28999999);
  float3 v17=lerp(pigment,(pigment*float3(0.70999998,0.70999998,0.70999998)),saturate(1.0));
  float3 v18=lerp(pigment,(pigment*float3(1.21,1.21,1.21)),saturate(1.0));
  float3 v19=lerp(v17,v18,saturate(v12));
  float3 v20=lerp(v19,(v19*float3(0.79000002,0.79000002,0.79000002)),saturate(1.0));
  float3 v21=lerp(v19,(v19*float3(1.1799999,1.1799999,1.1799999)),saturate(1.0));
  float3 v22=lerp(v20,v21,saturate(v16));
  float3 v23=lerp(v22,(v22*float3(0.52999997,0.63999999,0.38999999)),saturate(v14));
  float3 v24=lerp(v23,float3(0.63999999,0.59500003,0.47499999),saturate(v10));
  float3 v25=lerp(v24,(v24*float3(0.64999998,0.64999998,0.64999998)),saturate(v6));
  float v26=0.88 * 0.76999998;
  float v27=0.12 * roughness;
  float v28=v26 + v27;
  float v29=-0.22 * v6;
  float v30=v28 + v29;
  float v31=0.60000002 * v16;
  float v32=HVGrain(P,38.0,2.0,0.5,2.0,0.0);
  float v33=0.40000001 * v32;
  float v34=v31 + v33;
  float v35=v34*0.0071400002;
  pigment=v25;roughness=v30;relief=v35;
 }
#endif
#if defined(HV_PLANTS)
 // A|B4 - Straw
 [branch] if(_Finish.x==27.0){
  float v0=1.0 - i.masks.x;
  float v1=N.z;
  float v2=lerp(0.0,1.0,smoothstep(0,1,((v1) - (0.12))/((0.89999998) - (0.12))));
  float v3=0.75999999 * v2;
  float v4=0.23999999 + v3;
  float v5=v0 * v4;
  float v6=_HV_GlobalWetness * v5;
  float v7=v6 * 0.81;
  float v8=dot(P,i.finishAxis.xyz);
  float3 v9=float3(v8,v8,v8);
  float3 v10=i.finishAxis.xyz * v9;
  float3 v11=P - v10;
  float3 v12=P * float3(0.075000003,0.075000003,0.075000003);
  float3 v13=v11 + v12;
  float v14=HVGrain(v13,36.0,3.0,0.5,2.0,0.38);
  float v15=lerp(0.0,1.0,smoothstep(0,1,((v14) - (0.28999999))/((0.69) - (0.28999999))));
  float3 v16=lerp(pigment,(pigment*float3(0.57999998,0.57999998,0.57999998)),saturate(1.0));
  float3 v17=lerp(pigment,(pigment*float3(1.3200001,1.3200001,1.3200001)),saturate(1.0));
  float3 v18=lerp(v16,v17,saturate(v15));
  float3 v19=lerp(v18,(v18*float3(0.50999999,0.50999999,0.50999999)),saturate(v7));
  float v20=0.88 * 0.85000002;
  float v21=0.12 * roughness;
  float v22=v20 + v21;
  float v23=-0.22 * v7;
  float v24=v22 + v23;
  float v25=0.76999998 * v15;
  float v26=HVGrain(P,38.0,2.0,0.5,2.0,0.0);
  float v27=0.23 * v26;
  float v28=v25 + v27;
  float v29=v28*0.0071400002;
  pigment=v19;roughness=v24;relief=v29;
 }
#endif
#if defined(HV_ROOF)
 // A|B4 - Tile
 [branch] if(_Finish.x==28.0){
  float v0=1.0 - i.masks.x;
  float v1=N.z;
  float v2=lerp(0.0,1.0,smoothstep(0,1,((v1) - (0.12))/((0.89999998) - (0.12))));
  float v3=0.75999999 * v2;
  float v4=0.23999999 + v3;
  float v5=v0 * v4;
  float v6=_HV_GlobalWetness * v5;
  float v7=P.y;
  float v8=v7 * 2.45;
  float v9=HVGrain(P,1.15,3.0,0.5,2.0,0.0);
  float v10=v9 * 0.082999997;
  float v11=v8 + v10;
  float v12=frac(v11);
  float v13=lerp(0.0,1.0,smoothstep(0,1,((v12) - (0.83999997))/((1.0) - (0.83999997))));
  float v14=P.x;
  float v15=v14 * 16.110001;
  float v16=cos(v15);
  float v17=0.5 * v16;
  float v18=0.5 + v17;
  float v19=pow(max(0,v18),3.0999999);
  float v20=1.0 - v19;
  float v21=v13 * v20;
  float3 v22=lerp(pigment,(pigment*float3(0.77999997,0.77999997,0.77999997)),saturate(1.0));
  float3 v23=lerp(pigment,(pigment*float3(1.1799999,1.1799999,1.1799999)),saturate(1.0));
  float3 v24=lerp(v22,v23,saturate(v9));
  float3 v25=lerp(v24,(v24*float3(0.63,0.63,0.63)),saturate(v21));
  float3 v26=lerp(v25,(v25*float3(0.68000001,0.68000001,0.68000001)),saturate(v6));
  float v27=0.2 * v9;
  float v28=0.55000001 + v27;
  float v29=0.88 * v28;
  float v30=0.12 * roughness;
  float v31=v29 + v30;
  float v32=-0.22 * v6;
  float v33=v31 + v32;
  float v34=0.67000002 * v19;
  float v35=0.23999999 * v12;
  float v36=HVGrain(P,38.0,2.0,0.5,2.0,0.0);
  float v37=0.090000004 * v36;
  float v38=v35 + v37;
  float v39=v34 + v38;
  float v40=v39*0.0050399999;
  pigment=v26;roughness=v33;relief=v40;
 }
#endif
#if defined(HV_OAK)
 // A|B4 - Wet oak
 [branch] if(_Finish.x==29.0){
  float v0=1.0 - i.masks.x;
  float v1=N.z;
  float v2=lerp(0.0,1.0,smoothstep(0,1,((v1) - (0.12))/((0.89999998) - (0.12))));
  float v3=0.75999999 * v2;
  float v4=0.23999999 + v3;
  float v5=v0 * v4;
  float v6=_HV_GlobalWetness * v5;
  float v7=P.z;
  float v8=lerp(0.0,1.0,smoothstep(0,1,((v7) - (8.1000004))/((4.3000002) - (8.1000004))));
  float v9=dot(P,i.finishAxis.xyz);
  float3 v10=float3(v9,v9,v9);
  float3 v11=i.finishAxis.xyz * v10;
  float3 v12=P - v11;
  float3 v13=P * float3(0.075000003,0.075000003,0.075000003);
  float3 v14=v12 + v13;
  float v15=HVGrain(v14,11.0,3.0,0.5,2.0,0.38);
  float v16=lerp(0.0,1.0,smoothstep(0,1,((v15) - (0.28999999))/((0.69) - (0.28999999))));
  float3 v17=lerp(pigment,(pigment*float3(0.57999998,0.57999998,0.57999998)),saturate(1.0));
  float3 v18=lerp(pigment,(pigment*float3(1.3200001,1.3200001,1.3200001)),saturate(1.0));
  float3 v19=lerp(v17,v18,saturate(v16));
  float3 v20=lerp(v19,(v19*float3(0.68000001,0.68000001,0.68000001)),saturate(v8));
  float3 v21=lerp(v20,(v20*float3(0.64999998,0.64999998,0.64999998)),saturate(v6));
  float v22=-0.25 * v8;
  float v23=0.70999998 + v22;
  float v24=0.88 * v23;
  float v25=0.12 * roughness;
  float v26=v24 + v25;
  float v27=-0.22 * v6;
  float v28=v26 + v27;
  float v29=0.76999998 * v16;
  float v30=HVGrain(P,38.0,2.0,0.5,2.0,0.0);
  float v31=0.23 * v30;
  float v32=v29 + v31;
  float v33=v32*0.0046199998;
  pigment=v21;roughness=v28;relief=v33;
 }
#endif
#if defined(HV_PLANTS) || defined(HV_FIBRE)
 // A|B41 - Bark grain
 [branch] if(_Finish.x==30.0){
  float v0=1.0 - i.masks.x;
  float v1=N.z;
  float v2=lerp(0.0,1.0,smoothstep(0,1,((v1) - (0.12))/((0.89999998) - (0.12))));
  float v3=0.75999999 * v2;
  float v4=0.23999999 + v3;
  float v5=v0 * v4;
  float v6=_HV_GlobalWetness * v5;
  float v7=P.z;
  float v8=lerp(0.0,1.0,smoothstep(0,1,((v7) - (6.8000002))/((3.3) - (6.8000002))));
  float v9=HVGrain(P,1.15,3.0,0.5,2.0,0.0);
  float v10=lerp(0.0,1.0,smoothstep(0,1,((v9) - (0.49000001))/((0.69999999) - (0.49000001))));
  float v11=0.68000001 * v2;
  float v12=0.22 + v11;
  float v13=v10 * v12;
  float v14=HVGrain(i.finishData.xyz,3.55,3.0,0.5,2.0,0.38);
  float v15=lerp(0.0,1.0,smoothstep(0,1,((v14) - (0.28999999))/((0.69) - (0.28999999))));
  float3 v16=lerp(pigment,(pigment*float3(0.57999998,0.57999998,0.57999998)),saturate(1.0));
  float3 v17=lerp(pigment,(pigment*float3(1.3200001,1.3200001,1.3200001)),saturate(1.0));
  float3 v18=lerp(v16,v17,saturate(v15));
  float3 v19=lerp(v18,(v18*float3(0.57999998,0.74000001,0.38999999)),saturate(v13));
  float3 v20=lerp(v19,(v19*float3(0.67000002,0.67000002,0.67000002)),saturate(v8));
  float3 v21=lerp(v20,(v20*float3(0.64999998,0.64999998,0.64999998)),saturate(v6));
  float v22=0.88 * 0.86000001;
  float v23=0.12 * roughness;
  float v24=v22 + v23;
  float v25=-0.22 * v6;
  float v26=v24 + v25;
  float v27=0.76999998 * v15;
  float v28=HVGrain(P,38.0,2.0,0.5,2.0,0.0);
  float v29=0.23 * v28;
  float v30=v27 + v29;
  float v31=v30*0.028979998;
  pigment=v21;roughness=v26;relief=v31;
 }
#endif
 HVRelief(i.world,n,relief);
 roughness=clamp(roughness,.035,1);pigment=max(0,pigment);
}
