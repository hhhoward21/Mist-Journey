using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using HiddenVillage;

class Check {
 static void Need(bool ok,string why){HVIO.Check(ok,why);}
 static float[] Planes(double[] xyz,double[] aim){
  var eye=new System.Numerics.Vector3((float)xyz[0],(float)xyz[1],(float)xyz[2]);
  var target=new System.Numerics.Vector3((float)aim[0],(float)aim[1],(float)aim[2]);
  var dir=System.Numerics.Vector3.Normalize(target-eye);
  var right=System.Numerics.Vector3.Normalize(System.Numerics.Vector3.Cross(System.Numerics.Vector3.UnitY,dir));
  var up=System.Numerics.Vector3.Cross(dir,right);
  float half=(float)Math.Tan(Math.PI/6),width=half*16/9;
  var normals=new[]{dir,-dir,dir*width+right,dir*width-right,dir*half+up,dir*half-up};
  var result=new float[24];
  for(int i=0;i<6;i++){
   var n=System.Numerics.Vector3.Normalize(normals[i]);int j=i*4;
   result[j]=n.X;result[j+1]=n.Y;result[j+2]=n.Z;
   result[j+3]=-System.Numerics.Vector3.Dot(n,eye)+(i==0?-.055f:i==1?4200f:0);
  }
  return result;
 }
 static void Main(string[] args){
  var b=new HVBundle(args[0],true);var w=new HVLandmarkAndWaterManager(b);
  var plan=new HVStreamPlan(w);var counts=new Dictionary<string,int>();
  var inventory=new HashSet<string>();var sum=new JObject();var tests=new JArray();
  int sharedUris=0,water=0,groups=0,atomic=0,deps=0,permanent=0;
  void Owner(string path){
   Need((bool)b.route[path]["visible"]&&!path.Contains("_SystemCarrier_"),"carrier leaked");
   Need(inventory.Add(path),"duplicate owner "+path);
  }
  foreach(var t in w.tiles.Values){
   foreach(var file in t.world.Concat(t.herb0).Concat(t.herb1))Owner(file);
  }
  foreach(var s in w.sites.Values){
   foreach(var file in s.near.Union(s.far))Owner(file);
   if(s.terrain){
    string Source(string uri)=>(string)b.route[uri]["source"];
    Need(s.guarded.Select(Source).ToHashSet().SetEquals(s.near.Select(Source)),"safe mode coverage");
    Need(s.guarded.All(uri=>!HVEdgeGuard.Keys.Contains(s.key+"/"+Source(uri))||(string)b.route[uri]["layer"]=="Near"),"guard leaked");
   }
   if(s.water){water+=s.near.Length;continue;}
   if(!s.terrain){groups++;sharedUris+=s.near.Intersect(s.far).Count();}
   else permanent+=s.near.Intersect(s.far).Count();
   Need(!HVRules.Near(s.mid+16,s.mid,s.band,0)&&HVRules.Near(s.mid-16,s.mid,s.band,1),"landmark boundary");
   Need(HVRules.Near(s.mid,s.mid,s.band,0)&&!HVRules.Near(s.mid,s.mid,s.band,1),"landmark oscillation");
   foreach(var list in new[]{s.near,s.far}){
    Need(!s.CanCommit(list.Length-1,list.Length,id=>true,false),"partial group");
    Need(!s.CanCommit(list.Length,list.Length,id=>true,true),"cancelled submission");
    Need(s.CanCommit(list.Length,list.Length,id=>true,false),"full group");
    if(s.requires.Length>0){
     Need(!s.CanCommit(list.Length,list.Length,id=>false,false),"missing water accepted");
     Need(s.requires.All(id=>w.sites[id].water),"unresolved water");deps++;
    }
    atomic++;
   }
  }
  Need(inventory.SetEquals(b.route.Properties().Where(p=>(bool)p.Value["visible"]).Select(p=>p.Name)),"owner coverage");
  Need(groups==10&&water==185&&sharedUris==33&&deps==4,"resident groups");
  Need(inventory.Any(p=>(string)b.route[p]["source"]=="O0687")&&inventory.Any(p=>(string)b.route[p]["source"]=="O0987"),"ground");
  Need(HVRules.Herb(51,50,120,0)==0&&HVRules.Herb(51,50,120,1)==1&&HVRules.Herb(123,50,120,1)==2&&HVRules.Herb(119,50,120,2)==2&&HVRules.Herb(117,50,120,2)==1,"herb hysteresis");
  int familyChecks=0,hard=0,sharedLOD=0;
  foreach(var f in w.families){
   Need(f.Level(0,1,-1)==0&&f.Level(f.cull*2,1,0)==3,"family near/far");
   if(f.limit>0){
    Need(f.Level(f.limit+.001,.3,0)==3,"view limit stretched");hard++;
   }else{
    Need(f.Level(f.first*1.05,1,0)==0&&f.Level(f.first*1.05,1,1)==1&&f.Level(f.second*.97,1,2)==2&&f.Level(f.second*.97,1,1)==1,"instance hysteresis");
   }
   if(f.ids.Distinct().Count()<3)sharedLOD++;
   Need(f.ids.All(id=>w.paths[id].Length>0),"bad LOD");familyChecks++;
  }
  Need(HVRules.Fov(45)<HVRules.Fov(60)&&HVRules.Fov(60)<HVRules.Fov(90),"FOV");
  Need(HVRules.Sign(-1)==1&&HVRules.Sign(1e-12)==0,"sign buckets");
  Need(HVRules.Coord(-128)==1&&HVRules.Coord(.001)==-1&&HVRules.Coord(-127.999)==0&&HVRules.Coord(128.001)==-2,"floor");
  int cold=0,reachable=0,maxNear=0;
  var selected=new HashSet<string>();
  foreach(var t in w.tiles.Values){
   double x=-128*t.x-64,z=-128*t.z-64;
   plan.Reset();plan.Evaluate(x,4,z,x,z,60,k=>false);
   Need(plan.nearTerrain==0&&plan.goal.ContainsKey("P/"+t.key),"cold");cold++;
   plan.Evaluate(x,4,z,x,z,60,k=>true);
   Need(plan.goal["Terrain/"+t.key].level==0&&plan.nearTerrain<195,"terrain global near");
   Need(plan.goal.Values.Count(q=>q.site!=null&&q.site.water)==7,"missing resident water");
   var physKeys=plan.goal.Values.Where(q=>q.kind==HVTaskKind.Physics).Select(q=>q.key).ToHashSet();
   Need(physKeys.Count==w.tiles.Values.Count(q=>Math.Max(Math.Abs(q.x-t.x),Math.Abs(q.z-t.z))<=1),"wrong ring");
   plan.Evaluate(x+800,88,z-400,x,z,90,k=>true);
   Need(physKeys.SetEquals(plan.goal.Values.Where(q=>q.kind==HVTaskKind.Physics).Select(q=>q.key)),"camera affected collisions");
   plan.Evaluate(x,4,z,x,z,60,k=>true);maxNear=Math.Max(maxNear,plan.nearTerrain);
   selected.Clear();
   foreach(var task in plan.goal.Values)foreach(var path in task.files)Need(selected.Add(path),"double draw "+path);
   reachable++;
  }
  long expanded=0,stored=0;int phys=0,proxy=0,shared=0,frames=0,staticParts=0,max=0;
  var corners=new HashSet<int>();var sources=new bool[257271];var batcher=new HVBatchSelector();
  var rejected=new float[24];rejected[0]=1;rejected[3]=-50000;
  var all=new float[24];int visible=0,batches=0,blocked=0,empty=0,splitCalls=0,maxDraw=0,boards=0;
  var table=new Dictionary<string,HVCellReader>();
  foreach(var t in w.tiles.Values){
   var c=b.Cell(t.key);table[t.key]=c;
   var physics=new HVPhysicsPlan(w,t,c,default);phys+=physics.pieces.Count;
   foreach(var p in physics.pieces){
    max=Math.Max(max,p.xyz.Length/3);
    Need(p.xyz.Length/3<65000&&p.xyz.All(HVIO.Finite)&&p.indices.All(a=>a>=0&&a<p.xyz.Length/3),"invalid physics");
    Need(p.layer==8||p.layer==9||p.layer==10,"physics layer");
   }
   foreach(var row in HVPhysicsPlan.Rows(w,t,c)){
    Need(w.ids[row.model]!="O0896","frame1261");
    if(row.source>=0)Need(corners.Add(row.source),"repeated proxy");
   }
   boards+=t.physics.Count(uri=>(string)b.route[uri]["source"]=="O1246");
   expanded+=physics.triangles;stored+=physics.storedTriangles;proxy+=physics.proxies;frames+=physics.frames;staticParts+=physics.staticParts;shared+=physics.sharedInstances;
   var last=HVBatchSelector.Cold(c.records.Length);
   if(last.Length==0)empty++;
   foreach(var batch in c.batches){
    batches++;var family=w.families[batch.family];
    Need(!batcher.Select(c,batch,family,last,rejected,0,0,0,1),"outside frustum");blocked++;
    double x=-(128*t.x+64),z=-(128*t.z+64);
    Need(batcher.Select(c,batch,family,last,all,x,0,z,1),"inside frustum");
    int n=0;
    for(int k=0;k<batcher.groups;k++){
     int count=batcher.count[k];n+=count;
     for(int offset=0;offset<count;offset+=HVBatchSelector.Capacity){
      int size=Math.Min(count-offset,HVBatchSelector.Capacity);
      maxDraw=Math.Max(maxDraw,size);Need(size<=511&&size!=0,"draw count");splitCalls++;
      for(int i=0;i<size;i++){
       int r=batcher.rows[k][offset+i];var rec=c.records[r];
       Need(!sources[rec.matrixRow]&&family.ids[last[r]]==batcher.requested[k]&&rec.sign==batch.sign,"row order or duplicate");sources[rec.matrixRow]=true;
       for(int j=0;j<4;j++)Need(HVIO.Finite(c.rgba[r*4+j]),"tint");
      }
     }
    }
    visible+=n;Need(n+batcher.skipped==batch.count,"batch loss");
   }
  }
  Need(boards==2&&staticParts==1143&&frames==11&&proxy==45504&&shared==1548&&empty==5&&batches==24071,"counts");
  var views=(JArray)HVIO.Json(Path.Combine(b.root,"E3_Binary/Diagnostic_Slices.json"))["pilots"];
  foreach(var view in views){
   var eye=view["eye"].Values<double>().ToArray();plan.Reset();plan.Evaluate(eye[0],eye[1],eye[2],eye[0],eye[2],60,k=>true);
   var frustum=Planes(eye,view["target"].Values<double>().ToArray());
   int inView=0,frustumRejected=0,calls=0,frustumBatches=0;
   var histCamera=HVBatchSelector.Cold(0);int pointCulled=0;
   long filtered=0,coarseOnly=0;var needed=new HashSet<int>();
   var levels=new int[4];var models=new HashSet<int>();long triangles=0,level0=0;int n=0;
   foreach(var u in plan.goal.Values.Where(u=>u.kind==HVTaskKind.Instances)){
    var c=table[u.tile.key];var hist=HVBatchSelector.Cold(c.records.Length);histCamera=HVBatchSelector.Cold(c.records.Length);
    foreach(var batch in c.batches){
     var f=w.families[batch.family];
     bool intersects=HVRules.Visible(batch.bounds,frustum);
     if(intersects)frustumBatches++;else frustumRejected++;
     batcher.Select(c,batch,f,hist,all,eye[0],eye[1],eye[2],1);
     if(intersects){
      batcher.Select(c,batch,f,histCamera,frustum,eye[0],eye[1],eye[2],1);
      pointCulled+=batcher.offscreen;
     }
     if(intersects)for(int v=0;v<batcher.groups;v++){
      int model=batcher.requested[v];
      calls+=(batcher.count[v]+255)/256*w.paths[model].Sum(path=>b.geometry[path]["materials"].Count());
     }
     for(int j=batch.start;j<batch.start+batch.count;j++){
      int l=hist[j];levels[l]++;n++;
      if(l==3)continue;
      if(intersects)coarseOnly+=(long)b.table["models"][f.ids[l]-1]["triangles"];
      if(intersects&&f.Within(c,j,frustum)){inView++;needed.Add(f.ids[l]);filtered+=(long)b.table["models"][f.ids[l]-1]["triangles"];}
      models.Add(f.ids[l]);triangles+=(long)b.table["models"][f.ids[l]-1]["triangles"];
      level0+=(long)b.table["models"][f.ids[0]-1]["triangles"];
     }
    }
   }
   Need(inView>0&&frustumRejected>0&&filtered<=triangles,"Frustum test");
   var probes=new JObject{{"keptBatches",frustumBatches},{"additionalInstanceCull",pointCulled},{"batchOnlyTriangles",coarseOnly},{"rejectedBatches",frustumRejected},{"instanceRows",inView},{"modelIDs",needed.Count},{"triangles",filtered},{"estimatedSubmeshSubmissions",calls}};
   tests.Add(new JObject{{"frustum16x9",probes},{"location",(string)view["name"]},{"physicsCells",plan.physics},{"visibleTerrainNear",plan.nearTerrain},{"instanceCells",plan.liveCells},{"modelIDs",models.Count},{"lod012AndDistanceCulled",new JArray(levels)},{"outsideLoadedCells",257271-n},{"lod0TrianglesSameRows",level0},{"selectedTriangles",triangles}});
  }
  sum["phase"]="B4.4E-3B";sum["offline"]="PASS";sum["unity6Editor"]="NOT_RUN";sum["gpu"]="NOT_RUN";sum["walk"]="NOT_RUN";
  sum["selectionScope"]="Production CPU distance selection at 60-degree vertical FOV. Main counts use all directions. frustum16x9 fields additionally test the actual view direction and batch AABBs. No static surfaces in instance costs.";
  sum["residency"]=new JObject{{"cellCentres",reachable},{"coldBootCentres",cold},{"nearTerrainPeakAtCentres",maxNear},{"uniqueVisualURIs",inventory.Count},{"duplicateOwners",0},{"residentWaterParts",water},{"landmarks",groups},{"sharedLandmarkUris",sharedUris},{"nearOnlyTerrainSourceCells",w.reservedNear},{"nearOnlyTerrainFiles",permanent},{"optionalGuardPairs",HVEdgeGuard.Keys.Count},{"commitScenarios",atomic},{"blockedMissingDependencyScenarios",deps},{"directionsChecked","Near and Far, partial, complete, cancelled"}};
  sum["instances"]=new JObject{{"families",familyChecks},{"hardLimits",hard},{"repeatedLOD",sharedLOD},{"inputRows",sources.Length},{"candidateBatches",batches},{"rejectedAllOutside",blocked},{"populationAtOwnCellCentres",visible},{"distanceRejectedAtOwnCellCentres",sources.Length-visible},{"splitGroupsBeforeParts",splitCalls},{"maxSplit",maxDraw},{"staticOnly",empty}};
  sum["physics"]=new JObject{{"staticParts",staticParts},{"uniqueInstanceProxies",corners.Count},{"activeFrames",frames},{"bridgeBoards",boards},{"inactiveFrame1261",true},{"largeSharedRockInstances",shared},{"pieceGroupsByCell",phys},{"maxVertices",max},{"expandedTriangles",expanded},{"storedTrianglesBeforeCrossCellReuse",stored},{"playerRingsCompared",reachable}};
  sum["sites"]=tests;
  File.WriteAllText(args[1],sum.ToString());Console.WriteLine("PASS "+reachable+" / "+batches+" / "+proxy);
 }
}
