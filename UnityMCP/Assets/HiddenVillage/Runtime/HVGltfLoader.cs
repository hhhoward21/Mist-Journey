// No Unity dependencies. The headless regression harness uses exactly this decoder.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Newtonsoft.Json.Linq;

namespace HiddenVillage {
 public static class HVIO {
  public static void Check(bool test,string message) { if(!test) throw new InvalidDataException(message); }
  public static string PathIn(string root,string uri) {
   Check(!String.IsNullOrWhiteSpace(uri)&&!Path.IsPathRooted(uri)&&uri.IndexOf(':')<0,"Invalid relative asset URI: "+uri);
   string r=Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar)+Path.DirectorySeparatorChar;
   string p=Path.GetFullPath(Path.Combine(r,uri.Replace('/',Path.DirectorySeparatorChar)));
   Check(p.StartsWith(r,StringComparison.Ordinal),"Asset URI outside bundle");return p;
  }
  public static string Hex(byte[] b) {return BitConverter.ToString(b).Replace("-","").ToLowerInvariant();}
  public static string Hash(byte[] b){ using(var h=SHA256.Create())return Hex(h.ComputeHash(b));}
  public static string FileHash(string p){using(var h=SHA256.Create())using(var f=File.OpenRead(p))return Hex(h.ComputeHash(f));}
  public static JObject Json(string path)=>JObject.Parse(File.ReadAllText(path,Encoding.UTF8));
  public static byte[] Read(string p,int limit=128*1024*1024) {
   long size=new FileInfo(p).Length;Check(size>0&&size<=limit,"File size out of range: "+p);
   var b=File.ReadAllBytes(p);Check(b.LongLength==size,"File changed during read");return b;
  }
  public static bool Finite(float x)=>!Single.IsNaN(x)&&!Single.IsInfinity(x);
 }
 public sealed class HVGeometry {
  public sealed class Channel {public int width; public float[] data;}
  public sealed class Draw {public string material; public int[] indices;}
  public readonly SortedDictionary<string,Channel> attributes=new SortedDictionary<string,Channel>(StringComparer.Ordinal);
  public readonly List<Draw> draws=new List<Draw>();
  public int vertices,flow=-1;public float[] translation=new float[3];
  // Keep the original E1 vertex positions in display, collision and bathymetry.
  // The reflective helper sheets have no physical surface in the master scene.
  public void FitShore(string source){
   if(source=="O1939"){
    // Keep the camera-only reflection cards. Their exported collider would
    // otherwise put a solid floor across the water.
    var positions=attributes["POSITION"].data;
    float Height(int index)=>positions[3*index+1]+translation[1];
    foreach(var draw in draws){
     if(draw.material!="Physics|Solid")continue;
     var t=draw.indices;int write=0;
     for(int i=0;i<t.Length;i+=3){
      float y=Height(t[i]);
      if((Math.Abs(y+5.397f)<.0003f||Math.Abs(y+5.375f)<.0003f)&&
         Math.Abs(Height(t[i+1])-y)<.0003f&&Math.Abs(Height(t[i+2])-y)<.0003f)continue;
      t[write++]=t[i];t[write++]=t[i+1];t[write++]=t[i+2];
     }
     if(write<t.Length)Array.Resize(ref draw.indices,write);
    }
    return;
   }
  }
  public long Cost=>attributes.Sum(p=>4L*p.Value.data.Length)+draws.Sum(q=>4L*q.indices.Length);
  public string Fingerprint() {
   using(var hash=SHA256.Create()){
    var scratch=System.Buffers.ArrayPool<byte>.Shared.Rent(65536);
    try{
     void Add(Array data){
      int length=Buffer.ByteLength(data);
      for(int offset=0;offset<length;offset+=scratch.Length){
       int count=Math.Min(scratch.Length,length-offset);
       Buffer.BlockCopy(data,offset,scratch,0,count);
       hash.TransformBlock(scratch,0,count,scratch,0);
      }
     }
     Add(translation);foreach(var v in attributes.Values)Add(v.data);foreach(var dr in draws)Add(dr.indices);
     hash.TransformFinalBlock(Array.Empty<byte>(),0,0);return HVIO.Hex(hash.Hash);
    }finally{System.Buffers.ArrayPool<byte>.Shared.Return(scratch);}
   }
  }
 }
 public sealed class HVGltfLoader {
  internal struct View {
   public byte[] b; public int offset,step,count,size,kind,width;public bool normalized;
   public float Value(int i,int j) {
    int p=offset+step*i+size*j;
    switch(kind){
     case 5120: int sb=unchecked((sbyte)b[p]);return normalized?Math.Max(-1f,sb/127f):sb;
     case 5121: return normalized?b[p]/255f:b[p];
     case 5122: int ss=BitConverter.ToInt16(b,p);return normalized?Math.Max(-1f,ss/32767f):ss;
     case 5123: uint us=BitConverter.ToUInt16(b,p);return normalized?us/65535f:us;
     case 5125: return BitConverter.ToUInt32(b,p);
     case 5126: return BitConverter.ToSingle(b,p);
     default:throw new InvalidDataException("Bad component type");
    }
   }
   public int Index(int i) {
    int p=offset+step*i;
    if(kind==5121)return b[p];
    if(kind==5123)return BitConverter.ToUInt16(b,p);
    if(kind==5125)return checked((int)BitConverter.ToUInt32(b,p));
    throw new InvalidDataException("Unsigned indices required");
   }
  }
  internal static View Access(JObject g,int i,byte[] b,int start,int limit) {
   var ac=g["accessors"][i];var v=g["bufferViews"][(int)ac["bufferView"]];
   HVIO.Check(ac["sparse"]==null&&(int)v["buffer"]==0,"Sparse/multiple buffers outside the E2 profile");
   int kind=(int)ac["componentType"],w=(string)ac["type"]=="SCALAR"?1:(string)ac["type"]=="VEC2"?2:(string)ac["type"]=="VEC3"?3:(string)ac["type"]=="VEC4"?4:0;
   int size=(kind==5120||kind==5121)?1:(kind==5122||kind==5123)?2:(kind==5125||kind==5126)?4:0;
   int n=(int)ac["count"],off=(int?)ac["byteOffset"]??0,baseOffset=(int?)v["byteOffset"]??0,
    len=(int)v["byteLength"],step=(int?)v["byteStride"]??(w*size);
   bool norm=(bool?)ac["normalized"]??false;
   HVIO.Check(w>0&&size>0&&n>0&&off>=0&&len>=0&&off<=len&&baseOffset>=0&&step>=w*size&&(long)baseOffset+len<=limit
    && off+(n-1L)*step+w*size<=len&&(!norm||kind<5125),"Invalid accessor or stride");
   return new View{b=b,offset=start+off+baseOffset,step=step,count=n,width=w,size=size,kind=kind,normalized=norm};
  }
  public static HVGeometry Read(string root,string uri,JObject contract,CancellationToken ct=default(CancellationToken)) {
   ct.ThrowIfCancellationRequested();HVIO.Check(BitConverter.IsLittleEndian,"Little-endian platform required");
   string file=HVIO.PathIn(root,uri);var raw=HVIO.Read(file);byte[] b;int start=0;JObject g;
   if(contract?["sha256"]!=null) HVIO.Check(HVIO.Hash(raw)==(string)contract["sha256"],"Hash mismatch "+uri);
   if(file.EndsWith(".glb",StringComparison.OrdinalIgnoreCase)) {
    HVIO.Check(raw.Length>=28&&BitConverter.ToUInt32(raw,0)==0x46546c67&&BitConverter.ToUInt32(raw,4)==2&&BitConverter.ToUInt32(raw,8)==raw.Length&&BitConverter.ToUInt32(raw,16)==0x4e4f534a,"GLB header");
    int n=BitConverter.ToInt32(raw,12);
    HVIO.Check(n>=2&&n<=raw.Length-28&&BitConverter.ToUInt32(raw,24+n)==0x004e4942&&BitConverter.ToInt32(raw,20+n)==raw.Length-28-n,"GLB chunks");
    g=JObject.Parse(Encoding.UTF8.GetString(raw,20,n));b=raw;start=28+n;
   } else {
    HVIO.Check(file.EndsWith(".gltf",StringComparison.OrdinalIgnoreCase),"Not GLB/glTF");
    g=JObject.Parse(Encoding.UTF8.GetString(raw));string bin=(string)g["buffers"][0]["uri"];
    b=HVIO.Read(HVIO.PathIn(Path.GetDirectoryName(file),bin));
    if(contract?["binSHA"]!=null) HVIO.Check(HVIO.Hash(b)==(string)contract["binSHA"],"Binary hash mismatch "+uri);
   }
   int limit=(int)g["buffers"][0]["byteLength"];
   HVIO.Check((string)g["asset"]["version"]=="2.0"&&g["buffers"].Count()==1&&g["meshes"].Count()==1&&g["nodes"].Count()==1&&limit>0&&b.Length-start-limit>=0&&b.Length-start-limit<=3,"Unsupported glTF layout "+uri);
   var node=g["nodes"][0];HVIO.Check((int)node["mesh"]==0&&node["matrix"]==null&&node["rotation"]==null&&node["scale"]==null,"Unsupported node transform");
   var result=new HVGeometry{flow=(int?)contract?["flow"]??-1};
   if(node["translation"]!=null)for(int k=0;k<3;k++)result.translation[k]=(float)node["translation"][k];
   result.translation[0]=-result.translation[0];
   var pr=g["meshes"][0]["primitives"];var attrs=(JObject)pr[0]["attributes"];
   foreach(var entry in attrs.Properties()){
    ct.ThrowIfCancellationRequested();
    var a=Access(g,(int)entry.Value,b,start,limit);var key=entry.Name;
    HVIO.Check(a.count<65000&&(result.vertices==0||result.vertices==a.count),"Vertex count mismatch");
    result.vertices=a.count;var data=new float[a.count*a.width];
    for(int i=0;i<a.count;i++)for(int j=0;j<a.width;j++){
     float value=a.Value(i,j);if(!HVIO.Finite(value))throw new InvalidDataException("Non-finite vertex");
     if(((key=="POSITION"||key=="NORMAL"||key=="TANGENT")&&j==0)||(key=="TANGENT"&&j==3))value=-value;
     if(key=="TEXCOORD_0"&&result.flow!=0&&j==1)value=1f-value;
     data[i*a.width+j]=value;
    }
    result.attributes.Add(key,new HVGeometry.Channel{width=a.width,data=data});
   }
   HVIO.Check(result.attributes["POSITION"].width==3&&result.translation.All(HVIO.Finite),"Bad geometry");
   int draw=0;
   foreach(var part in pr) {
    ct.ThrowIfCancellationRequested();
    HVIO.Check(((int?)part["mode"]??4)==4&&JToken.DeepEquals(part["attributes"],attrs),"E2 requires shared triangle streams");
    var f=Access(g,(int)part["indices"],b,start,limit);
    HVIO.Check(f.width==1&&!f.normalized&&f.count%3==0&&f.count<=30000000,"Invalid triangle count");
    int[] tr=new int[f.count];
    for(int i=0;i<tr.Length;i+=3){
     int p=f.Index(i),q=f.Index(i+1),r=f.Index(i+2);if(Math.Max(p,Math.Max(q,r))>=result.vertices)throw new InvalidDataException("Index out of range");
     tr[i]=p;tr[i+1]=r;tr[i+2]=q;
    }
    int mi=(int?)part["material"]??0;
    string key=(string)g["materials"]?[mi]?["extras"]?["rebuildKey"]??(string)contract?["materials"]?[draw];
    HVIO.Check(!String.IsNullOrEmpty(key)&& (contract==null||key==(string)contract["materials"][draw]),"Material lookup mismatch");
    result.draws.Add(new HVGeometry.Draw{indices=tr,material=key});draw++;
   }
   if(contract!=null)HVIO.Check(draw==contract["materials"].Count()&&result.vertices==(int)contract["vertices"],"Contract mismatch");
   return result;
  }
 }
}
