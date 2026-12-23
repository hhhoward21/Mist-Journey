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
   public float x,y,z,turn,sin,cos,amount,random,edge,detail;public int kind,host;
  }
  public sealed class Patch {
   public readonly List<Root> roots;
   public Patch(int capacity=0){roots=new List<Root>(capacity);}
   public readonly int[] start=new int[65];
   public int tried,rejected,x,z;public float minY=float.MaxValue,maxY=float.MinValue;
  }
  public readonly string[][] models=new string[8][];
  public readonly List<int> ids=new List<int>();
  readonly HVBundle bundle;readonly byte[] mask;readonly JObject authored;
  readonly double u0,v0,du,dv;
  public readonly Dictionary<string,List<string>> files=new Dictionary<string,List<string>>();
  readonly Dictionary<(int x,int z),string> keys=new Dictionary<(int,int),string>();
  public string TileKey(int x,int z)=>keys.TryGetValue((x,z),out var name)?name:null;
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
  byte[] clearance;
  byte[] ClearanceMap=>clearance??(clearance=Decode(mask,CancellationToken.None));
  public string MaskDigest()=>HVIO.Hash(ClearanceMap);
  readonly byte[] banks;
  readonly Dictionary<string,(int first,int end,int limit)> margins=new Dictionary<string,(int,int,int)>();
  public HVMeadowData(HVBundle b,CancellationToken token,byte[] supplemental=null){
   banks=supplemental;
   for(int p=0;banks!=null&&p<banks.Length;){
    string tile=BitConverter.ToInt32(banks,p)+"_"+BitConverter.ToInt32(banks,p+4);
    int end=p+16+16*BitConverter.ToInt32(banks,p+8);
    int limit=end+4*BitConverter.ToInt32(banks,p+12);
    HVIO.Check(end>=p+16&&limit>=end&&limit<=banks.Length,"Bad bank meadow "+tile);
    margins.Add(tile,(p+16,end,limit));p=limit;
   }
   bundle=b;var src=HVIO.Json(Path.Combine(b.root,"E2/Streaming/Grass_System_Data.json"));
   var m=src["mask"];var raw=HVIO.Read(HVIO.PathIn(b.root,(string)m["file"]));
   HVIO.Check(HVIO.Hash(raw)==(string)m["sha256"]&&(string)m["space"]=="Non-Color","Bad grass mask");
   // CPU clearance is needed by validation only. Live masks are baked into the source points.
   mask=raw;authored=(JObject)HVIO.Json(Path.Combine(b.root,"WeatherTiles","Meadow.json"))["cells"];
   HVIO.Check(authored.Count==195,"Meadow tile index incomplete");var bounds=src["maskBoundsBlenderXY"];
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
   foreach(string key in files.Keys){
    var pair=key.Split('_');keys.Add((int.Parse(pair[0]),int.Parse(pair[1])),key);
   }
   HVIO.Check(files["-3_4"].Count==0&&files.Count==195&&files.Values.Sum(x=>x.Count)==203,"Missing scatter surface");
  }
  int Read(double u,double v){
   int x=(int)Math.Floor(u),y=(int)Math.Floor(v);
   return x<0||x>=W||y<0||y>=W?0:ClearanceMap[(W-1-y)*W+x];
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
  static float Smooth(float t){t=Math.Max(0,Math.Min(1,t));return t*t*(3-2*t);}
  public static float MainScale(float d)=>1.13f-1.095f*Smooth((d-42)/164);
  public static float DetailScale(float d)=>1-Smooth((d-17)/21);
  public static float Density(float d)=>1-Smooth((d-90)/130);
  public static float Edge(float d,float edge)=>1-(1-edge)*(1-Smooth((d-10)/7));
  public Patch Generate(string key,CancellationToken token){
   token.ThrowIfCancellationRequested();
   var entry=authored[key];int count=(int)entry["count"];
   byte[] raw=HVIO.Read(HVIO.PathIn(bundle.root,"WeatherTiles/"+key+".hvgrass"));
   int x=BitConverter.ToInt32(raw,4),z=BitConverter.ToInt32(raw,8);
   HVIO.Check(raw.Length==16L+count*32L&&BitConverter.ToInt32(raw,0)==0x31475648&&
      key==x+"_"+z&&BitConverter.ToInt32(raw,12)==count&&HVIO.Hash(raw)==(string)entry["sha256"],"Invalid grass tile "+key);
   margins.TryGetValue(key,out var span);
   int next=span.first,skip=span.end,total=count+(span.end-next)/16;
   var patch=new Patch(total){tried=total,x=x,z=z};
   int prior=-1;
   void Append(Root r){
    double angle=r.turn*(Math.PI/180.0);
    r.sin=(float)Math.Sin(angle);r.cos=(float)Math.Cos(angle);
    patch.minY=Math.Min(patch.minY,r.y);patch.maxY=Math.Max(patch.maxY,r.y);patch.roots.Add(r);
   }
   // Merge the two sorted sets in the original 16 m bins.
   void BeginBin(int bin){
    while(prior<bin){
     patch.start[++prior]=patch.roots.Count;
     while(next<span.end&&banks[next+15]==prior){
      int host=BitConverter.ToInt32(banks,next+12);
      uint seed=Mix((uint)next);
      Append(new Root{x=BitConverter.ToSingle(banks,next),y=BitConverter.ToSingle(banks,next+4),z=BitConverter.ToSingle(banks,next+8),
       host=host,edge=banks[next+14]/255f,turn=(seed&65535)*.005493164f,kind=(int)(seed>>30),
       random=(Mix(seed)>>8)*(1f/16777216f),detail=((seed>>16)&255)/256f,amount=.83f+((seed>>24)&63)*.0033f});
      next+=16;
     }
    }
   }
   for(int i=0,p=16;i<count;i++,p+=32){
    if((i&1023)==0)token.ThrowIfCancellationRequested();
    // Row numbers refer to the verified original layout, before adding the bank roots.
    if(skip<span.limit&&BitConverter.ToInt32(banks,skip)==i){patch.rejected++;skip+=4;continue;}
    int id=BitConverter.ToInt32(raw,p+28);
    var r=new Root{x=BitConverter.ToSingle(raw,p),y=BitConverter.ToSingle(raw,p+4),z=BitConverter.ToSingle(raw,p+8),
     turn=-BitConverter.ToSingle(raw,p+12)*359.98938f,amount=BitConverter.ToSingle(raw,p+16),
     detail=BitConverter.ToSingle(raw,p+20),edge=BitConverter.ToSingle(raw,p+24),kind=id&3,
     random=(Mix(unchecked((uint)id))>>8)*(1f/16777216f)};
    int col=(int)Math.Floor(-r.x/16d)-8*x,row=(int)Math.Floor(-r.z/16d)-8*z;
    int bin=col*8+row;
    HVIO.Check((uint)col<8&&(uint)row<8&&bin>=prior&&r.amount>=.799f&&r.amount<=1.251f,"Bad grass sample");
    if(prior<bin)BeginBin(bin);Append(r);
   }
   BeginBin(64);HVIO.Check(skip==span.limit&&patch.start[64]+patch.rejected==total,"Incomplete grass bins "+key);
   return patch;
  }
 }
}
