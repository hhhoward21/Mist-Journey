using System;
using System.IO;
using System.IO.Compression;
using System.Threading;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
namespace HiddenVillage {
 // The source is a SHA-pinned, non-interlaced RGBA8 clearance map. Rows remain in PNG order.
 public sealed class HVMeadowData {
  public struct Root {
   public float x,y,z,turn,amount,random;public int kind,host;
  }
  public sealed class Patch {
   public readonly List<Root> roots=new List<Root>();
   public int tried,rejected;public float minY=float.MaxValue,maxY=float.MinValue;
  }
  public readonly string[][] models=new string[8][];
  public readonly List<int> ids=new List<int>();
  readonly HVBundle bundle;readonly byte[] mask;
  readonly double u0,v0,du,dv;
  public readonly Dictionary<string,List<string>> files=new Dictionary<string,List<string>>();
  const int W=4096;
  static int Big(byte[] b,int p)=>(b[p]<<24)|(b[p+1]<<16)|(b[p+2]<<8)|b[p+3];
  static int Paeth(int a,int b,int c){
   int x=Math.Abs(b-c),y=Math.Abs(a-c),z=Math.Abs(a+b-2*c);return x<=y&&x<=z?a:y<=z?b:c;
  }
  static byte[] Decode(byte[] data,CancellationToken token){
   HVIO.Check(Big(data,16)==W&&Big(data,20)==W&&data[24]==8&&data[25]==6&&data[28]==0,"Expected 4096 RGBA8 grass mask");
   var pixels=new byte[W*W];var prev=new byte[W*4+4];var row=new byte[prev.Length];
   using(var stream=new MemoryStream()){
    for(int j=8;j+12<=data.Length;){
     int n=Big(data,j);HVIO.Check(n>=0&&j+12L+n<=data.Length,"Invalid PNG chunk");
     if(Big(data,j+4)==0x49444154)stream.Write(data,j+8,n);j+=12+n;
    }
    stream.Position=2;
    using(var z=new DeflateStream(stream,CompressionMode.Decompress)){
     for(int y=0;y<W;y++){
      token.ThrowIfCancellationRequested();int filter=z.ReadByte();HVIO.Check(filter>=0&&filter<=4,"Invalid row");
      for(int p=4;p<row.Length;){int n=z.Read(row,p,row.Length-p);if(n<=0)throw new EndOfStreamException();p+=n;}
      for(int x=4;x<row.Length;x++){
       int a=row[x-4],b=prev[x],c=prev[x-4];
       int predict=filter==0?0:filter==1?a:filter==2?b:filter==3?(a+b)/2:Paeth(a,b,c);
       row[x]=unchecked((byte)(row[x]+predict));
      }
      for(int j=0;j<W;j++)pixels[y*W+j]=row[j*4+4];
      var old=prev;prev=row;row=old;
     }
    }
   }return pixels;
  }
  public string MaskDigest()=>HVIO.Hash(mask);
  public HVMeadowData(HVBundle b,CancellationToken token){
   bundle=b;var src=HVIO.Json(Path.Combine(b.root,"E2/Streaming/Grass_System_Data.json"));
   var m=src["mask"];var raw=HVIO.Read(HVIO.PathIn(b.root,(string)m["file"]));
   HVIO.Check(HVIO.Hash(raw)==(string)m["sha256"]&&(string)m["space"]=="Non-Color","Bad grass mask");
   mask=Decode(raw,token);var bounds=src["maskBoundsBlenderXY"];
   u0=(double)bounds[0][0];v0=(double)bounds[0][1];du=W/((double)bounds[1][0]-u0);dv=W/((double)bounds[1][1]-v0);
   int ix=0;
   foreach(var p in ((JObject)src["prototypes"]).Properties()){
    string id=(string)p.Value;var model=b.table["models"].Single(v=>(string)v["id"]==id);
    ids.Add(int.Parse(id.Substring(1)));models[ix++]=model["paths"].Values<string>().ToArray();
   }
   HVIO.Check(ix==8&&ids.SequenceEqual(Enumerable.Range(1894,8)),"Unexpected tuft selection");
   foreach(var p in b.route.Properties()){
    string id=(string)p.Value["source"],layer=(string)p.Value["layer"];
    if(!((id=="O0987"||id=="O0687")&&layer=="Near"||id=="O1430"&&layer=="SystemCarrier"))continue;
    string k=(string)p.Value["cell"];if(!files.ContainsKey(k))files[k]=new List<string>();files[k].Add(p.Name);
   }
   foreach(var tile in ((JObject)b.table["cells"]).Properties())if(!files.ContainsKey(tile.Name))files.Add(tile.Name,new List<string>());
   HVIO.Check(files["-3_4"].Count==0&&files.Count==195&&files.Values.Sum(x=>x.Count)==203,"Missing scatter surface");
  }
  int Read(double u,double v){
   int x=(int)Math.Floor(u),y=(int)Math.Floor(v);
   return x<0||x>=W||y<0||y>=W?0:mask[(W-1-y)*W+x];
  }
  public float Clearance(double x,double z){
   double u=(-x-u0)*du,v=(-z-v0)*dv;int val=255;
   for(int j=-1;j<=1;j+=2)for(int k=-1;k<=1;k+=2){
    val=Math.Min(val,Read(u+.001*j,v+.001*k));
    val=Math.Min(val,Read(u+.23*du*j,v+.23*dv*k));
   }
   return val/255f;
  }
  public static uint Mix(uint x){unchecked{x^=x>>16;x*=0x7feb352d;x^=x>>15;x*=0x846ca68b;return x^(x>>16);}}
  static float Rand(uint x)=>(Mix(x)>>8)*(1f/16777216f);
  public static float MainScale(float d){
   float t=Math.Max(0,Math.Min(1,(d-42)/164));return (1.13f-1.095f*t)*Math.Max(0,Math.Min(1,(220-d)/14));
  }
  public static float DetailScale(float d)=>Math.Max(0,Math.Min(1,(38-d)/21));
  public Patch Generate(string key,CancellationToken token){
   token.ThrowIfCancellationRequested();var patch=new Patch();var fields=key.Split('_');int left=-128*(int.Parse(fields[0])+1),bottom=-128*(int.Parse(fields[1])+1);
   var grid=new Root[16384];var eligible=new bool[grid.Length];
   for(int j=0;j<grid.Length;j++){
    int x=left+(j&127),z=bottom+(j>>7);uint h=Mix(unchecked((uint)x*73856093u^(uint)z*19349663u));
    float px=x+.06f+.88f*Rand(h),pz=z+.06f+.88f*Rand(h+1),clear=Clearance(px,pz);
    patch.tried++;
    if(clear<.02f||Rand(h+2)>clear){patch.rejected++;continue;}
    eligible[j]=true;grid[j]=new Root{x=px,y=float.NegativeInfinity,z=pz,turn=Rand(h+3)*360,amount=.77f+Rand(h+4)*.45f,random=Rand(h+5),kind=(int)(h%4)};
   }
   foreach(string file in files[key]){
    token.ThrowIfCancellationRequested();var g=bundle.Model(file,token);var p=g.attributes["POSITION"].data;var t=g.translation;
    int src=int.Parse(((string)bundle.route[file]["source"]).Substring(1));
    foreach(var draw in g.draws)for(int j=0;j<draw.indices.Length;j+=3){
     if((j&1023)==0)token.ThrowIfCancellationRequested();
     int a=3*draw.indices[j],b=3*draw.indices[j+1],c=3*draw.indices[j+2];
     double ax=(double)p[a]+t[0],az=(double)p[a+2]+t[2];
     double bx=p[b]-p[a],bz=p[b+2]-p[a+2],cx=p[c]-p[a],cz=p[c+2]-p[a+2],by=p[b+1]-p[a+1],cy=p[c+1]-p[a+1];
     double det=bx*cz-bz*cx,nx=by*cz-bz*cy,nz=bx*cy-by*cx;
     if(Math.Abs(det)<1e-9||det*det<.89*(nx*nx+nz*nz))continue;
     int x0=Math.Max(0,(int)Math.Floor(ax+Math.Min(0,Math.Min(bx,cx))-left));
     int x1=Math.Min(127,(int)Math.Floor(ax+Math.Max(0,Math.Max(bx,cx))-left));
     int z0=Math.Max(0,(int)Math.Floor(az+Math.Min(0,Math.Min(bz,cz))-bottom));
     int z1=Math.Min(127,(int)Math.Floor(az+Math.Max(0,Math.Max(bz,cz))-bottom));
     for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){
      int i=z*128+x;if(!eligible[i])continue;
      double dx=grid[i].x-ax,dz=grid[i].z-az,u=(dx*cz-dz*cx)/det,v=(bx*dz-bz*dx)/det;
      if(u<0||v<0||u+v>1)continue;
      float y=(float)(p[a+1]+t[1]+u*by+v*cy);
      if(y>grid[i].y){grid[i].y=y;grid[i].host=src;}
     }
    }
   }
   for(int j=0;j<grid.Length;j++)if(eligible[j]&&grid[j].host!=0){
    var root=grid[j];patch.roots.Add(root);patch.minY=Math.Min(patch.minY,root.y);patch.maxY=Math.Max(patch.maxY,root.y);
   }
   return patch;
  }
 }
}
