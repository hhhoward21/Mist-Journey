TEXTURE2D(_HV_WaterIndex);
TEXTURE2D_ARRAY(_HV_WaterColumns);
float _HV_WaterNaturalCount;
float2 HVColumnAt(uint2 cell,int slice){
 float4 bytes=round(LOAD_TEXTURE2D_ARRAY(_HV_WaterColumns,cell%192u,slice)*255);
 return (bytes.xz+256*bytes.yw-32768)*.01;
}
// Same centimetre units and layer selection as HVWaterVolume.
float2 HVColumn(float2 world,float level){
 int2 p=(int2)floor((world+float2(1152,896))*3);
 if(any(p<0)||any(p>=int2(6528,5760)))return -400;
 uint2 cell=(uint2)p;
 int2 tiles=(int2)round(LOAD_TEXTURE2D(_HV_WaterIndex,cell/192u).rg*255);
 float2 natural=-400;
 if(tiles.x>0)natural=HVColumnAt(cell,tiles.x-1);
 if(tiles.y>0&&abs(level-natural.x)>.044){
  float2 upper=HVColumnAt(cell,(int)_HV_WaterNaturalCount+tiles.y-1);
  if(upper.x>upper.y+.015&&abs(upper.x-natural.x)>.55&&abs(upper.x-level)<abs(natural.x-level))return upper;
 }
 return natural;
}
float2 HVColumn(float2 world){return HVColumn(world,-5.4);}

// Angular jitter at the end of a jet moves the spray, crown and pressure waves together.
float2 HVJetLanding(float2 axis,float t){
 float seed=dot(axis,float2(5,3));
 return axis*(.092*cos(2.1*t-seed))+float2(-axis.y,axis.x)*(.129*sin(2.6*t+seed));
}
