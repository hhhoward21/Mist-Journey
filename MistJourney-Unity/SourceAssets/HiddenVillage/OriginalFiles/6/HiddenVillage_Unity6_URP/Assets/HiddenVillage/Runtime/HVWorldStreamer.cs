using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using Newtonsoft.Json.Linq;
using Watch=System.Diagnostics.Stopwatch;

namespace HiddenVillage {
 [RequireComponent(typeof(Camera))]
 public sealed class HVWorldStreamer : MonoBehaviour {
  [Min(1)] public int maxConcurrentChunkLoads=2;
  [Min(1)] public int maxChunkActivationsPerFrame=1;
  [Min(.1f)] public float frameUploadBudgetMs=3.5f;
  [Min(128)] public int cacheMiB=1536;
  [Min(128)] public float staticRadius=285;
  [Tooltip("Extra diagnostic option. Hold near geometry for source tiles with non-matching near/far edge samples. Uses more memory.")]
  public bool protectTerrainBorders;
  public Material template;
  public readonly HVTreeSpeciesSwapper Trees=new HVTreeSpeciesSwapper();
  public static HVWorldStreamer Active{get;private set;}
  public bool CanReadEnvironment=>busy.Count<Math.Min(8,Math.Max(1,maxConcurrentChunkLoads));
  public bool GroundLoaded(string k)=>active.TryGetValue("Terrain/"+k,out var unit)&&unit.req.level!=1;
  public bool Limited=>plan!=null&&plan.pilotCell!=null;
  public int Pending=>busy.Count+queue.Count;
  public int Missing=>rendererHV?.unavailable??0;
  public int BatchCount=>rendererHV?.submissions??0;
  public int StaticCount=>rendererHV?.staticSubmissions??0;
  public int LiveCount=>active.Count;
  public long CacheBytes=>cache?.Bytes??0;
  public bool Settled=>World!=null&&PhysicsReady&&Pending==0&&Missing==0&&!Trees.Busy&&
   !(HVAtmosphere.Active&&HVAtmosphere.Active.Busy)&&AllReady();
  bool AllReady(){
   foreach(var p in goals)if(!active.TryGetValue(p.Key,out var v)||v.req.level!=p.Value.level)return false;
   return true;
  }
  public bool Running=>lifetime!=null;
  public bool PhysicsReady{get;private set;}
  public string State{get;private set;}="串流尚未啟動";
  public string RecentIssue{get;private set;}="";
  public HVLandmarkAndWaterManager World{get;private set;}
  public int overshoots,failures,cancelled;
  public float longestSlice;
  public string Stats{
   get{
    if(!Running||World==null)return State;
    return $"{State}   格號 {location}  ·  就緒 {active.Count}  ·  讀取 {busy.Count}  ·  等候 {waiting}\n"+
     $"物理 {solidCells}/{plan.physics} 格   {solids} 個碰撞體   ·   可行走 {(PhysicsReady?"是":"否")}\n"+
     $"實例 {rendererHV.drawn:N0} 筆   等模型 {rendererHV.unavailable:N0} 筆   視錐外 {rendererHV.culled:N0} 批，另略過 {rendererHV.individualCull:N0} 筆\n"+
     $"送出實例 {rendererHV.submissions:N0} 批   靜態 {rendererHV.staticSubmissions:N0} 批   快取估算 {cache.Bytes/1048576f:F0} MiB\n"+
     $"取消 {cancelled}   失敗 {failures}   上傳超時 {overshoots} 幀   最長 {longestSlice:F1} ms";
   }
  }
  sealed class Unit:IDisposable {
   public HVRequest req;public HVAssetCache.Lease lease;public HVPhysicsStreamer solids;
   public HVCellReader cell;public sbyte[] levels;
   public readonly List<HVAssetCache.Part> parts=new List<HVAssetCache.Part>();
   public void Dispose(){solids?.Dispose();lease?.Dispose();}
  }
  sealed class Job {
   public HVRequest req;public CancellationTokenSource stop;
  }
  CancellationTokenSource lifetime;
  readonly Dictionary<string,Unit> active=new Dictionary<string,Unit>();
  readonly Dictionary<string,Job> busy=new Dictionary<string,Job>();
  readonly Dictionary<string,float> retry=new Dictionary<string,float>();
  readonly Dictionary<string,HVRequest> goals=new Dictionary<string,HVRequest>();
  readonly List<string> retire=new List<string>();
  readonly List<HVRequest> queue=new List<HVRequest>();
  readonly Queue<Unit> prepared=new Queue<Unit>();
  readonly Watch timer=new Watch();
  HVInstancedRenderer rendererHV;
  Func<int,List<HVAssetCache.Part>> demand;
  HVStreamPlan plan;HVAssetCache cache;Camera view;HVExplorer explorer;
  Unit[] models;float[] lastNeed;string[] modelKeys;
  float evaluateAt;int frame=-1,waiting,solids,solidCells;
  string location;bool resetLod;
  void OnEnable(){Active=this;if(!GetComponent<HVRuntimeTelemetryExporter>())gameObject.AddComponent<HVRuntimeTelemetryExporter>();view=GetComponent<Camera>();explorer=GetComponent<HVExplorer>();}
  void OnDisable(){if(Active==this)Active=null;StopWorld();}
  public async void Launch(string path,int pilot,bool limited=false){
   StopWorld();
   if(!SystemInfo.supportsInstancing||SystemInfo.graphicsShaderLevel<35||!template||!template.shader.isSupported){
    State="顯示裝置或 Shader 不支援此實例模式，停止載入。";Debug.LogWarning(State);return;
   }
   if(HVPreview.Active){HVPreview.Active.Clear();HVPreview.Active.enabled=false;}
   lifetime=new CancellationTokenSource();var stop=lifetime.Token;
   State="背景重驗資產與分區";RecentIssue="";cancelled=failures=overshoots=0;longestSlice=0;
   try{
    var data=await Task.Run(()=>new HVLandmarkAndWaterManager(new HVBundle(path,true,stop)),stop);
    stop.ThrowIfCancellationRequested();
    var pilots=await Task.Run(()=>{
     var shots=HVIO.Json(Path.Combine(data.bundle.root,"E3_Binary","Diagnostic_Slices.json"));
     if(pilot==6){
      var fx=HVIO.Json(Path.Combine(data.bundle.root,"E2","Streaming","Dynamic_FX_Emitters.json"));
      var clock=HVSurvey.Views(data.bundle,fx)[6];
      ((JArray)shots["pilots"]).Add(new JObject{{"eye",new JArray(clock.eye)},{"target",new JArray(clock.target)}});
     }
     return shots;
    },stop);
    stop.ThrowIfCancellationRequested();
    var look=HVAtmosphere.Active;if(look)await look.Prepare(data.bundle,stop);stop.ThrowIfCancellationRequested();
    World=data;Trees.Attach(data.bundle,Gate,Sample);plan=new HVStreamPlan(data);cache=new HVAssetCache(Math.Max(128,cacheMiB)*1048576L);
    rendererHV=new HVInstancedRenderer();demand=RequireModel;
    models=new Unit[data.paths.Length];lastNeed=new float[models.Length];modelKeys=new string[models.Length];
    for(int i=1;i<models.Length;i++){modelKeys[i]="M/"+i;lastNeed[i]=-100;}
    explorer.Begin(this,(JArray)pilots["pilots"]);
    explorer.Pilot(pilot);
    if(limited)plan.Pin(pilot,transform.position.x,transform.position.z);
    if(look)look.Begin(data.bundle,cache,template,null,Gate,Sample);
    State=limited?$"限定試點 {plan.pilotCell}  ·  {plan.pilotTiles.Count} 格":"全村串流中";
   }catch(OperationCanceledException){}
   catch(Exception ex){if(!stop.IsCancellationRequested){StopWorld();State=ex.Message;Debug.LogException(ex);}}
  }
  public void StopWorld(){
   if(lifetime==null)return;
   GetComponent<HVRuntimeTelemetryExporter>()?.Cancel();
   Trees.Stop();HVAtmosphere.Active?.End();lifetime.Cancel();lifetime.Dispose();lifetime=null;
   foreach(var j in busy.Values)j.stop.Cancel();busy.Clear();
   foreach(var u in active.Values)u.Dispose();active.Clear();
   while(prepared.Count>0)prepared.Dequeue().Dispose();
   cache?.Dispose();cache=null;World=null;plan=null;models=null;goals.Clear();queue.Clear();retry.Clear();
   timer.Reset();frame=-1;elapsed=0;waiting=solids=solidCells=0;location=null;PhysicsReady=false;State="已停止串流";explorer?.End();
   if(isActiveAndEnabled){var preview=GetComponent<HVPreview>();if(preview)preview.enabled=true;}
  }
  public void Jumped(){PhysicsReady=false;plan?.Reset();evaluateAt=0;resetLod=true;location=null;}
  public bool ReadyAt(Vector3 position){
   if(!PhysicsReady||World==null)return false;
   int x=HVRules.Coord(position.x),z=HVRules.Coord(position.z);
   return location==x+"_"+z&&World.tiles.ContainsKey(location)&&(!Limited||location==plan.pilotCell);
  }
  bool Live(string id)=>active.ContainsKey(id);
  List<HVAssetCache.Part> RequireModel(int signed){
   int i=Math.Abs(signed);var u=models[i];
   if(signed>0||u!=null)lastNeed[i]=Time.unscaledTime;
   return u?.parts;
  }
  void SetGoals(){
   var eye=view.transform.position;var foot=explorer.Anchor;
   location=HVRules.Key(foot.x,foot.z);
   plan.Evaluate(eye.x,eye.y,eye.z,foot.x,foot.z,view.fieldOfView,Live,staticRadius,protectTerrainBorders);
   goals.Clear();foreach(var pair in plan.goal)goals.Add(pair.Key,pair.Value);
   for(int i=1;i<models.Length;i++){
    if(Time.unscaledTime-lastNeed[i]>(models[i]!=null?4f:1.25f))continue;
    string k=modelKeys[i];goals.Add(k,new HVRequest{kind=HVTaskKind.Prototype,key=k,model=i,priority=48,files=World.paths[i]});
   }
   retire.Clear();
   foreach(var pair in active){
    if(!goals.ContainsKey(pair.Key))retire.Add(pair.Key);
    else if(resetLod&&pair.Value.cell!=null)pair.Value.levels=HVBatchSelector.Cold(pair.Value.cell.records.Length);
   }
   resetLod=false;
   foreach(string key in retire){
    var u=active[key];active.Remove(key);if(u.req.model!=0)models[u.req.model]=null;u.Dispose();
   }
   foreach(var pair in busy)if(!Wanted(pair.Value.req)&&!pair.Value.stop.IsCancellationRequested){pair.Value.stop.Cancel();cancelled++;}
   queue.Clear();
   foreach(var pair in goals){
    var r=pair.Value;if(busy.ContainsKey(pair.Key)||(active.TryGetValue(pair.Key,out var unit)&&unit.req.level==r.level))continue;
    if(retry.TryGetValue(pair.Key,out float when)&&Time.unscaledTime<when)continue;
    queue.Add(r);
   }
   queue.Sort((x,y)=>y.priority.CompareTo(x.priority));waiting=queue.Count;
  }
  bool Wanted(HVRequest r)=>goals.TryGetValue(r.key,out var now)&&now.level==r.level;
  // Time only main-thread submission slices. A single Unity allocation/cook cannot be pre-empted.
  double elapsed;bool counted;
  void Sample(){
   if(!timer.IsRunning)return;
   timer.Stop();elapsed+=timer.Elapsed.TotalMilliseconds;timer.Reset();
   longestSlice=Math.Max(longestSlice,(float)elapsed);
   if(elapsed>frameUploadBudgetMs&&!counted){overshoots++;counted=true;}
  }
  void Frame(){
   if(frame==Time.frameCount)return;
   Sample();frame=Time.frameCount;elapsed=0;counted=false;
  }
  async Task Gate(CancellationToken ct){
   ct.ThrowIfCancellationRequested();Frame();Sample();
   while(elapsed>=Math.Max(.1f,frameUploadBudgetMs)){
    await Task.Yield();ct.ThrowIfCancellationRequested();Frame();Sample();
   }
   timer.Restart();
  }
  async Task Load(Job job,HVLandmarkAndWaterManager catalog){
   var r=job.req;var ct=job.stop.Token;
   Unit u=new Unit{req=r,lease=new HVAssetCache.Lease(cache)};bool submitted=false;
   try{
    switch(r.kind){
     case HVTaskKind.Instances:
      u.cell=await Task.Run(()=>catalog.bundle.Cell(r.tile.key),ct);ct.ThrowIfCancellationRequested();
      u.levels=HVBatchSelector.Cold(u.cell.records.Length);break;
     case HVTaskKind.Physics:
      var p=await Task.Run(()=>new HVPhysicsPlan(catalog,r.tile,catalog.bundle.Cell(r.tile.key),ct),ct);ct.ThrowIfCancellationRequested();
      await Gate(ct);u.solids=new HVPhysicsStreamer(r.tile.key);
      await u.solids.Upload(p,u.lease,r.tile.key,Gate,ct);break;
     default:
      foreach(var path in r.files){
       u.parts.Add(await HVAssetCache.Acquire(u.lease,catalog.bundle,path,template,ct,Gate,r.kind==HVTaskKind.Prototype,Sample));
       ct.ThrowIfCancellationRequested();Sample();
      }break;
    }
    ct.ThrowIfCancellationRequested();prepared.Enqueue(u);submitted=true;
   }catch(OperationCanceledException){}
   catch(Exception e){
    if(!ct.IsCancellationRequested){
     failures++;RecentIssue=r.key+"  "+e.Message;Debug.LogWarning("[HV] "+RecentIssue);
     retry[r.key]=Time.unscaledTime+12;
    }
   }finally{
    if(!ct.IsCancellationRequested)Sample();
    if(!submitted){
     u.Dispose();if(busy.TryGetValue(r.key,out var current)&&current==job)busy.Remove(r.key);
     job.stop.Dispose();
    }
   }
  }
  void Commit(){
   int allowance=Math.Max(1,maxChunkActivationsPerFrame),n=prepared.Count;
   while(n-->0&&allowance>0&&elapsed<Math.Max(.1f,frameUploadBudgetMs)){
    var u=prepared.Dequeue();var r=u.req;var job=busy[r.key];
    bool stale=job.stop.IsCancellationRequested||!Wanted(r);
    if(!stale&&!r.Allowed(Live,u.parts.Count,false)){prepared.Enqueue(u);continue;}
    job.stop.Dispose();busy.Remove(r.key);
    if(stale){u.Dispose();continue;}
    timer.Restart();
    active.TryGetValue(r.key,out var old);
    u.solids?.Enable();active[r.key]=u;
    if(r.model!=0)models[r.model]=u;
    old?.Dispose();allowance--;Sample();
   }
  }
  void LateUpdate(){
   if(World==null)return;
   try{
    Frame();Sample();cache.Collect();var position=explorer.Anchor;
    if(Time.unscaledTime>=evaluateAt||HVRules.Coord(position.x)+"_"+HVRules.Coord(position.z)!=location){
     evaluateAt=Time.unscaledTime+.2f;SetGoals();
    }
    Commit();
    int capacity=Math.Min(8,Math.Max(1,maxConcurrentChunkLoads));
    if(HVAtmosphere.Active&&HVAtmosphere.Active.Busy)capacity=Math.Max(0,capacity-1);
    while(queue.Count>0&&busy.Count<capacity&&elapsed<Math.Max(.1f,frameUploadBudgetMs)){
     int n=queue.Count-1;var r=queue[n];queue.RemoveAt(n);
     if(r.site!=null&&Array.Exists(r.site.requires,id=>!Live(id)))continue;
     if(busy.ContainsKey(r.key)||!Wanted(r))continue;
     var j=new Job{req=r,stop=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token)};
     busy.Add(r.key,j);_=Load(j,World);Sample();
    }
    waiting=queue.Count;solids=solidCells=0;
    Trees.Drawn=0;rendererHV.Begin(view);
    foreach(var u in active.Values){
     if(u.cell!=null)rendererHV.Draw(u.cell,Trees.Families??World.families,u.levels,demand,Trees);
     else if(u.solids!=null){solidCells++;solids+=u.solids.Count;}
     else if(u.req.kind==HVTaskKind.Scene)foreach(var p in u.parts)rendererHV.Static(p);
    }
    Trees.Drawn=rendererHV.swapped;PhysicsReady=World.tiles.ContainsKey(location)&&plan.physics>0&&solidCells==plan.physics;
   }catch(Exception e){StopWorld();State=e.Message;Debug.LogException(e);}
  }
 }
}
