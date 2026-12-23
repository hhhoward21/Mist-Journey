using System;
using System.IO;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
namespace HiddenVillage {
 public sealed class HVCellReader {
  public struct Batch {
   public int family,sign,start,count,collider,subcell;
   public float[] bounds;
  }
  public struct Row {
   public int family,source,matrixRow,collider,sign,auxOffset,auxBytes;public uint seed;
  }
  public readonly int x,y;
  internal bool[] excluded;
  public readonly Row[] records;public readonly Batch[] batches;
  public readonly float[] matrices,rgba; public readonly byte[] extra;
  public double[] TransformSource(int i){
   var a=new double[10];Buffer.BlockCopy(extra,records[i].auxOffset,a,0,80);return a;
  }
  public Dictionary<string,Array> ExtraColumns(int row,JObject table){
   var r=records[row];var result=new Dictionary<string,Array>();int p=r.auxOffset+80;
   string host=(string)table["families"][r.family]["host"];
   foreach(var v in table["hosts"][host]["extraLayout"]){
    int count=(int)v["length"];Array a=(string)v["dtype"]=="i64"?(Array)new long[count]:new double[count];
    Buffer.BlockCopy(extra,p,a,0,8*count);p+=8*count;result.Add((string)v["name"],a);
   }
   HVIO.Check(p==r.auxOffset+r.auxBytes,"Column layout drift");return result;
  }
  static int U(byte[] b,int pos)=>checked((int)BitConverter.ToUInt32(b,pos));
  public HVCellReader(byte[] input,int gridX,int gridY,int familyCount,int modelCount) {
   var b=(byte[])input.Clone();
   HVIO.Check(BitConverter.IsLittleEndian&&b.Length>=128&&BitConverter.ToUInt32(b,0)==0x33435648&&BitConverter.ToUInt16(b,4)==1&&BitConverter.ToUInt16(b,6)==128,"Unknown HVC3 header");
   x=BitConverter.ToInt32(b,8);y=BitConverter.ToInt32(b,12);
   int n=U(b,16),nb=U(b,20),meta=U(b,28),m=U(b,32),c=U(b,36),e=U(b,40),size=U(b,44);
   HVIO.Check(x==gridX&&y==gridY&&n<=257271&&nb<=n&&U(b,24)==128&&meta==128+nb*48&&m==meta+32*n&&c==m+n*48&&e==c+16*n&&e+(long)size==b.Length&&U(b,48)==b.Length&&U(b,52)==32&&U(b,56)==48&&U(b,60)==16,"Cell range");
   string hash=BitConverter.ToString(b,64,32).Replace("-","").ToLowerInvariant();Array.Clear(b,64,32);
   HVIO.Check(hash==HVIO.Hash(b),"Cell checksum");
   batches=new Batch[nb];records=new Row[n];matrices=new float[n*12];rgba=new float[n*4];extra=new byte[size];
   Buffer.BlockCopy(b,m,matrices,0,n*48);Buffer.BlockCopy(b,c,rgba,0,n*16);Buffer.BlockCopy(b,e,extra,0,size);
   int first=0,aux=0;
   for(int i=0;i<nb;i++){
    int t=128+i*48;var block=new Batch{family=U(b,t),sign=U(b,t+4),start=U(b,t+8),count=U(b,t+12),collider=U(b,t+16),subcell=U(b,t+20),bounds=new float[6]};
    Buffer.BlockCopy(b,t+24,block.bounds,0,24);
    HVIO.Check(block.start==first&&block.count>0&&block.count<=511&&first+block.count<=n&&block.family<familyCount&&block.sign<=1&&block.collider<=modelCount&&block.subcell<16,"Invalid batch");
    HVIO.Check(Array.TrueForAll(block.bounds,HVIO.Finite),"Non-finite bounds");
    for(int k=0;k<3;k++)HVIO.Check(block.bounds[k]<=block.bounds[k+3],"Inverted bounds");
    batches[i]=block;
    for(int j=0;j<block.count;j++,first++){
     t=meta+first*32;var rec=new Row{family=U(b,t),source=U(b,t+4),matrixRow=U(b,t+8),seed=BitConverter.ToUInt32(b,t+12),collider=U(b,t+16),sign=U(b,t+20),auxOffset=U(b,t+24),auxBytes=U(b,t+28)};
     HVIO.Check(rec.family==block.family&&rec.collider==block.collider&&rec.sign==block.sign&&rec.matrixRow<257271&&aux==rec.auxOffset&&rec.auxBytes>=80&&aux+(long)rec.auxBytes<=size,"Record mismatch");
     aux+=rec.auxBytes;records[first]=rec;
    }
   }
   HVIO.Check(first==n&&aux==size&&Array.TrueForAll(matrices,HVIO.Finite)&&Array.TrueForAll(rgba,HVIO.Finite),"Invalid cell values");
  }
 }
 public sealed class HVBundle {
  public readonly string root;public readonly JObject table,geometry,route,inventory,handoff;
  public HVBundle(string rootPath,bool deep,CancellationToken ct=default(CancellationToken)){
   root=Path.GetFullPath(rootPath);var v=HVIO.Json(Path.Combine(root,"Verification.json"));
   HVIO.Check((int)v["measured"]["instances"]==257271&&(int)v["dependency_missing"]==0,"Invalid E2 base");
   string bin=Path.Combine(root,"E3_Binary");var man=HVIO.Json(Path.Combine(bin,"Manifest.json"));
   HVIO.Check((int)man["schema"]==1&&(string)man["generator"]=="B4.4E3A","Unknown E3 schema");
   HVIO.Check(((JObject)man["files"]).Count==203,"Incomplete E3 manifest");
   foreach(var item in ((JObject)man["files"]).Properties()){
    ct.ThrowIfCancellationRequested();string path=HVIO.PathIn(bin,item.Name);
    HVIO.Check(File.Exists(path)&&((!deep&&item.Name.EndsWith(".hvcell",StringComparison.Ordinal))||HVIO.FileHash(path)==(string)item.Value),"Bad file "+item.Name);
   }
   table=HVIO.Json(Path.Combine(bin,"Global_String_and_Family_Table.json"));
   geometry=(JObject)HVIO.Json(Path.Combine(bin,"Vertex_Channel_Manifest.json"))["files"];
   route=(JObject)HVIO.Json(Path.Combine(bin,"Render_Ownership_Manifest.json"))["files"];
   inventory=HVIO.Json(Path.Combine(bin,"Material_Inventory.json"));handoff=HVIO.Json(Path.Combine(bin,"Handoff.json"));
   HVIO.Check(geometry.Count==4179&&route.Count==4179&&((JObject)table["cells"]).Count==195,"Incomplete catalogue");
   if(deep){
    // Bound concurrent reads so the title film and the editor retain CPU time.
    var options=new ParallelOptions{CancellationToken=ct,MaxDegreeOfParallelism=Math.Min(4,Environment.ProcessorCount)};
    HVIO.Check(HVIO.FileHash(Path.Combine(root,"E2/Streaming/WorldMatrices.f32"))==(string)man["sourceSHA"],"E2 matrix hash");
    foreach(var top in new[]{"internal","resolvedHashes"}){
     var checks=HVIO.Json(Path.Combine(root,top=="internal"?"Dependency_Manifest.json":"Resolved_Models.json"));
     Parallel.ForEach(((JObject)checks[top]).Properties(),options,p=>{
      HVIO.Check(HVIO.FileHash(HVIO.PathIn(root,p.Name))==(string)p.Value,"Asset drift "+p.Name);
     });
    }
   }
  }
  public HVCellReader Cell(string key){
   var xy=key.Split('_');HVIO.Check(xy.Length==2&&table["cells"][key]!=null,"Cell absent "+key);
   var data=HVIO.Read(HVIO.PathIn(root,"E3_Binary/Cells/"+key+".hvcell"));
   HVIO.Check(HVIO.Hash(data)==(string)table["cells"][key]["sha256"],"Cell digest");
   return new HVCellReader(data,int.Parse(xy[0]),int.Parse(xy[1]),((JArray)table["families"]).Count,((JArray)table["models"]).Count);
  }
  public HVGeometry Model(string path,CancellationToken ct=default(CancellationToken)){
   var g=(JObject)geometry[path];HVIO.Check(g!=null,"Unknown mesh "+path);
   var mesh=HVGltfLoader.Read(root,path,g,ct);
   HVIO.Check(mesh.Fingerprint()==(string)g["unityDigest"],"Unity basis verification failed "+path);return mesh;
  }
 }
}
