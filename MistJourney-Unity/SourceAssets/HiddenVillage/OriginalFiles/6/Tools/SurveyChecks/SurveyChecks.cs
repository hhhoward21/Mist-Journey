using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Linq;
using System.IO;
using System.Text;
using HiddenVillage;
using Newtonsoft.Json.Linq;
class SurveyChecks {
 static void Check(bool ok,string msg){if(!ok)throw new InvalidDataException(msg);}
 static void Fixture(string file,float y,float h){
  // Two static nodes. The second uses opposite handedness and a translated base.
  var g=JObject.Parse(@"{'asset':{'version':'2.0'},'scene':0,'scenes':[{'nodes':[0]}],
  'nodes':[{'translation':[0,1,0],'children':[1,2]},{'mesh':0},{'mesh':0,'scale':[-1,1,1]}],
  'meshes':[{'primitives':[{'attributes':{'POSITION':0},'indices':1,'material':0}]}],
  'materials':[{'pbrMetallicRoughness':{'baseColorFactor':[0.8,0.5,0.3,1]}}],
  'buffers':[{'byteLength':42}],'bufferViews':[{'buffer':0,'byteLength':36},{'buffer':0,'byteOffset':36,'byteLength':6}],
  'accessors':[{'bufferView':0,'count':3,'type':'VEC3','componentType':5126},{'bufferView':1,'count':3,'type':'SCALAR','componentType':5123}]}");
  var json=Encoding.UTF8.GetBytes(g.ToString(Newtonsoft.Json.Formatting.None));int n=(json.Length+3)&~3;
  using(var s=new BinaryWriter(File.Create(file))){
   s.Write(0x46546c67);s.Write(2);s.Write(28+n+44);s.Write(n);s.Write(0x4e4f534a);s.Write(json);
   for(int i=json.Length;i<n;i++)s.Write((byte)32);
   s.Write(44);s.Write(0x004e4942);
   foreach(float x in new[]{0f,y,0f,3f,y,0f,1f,y+h,0f})s.Write(x);
   for(ushort i=0;i<3;i++)s.Write(i);s.Write((ushort)0);
  }
 }
 static void Main(string[] args){
  var b=new HVBundle(args[0],true);var w=new HVLandmarkAndWaterManager(b);var spec=HVTreeRules.Slots(b);
  var tour=new HVSurvey(b);
  string dir=Path.Combine(Path.GetTempPath(),"HV-fixture-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
  try{
   Fixture(Path.Combine(dir,"a.glb"),-3,6);Fixture(Path.Combine(dir,"b.glb"),0,3);Fixture(Path.Combine(dir,"c.glb"),1,2);Fixture(Path.Combine(dir,"flat.glb"),1,0);
   File.WriteAllText(Path.Combine(dir,"bad.glb"),"broken");
   var roles=(JObject)b.handoff["swapRoles"];var entries=new JObject();
   foreach(var p in roles.Properties())if(HVTreeRules.Whole((string)p.Value["role"]))entries.Add(p.Name,JObject.Parse(@"{'heightScale':1.125,'choices':[{'key':'original','weight':1},{'key':'a','weight':2,'L0':'a.glb','L1':'b.glb','L2':'c.glb'},{'key':'b','weight':1,'L0':'c.glb','L1':'b.glb','L2':'a.glb','heightScale':0.95}]}"));
   var doc=new JObject{{"schema",1},{"slots",entries}};
   var text=doc.ToString();var cfg=HVTreeRules.Build(b,dir,text,default);var bind=new HVTreeRules.Binding(b,cfg);
   var second=HVTreeRules.Build(b,dir,text,default);Check(second.digest==cfg.digest,"Hash unstable");
   var orig=new HVTreeRules.Binding(b,HVTreeRules.Build(b,dir,"{\"schema\":1,\"slots\":{}}",default));Check(orig.families.All(f=>f.renderKey==null)&&orig.external.Count==0,"reset");
   var mock=cfg.trees.Values.First();Check(mock.pieces.Count==2&&mock.pieces[0].geo.draws[0].indices.SequenceEqual(new[]{0,2,1})&&mock.pieces[1].geo.draws[0].indices.SequenceEqual(new[]{0,1,2}),"Winding");
   HVTreeRules.Fit(12,-2,5,-4,.8,out double sc,out double y);Check(Math.Abs(y-4*sc+2)<1e-7,"Base translation");
   var examples=(JObject)entries["Cherry_A"];
   var bad=new JArray();
   void Reject(string name,string input){
    try{HVTreeRules.Build(b,dir,input,default);}catch(Exception ex)when(ex is InvalidDataException||ex is IOException||ex is Newtonsoft.Json.JsonException||ex is UnauthorizedAccessException){bad.Add(name);return;}
    throw new Exception("Rejected test accepted "+name);
   }
   string One(string slot)=>new JObject{{"schema",1},{"slots",new JObject{{slot,examples.DeepClone()}}}}.ToString(Newtonsoft.Json.Formatting.None);
   foreach(var p in roles.Properties())if(entries[p.Name]==null)Reject("locked "+p.Name,One(p.Name));
   var single=One("Cherry_A");Reject("unknown",One("not-a-slot"));Reject("escape",single.Replace("a.glb","../a.glb"));Reject("missing",single.Replace("a.glb","none.glb"));Reject("flat",single.Replace("a.glb","flat.glb"));Reject("corrupt",single.Replace("a.glb","bad.glb"));Reject("level",single.Replace(",\"L2\":\"c.glb\"",""));Reject("weight",single.Replace("\"weight\":2","\"weight\":0"));Reject("key",single.Replace("\"key\":\"b\"","\"key\":\"a\""));Reject("nonfinite",single.Replace("1.125","NaN"));
   try{HVTreeRules.Build(b,dir,text,new CancellationToken(true));throw new Exception("Uncancelled");}catch(OperationCanceledException){bad.Add("cancel");}
   int total=0,trees=0,locked=0,proxy=0,maxGroup=0,maxDraw=0,treesOnly=0;double error=0,worldError=0;
   var chosen=new int[3];var samples=new Dictionary<string,int>();var sel=new HVBatchSelector();var planes=new float[24];var seen=new HashSet<int>();
   foreach(var key in w.tiles.Keys){
    var cell=b.Cell(key);var state=HVBatchSelector.Cold(cell.records.Length);
    foreach(var batch in cell.batches){
     var f=bind.families[batch.family];var src=w.families[batch.family];
     var fam=b.table["families"][batch.family];string tag=(string)fam["swapSlot"];
     Check(f.collider==src.collider&&f.ids.SequenceEqual(src.ids),"Prototype change");
     if(f.renderKey!=null){
      int start=batch.start*12;
      sel.Select(cell,batch,f,state,planes,cell.matrices[start+3],cell.matrices[start+7],cell.matrices[start+11],1);
      maxGroup=Math.Max(sel.groups,maxGroup);
      int got=sel.skipped+sel.offscreen;
      for(int k=0;k<sel.groups;k++){
       for(int i=0;i<sel.count[k];i++){
        int row=sel.rows[k][i];Check(sel.requested[k]==f.renderKey(cell.records[row].seed,state[row]),"Batch order");got++;
       }
       maxDraw=Math.Max(maxDraw,Math.Min(HVBatchSelector.Capacity,sel.count[k]));
      }Check(got==batch.count,"Lost row");
     }
     for(int i=batch.start;i<batch.start+batch.count;i++){
      var row=cell.records[i];Check(seen.Add(row.matrixRow),"Duplicate");total++;if(row.collider>0)proxy++;
      if(f.category!="Tree"){Check(f.renderKey==null,"Non-tree changed");continue;}trees++;
      if(tag==null||!entries.ContainsKey(tag)){Check(f.renderKey==null,"Locked");locked++;continue;}
      treesOnly++;samples[tag]=1+(samples.TryGetValue(tag,out var count)?count:0);
      var slot=cfg.slots[tag];int pick=slot.Select(row.seed);chosen[pick]++;
      Check(pick==second.slots[tag].Select(row.seed),"Replay drift");
      for(int l=0;l<3;l++){
       int id=f.renderKey(row.seed,l);var choice=slot.options[pick];
       if(choice.original){Check(id==src.ids[l],"Original changed");continue;}
       var obj=bind.external[-id-1];Check(obj.choice==choice&&obj.level==l,"Choice changed");
       var model=choice.trees[l];double s=choice.scales[l],t=choice.offsets[l],expected=(double)spec[tag]["baseY"];
       double height=(double)spec[tag]["heightM"]*(pick==1?1.125:.95);
       Check(Math.Abs(s*model.Height-height)<1e-6,"Scale");
       float baseY=(float)model.min[1]*(float)s+(float)t;
       error=Math.Max(error,Math.Abs(baseY-expected));
       for(int ax=0;ax<3;ax++){
        int j=i*12+ax*4;float a=cell.matrices[j+1],d=cell.matrices[j+3];
        double got=(a*(float)s)*(float)model.min[1]+(d+a*(float)t);
        worldError=Math.Max(worldError,Math.Abs(got-(d+a*expected)));
       }
      }
     }
    }
   }
   Check(total==257271&&trees==59877&&proxy==45504&&chosen.All(v=>v>0)&&error<.0005&&worldError<.0005&&samples.Count==67,"Tree count/fit "+total+" "+trees+" "+proxy+" "+samples.Count+" "+worldError);
   var pilot=new JArray();for(int j=0;j<tour.views.Count;j++){
    var shot=tour.views[j];var pt=shot.eye;var p=new HVStreamPlan(w);p.Pin(j,pt[0],pt[2]);
    p.Evaluate(pt[0],pt[1],pt[2],pt[0],pt[2],60,k=>false);
    Check(p.liveCells<=9&&p.liveCells==p.physics&&p.physics>0&&p.nearTerrain==p.physics,"Leaked pilot");
    foreach(var act in p.goal.Values){if(act.site!=null)Check(act.site.requires.All(k=>p.goal.ContainsKey(k)),"Water dependencies");if(act.tile!=null)Check(p.pilotTiles.Contains(act.tile.key),"Tile leak");}
    pilot.Add(JObject.FromObject(new{shot.label,p.pilotCell,p.liveCells,p.physics,p.nearTerrain,sites=p.pilotSites.OrderBy(x=>x,StringComparer.Ordinal).ToArray()}));
   }
   int unknown=tour.routes.Concat(tour.doors).Count(q=>!w.tiles.ContainsKey(q.Tile));Check(unknown==0,"Probe outside grid "+unknown);
   var result=JObject.FromObject(new{phase="B4.4E-3D",offline="PASS",experimental="temporary GLB fixture only",total,trees,locked,wholeTreeRows=treesOnly,proxy,slots=roles.Count,unlocked=entries.Count,blocked=roles.Count-entries.Count,choices=chosen,bySlot=samples,anchorMaxLocalM=error,anchorMaxWorldAxisM=worldError,maxGroup,maxDraw,modelHashRepeat=true,bad,passEmptyRestore=true,views=pilot,routeSamples=tour.routes.Count,doorSamples=tour.doors.Count,unknown,edges=tour.edges.Select(q=>new{q.index,q.name,q.local,q.Tile,expected=tour.legacy[q.index]["offsetProbeHit"],errorM=HVSurvey.Distance(q.p,tour.legacy[q.index]["xyz"].Values<double>().ToArray())}).ToArray(),unity6="NOT_RUN",gpu="NOT_RUN",playMode="NOT_RUN",fps="NOT_RUN",capsule="NOT_RUN"});
   File.WriteAllText(args[1],result.ToString());Console.WriteLine("PASS "+total+" / "+treesOnly+" / "+locked);
  }finally{Directory.Delete(dir,true);}
 }
}
