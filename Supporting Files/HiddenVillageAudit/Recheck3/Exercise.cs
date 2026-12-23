using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using HiddenVillage;
using Newtonsoft.Json.Linq;

public static class Exercise {
 static void Check(bool ok,string info){if(!ok)throw new InvalidOperationException(info);}
 static void Main(string[] args){
  string root=Path.GetFullPath(args[0]),world=Path.Combine(root,"HV_Assembled"),outDir=Path.GetFullPath(args[1]);
  string res=Path.Combine(root,"Assets","HiddenVillage","Resources");
  var bundle=new HVBundle(world,true);
  var w=new HVLandmarkAndWaterManager(bundle);
  Check(w.routeSamples==22878&&w.entrances==128&&w.routeTiles.Count>0&&w.doorTiles.Count>0,"Access data");
  Check(w.routeTiles.All(key=>w.AccessPriority(key,0)>0&&w.AccessPriority(key,200)==0),"Route priority");
  Check(w.doorTiles.All(key=>w.AccessPriority(key,0)==5),"Door priority");
  Console.WriteLine("Route samples "+w.routeSamples+" / "+w.routeTiles.Count+" cells, doors "+w.entrances+" / "+w.doorTiles.Count+" cells");
  var plan=new HVStreamPlan(w);var originalLOD=new HVStreamPlan(w);var distant=new HashSet<string>();
  var bindings=new HVSurfaceIndex(File.ReadAllText(Path.Combine(res,"HVSurfaceIndex.json")));bindings.Verify(bundle);
  var matrix=File.ReadAllBytes(Path.Combine(world,"E2","Streaming","WorldMatrices.f32"));
  var visited=new HashSet<int>();
  var requested=new HashSet<string>();var colliders=new HashSet<string>();
  var users=new int[w.families.Length];var plans=0;var maxCells=0;int pieces=0,proxies=0,frames=0;
  var biomes=HVIO.Json(Path.Combine(res,"HVBiomes.json"));
  var env=HVIO.Json(Path.Combine(res,"HVSceneLight.json"));
  var right=(float)env["controls"]["AW_WindX"];var forward=(float)env["controls"]["AW_WindY"];
  var map=new HVRainMap(world,-right,-forward);
  HVRainMap.ValidatePayload(world);
  var meadow=new HVMeadowData(bundle,CancellationToken.None);
  var fx=new HVEmitterData(bundle,CancellationToken.None);
  int airborne=0;
  foreach(var sample in fx.points){
   for(int t=0;t<101;t++)if(sample.At(.109f*t,1,out float u)){
    Check(u>=0&&u<1,"Bad time span");airborne++;
   }
   if(sample.rain||sample.eave)Check(!sample.At(.5f,0,out _),"Dry particle emitted");
  }
  Check(fx.names.Count==8&&fx.points.Count==9833&&airborne>0,"Effect count");
  Console.WriteLine("FX "+fx.points.Count+" particles, "+airborne+" active samples, max source location error "+fx.maxPositionError);
  var tx=new HVWeatherState((JObject)env["controls"],(JObject)env["atmosphere"]);
  tx.Evaluate(0,(float)env["controls"]["AW_Rain"],(float)env["controls"]["AW_Wetness"]);
  Console.WriteLine($"Default Film={tx.Film} Pools={tx.Pools} Eaves={tx.Eaves} Air={tx.AirRemaining}");
  tx.Evaluate(0,1,1);tx.Evaluate(1,0,1);Check(tx.Eaves>0&&tx.AirRemaining>0,"Initial drying");
  tx.Evaluate(5,0,1);Check(tx.AirRemaining==0&&tx.Pools>0,"Rain residue");
  tx.Evaluate(120,0,1);Check(tx.Pools==0&&tx.Eaves==0,"Drying failed");
  var sentinel=new HashSet<string>();int totalGrass=0;var models=new HashSet<string>();
  void Visit(float x,float y,float z){
   plan.Evaluate(x,y,z,x,z,41d,key=>true,512,true,true);
   originalLOD.Evaluate(x,y,z,x,z,41d,key=>true,512,false,true);
   foreach(var r in originalLOD.goal.Values)foreach(var f in r.files)distant.Add(f);
   plans++;maxCells=Math.Max(maxCells,plan.liveCells);
   foreach(var item in plan.goal.Values)foreach(var path in item.files)requested.Add(path);
  }
  foreach(var start in w.starts)Visit(start[0],start[1],start[2]);
  foreach(var tile in w.tiles.Values){
   var cell=bundle.Cell(tile.key);
   for(int i=0;i<cell.records.Length;i++){
    var row=cell.records[i];Check(visited.Add(row.matrixRow),"Duplicate original row");
    users[row.family]++;
    for(int j=0;j<12;j++)Check(BitConverter.ToSingle(matrix,48*row.matrixRow+4*j)==cell.matrices[12*i+j],"World coordinate mismatch "+row.matrixRow);
    var f=w.families[row.family];
    for(int j=0;j<3;j++)foreach(var path in w.paths[f.ids[j]])models.Add(path);
   }
   Visit(-tile.x*128-64,12,-tile.z*128-64);
   foreach(var path in tile.physics)colliders.Add(path);
   foreach(var row in HVPhysicsPlan.Rows(w,tile,cell))foreach(var file in w.paths[row.model])colliders.Add(file);
   var collision=new HVPhysicsPlan(w,tile,cell,CancellationToken.None);
   pieces+=collision.staticParts;proxies+=collision.proxies;frames+=collision.frames;
   var roots=meadow.Generate(tile.key,CancellationToken.None);totalGrass+=roots.roots.Count;
   Check(roots.start[0]==0&&roots.start[64]==roots.roots.Count,"Meadow bin limits");
   for(int i=0;i<64;i++)Check(roots.start[i]<=roots.start[i+1],"Meadow bin ordering");
   foreach(var row in roots.roots){
    Check(row.kind>=0&&row.kind<4&&row.detail>=0&&row.detail<=1&&row.edge>=.209f&&row.edge<=1.001f,"Meadow fields");
   }
   sentinel.Add(tile.key);
  }
  foreach(var tuft in meadow.models)foreach(var part in tuft)models.Add(part);
  Check(visited.Count==257271&&totalGrass==10310722&&sentinel.Count==195&&maxCells<195,"Cell coverage");
  Console.WriteLine("Stream plans "+plans+", maximum live instance cells "+maxCells+", rows "+visited.Count+", active families "+users.Count(n=>n>0));
  Console.WriteLine("Physics "+pieces+" static pieces, "+proxies+" proxies, "+frames+" frames. Meadow roots "+totalGrass);
  var hitIndex=HVIO.Json(Path.Combine(world,"WeatherTiles","Rain.json"));
  int hits=0,queries=0,tested=0;
  foreach(var it in ((JObject)hitIndex["cells"]).Properties()){
   string[] o=it.Name.Split('_');int x=int.Parse(o[0]),z=int.Parse(o[1]);
   var bytes=File.ReadAllBytes(Path.Combine(world,"WeatherTiles",it.Name+".hvrain"));
   var tile=new HVRainMap.Tile(bytes,x,z,(int)it.Value["count"],(string)it.Value["sha256"]);
   for(int i=0;i<128;i+=2)for(int j=0;j<128;j+=2){
    float height=tile.First(128*x+i+.25f,128*z+j+.25f);
    if(float.IsFinite(height)){hits++;Check(height>=-293&&height<122,"Contact bound");}
    queries++;
   }
   tested++;
  }
  Check(tested==195&&hits>0,"No rain contacts found");
  foreach(var pair in new[]{"Canopy","Understory"}){
   var seen=new HashSet<int>();int placed=0;
   foreach(var item in ((JObject)biomes[pair]).Properties()){
    int sum=0;foreach(int id in item.Value["families"].Values<int>()){Check(seen.Add(id),"Duplicate family");sum+=users[id];}
    Check(sum>0,"Unplaced interaction data "+item.Name);placed+=sum;
   }
   Console.WriteLine(pair+" "+seen.Count+" families "+placed+" placements");
  }
  Console.WriteLine("Contact tiles "+tested+", ray queries "+queries+", surface hits "+hits);
  var results=new JObject{{"plans",plans},{"maxCells",maxCells},{"meadow",totalGrass},{"contactHits",hits},{"contactQueries",queries},
   {"physical",new JArray(colliders.OrderBy(x=>x))},{"models",new JArray(models.OrderBy(x=>x))},{"scene",new JArray(requested.OrderBy(x=>x))},{"familyRows",new JArray(users)}};
  distant.ExceptWith(requested);
  foreach(var f in distant)Check((string)bundle.route[f]["domain"]=="Terrain"&&(string)bundle.route[f]["layer"]=="LOD_Far","Unexpected guarded path "+f);
  results["guardedAlternate"]=new JArray(distant.OrderBy(x=>x));
  Console.WriteLine("Alternate far meshes excluded only when border protection is enabled "+distant.Count);
  File.WriteAllText(Path.Combine(outDir,"RuntimeRoutes.json"),results.ToString());
  var thresholds=new JArray();var reachable=new HashSet<string>();
  for(int k=0;k<w.families.Length;k++){
   var fam=w.families[k];var levels=new HashSet<int>();
   for(int j=0;j<=8000;j++){
    int l=fam.Level(j*.1,HVRules.Fov(41),-1,true);
    if(l==3)continue;
    levels.Add(l);
   }
   foreach(int l in levels)foreach(string f in w.paths[fam.ids[l]])reachable.Add(f);
   thresholds.Add(new JArray(levels.OrderBy(x=>x)));
  }
  foreach(var tuft in meadow.models)foreach(var part in tuft)reachable.Add(part);
  Console.WriteLine($"Reachable model paths {reachable.Count} / {models.Count} under LOD rules, FOV 41");
  File.WriteAllText(Path.Combine(outDir,"Lod.json"),new JObject{{"levels",thresholds},{"paths",new JArray(reachable.OrderBy(x=>x))}}.ToString());
  var trimmed=new System.Collections.Concurrent.ConcurrentBag<string>();int decoded=0;
  Parallel.ForEach(bundle.geometry.Properties(),new ParallelOptions{MaxDegreeOfParallelism=3},f=>{
   var geo=bundle.Model(f.Name);
   var prior=geo.draws.Select(d=>d.indices.Length).ToArray();
   geo.FitShore((string)bundle.route[f.Name]["source"]);
   for(int j=0;j<prior.Length;j++){
    var dr=geo.draws[j];
    if(prior[j]!=dr.indices.Length||dr.indices.Length==0)trimmed.Add(f.Name+";"+j+";"+dr.material+";"+(prior[j]/3)+";"+dr.indices.Length/3);
   }
   Interlocked.Increment(ref decoded);
  });
  File.WriteAllLines(Path.Combine(outDir,"shore.txt"),trimmed.OrderBy(x=>x));Check(decoded==4179,"Mesh decoder count");
  Console.WriteLine("PASS original C# loaders, "+decoded+" geometry digests, "+requested.Count+" planned scene parts, "+models.Count+" family and meadow paths, "+colliders.Count+" collision paths.");
 }
}
