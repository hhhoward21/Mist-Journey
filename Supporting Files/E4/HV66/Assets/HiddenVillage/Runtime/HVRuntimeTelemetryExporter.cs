using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using Unity.Profiling;
using UnityEngine.Profiling;
using Newtonsoft.Json.Linq;

namespace HiddenVillage {
 // Automatic optical-path replay and separate physics queries. Never step the player or move a source.
 [DefaultExecutionOrder(350)]
 public sealed class HVRuntimeTelemetryExporter:MonoBehaviour {
  public const string Report="B4_4E4_Unity_Live_Report.json";
  public static string OutputFolder=>Path.Combine(Application.persistentDataPath,"HiddenVillage","Reports");
  public string Status{get;private set;}="等待全村啟動";
  public string Output{get;private set;}
  public bool Busy=>ticket!=null;
  public bool Saving{get;private set;}
  public int stableFrames=30,sampleFrames=120;
  public float timeoutSeconds=90;
  CancellationTokenSource ticket;
  HVWorldStreamer world;HVExplorer explorer;
  HVSurvey data;
  JObject report;
  Vector3 formerPos;Quaternion formerRot;
  ProfilerRecorder dc;
  bool disposed=true,deep,waiting;
  int stage,idx,warmed;
  float started;
  string currentTile;
  HVSurvey.Row last;
  readonly RaycastHit[] hits=new RaycastHit[64];
  static readonly Vector3[] shifts={Vector3.zero,Vector3.left*.12f,Vector3.right*.12f,Vector3.forward*.12f,Vector3.back*.12f};
  const int Mask=(1<<8)|(1<<9)|(1<<10);
  const float R=.36f;
  static Vector3 V(double[] a)=>new Vector3((float)a[0],(float)a[1],(float)a[2]);
  static JArray XYZ(Vector3 p)=>new JArray(p.x,p.y,p.z);
  static float Now=>Time.realtimeSinceStartup;
  sealed class Segment {
   public readonly List<float> ms=new List<float>();
   public long submissions,objects,cachePeak,totalPeak,monoPeak,draws,nativePeak;public int validDraws,missing,pending;
   public void Record(HVWorldStreamer w,ProfilerRecorder counter){
    float dt=Time.unscaledDeltaTime*1000f;if(dt<=0||!HVIO.Finite(dt))return;ms.Add(dt);
    submissions+=w.BatchCount+(HVAtmosphere.Active?HVAtmosphere.Active.Batches:0);objects+=w.StaticCount;
    missing=Math.Max(missing,w.Missing);pending=Math.Max(pending,w.Pending);
    cachePeak=Math.Max(cachePeak,w.CacheBytes);
    long total=Profiler.GetTotalAllocatedMemoryLong(),mono=Profiler.GetMonoUsedSizeLong();
    totalPeak=Math.Max(total,totalPeak);monoPeak=Math.Max(mono,monoPeak);
    if(total>0&&mono>0)nativePeak=Math.Max(nativePeak,total-mono);
    if(counter.Valid&&counter.Count>0&&counter.LastValue>=0){draws+=counter.LastValue;validDraws++;}
   }
   public JObject Stats(){
    ms.Sort();int n=ms.Count;if(n==0)return new JObject{{"frames",0}};
    double avg=ms.Average(d=>(double)d);
    long? M(long v)=>v>0?v:(long?)null;
    return JObject.FromObject(new{frames=n,meanFrameMs=avg,fps=1000/avg,p95Ms=ms[(int)Math.Ceiling(n*.95)-1],p99Ms=ms[(int)Math.Ceiling(n*.99)-1],worstMs=ms[n-1],
     drawCallsMean=validDraws==0?(double?)null:(double)draws/validDraws,validDrawFrames=validDraws,
     instanceSubmissionsMean=(double)submissions/n,staticSubmissionsMean=(double)objects/n,
     maxMissingModels=missing,maxPending=pending,managedUsedPeakBytes=M(monoPeak),unityAllocatedPeakBytes=M(totalPeak),
     estimatedNonManagedPeakBytes=M(nativePeak),nativeExactPeakBytes=(long?)null,cacheEstimatePeakBytes=cachePeak});
   }
  }
  Segment fixedPoint;
  readonly Dictionary<string,Segment> movement=new Dictionary<string,Segment>();
  readonly Dictionary<string,Counts> counts=new Dictionary<string,Counts>();
  public sealed class Counts {
   public int examined,centreAbsent,footAbsent,capsuleContacts,swept,blockedSweeps,incomplete;
  }
  JArray warnings,fixedViews,special,problems;
  JToken Weather(){
   var a=HVAtmosphere.Active;if(!a)return null;
   return JObject.FromObject(new {a.UsingLook,a.wetness,a.rain,a.density,a.speed,a.flow,a.degrees,a.force,a.alphaCoverage});
  }
  public async void StartAudit(bool full){
   if(Busy||Saving)return;
   world=GetComponent<HVWorldStreamer>();explorer=GetComponent<HVExplorer>();
   if(!world||world.World==null||world.Limited||world.Trees.Busy||!explorer||explorer.Walking){Status="請先啟動全村並切回飛行，等待樹種載入完成。";return;}
   var call=ticket=new CancellationTokenSource();var ct=call.Token;deep=full;
   try{
    data=null;report=null;Output=null;Status="重建巡檢視點與歷史索引";
    var bundle=world.World.bundle;
    var tour=await Task.Run(()=>new HVSurvey(bundle),ct);ct.ThrowIfCancellationRequested();
    formerPos=transform.position;formerRot=transform.rotation;
    var look=Weather();var config=world.Trees.Digest;
    movement.Clear();counts.Clear();last=null;stage=idx=0;currentTile=null;
    fixedViews=new JArray();special=new JArray();warnings=new JArray();problems=new JArray();
    report=JObject.FromObject(new{version="B4.4E-4",tool="B4.4E-3D",startUtc=DateTime.UtcNow.ToString("o"),full,unity=Application.unityVersion,platform=Application.platform.ToString(),editor=Application.isEditor,
     graphics=SystemInfo.graphicsDeviceName,cpu=SystemInfo.processorType,ramMiB=SystemInfo.systemMemorySize,vramMiB=SystemInfo.graphicsMemorySize,
     resolution=new[]{Screen.width,Screen.height},fov=GetComponent<Camera>().fieldOfView,vSync=QualitySettings.vSyncCount,targetFPS=Application.targetFrameRate,scene="HV_Preview",look,overrideSHA=config,
     manifestSHA=HVIO.FileHash(Path.Combine(bundle.root,"E3_Binary","Manifest.json")),
     stableFrames,sampleFrames,timeoutSeconds,world.cacheMiB,world.maxConcurrentChunkLoads,world.maxChunkActivationsPerFrame,world.frameUploadBudgetMs,world.protectTerrainBorders,
     supportDefinition="Eye minus 0.5 to 3 m, |normal.y| >= 0.3, centre and cardinal offsets 0.12 m. Unity raycast and swept capsule. No character traversal proof.",
     counters="Main loop unscaled frame time. Draw Calls Count via ProfilerRecorder when available. Instance submissions count issued calls from scenery, grass and droplets only. Unity allocated minus managed is an estimate. Missing counters are null.",
     probeDefinition="Raw optical path. Capsule radius 0.36 height 1.885 centre eye minus 0.6425. Contact may include the floor. No snapping. Door indices are separate."});
    report["fixed"]=fixedViews;report["historical"]=special;report["issues"]=warnings;report["probeExceptions"]=problems;
    try{dc=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Draw Calls Count",1);disposed=false;}
    catch(Exception e){warnings.Add("Draw Calls unavailable "+e.Message);}
    explorer.Guide(true);data=tour;Position();
   }catch(OperationCanceledException){}catch(Exception e){if(ticket==call){Debug.LogException(e);End("ERROR",e.Message);}}
  }
  void OnDisable(){Cancel();}
  public void Cancel(){if(Busy)End("CANCELLED","由使用者或場景停止");}
  void End(string outcome,string detail){
   if(!Busy)return;
   ticket.Cancel();ticket.Dispose();ticket=null;
   if(!disposed){if(dc.Valid)dc.Dispose();dc=default;disposed=true;}
   if(data!=null&&explorer){
    explorer.Guide(false);
    if(world&&world.Running)explorer.Aim(formerPos,formerPos+formerRot*Vector3.forward,true);
   }
   Status=outcome+"  "+detail;data=null;
   if(report==null)return;
   if(world){
    report["loadFailures"]=world.failures;report["uploadOvershoots"]=world.overshoots;report["longestUploadMs"]=world.longestSlice;
    report["lastLoadIssue"]=world.RecentIssue;report["endOverride"]=world.Trees.Digest;
    if(world.failures>0)warnings.Add("Loader failures recorded");
    if((string)report["overrideSHA"]!=world.Trees.Digest)warnings.Add("Tree configuration changed");
   }
   report["endLook"]=Weather();if(!JToken.DeepEquals(report["look"],report["endLook"]))warnings.Add("Weather changed during survey");
   if(HVAtmosphere.Active&&HVAtmosphere.Active.Fault!=null)warnings.Add(HVAtmosphere.Active.Fault);
   if(outcome=="COMPLETED"&&(fixedViews.Count!=7||special.Count!=6||warnings.Any(q=>q.ToString().StartsWith("Timeout ",StringComparison.Ordinal))))outcome="INCOMPLETE";
   Status=outcome+"  "+detail;
   report["status"]=outcome;report["detail"]=detail;report["endUtc"]=DateTime.UtcNow.ToString("o");
   report["stage"]=stage;report["index"]=idx;report["groups"]=JObject.FromObject(counts);
   report["requiresReview"]=true;
   report["physicsCoverageComplete"]=outcome=="COMPLETED"&&deep&&counts.Values.Sum(s=>s.examined)==30152&&counts.Values.All(s=>s.incomplete==0);
   report["knownIssue"]="11052 remains an explicit review point even where the live result differs.";
   var snapshot=report;report=null;string dir=Path.Combine(OutputFolder,DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff")+"_"+Guid.NewGuid().ToString("N").Substring(0,6));
   var travel=new Dictionary<string,Segment>(movement);Save(snapshot,travel,dir);
  }
  async void Save(JObject snapshot,Dictionary<string,Segment> travel,string dir){
   Saving=true;
   try{
    string file=Path.Combine(dir,Report);
    await Task.Run(()=>{
     var byCell=new JObject();foreach(var pair in travel)byCell[pair.Key]=pair.Value.Stats();snapshot["travelByCell"]=byCell;
     Directory.CreateDirectory(dir);File.WriteAllText(file+".tmp",snapshot.ToString());File.Move(file+".tmp",file);
    });
    Output=file;Debug.Log("[HV] "+file);
   }catch(Exception e){Status="報告寫入失敗 "+e.Message;Debug.LogException(e);}
   finally{Saving=false;}
  }
  List<HVSurvey.Row> Track=>stage==1?data.edges:stage==2?data.routes:data.doors;
  void Position(){
   if(stage==0&&idx>=data.views.Count){stage=1;idx=0;}
   if(stage>0&&idx>=Track.Count){stage++;idx=0;last=null;currentTile=null;}
   if(stage==4||!deep&&stage==2){End("COMPLETED","取樣結束，請查看異常清單");return;}
   waiting=true;warmed=0;started=Now;
   if(stage==0){
    fixedPoint=new Segment();var shot=data.views[idx];explorer.Aim(V(shot.eye),V(shot.target),true);Status="定點  "+shot.label;return;
   }
   var path=Track;var q=path[idx];var p=V(q.p);
   bool jump=stage==1||last==null||last.name!=q.name;
   Vector3 direction=idx+1<path.Count&&path[idx+1].name==q.name?V(path[idx+1].p)-p:!jump?p-V(last.p):Vector3.forward;
   explorer.Aim(p,p+direction.normalized*4,jump);
   waiting=jump||currentTile!=q.Tile;currentTile=q.Tile;
   if(waiting||idx%30==0)Status=$"{q.name}    {idx+1} / {path.Count}";
  }
  int Hit(Vector3 origin,out float gap,out float slope){
   gap=999;slope=0;
   int n=Physics.RaycastNonAlloc(origin+Vector3.down*.5f,Vector3.down,hits,2.5f,Mask,QueryTriggerInteraction.Ignore);
   if(n==hits.Length)return -1;
   for(int i=0;i<n;i++){
    var h=hits[i];if(Mathf.Abs(h.normal.y)<.3f||h.distance+.5f>=gap)continue;
    gap=h.distance+.5f;slope=h.normal.y;
   }
   return gap<=3?1:0;
  }
  Counts Totals(string key){if(!counts.TryGetValue(key,out var x))counts.Add(key,x=new Counts());return x;}
  void Probe(HVSurvey.Row q){
   var p=V(q.p);var label=stage==1?"historical":q.name;var c=Totals(label);
   int centre=Hit(p,out float gap,out float slope);bool foot=centre==1,saturated=centre<0;int flags=0;
   for(int j=1;j<5;j++){
    int test=Hit(p+shifts[j],out _,out _);if(test==1){flags|=1<<(j-1);foot=true;}if(test<0)saturated=true;
   }
   Vector3 low=p-Vector3.up*1.225f,high=p-Vector3.up*.06f;
   bool contact=Physics.CheckCapsule(low,high,R,Mask,QueryTriggerInteraction.Ignore);
   bool sweep=false,checkedSweep=false;
   if(stage!=1&&last!=null&&last.name==q.name){
    var old=V(last.p);var delta=p-old;
    if(delta.sqrMagnitude>1e-9f){
     checkedSweep=true;c.swept++;
     sweep=Physics.CapsuleCast(old-Vector3.up*1.225f,old-Vector3.up*.06f,R,delta.normalized,delta.magnitude,Mask,QueryTriggerInteraction.Ignore);
    }
   }
   c.examined++;if(saturated)c.incomplete++;
   if(centre==0)c.centreAbsent++;if(!foot&&!saturated)c.footAbsent++;
   if(contact)c.capsuleContacts++;if(sweep)c.blockedSweeps++;
   if(stage==1||centre<=0||contact||sweep||saturated){
    var obs=JObject.FromObject(new{q.name,q.index,q.local,tile=q.Tile,point=XYZ(p),centre=centre<0?(bool?)null:centre==1,foot=saturated&&!foot?(bool?)null:foot,offsetBits=flags,
     centreGapM=centre==1?(float?)gap:null,normalY=centre==1?(float?)slope:null,contact,blockedSweep=checkedSweep?(bool?)sweep:null,saturated});
    if(stage==1){
     var baseline=data.legacy[q.index];obs["baseline"]=baseline.DeepClone();special.Add(obs);
     if(saturated||centre!=0||foot!=(bool)baseline["offsetProbeHit"])warnings.Add("Review changed support at historical point "+q.index);
    }
    else problems.Add(obs);
   }
  }
  void LateUpdate(){
   if(data==null||!Busy)return;
   try{
    if(!world||world.World==null){Cancel();return;}
    if(waiting){
     bool ready=world.ReadyAt(transform.position)&&(stage>=2||world.Settled);
     if(!ready||Now-started<.4f)warmed=0;else warmed++;
     if(warmed<(stage<2?Math.Max(1,stableFrames):2)){
      if(Now-started<timeoutSeconds)return;
      string label=stage==0?data.views[idx].label:Track[idx].name;
      warnings.Add("Timeout "+label+" #"+idx);
      if(stage==0)fixedViews.Add(new JObject{{"location",label},{"status","TIMEOUT"}});
      else{
       var q=Track[idx];Totals(stage==1?"historical":q.name).incomplete++;
       var missing=new JObject{{"name",q.name},{"index",q.index},{"status","TIMEOUT"},{"tile",q.Tile}};
       if(stage==1)special.Add(missing);else problems.Add(missing);
       if(stage>=2){End("INCOMPLETE","物理格逾時，未完成後續取樣");return;}
      }
      idx++;Position();return;
     }
     waiting=false;
    }
    if(stage==0){
     if(!world.Settled){waiting=true;warmed=0;fixedPoint=new Segment();return;}
     fixedPoint.Record(world,dc);
     if(fixedPoint.ms.Count<Math.Max(1,sampleFrames))return;
     var stats=fixedPoint.Stats();stats["location"]=data.views[idx].label;stats["status"]="MEASURED";stats["eye"]=XYZ(transform.position);fixedViews.Add(stats);
    }else{
     if(!world.ReadyAt(transform.position)){waiting=true;return;}
     var q=Track[idx];Probe(q);
     if(stage>=2){
      if(!movement.TryGetValue(q.Tile,out var part))movement.Add(q.Tile,part=new Segment());
      part.Record(world,dc);
     }
     last=q;
    }
    idx++;Position();
   }catch(Exception e){End("ERROR",e.Message);Debug.LogException(e);}
  }
 }
}
