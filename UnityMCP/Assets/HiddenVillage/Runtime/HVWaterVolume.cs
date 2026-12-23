using System;
using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace HiddenVillage {
 // E4 bathymetry. Sparse 64 metre tiles, three samples per metre. Each column
 // contains surface and solid bed in centimetres, biased by 32768. Zero is dry.
 public sealed class HVWaterVolume : IDisposable {
  const int Width=34, Height=30, Size=192;
  readonly byte[] tiles=new byte[2*Width*Height];
  readonly byte[][] columns,channels;
  readonly int[] bins,offsets,faces;
  readonly float[] vertices;
  readonly Texture2D lookup;
  readonly Texture2DArray atlas;

  public HVWaterVolume(){
   var resource=Resources.Load<TextAsset>("HVWater");
   using var stream=new MemoryStream(resource.bytes);
   using var reader=new BinaryReader(new DeflateStream(stream,CompressionMode.Decompress));
   int n=reader.ReadInt32();
   // E1 channels include aqueducts above the river. Keep both layers at the same XZ.
   using var extra=new BinaryReader(new DeflateStream(new MemoryStream(Resources.Load<TextAsset>("HVWaterChannels").bytes),CompressionMode.Decompress));
   int triangles=extra.ReadInt32(),blocks=extra.ReadInt32(),indices=extra.ReadInt32();
   void Read(Array dest){
    int size=Buffer.ByteLength(dest);
    Buffer.BlockCopy(extra.ReadBytes(size),0,dest,0,size);
   }
   Read(vertices=new float[triangles*9]);
   Read(bins=new int[blocks]);
   Read(offsets=new int[blocks+1]);
   Read(faces=new int[indices]);
   int m=extra.ReadInt32();
   columns=new byte[n][];channels=new byte[m][];
   atlas=new Texture2DArray(Size,Size,n+m,TextureFormat.RGBA32,false,true){filterMode=FilterMode.Point};
   for(int i=0;i<n+m;i++){
    var source=i<n?reader:extra;
    int x=source.ReadInt32(),z=source.ReadInt32();
    tiles[2*(z*Width+x)+(i<n?0:1)]=(byte)(i<n?i+1:i-n+1);
    var bytes=source.ReadBytes(Size*Size*4);
    if(i<n)columns[i]=bytes;else channels[i-n]=bytes;
    atlas.SetPixelData(bytes,0,i);
   }
   atlas.Apply(false,true);
   lookup=new Texture2D(Width,Height,TextureFormat.RG16,false,true){filterMode=FilterMode.Point};
   lookup.LoadRawTextureData(tiles);lookup.Apply(false,true);
   Shader.SetGlobalFloat("_HV_WaterNaturalCount",n);
   Shader.SetGlobalTexture("_HV_WaterIndex",lookup);
   Shader.SetGlobalTexture("_HV_WaterColumns",atlas);
  }

  public bool Sample(Vector3 point,out float surface,out float bed)=>Column(point,false,out surface,out bed);
  // Worker-side vegetation filtering must not raycast. Use the matching bed on
  // each layer, so a bridge or a high aqueduct cannot erase a garden beneath it.
  internal bool Drowned(Vector3 root){
   for(int j=0;j<2;j++){
    if(!Column(root,j==1,out float surface,out float bed))continue;
    if(surface>bed+.015f&&root.y<surface-.03f&&(j==0||root.y>=bed-.32f))return true;
   }
   return false;
  }
  bool Column(Vector3 point,bool upper,out float surface,out float bed){
   surface=bed=0;
   int x=Mathf.FloorToInt((point.x+1152)*3),z=Mathf.FloorToInt((point.z+896)*3);
   if(x<0||z<0||x>=Size*Width||z>=Size*Height)return false;
   int slice=tiles[2*(z/Size*Width+x/Size)+(upper?1:0)];
   if(slice==0)return false;
   var data=(upper?channels:columns)[slice-1];int j=4*(z%Size*Size+x%Size);
   int h=data[j]+256*data[j+1];
   if(h==0)return false;
   surface=(h-32768)*.01f;
   int bottom=data[j+2]+256*data[j+3];
   bed=bottom==0&&upper?surface-.24f:(bottom-32768)*.01f;
   return true;
  }

  // Each 2 m bin references exact horizontal E1 triangles. Never infer wet ground
  // from a bounding rectangle or from the water beneath a dry bridge.
  public bool SampleWaterInteraction(Vector3 worldPos,out float surfaceY,out float bedY){
   bool natural=Sample(worldPos,out surfaceY,out bedY)&&surfaceY-bedY>=.015f;
   if(worldPos.x> -255&&worldPos.x< -250&&worldPos.z>603&&worldPos.z<608&&HVWorldStreamer.Active&&HVWorldStreamer.Active.GameplayAnchor!=null){
    var local=Quaternion.Inverse(HVStonework.Facing)*(worldPos-HVStonework.Landing);
    local.y=-8;
    for(int i=0;i<6;i++){
     var step=HVStonework.Tread(i);
     if(!step.Contains(local))continue;
     surfaceY=-5.4f;bedY=step.max.y;
     return surfaceY>bedY+.015f;
    }
   }
   if(natural&&Mathf.Abs(worldPos.y-surfaceY)<1.8f&&surfaceY-bedY>1.9f)return true;
   int x=Mathf.FloorToInt((worldPos.x+1152)*.5f),z=Mathf.FloorToInt((worldPos.z+896)*.5f);
   if(x<0||z<0||x>=1088||z>=960)return false;
   int bin=Array.BinarySearch(bins,z*1088+x);
   if(bin<0)return natural;
   float closest=float.MaxValue,level=0;
   for(int k=offsets[bin];k<offsets[bin+1];k++){
    int j=faces[k]*9;
    float ax=vertices[j],az=vertices[j+2],dx=worldPos.x-ax,dz=worldPos.z-az;
    float ux=vertices[j+3]-ax,uz=vertices[j+5]-az,vx=vertices[j+6]-ax,vz=vertices[j+8]-az;
    float det=ux*vz-uz*vx;
    if(Mathf.Abs(det)<1e-8f)continue;
    float u=(dx*vz-dz*vx)/det,v=(dz*ux-dx*uz)/det;
    if(u<-.00001f||v<-.00001f||u+v>1.00001f)continue;
    float h=vertices[j+1]*(1-u-v)+vertices[j+4]*u+vertices[j+7]*v;
    float gap=Mathf.Abs(worldPos.y-h);
    if(gap<closest){level=h;closest=gap;}
   }
   if(closest==float.MaxValue)return natural&&surfaceY-bedY>1.03f;
   if(natural&&Mathf.Abs(level-surfaceY)<.045f){
    surfaceY=level;
    return surfaceY-bedY>=.015f;
   }
   if(natural&&(Mathf.Abs(level-surfaceY)<.55f||Mathf.Abs(worldPos.y-surfaceY)<closest))return true;
   var origin=new Vector3(worldPos.x,level+.014f,worldPos.z);
   if(!Physics.Raycast(origin,Vector3.down,out var floor,40,1792,QueryTriggerInteraction.Ignore))return natural;
   surfaceY=level;bedY=floor.point.y;
   return surfaceY-bedY>=.015f;
  }

  public void SetEye(Vector3 eye){
   float depth=SampleWaterInteraction(eye,out float level,out float bed)&&eye.y>=bed-.12f ? Mathf.Max(0,level-eye.y) : 0;
   Shader.SetGlobalVector("_HV_Immersion",new Vector4(level,depth,Mathf.Clamp01(depth*6),0));
  }

  public void Dispose(){
   Shader.SetGlobalVector("_HV_Immersion",Vector4.zero);
   Shader.SetGlobalTexture("_HV_WaterIndex",null);Shader.SetGlobalTexture("_HV_WaterColumns",null);
   UnityEngine.Object.Destroy(lookup);UnityEngine.Object.Destroy(atlas);
  }
 }
}
