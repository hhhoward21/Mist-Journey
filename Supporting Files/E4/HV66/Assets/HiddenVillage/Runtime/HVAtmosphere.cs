using System;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace HiddenVillage {
 [RequireComponent(typeof(Camera))]
 [DefaultExecutionOrder(200)]
 public sealed class HVAtmosphere:MonoBehaviour {
  public static HVAtmosphere Active{get;private set;}
  public Shader lit,leaves,grass,water,drops,sky;
  Material dome,priorSky;CameraClearFlags priorClear;
  public bool useLook=true,alphaCoverage;
  [Range(0,1)]public float wetness=.83f,rain,density=.38f;
  [Range(0,2)]public float force=.65f;
  [Range(0,4)]public float speed=1.4f,flow=1;
  [Range(-180,180)]public float degrees=-170.74f;
  public HVSurfaceIndex Index{get;private set;}
  public bool UsingLook=>Index!=null;
  public bool Busy=>loading||meadow!=null&&meadow.Busy;
  public string Fault{get;private set;}
  public int Batches=>(meadow?.Batches??0)+(effects?.Batches??0);
  public string Status=>status+"\n草叢 "+(meadow?.Count??0)+"  ·  快取格 "+(meadow?.Loaded??0)+"  ·  粒子 "+(effects?.Count??0);
  string status="等候載入";
  bool loading,changed;
  Camera view;Light sun,priorSun;
  AmbientMode priorAmbient;Color priorColor,priorFogColor;
  bool priorFog;FogMode priorMode;float priorDensity;
  readonly string[] keys={"_HV_GlobalWetness","_HV_Rain","_HV_Flow","_HV_UseA2C"};
  readonly float[] old=new float[4];Vector4 wind;
  CancellationTokenSource run;HVAssetCache.Lease held;
  HVDynamicFXManager effects;HVMeadowRenderer meadow;HashSet<string> allowed;
  public void Wire(){
   lit=Shader.Find("Hidden Village/TriplanarLit");leaves=Shader.Find("Hidden Village/FoliageWind");
   grass=Shader.Find("Hidden Village/MeadowGrass");water=Shader.Find("Hidden Village/WaterSuite");
   sky=Shader.Find("Hidden Village/Sky");drops=Shader.Find("Hidden Village/Droplets");
  }
  public Shader For(string family){
   switch(family){
    case "Lit":return lit;case "Foliage":return leaves;case "Meadow":return grass;case "Water":return water;
    default:throw new InvalidOperationException("Unknown material family "+family);
   }
  }
  void OnEnable(){view=GetComponent<Camera>();Active=this;}
  void OnDisable(){End();if(Active==this)Active=null;}
  public async Task Prepare(HVBundle b,CancellationToken ct){
   ct.ThrowIfCancellationRequested();
   if(!useLook){End();status="E-3B 診斷模式";return;}
   if(!lit||!leaves||!grass||!water||!drops||!sky)Wire();
   HVIO.Check(SystemInfo.supportsInstancing&&SystemInfo.graphicsShaderLevel>=45,"Use E-3B mode on devices without shader model 4.5 and instancing");
   foreach(var shader in new[]{lit,leaves,grass,water,drops,sky})
    HVIO.Check(shader&&shader.isSupported,"Check the six E-3C shaders in the Console");
   var asset=Resources.Load<TextAsset>("HVSurfaceIndex");HVIO.Check(asset,"Missing Resources/HVSurfaceIndex");
   string json=asset.text;
   var index=await Task.Run(()=>{var idx=new HVSurfaceIndex(json);idx.Verify(b);return idx;},ct);
   ct.ThrowIfCancellationRequested();Index=index;Fault=null;
   if(!changed){
    priorClear=view.clearFlags;priorSky=RenderSettings.skybox;priorSun=RenderSettings.sun;priorColor=RenderSettings.ambientLight;priorAmbient=RenderSettings.ambientMode;
    priorFog=RenderSettings.fog;priorMode=RenderSettings.fogMode;priorDensity=RenderSettings.fogDensity;priorFogColor=RenderSettings.fogColor;
    for(int i=0;i<4;i++)old[i]=Shader.GetGlobalFloat(keys[i]);wind=Shader.GetGlobalVector("_HV_WindParams");changed=true;
    if(!priorSun){
     sun=new GameObject("HV transient daylight").AddComponent<Light>();sun.type=LightType.Directional;
     sun.transform.rotation=Quaternion.Euler(42,-37,0);sun.color=new Color(1,.94f,.83f);sun.intensity=1.15f;
     sun.shadows=LightShadows.Soft;RenderSettings.sun=sun;
    }
    dome=new Material(sky);RenderSettings.skybox=dome;view.clearFlags=CameraClearFlags.Skybox;
    RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.41f,.48f,.55f);
    RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;RenderSettings.fogColor=view.backgroundColor;
   }
   Apply();
  }
  void Apply(){
   float angle=degrees*Mathf.Deg2Rad;
   Shader.SetGlobalVector("_HV_WindParams",new Vector4(Mathf.Cos(angle),Mathf.Sin(angle),force,speed));
   Shader.SetGlobalFloat(keys[0],wetness);Shader.SetGlobalFloat(keys[1],rain);Shader.SetGlobalFloat(keys[2],flow);
   Shader.SetGlobalFloat(keys[3],alphaCoverage?1:0);if(sun)sun.intensity=1.15f-.62f*rain;
   RenderSettings.fogDensity=.00088f+.00095f*rain;
  }
  public async void Begin(HVBundle b,HVAssetCache cache,Material template,HVSelection slice=null,Func<CancellationToken,Task> gate=null,Action finish=null){
   StopEffects();if(!UsingLook)return;
   if(slice!=null&&slice.cell==null){status="單一模型，停用地表與粒子";return;}
   run=new CancellationTokenSource();var ct=run.Token;loading=true;
   try{
    if(slice!=null){
     allowed=new HashSet<string>();
     foreach(var p in slice.Paths)if((string)b.route[p]["source"]=="O0987"&&(string)b.route[p]["layer"]=="Near")
      allowed.Add((string)b.route[p]["cell"]);
    }
    status="讀取動態發射器";
    var emit=await Task.Run(()=>new HVEmitterData(b,ct),ct);ct.ThrowIfCancellationRequested();
    effects=new HVDynamicFXManager(emit,drops);
    if(allowed!=null&&allowed.Count==0){status="樣區未載入近景地面，暫停植草";return;}
    status="檢查淨空遮罩與草叢";
    var data=await Task.Run(()=>new HVMeadowData(b,ct),ct);ct.ThrowIfCancellationRequested();
    held=new HVAssetCache.Lease(cache);var pending=new HVMeadowRenderer(data,ct);
    await pending.Load(b,held,template,gate,finish);ct.ThrowIfCancellationRequested();
    meadow=pending;status="天氣與地表已啟用";
   }catch(OperationCanceledException){}
   catch(Exception e){if(!ct.IsCancellationRequested){StopEffects();status=Fault=e.Message;Debug.LogException(e);}}
   finally{if(!ct.IsCancellationRequested){finish?.Invoke();loading=false;}}
  }
  void LateUpdate(){
   if(!UsingLook)return;Apply();
   try{
    var world=HVWorldStreamer.Active;bool streaming=world&&world.Running;
    meadow?.Render(view,density,!streaming||world.CanReadEnvironment,allowed,streaming?world.GroundLoaded:null);
    effects?.Render(view,rain,flow,streaming&&world.PhysicsReady);
   }catch(Exception e){StopEffects();status=Fault=e.Message;Debug.LogException(e);}
  }
  void StopEffects(){
   run?.Cancel();run?.Dispose();run=null;loading=false;
   effects?.Dispose();effects=null;meadow=null;held?.Dispose();held=null;allowed=null;
  }
  public void End(){
   StopEffects();Index=null;status="等候載入";if(!changed)return;
   changed=false;if(sun){sun.enabled=false;Destroy(sun.gameObject);}sun=null;
   if(view)view.clearFlags=priorClear;RenderSettings.skybox=priorSky;if(dome)Destroy(dome);dome=null;
   RenderSettings.sun=priorSun;RenderSettings.ambientMode=priorAmbient;RenderSettings.ambientLight=priorColor;
   RenderSettings.fog=priorFog;RenderSettings.fogMode=priorMode;RenderSettings.fogColor=priorFogColor;RenderSettings.fogDensity=priorDensity;
   for(int i=0;i<4;i++)Shader.SetGlobalFloat(keys[i],old[i]);Shader.SetGlobalVector("_HV_WindParams",wind);
  }
 }
}
