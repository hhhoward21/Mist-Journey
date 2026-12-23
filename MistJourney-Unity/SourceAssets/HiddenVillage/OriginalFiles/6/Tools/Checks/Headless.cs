using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using Newtonsoft.Json.Linq;
using HiddenVillage;
class Program {
 static void Main(string[] args) {
  var watch=Stopwatch.StartNew();
  var b=new HVBundle(args[0],true);var done=new bool[257271];var result=new byte[257271*48];
  int batches=0,n=0,staticOnly=0,fields=0,rows=0;
  foreach(var p in ((JObject)b.table["cells"]).Properties()){
   var cell=b.Cell(p.Name);batches+=cell.batches.Length;n++;if(cell.records.Length==0)staticOnly++;
   for(int i=0;i<cell.records.Length;i++){
    var rec=cell.records[i];HVIO.Check(!done[rec.matrixRow],"Duplicate row");done[rec.matrixRow]=true;rows++;
    Buffer.BlockCopy(cell.matrices,i*48,result,rec.matrixRow*48,48);fields+=cell.ExtraColumns(i,b.table).Count;
   }
  }
  HVIO.Check(done.All(x=>x)&&result.SequenceEqual(File.ReadAllBytes(Path.Combine(b.root,"E2/Streaming/WorldMatrices.f32"))),"Row mismatch");
  int count=0,glb=0,vertices=0,tris=0,peak=0;string file="";
  foreach(var item in b.geometry.Properties()){
   file=item.Name;var mesh=b.Model(file);count++;if(file.EndsWith(".glb"))glb++;
   peak=Math.Max(peak,mesh.vertices);vertices+=mesh.vertices;tris+=mesh.draws.Sum(x=>x.indices.Length/3);
   if(count%500==0)Console.WriteLine(count+" meshes");
  }
  HVIO.Check(vertices==22152963&&tris==15038351&&count==4179&&peak<65000,"Geometry totals");
  var samples=new JArray();
  for(int i=0;i<6;i++){
   var plan=HVSelection.Choose(b,i);samples.Add(new JObject{{"name",plan.label},{"meshes",plan.Paths.Length},{"drawParts",plan.items.Count}});
  }
  int prototypes=0;
  foreach(var id in b.table["models"]){HVSelection.Choose(b,-1,(string)id["id"]);prototypes++;}
  var badCases=new JArray();byte[] good=File.ReadAllBytes(Path.Combine(b.root,"E3_Binary/Cells/1_4.hvcell"));
  foreach(string name in new[]{"version","checksum","truncated","coordinate","pathEscape","cancelled"}){
   byte[] x=(byte[])good.Clone();
   if(name=="version")x[4]=2;
   if(name=="checksum")x[x.Length-1]^=1;
   if(name=="truncated")Array.Resize(ref x,x.Length-1);
   try{
    if(name=="pathEscape")HVIO.PathIn(b.root,"../other");
    else if(name=="cancelled")b.Model(file,new System.Threading.CancellationToken(true));
    else new HVCellReader(x,1,name=="coordinate"?-4:4,531,898);
    throw new Exception("Unexpected acceptance "+name);
   }catch(InvalidDataException){badCases.Add(name);}catch(OperationCanceledException)when(name=="cancelled"){badCases.Add(name);}
  }
  File.WriteAllText(args[1],new JObject{{"code","Production decoder without UnityEngine"},{"meshes",count},{"glb",glb},{"gltf",count-glb},{"vertices",vertices},{"triangles",tris},{"largest",peak},{"geometryDigestMatches",count},{"cells",n},{"emptyCells",staticOnly},{"batches",batches},{"matrixRows",rows},{"matrixSHA",HVIO.Hash(result)},{"hostExtras",fields},{"rejected",badCases},{"pilotPlans",samples},{"singleModelPlans",prototypes},{"seconds",watch.Elapsed.TotalSeconds},{"unityEditor","NOT_RUN"}}.ToString());
  Console.WriteLine("PASS "+rows+" rows, "+count+" meshes");
 }
}
