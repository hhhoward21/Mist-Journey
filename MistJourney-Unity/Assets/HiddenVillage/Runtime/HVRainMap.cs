using System;
using System.IO;
using System.Collections.Generic;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
namespace HiddenVillage {
 // The HV44 mesh is rain-only. Its projection preserves the first hit along
 // the authored rain direction without adding geometry to player physics.
 public sealed class HVRainMap {
  public sealed class Tile {
   public readonly int x,z;
   readonly int[] bins=new int[128*128+1];
   readonly int[] faces;
   readonly float[] vertices;
   public Tile(byte[] raw,int x,int z,int n,string sha){
    HVIO.Check(raw.Length==1044L+36L*n&&BitConverter.ToInt32(raw,0)==0x31525648&&
      BitConverter.ToInt32(raw,4)==x&&BitConverter.ToInt32(raw,8)==z&&BitConverter.ToInt32(raw,12)==n&&
      HVIO.Hash(raw)==sha,"Invalid HV44 tile "+x+"_"+z);
    this.x=x;this.z=z;
    var offsets=new int[257];
    Buffer.BlockCopy(raw,16,offsets,0,1028);vertices=new float[9*n];Buffer.BlockCopy(raw,1044,vertices,0,n*36);
    HVIO.Check(offsets[0]==0&&offsets[256]==n,"HV44 bin range");
    for(int i=0;i<256;i++)HVIO.Check(offsets[i+1]>=offsets[i],"Unsorted HV44 bins");
    // Build one-metre sub-bins off the main thread. Candidate bounds only:
    // the original barycentric test still decides each impact, including eaves.
    int[] indices=null;
    for(int pass=0;pass<2;pass++){
     for(int cell=0;cell<256;cell++){
      int left=(cell>>4)*8,bottom=(cell&15)*8;
      for(int j=offsets[cell]*9;j<offsets[cell+1]*9;j+=9){
       float ax=vertices[j],bx=vertices[j+3],cx=vertices[j+6];
       float az=vertices[j+2],bz=vertices[j+5],cz=vertices[j+8];
       int a=Math.Max(left,(int)Math.Floor(Math.Min(ax,Math.Min(bx,cx))-.003)-128*x);
       int b=Math.Min(left+7,(int)Math.Floor(Math.Max(ax,Math.Max(bx,cx))+.003)-128*x);
       int c=Math.Max(bottom,(int)Math.Floor(Math.Min(az,Math.Min(bz,cz))-.003)-128*z);
       int d=Math.Min(bottom+7,(int)Math.Floor(Math.Max(az,Math.Max(bz,cz))+.003)-128*z);
       for(int u=a;u<=b;u++)for(int v=c;v<=d;v++){
        int bin=u*128+v;
        if(pass==0)bins[bin]++;else indices[--bins[bin]]=j;
       }
      }
     }
     if(pass==0){
      for(int i=1;i<bins.Length;i++)bins[i]+=bins[i-1];
      indices=new int[bins[bins.Length-1]];
     }
    }
    faces=indices;
   }
   public float First(float px,float pz){
    int col=(int)Math.Floor(px)-128*x,row=(int)Math.Floor(pz)-128*z;
    if((uint)col>=128||(uint)row>=128)return float.NegativeInfinity;
    int bin=128*col+row;float best=float.NegativeInfinity;
    var a=vertices;int end=bins[bin+1];
    for(int i=bins[bin];i<end;i++){
     int j=faces[i];
     float ax=a[j],az=a[j+2],bx=a[j+3]-ax,bz=a[j+5]-az,cx=a[j+6]-ax,cz=a[j+8]-az;
     float det=bx*cz-bz*cx;
     if(det<1e-10f&&det>-1e-10f)continue;
     float dx=px-ax,dz=pz-az;
     float u=(dx*cz-dz*cx)/det;
     if(u<-.00001f||u>1.00001f)continue;
     float v=(bx*dz-bz*dx)/det;
     if(v<-.00001f||u+v>1.00001f)continue;
     float ay=a[j+1];float y=ay+u*(a[j+4]-ay)+v*(a[j+7]-ay);
     if(y>best)best=y;
    }
    return best;
   }
  }
  readonly string root;
  readonly JObject cells;
  readonly Dictionary<(int,int),Tile> loaded=new Dictionary<(int,int),Tile>();
  readonly List<(int,int)> discard=new List<(int,int)>();
  Task<Tile> pending;
  public readonly float dx,dz;
  public int CachedCount=>loaded.Count;
  public HVRainMap(string world,float windX,float windZ){
   root=Path.Combine(world,"WeatherTiles");
   var data=HVIO.Json(Path.Combine(root,"Rain.json"));cells=(JObject)data["cells"];
   dx=(float)data["dx"];dz=(float)data["dz"];
   HVIO.Check(cells.Count==195&&(int)data["triangles"]==2772528&&
     Math.Abs(dx-windX)<1e-6&&Math.Abs(dz-windZ)<1e-6,"HV44 source direction or manifest changed");
  }
  public static void ValidatePayload(string world){
   string folder=Path.Combine(world,"WeatherTiles");
   foreach(string name in new[]{"Rain","Meadow"}){
    var item=HVIO.Json(Path.Combine(folder,name+".json"));
    var parts=(JObject)item["cells"];
    long count=0;
    HVIO.Check(parts.Count==195&&(int)item["format"]==1,"Weather tile manifest "+name);
    foreach(var p in parts.Properties()){
     string path=HVIO.PathIn(folder,p.Name+(name=="Rain"?".hvrain":".hvgrass"));
     long n=(long)p.Value["count"];count+=n;
     HVIO.Check(new FileInfo(path).Length==(name=="Rain"?1044L+36*n:16L+32*n)&&
       HVIO.FileHash(path)==(string)p.Value["sha256"],"Bad "+name+" tile "+p.Name);
    }
    HVIO.Check(count==(long)item[name=="Rain"?"refs":"count"]&&count>0,"Bad point count "+name);
   }
  }
  public void Update(float x,float y,float z,bool wet){
   if(pending!=null&&pending.IsCompleted){
    var done=pending;pending=null;var t=done.GetAwaiter().GetResult();loaded[(t.x,t.z)]=t;
   }
   if(!wet){loaded.Clear();return;}
   double px=x+dx*y,pz=z+dz*y;
   int x0=(int)Math.Floor((px-32)/128),x1=(int)Math.Floor((px+32)/128);
   int z0=(int)Math.Floor((pz-32)/128),z1=(int)Math.Floor((pz+32)/128);
   discard.Clear();
   foreach(var key in loaded.Keys)
    if(key.Item1<x0||key.Item1>x1||key.Item2<z0||key.Item2>z1)discard.Add(key);
   foreach(var key in discard)loaded.Remove(key);
   if(pending!=null)return;
   for(int i=x0;i<=x1;i++)for(int j=z0;j<=z1;j++){
    if(loaded.ContainsKey((i,j)))continue;
    string key=i+"_"+j;var info=cells[key];if(info==null)continue;
    int tx=i,tz=j,n=(int)info["count"];string hash=(string)info["sha256"];
    pending=Task.Run(()=>new Tile(HVIO.Read(Path.Combine(root,key+".hvrain")),tx,tz,n,hash));
    return;
   }
  }
  public bool Ready(float x,float y,float z){
   // Only skip fallback raycasts once all nearby source cells have arrived.
   double px=x+dx*y,pz=z+dz*y;
   for(int i=(int)Math.Floor((px-22)/128);i<=(int)Math.Floor((px+22)/128);i++)
    for(int j=(int)Math.Floor((pz-22)/128);j<=(int)Math.Floor((pz+22)/128);j++)
     if(!loaded.ContainsKey((i,j)))return false;
   return true;
  }
  public bool First(float x,float y,float z,out float height){
   float px=x+y*dx,pz=z+y*dz;
   var key=((int)Math.Floor(px/128d),(int)Math.Floor(pz/128d));
   height=float.NegativeInfinity;
   if(!loaded.TryGetValue(key,out var t))return false;
   height=t.First(px,pz);return true;
  }
 }
}
