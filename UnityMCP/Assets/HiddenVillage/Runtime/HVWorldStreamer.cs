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
  public static string WorldPath(){
   string path=Environment.GetEnvironmentVariable("HV_BUNDLE_PATH");
   if(!string.IsNullOrWhiteSpace(path))return Path.GetFullPath(path);
   // Never fall back to the E4 test bundle when playing the production scene.
   string project=Path.GetFullPath(Path.Combine(Application.dataPath,"..","HV_Assembled"));
   if(Application.isEditor)return project;
   string packaged=Path.Combine(Application.streamingAssetsPath,"HV_Assembled");
   return File.Exists(Path.Combine(packaged,"Verification.json"))?packaged:project;
  }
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
  public bool GroundLoaded(string k)=>Live("Terrain/"+k);
  // Distant scenery can continue streaming once the arrival cell is playable.
  public bool ArrivalReady(Vector3 position){
   if(!ReadyAt(position)||!GroundLoaded(location)||!Live("I/"+location))return false;
   if(GameplayAnchor!=null&&HVAtmosphere.Active&&!HVAtmosphere.Active.EnvironmentReady)return false;
   if(goals.ContainsKey("W/"+location)&&!Live("W/"+location))return false;
   // The lake spans eleven cells. Its banks and the bridge belong to separate world chunks.
   if(World.lakeTiles.Contains(location)){
    foreach(string tile in World.lakeTiles)
     if(!Live("Terrain/"+tile)||goals.ContainsKey("W/"+tile)&&!Live("W/"+tile))return false;
   }
   foreach(var goal in goals.Values)
    if(goal.site!=null&&goal.site.Distance(position.x,position.y,position.z)<24
      &&(!active.TryGetValue(goal.key,out var unit)||unit.req.level!=goal.level))return false;
   return true;
  }
  public bool Limited=>plan!=null&&plan.pilotCell!=null;
  public int Pending=>busy.Count+queue.Count;
  public int Missing=>rendererHV?.unavailable??0;
  public int BatchCount=>rendererHV?.submissions??0;
  public int StaticCount=>rendererHV?.staticSubmissions??0;
  public int LiveCount=>active.Count;
  public int InstanceCells=>plan?.liveCells??0;
  public int ActivePhysicsCells=>solidCells;
  public int ActiveColliders=>solids;
  public int NearTerrainCells=>plan?.nearTerrain??0;
  public int ActiveInstances=>rendererHV?.drawn??0;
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
  // Some authored groups span several tiles. Select each source's near/far set as a unit,
  // even when the two representations have different numbers of mesh chunks.
  sealed class Detail {
   public Bounds bounds;
   public float range;
   public bool distant;
   public readonly List<HVAssetCache.Part> near=new(),far=new();
  }
  sealed class Unit:IDisposable {
   public HVRequest req;public HVAssetCache.Lease lease;public HVPhysicsStreamer solids;
   public HVCellReader cell;public sbyte[] levels;public double reach;
   public readonly List<HVAssetCache.Part> parts=new List<HVAssetCache.Part>();
   public List<HVAssetCache.Part> fixedParts;
   public Dictionary<string,Detail> details;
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
  HVGrounding stones;
  public string GroundingReport=>stones?.Report;
  internal bool InteriorView{get;private set;}
  HVInstancedRenderer rendererHV;
  Func<int,List<HVAssetCache.Part>> demand;
  HVStreamPlan plan;HVAssetCache cache;Camera view;HVExplorer explorer;
  Unit[] models;float[] lastNeed;string[] modelKeys;
  float evaluateAt;int frame=-1,waiting,solids,solidCells;
  string location;bool resetLod;
  // In gameplay the controlled character drives physics and the camera drives rendering.
  public Func<Vector3> GameplayAnchor { get; set; }
  Vector3 Foot => GameplayAnchor != null ? GameplayAnchor() : explorer.Anchor;
  void OnEnable(){
   Active=this;view=GetComponent<Camera>();explorer=GetComponent<HVExplorer>();
   if(explorer&&!GetComponent<HVRuntimeTelemetryExporter>())gameObject.AddComponent<HVRuntimeTelemetryExporter>();
  }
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
    // Scene entry checks the manifest. Cell, model and texture hashes are checked
    // on demand by the loaders, avoiding a second full-world disk pass at startup.
    bool audit=GameplayAnchor==null;
    var data=await Task.Run(()=>new HVLandmarkAndWaterManager(new HVBundle(path,audit,stop)),stop);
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
    stones=audit?null:new HVGrounding();
    if(stones!=null)await stones.Prepare(data,look?look.Water:null,stop);
    stop.ThrowIfCancellationRequested();
    World=data;Trees.Attach(data.bundle,Gate,Sample);plan=new HVStreamPlan(data);cache=new HVAssetCache(Math.Max(128,cacheMiB)*1048576L);
    rendererHV=new HVInstancedRenderer{grounding=stones};demand=RequireModel;
    models=new Unit[data.paths.Length];lastNeed=new float[models.Length];modelKeys=new string[models.Length];
    for(int i=1;i<models.Length;i++){modelKeys[i]="M/"+i;lastNeed[i]=-100;}
    if(GameplayAnchor==null){
     explorer.Begin(this,(JArray)pilots["pilots"]);
     explorer.Pilot(pilot);
    }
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
   rendererHV?.Dispose();rendererHV=null;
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
  // Slow only the component that approaches an unloaded physics tile.
  public Vector3 BufferTravel(Vector3 feet,Vector3 delta){
   if(ReadyAt(feet))return delta;
   int x=HVRules.Coord(feet.x),z=HVRules.Coord(feet.z);
   if(World==null||!Live("P/"+x+"_"+z))return Vector3.zero;
   float Brake(float value,float gap){
    float room=Mathf.Max(0,gap-.35f);
    return Mathf.Sign(value)*Mathf.Min(room,Mathf.Abs(value)*Mathf.SmoothStep(0,1,room/3));
   }
   int sx=Math.Sign(delta.x),sz=Math.Sign(delta.z);
   bool PendingTile(int i,int j){
    string k=i+"_"+j;
    return World.tiles.ContainsKey(k)&&!Live("P/"+k);
   }
   float a=sx>0?-128*x-feet.x:feet.x+128*(x+1);
   float b=sz>0?-128*z-feet.z:feet.z+128*(z+1);
   bool corner=sx!=0&&sz!=0&&PendingTile(x-sx,z-sz);
   if(sx!=0&&(PendingTile(x-sx,z)||corner&&b<.36f))delta.x=Brake(delta.x,a);
   if(sz!=0&&(PendingTile(x,z-sz)||corner&&a<.36f))delta.z=Brake(delta.z,b);
   return delta;
  }
  bool Live(string id)=>active.ContainsKey(id);
  List<HVAssetCache.Part> RequireModel(int signed){
   int i=Math.Abs(signed);var u=models[i];
   // A slow shader compilation must not age out models drawn in the previous frame.
   if(signed>0||u!=null)lastNeed[i]=Time.time;
   return u?.parts;
  }
  Vector3 previousFoot;
  float previousTime;
  void SetGoals(){
   var eye=view.transform.position;var foot=Foot;
   float nowTravel=Time.unscaledTime,dt=nowTravel-previousTime;
   var ahead=foot;
   if(GameplayAnchor!=null&&location!=null&&dt>.001f)
    ahead+=Vector3.ClampMagnitude((foot-previousFoot)/dt*1.5f,64);
   previousFoot=foot;previousTime=nowTravel;
   location=HVRules.Key(foot.x,foot.z);
   bool compact=GameplayAnchor!=null&&HVPreviewScope.Compact;
   plan.Evaluate(eye.x,eye.y,eye.z,foot.x,foot.z,view.fieldOfView,Live,compact&&!World.lakeTiles.Contains(location)?Math.Min(304,staticRadius):staticRadius,protectTerrainBorders,GameplayAnchor!=null,compact);
   goals.Clear();foreach(var pair in plan.goal)goals.Add(pair.Key,pair.Value);
   // Keep a low-detail fallback ready before a turn brings a nearby batch into view.
   if(GameplayAnchor!=null){
    var families=Trees.Families??World.families;
    float now=Time.time;double fov=HVRules.Fov(view.fieldOfView);
    foreach(var u in active.Values)if(u.cell!=null)foreach(var batch in u.cell.batches){
     var f=families[batch.family];if(f.renderKey!=null)continue;
     var b=batch.bounds;double range=f.cull*1.08/(fov*(compact?f.GameplayScale:1));
     if(f.limit>0)range=Math.Min(range,f.limit);
     range+=36;
     if(b[0]>eye.x+range||b[3]<eye.x-range||b[2]>eye.z+range||b[5]<eye.z-range)continue;
     lastNeed[f.ids[2]]=now;
      // Keep a sprint's worth of look-ahead at both plant transitions, including behind the camera.
      if(f.category=="Tree"||f.category=="Flora"){
       double d=Math.Max(HVRules.Gap(eye.x,b[0],b[3]),HVRules.Gap(eye.z,b[2],b[5]));
       if(d<28)lastNeed[f.ids[0]]=now;
       if(d<60)lastNeed[f.ids[1]]=now;
      }
    }
   }
   for(int i=1;i<models.Length;i++){
    if(Time.time-lastNeed[i]>(models[i]!=null?4f:1.25f))continue;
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
    if(r.kind==HVTaskKind.Physics&&r.tile.key!=location)
     r.priority=.01+HVRules.TileRange(r.tile.x,r.tile.z,ahead.x,ahead.z)*.065;
    // Give the ground ahead of a fast player priority over scenery on it.
    if(GameplayAnchor!=null&&r.site!=null&&r.site.terrain&&!Live(r.key)){
     double d=r.site.Distance(foot.x,foot.y,foot.z);
     if(d<320)r.priority=23+d*.075;
    }
    if(GameplayAnchor!=null&&World.lakeTiles.Contains(location)&&
       (r.site!=null&&r.site.terrain&&World.lakeTiles.Contains(r.site.key)||
        r.kind==HVTaskKind.Scene&&r.tile!=null&&World.lakeTiles.Contains(r.tile.key)&&r.key.StartsWith("W/")))
     r.priority=Math.Min(r.priority,27);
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
      stones?.Filter(u.cell);
      // Each instance origin lies in its source tile. Reject a whole tile only beyond every family's outer band.
     foreach(var batch in u.cell.batches){
      var f=catalog.families[batch.family];
      u.reach=Math.Max(u.reach,1.08*f.cull/f.GameplayScale);
     }
     u.levels=HVBatchSelector.Cold(u.cell.records.Length);break;
     case HVTaskKind.Physics:
      var p=await Task.Run(()=>new HVPhysicsPlan(catalog,r.tile,catalog.bundle.Cell(r.tile.key),ct),ct);ct.ThrowIfCancellationRequested();
      await Gate(ct);u.solids=new HVPhysicsStreamer(r.tile.key);
      await u.solids.Upload(p,u.lease,r.tile.key,Gate,ct);break;
     default:
      foreach(var path in r.files){
       u.parts.Add(await HVAssetCache.Acquire(u.lease,catalog.bundle,path,template,ct,Gate,r.kind==HVTaskKind.Prototype,Sample));
       ct.ThrowIfCancellationRequested();Sample();
      }
      if(r.kind==HVTaskKind.Scene&&r.level==0&&GameplayAnchor!=null){
       bool herbs=r.tile!=null&&r.files==r.tile.herb0;
       if(herbs||r.key=="Landmarks_and_Horizon/Northeast_Ruins_and_Grove"){
        var route=catalog.bundle.route;
        string Key(string path)=>(string)route[path]["cell"]+"/"+(string)route[path]["source"];
        u.details=new Dictionary<string,Detail>();u.fixedParts=new List<HVAssetCache.Part>();
        for(int i=0;i<r.files.Length;i++){
         var path=r.files[i];var part=u.parts[i];
         if(!herbs&&(string)route[path]["source"]!="O1277"){u.fixedParts.Add(part);continue;}
         string key=Key(path);var bounds=part.mesh.bounds;bounds.center+=part.origin;
         if(!u.details.TryGetValue(key,out var d))u.details.Add(key,d=new Detail{bounds=bounds,range=herbs?23:44});
         d.bounds.Encapsulate(bounds);d.near.Add(part);
        }
        foreach(var path in herbs?r.tile.herb1:r.site.far){
         if(!u.details.TryGetValue(Key(path),out var d))continue;
         d.far.Add(await HVAssetCache.Acquire(u.lease,catalog.bundle,path,template,ct,Gate,false,Sample));
         ct.ThrowIfCancellationRequested();Sample();
        }
       }
      }
      break;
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
    Frame();Sample();cache.Collect();var position=Foot;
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
    var look=HVAtmosphere.Active;
    Trees.Drawn=0;rendererHV.Begin(view,look?look.LakeReflection(Live("Water_Systems/lake")):null,World.lakeTiles.Contains(location));
    var biome=look?look.Biomes:null;
    biome?.Begin(view.transform.position,GameplayAnchor!=null?Foot:Vector3.zero,GameplayAnchor!=null,
      look.rain>0||look.SceneLight.Weather.Eaves>0);
    var eye=view.transform.position;
    double compactFov=GameplayAnchor!=null&&HVPreviewScope.Compact?HVRules.Fov(view.fieldOfView):0;
   // The aperture is behind an inward-facing camera. Do not submit exterior
   // foliage and distant terrain through the sealed roof and walls.
   bool inside=InteriorView=GameplayAnchor!=null&&eye.x>799&&eye.x<839.8f&&Mathf.Abs(eye.z+31.91f)<7.9f
       &&eye.y>4&&eye.y<12&&view.transform.forward.x>Mathf.Sin(view.fieldOfView*Mathf.Deg2Rad*.5f)*view.aspect;
    foreach(var u in active.Values){
     if(u.cell!=null){
      if(inside)continue;
      biome?.Gather(u.cell);
      if(compactFov>0&&HVRules.TileRange(u.cell.x,u.cell.y,eye.x,eye.z)*compactFov>u.reach)continue;
      rendererHV.Draw(u.cell,Trees.Families??World.families,u.levels,demand,Trees);
     }
     else if(u.solids!=null){u.solids.Turn();solidCells++;solids+=u.solids.Count;}
     else if(u.req.kind==HVTaskKind.Scene){
      if(inside&&u.req.site!=null&&(u.req.site.water||u.req.site.terrain&&u.req.site.key!="-7_0"))continue;
      foreach(var p in u.fixedParts??u.parts)if(p.waterTerrain==null||Live(p.waterTerrain))rendererHV.Static(p);
      if(u.details!=null)foreach(var d in u.details.Values){
       float range=d.range*(d.distant?.9f:1.1f);
       d.distant=compactFov>0&&d.far.Count>0&&d.bounds.SqrDistance(eye)>range*range;
       foreach(var p in d.distant?d.far:d.near)rendererHV.Static(p);
      }
     }
    }
    rendererHV.EndFrame();
    Trees.Drawn=rendererHV.swapped;PhysicsReady=World.tiles.ContainsKey(location)&&plan.physics>0&&solidCells==plan.physics;
   }catch(Exception e){StopWorld();State=e.Message;Debug.LogException(e);}
  }
 }
}
