using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.IO;
using System.Threading;
using Newtonsoft.Json.Linq;

namespace HiddenVillage {
 // Static, self-contained glTF 2.0. Bake only the file-local node transforms into temporary geometry.
 public sealed class HVTreeGlb {
  public sealed class Piece {
   public HVGeometry geo;
   public float[] tint={1,1,1,1};
   public byte[] image;
   public int width,height;
   public float cutoff;
   public bool wood;
  }
  public readonly List<Piece> pieces=new List<Piece>();
  public readonly double[] min={double.PositiveInfinity,double.PositiveInfinity,double.PositiveInfinity};
  public readonly double[] max={double.NegativeInfinity,double.NegativeInfinity,double.NegativeInfinity};
  public string hash;
  public long cost;
  public double Height=>max[1]-min[1];
  static void Guard(bool good,string msg){HVIO.Check(good,"Tree GLB / "+msg);}
  static double[] Values(JToken q,params double[] fallback){
   if(q==null)return fallback;
   var a=q.Values<double>().ToArray();
   Guard(a.Length==fallback.Length&&a.All(x=>Math.Abs(x)<1e8),"Invalid TRS");return a;
  }
  static double[] Matrix(JToken n){
   if(n["matrix"]!=null){
    Guard(n["translation"]==null&&n["rotation"]==null&&n["scale"]==null,"TRS and matrix");
    var m=Values(n["matrix"],new double[16]);
    Guard(m[3]==0&&m[7]==0&&m[11]==0&&m[15]==1,"Non-affine");return m;
   }
   var t=Values(n["translation"],0,0,0);var s=Values(n["scale"],1,1,1);var q=Values(n["rotation"],0,0,0,1);
   double x=q[0],y=q[1],z=q[2],w=q[3];
   Guard(Math.Abs(x*x+y*y+z*z+w*w-1)<.001,"Quaternion");
   return new double[]{
    (1-2*y*y-2*z*z)*s[0],2*(x*y+z*w)*s[0],2*(x*z-y*w)*s[0],0,
    2*(x*y-z*w)*s[1],(1-2*x*x-2*z*z)*s[1],2*(y*z+x*w)*s[1],0,
    2*(x*z+y*w)*s[2],2*(y*z-x*w)*s[2],(1-2*x*x-2*y*y)*s[2],0,
    t[0],t[1],t[2],1};
  }
  static double[] Mul(double[] a,double[] b){
   var v=new double[16];
   for(int j=0;j<4;j++)for(int i=0;i<4;i++)for(int k=0;k<4;k++)v[i+4*j]+=a[i+4*k]*b[k+4*j];
   return v;
  }
  // Column-major cofactor matrix for the inverse transpose.
  static double[] Cof(double[] m){
   var c=new double[12];
   for(int i=0;i<3;i++)for(int j=0;j<3;j++){
    int x=(i+1)%3,y=(i+2)%3,u=4*((j+1)%3),v=4*((j+2)%3);
    c[i+4*j]=m[u+x]*m[v+y]-m[u+y]*m[v+x];
   }
   return c;
  }
  static int Big(byte[] b,int i)=>(b[i]<<24)|(b[i+1]<<16)|(b[i+2]<<8)|b[i+3];
  static void Size(Piece p){
   var b=p.image;
   if(b.Length>=24&&Big(b,0)==unchecked((int)0x89504e47)&&Big(b,12)==0x49484452){
    p.width=Big(b,16);p.height=Big(b,20);
   }else if(b.Length>12&&b[0]==255&&b[1]==216){
    int i=2;
    while(i+9<b.Length&&b[i]==255){
     int code=b[i+1],n=b[i+2]*256+b[i+3];if(n<2)break;
     if(code>=192&&code<=194){p.width=b[i+7]*256+b[i+8];p.height=b[i+5]*256+b[i+6];break;}i+=n+2;
    }
   }
   Guard(p.width>0&&p.height>0&&p.width<=8192&&p.height<=8192,"Unsupported/oversize embedded image");
  }
  public static HVTreeGlb Read(string path,CancellationToken ct){
   ct.ThrowIfCancellationRequested();
   var bytes=HVIO.Read(path,96*1024*1024);
   int I(int o)=>BitConverter.ToInt32(bytes,o);
   Guard(bytes.Length>=32&&I(0)==0x46546c67&&I(4)==2&&I(8)==bytes.Length&&I(16)==0x4e4f534a,"Header");
   int n=I(12);Guard(n>0&&n<=Math.Min(bytes.Length-28,8*1024*1024)&&I(24+n)==0x004e4942&&I(20+n)==bytes.Length-n-28,"Chunks");
   var g=JObject.Parse(Encoding.UTF8.GetString(bytes,20,n));int start=n+28,limit=(int)g["buffers"][0]["byteLength"];
   Guard((string)g["asset"]["version"]=="2.0"&&g["buffers"].Count()==1&&g["buffers"][0]["uri"]==null&&limit>0&&bytes.Length-start-limit>=0&&bytes.Length-start-limit<4,"Need self-contained GLB");
   Guard(g["skins"]==null&&g["animations"]==null&&g["extensionsRequired"]?.Any()!=true,"Unsupported animation, skin or required extension");
   var model=new HVTreeGlb{hash=HVIO.Hash(bytes)};var seen=new HashSet<int>();
   var textures=new Dictionary<int,byte[]>();
   void Visit(int idx,double[] parent,int depth){
    ct.ThrowIfCancellationRequested();Guard(depth<=64&&seen.Add(idx)&&seen.Count<=1024,"Node graph");
    var node=g["nodes"][idx];Guard(node["extensions"]?["EXT_mesh_gpu_instancing"]==null,"Expand nested node instances first");var m=Mul(parent,Matrix(node));var c=Cof(m);
    double determinant=m[0]*c[0]+m[1]*c[1]+m[2]*c[2];
    Guard(Math.Abs(determinant)>1e-14&&Math.Abs(determinant)<1e18,"Degenerate transform");
    if(node["children"]!=null)foreach(int j in node["children"].Values<int>())Visit(j,m,depth+1);
    if(node["mesh"]==null)return;
    foreach(var primitive in g["meshes"][(int)node["mesh"]]["primitives"]){
     ct.ThrowIfCancellationRequested();
     Guard(model.pieces.Count<512&&((int?)primitive["mode"]??4)==4&&primitive["targets"]==null&&primitive["extensions"]==null,"Only static uncompressed triangles");
     var piece=new Piece{geo=new HVGeometry()};var geo=piece.geo;
     var attrs=(JObject)primitive["attributes"];
     foreach(var attr in attrs.Properties()){
      string k=attr.Name;
      if(k!="POSITION"&&k!="NORMAL"&&k!="TEXCOORD_0"&&k!="COLOR_0")continue;
      var v=HVGltfLoader.Access(g,(int)attr.Value,bytes,start,limit);
      Guard(v.count<=1000000&&(geo.vertices==0||geo.vertices==v.count)&&(k=="TEXCOORD_0"?v.width==2:k=="COLOR_0"?v.width>=3:v.width==3),"Invalid vertex channel");
      geo.vertices=v.count;var data=new float[v.count*v.width];
      for(int i=0;i<v.count;i++){
       if((i&8191)==0)ct.ThrowIfCancellationRequested();
       int b=i*v.width;
       if(k=="POSITION"||k=="NORMAL"){
        bool pos=k=="POSITION";var matrix=pos?m:c;
        double nx=v.Value(i,0),ny=v.Value(i,1),nz=v.Value(i,2);
        double T(int j)=>matrix[j]*nx+matrix[j+4]*ny+matrix[j+8]*nz+(pos?m[12+j]:0);
        double x=-T(0),y=T(1),z=T(2),f=pos?1:Math.Sign(determinant)/Math.Max(1e-22,Math.Sqrt(x*x+y*y+z*z));
        data[b]=(float)(x*f);data[b+1]=(float)(y*f);data[b+2]=(float)(z*f);
       }else{
        for(int j=0;j<v.width;j++)data[b+j]=v.Value(i,j);
        if(k=="TEXCOORD_0")data[b+1]=1-data[b+1];
       }
      }
      Guard(Array.TrueForAll(data,HVIO.Finite),"Non-finite vertices");
      geo.attributes.Add(k,new HVGeometry.Channel{width=v.width,data=data});
     }
     Guard(geo.attributes.ContainsKey("POSITION"),"Missing positions");
     bool indexed=primitive["indices"]!=null;
     var ix=indexed?HVGltfLoader.Access(g,(int)primitive["indices"],bytes,start,limit):default;
     int total=indexed?ix.count:geo.vertices;
     Guard(total%3==0&&total<=6000000&&(!indexed||(ix.width==1&&!ix.normalized)),"Triangle count");
     var indices=new int[total];var xyz=geo.attributes["POSITION"].data;
     for(int i=0;i<total;i++){
      int id=indexed?ix.Index(i):i;Guard(id>=0&&id<geo.vertices,"Index out of range");indices[i]=id;
      for(int j=0;j<3;j++){double p=xyz[id*3+j];model.min[j]=Math.Min(model.min[j],p);model.max[j]=Math.Max(model.max[j],p);}
     }
     if(determinant>0)for(int i=0;i<total;i+=3){int h=indices[i+1];indices[i+1]=indices[i+2];indices[i+2]=h;}
     geo.draws.Add(new HVGeometry.Draw{indices=indices,material="ExternalTree"});
     var mat=primitive["material"]!=null?g["materials"][(int)primitive["material"]]:new JObject();
     var pbr=mat["pbrMetallicRoughness"];var tex=pbr?["baseColorTexture"];
     piece.tint=Values(pbr?["baseColorFactor"],1,1,1,1).Select(x=>(float)x).ToArray();
     Guard(piece.tint.All(x=>x>=0&&x<=1)&&piece.tint[3]>0,"Base color");
     string alpha=(string)mat["alphaMode"]??"OPAQUE";
     Guard(alpha=="OPAQUE"||alpha=="MASK","Use MASK for leaves");
     piece.cutoff=alpha=="MASK"?((float?)mat["alphaCutoff"]??.5f)/piece.tint[3]:0;
     Guard(piece.cutoff>=0&&piece.cutoff<=1,"Alpha cutoff");
     string label=((string)mat["name"]??"").ToLowerInvariant();
     piece.wood=alpha=="OPAQUE"&&(label.Contains("trunk")||label.Contains("wood")||label.Contains("bark")||label.Contains("樹幹"));
     if(tex!=null){
      Guard(((int?)tex["texCoord"]??0)==0&&geo.attributes.ContainsKey("TEXCOORD_0")&&tex["extensions"]==null,"Base texture requires plain UV0");
      int id=(int)g["textures"][(int)tex["index"]]["source"];var img=g["images"][id];
      if(!textures.TryGetValue(id,out var png)){
       Guard(img["uri"]==null&&img["bufferView"]!=null,"Embed base image inside GLB");
       var view=g["bufferViews"][(int)img["bufferView"]];int a=(int?)view["byteOffset"]??0,b=(int)view["byteLength"];
       Guard((int)view["buffer"]==0&&a>=0&&b>0&&(long)a+b<=limit,"Image bounds");
       png=new byte[b];Buffer.BlockCopy(bytes,start+a,png,0,b);textures.Add(id,png);
       piece.image=png;Size(piece);model.cost+=6L*piece.width*piece.height+b;
      }else{piece.image=png;Size(piece);}
     }
     model.cost+=geo.Cost+80L*geo.vertices;
     Guard(model.cost<=256L*1024*1024,"Decoded asset exceeds budget");
     model.pieces.Add(piece);
    }
   }
   var roots=g["scenes"][(int?)g["scene"]??0]["nodes"];
   foreach(int i in roots.Values<int>())Visit(i,Matrix(new JObject()),0);
   Guard(model.pieces.Count>0&&model.Height>1e-5&&model.Height<1e6,"Empty or zero-height model");
   return model;
  }
 }
}
