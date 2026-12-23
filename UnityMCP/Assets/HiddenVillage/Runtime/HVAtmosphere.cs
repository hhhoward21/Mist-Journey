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
  Texture priorPanorama,priorCaveSky,priorGrain;
  Texture3D caveSky,grain;
  // Original 4K maps. Unity uploads the pre-imported BC7 colour and R8 road
  // mask separately, without decoding full RGBA copies for neighbouring cells.
  Texture2D groundColor,groundRoad,groundTracks,groundClearance;
  internal Texture2D SharedGround(string hash){
   switch(hash){
    case "f2c472c5ba279849ba1a4f1bf1e8b29b7936d57cf8ce62c114b9a5ec95c4fa49":return groundTracks;
    case "0254078e2a7ef3c470a2a423877f7749fe05f016383b42746b8bd0e83d0b3a9f":return groundClearance;
    case "0a0197056be827c19a5303c350b501e05a2c6c8e11d4645ba1f1bc1517796e33":return groundColor;
    case "99fdfd213be0c64383decb888b25248a8037b5a3caf2273be4b51ddd8b27f2c9":return groundRoad;
    default:return null;
   }
  }
  static async Task<Texture2D> LoadGround(string id,CancellationToken ct){
   ct.ThrowIfCancellationRequested();
   var request=Resources.LoadAsync<Texture2D>(id);
   await request;
   ct.ThrowIfCancellationRequested();
   var map=request.asset as Texture2D;
   HVIO.Check(map&&map.width==4096&&map.height==4096,"Invalid 4K village map "+id);
   return map;
  }
  public bool useLook=true,alphaCoverage;
  [Range(0,1)]public float wetness,rain,density=.86f;
  public bool overrideWetness;
  [Range(-2,2)]public float exposureEV=.21f;
  [Range(0,1)]public float sharpness=.85f;
  [Range(0,2)]public float force=.65f;
  [Range(0,4)]public float speed=1.4f,flow=1;
  [Range(-180,180)]public float degrees=-170.74f;
  public HVSurfaceIndex Index{get;private set;}
  public HVWaterVolume Water{get;private set;}
  public HVSceneLight SceneLight{get;private set;}
  public HVBiomes Biomes{get;private set;}
  public bool EnvironmentReady=>UsingLook&&meadow!=null&&effects!=null&&Fault==null;
  float weatherOrigin,priorPool;Vector4 priorProbe,priorExtent;
  public bool UsingLook=>Index!=null;
  public bool Busy=>loading||meadow!=null&&meadow.Busy;
  public string Fault{get;private set;}
  public int Batches=>(meadow?.Batches??0)+(effects?.Batches??0);
  public string Status=>status+"\n草叢 "+(meadow?.Count??0)+"  ·  快取格 "+(meadow?.Loaded??0)+"  ·  粒子 "+(effects?.Count??0);
  string status="等候載入";
  bool loading,changed;
  Camera view;Light sun,priorSun;
  Camera mirror;
  Vector3 reflectedEye,reflectedDirection;
  Bounds reflectedBounds;
  float reflectUntil;int reflectedFrame;
  RenderTexture reflectedLake;
  static readonly Bounds LakeBounds=new Bounds(new Vector3(-429.72f,-5.4f,629.12f),new Vector3(442.5f,.15f,264.5f));
  readonly Plane[] viewPlanes=new Plane[6];
  AmbientMode priorAmbient;Color priorColor,priorFogColor;
  bool priorFog;FogMode priorMode;float priorDensity;
  readonly string[] keys={"_HV_GlobalWetness","_HV_Rain","_HV_Flow","_HV_UseA2C","_HV_RainAge","_HV_RainResidual","_HV_CompactDetail","_HV_RenderShadows"};
  readonly float[] old=new float[8];Vector4 wind;
  CancellationTokenSource run;HVAssetCache.Lease held;
  HVDynamicFXManager effects;HVMeadowRenderer meadow;HashSet<string> allowed;
  public void Wire(){
   lit=Shader.Find("Hidden Village/TriplanarLit");leaves=Shader.Find("Hidden Village/FoliageWind");
   grass=Shader.Find("Hidden Village/MeadowGrass");water=Shader.Find("Hidden Village/WaterSuite");
   sky=Shader.Find("Hidden Village/Sky");drops=Shader.Find("Hidden Village/Droplets");
  }
  public Shader For(string family){
   switch(family){
    case "Effects":return drops;case "Lit":return lit;case "Foliage":return leaves;case "Meadow":return grass;case "Water":return water;
    default:throw new InvalidOperationException("Unknown material family "+family);
   }
  }
  readonly HashSet<Material> coverage=new HashSet<Material>();
  bool lastCoverage;
  internal void TrackCoverage(Material m){
   coverage.Add(m);m.SetFloat("_A2C",alphaCoverage?1:0);
  }
  void OnEnable(){
   view=GetComponent<Camera>();Active=this;
   RenderPipelineManager.beginCameraRendering+=CameraLighting;
   if(TryGetComponent<HVPreviewScope>(out var scope)&&scope.enabled)alphaCoverage=!HVPreviewScope.Compact;
   if(!overrideWetness&&rain<=.001f)wetness=0;
  }
  void OnDisable(){RenderPipelineManager.beginCameraRendering-=CameraLighting;End();if(Active==this)Active=null;}
  void CameraLighting(ScriptableRenderContext context,Camera camera){
   if(!UsingLook||!changed)return;
   bool active=sun&&sun.enabled&&sun.shadows!=LightShadows.None&&
    GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp&&urp.shadowDistance>0;
   if(camera.TryGetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(out var settings))active&=settings.renderShadows;
   Shader.SetGlobalFloat(keys[7],active?1:0);
  }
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
   ct.ThrowIfCancellationRequested();
   if(!groundColor)groundColor=await LoadGround("HVGroundColor",ct);
   if(!groundRoad)groundRoad=await LoadGround("HVGroundRoad",ct);
   if(!groundTracks)groundTracks=await LoadGround("HVGroundTracks",ct);
   if(!groundClearance)groundClearance=await LoadGround("HVGroundClearance",ct);
   ct.ThrowIfCancellationRequested();Index=index;Fault=null;
   if(Water==null)Water=new HVWaterVolume();
   if(!changed){
    var stream=GetComponent<HVWorldStreamer>();
    SceneLight=new HVSceneLight(this,stream&&stream.GameplayAnchor!=null);
    Biomes=new HVBiomes(b,SceneLight.RainDirection);
    weatherOrigin=Time.time;
    priorPool=Shader.GetGlobalFloat("_HV_StandingWater");
    priorProbe=Shader.GetGlobalVector("_HV_Probe");
    priorExtent=Shader.GetGlobalVector("_HV_ProbeExtent");
    priorClear=view.clearFlags;priorSky=RenderSettings.skybox;priorSun=RenderSettings.sun;priorColor=RenderSettings.ambientLight;priorAmbient=RenderSettings.ambientMode;
    priorFog=RenderSettings.fog;priorMode=RenderSettings.fogMode;priorDensity=RenderSettings.fogDensity;priorFogColor=RenderSettings.fogColor;
    for(int i=0;i<keys.Length;i++)old[i]=Shader.GetGlobalFloat(keys[i]);wind=Shader.GetGlobalVector("_HV_WindParams");changed=true;
    if(!priorSun){
     sun=new GameObject("HV transient daylight").AddComponent<Light>();sun.type=LightType.Directional;
     SceneLight.SetSun(sun);RenderSettings.sun=sun;
    }
    priorPanorama=Shader.GetGlobalTexture("_HV_Panorama");
    priorCaveSky=Shader.GetGlobalTexture("_HV_CaveSky");
    priorGrain=Shader.GetGlobalTexture("_HV_Grain");
    var coverage=Resources.Load<TextAsset>("HVCaveSky");
    HVIO.Check(coverage&&coverage.dataSize==96*48*672,"Missing cave and canyon light coverage");
    caveSky=new Texture3D(96,48,672,TextureFormat.R8,false){wrapMode=TextureWrapMode.Clamp};
    caveSky.SetPixelData(coverage.bytes,0);caveSky.Apply(false,true);
    Shader.SetGlobalTexture("_HV_CaveSky",caveSky);
    var noise=Resources.Load<TextAsset>("HVGrain");
    HVIO.Check(noise&&noise.dataSize==192*192*192,"Missing procedural grain");
    grain=new Texture3D(192,192,192,TextureFormat.R8,true){wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear};
    grain.SetPixelData(noise.bytes,0);grain.Apply(true,true);
    Shader.SetGlobalTexture("_HV_Grain",grain);
    var panorama=Resources.Load<Texture2D>("VillageSky");
    HVIO.Check(panorama,"Missing Resources/VillageSky");
    Shader.SetGlobalTexture("_HV_Panorama",panorama);
    dome=new Material(sky);RenderSettings.skybox=dome;view.clearFlags=CameraClearFlags.Skybox;
    RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.41f,.48f,.55f);
    RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;RenderSettings.fogColor=new Color(.56f,.64f,.69f);
   }
   Apply();
  }
  // Mirror the active game camera about the original O1884 plane. Only render while it is in view.
  internal Camera LakeReflection(bool lakeLoaded){
   var eye=view.transform.position;
   GeometryUtility.CalculateFrustumPlanes(view,viewPlanes);
   Bounds planeBounds=LakeBounds;
   bool authored=UsingLook&&SceneLight.UseProbes;float closest=215*215;
   if(authored){
    foreach(var candidate in SceneLight.ProbeBounds){
     float distance=candidate.SqrDistance(eye);
     if(distance<closest&&eye.y>candidate.center.y+.015f&&GeometryUtility.TestPlanesAABB(viewPlanes,candidate)){
      planeBounds=candidate;closest=distance;
     }
    }
   }
   float level=planeBounds.center.y;
   if(authored&&closest>=215*215&&lakeLoaded)authored=false;
   if(!UsingLook||!authored&&!lakeLoaded||eye.y<=level+.015f||planeBounds.SqrDistance(eye)>215*215||
      !GeometryUtility.TestPlanesAABB(viewPlanes,planeBounds)||authored&&closest>=215*215){
    reflectUntil=0;if(mirror)mirror.enabled=false;
    // Gameplay only uses the live reflected geometry. Keep the old cards in asset previews.
    Shader.SetGlobalFloat("_HV_LakeActive",HVWorldStreamer.Active&&HVWorldStreamer.Active.GameplayAnchor!=null?-1:0);
    return null;
   }
   bool compact=HVPreviewScope.Compact&&HVWorldStreamer.Active&&HVWorldStreamer.Active.GameplayAnchor!=null;
   if(!mirror){
    var go=new GameObject("HV lake reflection"){hideFlags=HideFlags.HideAndDontSave};
    mirror=go.AddComponent<Camera>();
    mirror.clearFlags=CameraClearFlags.Skybox;
    go.AddComponent<Skybox>().material=dome;
    mirror.cullingMask=1;
    mirror.useOcclusionCulling=false;
    mirror.allowMSAA=false;
    mirror.allowHDR=false;
    var settings=go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
    settings.renderShadows=false;
    settings.requiresColorTexture=false;
    settings.requiresDepthTexture=false;
   }
   int unit=compact?(HVPreviewScope.Quality==HVPreviewScope.Profile.Balanced?36:24):48;
   if(!reflectedLake||reflectedLake.width!=16*unit){
    reflectUntil=0;
    if(reflectedLake){mirror.targetTexture=null;reflectedLake.Release();Destroy(reflectedLake);}
    mirror.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderShadows=false;
    reflectedLake=new RenderTexture(16*unit,9*unit,24,RenderTextureFormat.ARGB32){
     name="HV lake reflection",filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp,
     useMipMap=true,autoGenerateMips=true,hideFlags=HideFlags.HideAndDontSave
    };
    mirror.targetTexture=reflectedLake;
    Shader.SetGlobalTexture("_HV_LakeMirror",reflectedLake);
   }
   // The water shader projects world positions through the last matching reflection matrix.
   float travel=(eye-reflectedEye).sqrMagnitude,alignment=Vector3.Dot(reflectedDirection,view.transform.forward);
   bool stationary=travel<.0001f&&alignment>.999999f;
   bool reuseMotion=Time.frameCount-reflectedFrame<=2&&travel<.13f&&alignment>.998f;
   if(view.enabled&&!view.targetTexture&&Time.unscaledTime<reflectUntil&&reflectedBounds==planeBounds&&
      Mathf.Abs(mirror.fieldOfView-view.fieldOfView)<.05f&&(stationary||reuseMotion)){
    mirror.enabled=false;
    return null;
   }
   reflectedFrame=Time.frameCount;
   reflectedBounds=planeBounds;reflectedEye=eye;reflectedDirection=view.transform.forward;
   reflectUntil=view.enabled&&!view.targetTexture?Time.unscaledTime+.22f:0;
   mirror.enabled=true;
   mirror.depth=view.depth-1;
   mirror.fieldOfView=view.fieldOfView;
   mirror.orthographic=view.orthographic;
   mirror.orthographicSize=view.orthographicSize;
   mirror.aspect=view.aspect;
   mirror.nearClipPlane=view.nearClipPlane;
   mirror.farClipPlane=Mathf.Min(1600f,view.farClipPlane);
   eye.y=2*level-eye.y;
   var f=Vector3.Reflect(view.transform.forward,Vector3.up);
   var u=-Vector3.Reflect(view.transform.up,Vector3.up);
   mirror.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(f,u));
   mirror.ResetProjectionMatrix();
   var worldToCamera=mirror.worldToCameraMatrix;
   var plane=worldToCamera.inverse.transpose*new Vector4(0,1,0,-level-.01f);
   mirror.projectionMatrix=mirror.CalculateObliqueMatrix(plane);
   Shader.SetGlobalMatrix("_HV_LakeVP",mirror.projectionMatrix*worldToCamera);
   Shader.SetGlobalVector("_HV_Probe",planeBounds.center);
   Shader.SetGlobalVector("_HV_ProbeExtent",planeBounds.extents);
   Shader.SetGlobalFloat("_HV_LakeActive",authored?2:1);
   return mirror;
  }
  void Apply(){
   if(lastCoverage!=alphaCoverage){
    lastCoverage=alphaCoverage;
    coverage.RemoveWhere(m=>!m);
    foreach(var m in coverage)m.SetFloat("_A2C",alphaCoverage?1:0);
   }
   float angle=degrees*Mathf.Deg2Rad;
   Shader.SetGlobalVector("_HV_WindParams",new Vector4(Mathf.Cos(angle),Mathf.Sin(angle),force,speed));
   SceneLight.UpdateLights(view.transform.position);
   // AW wetness describes rain saturation. A clear arrival has no wet film.
   SceneLight.Weather.Evaluate(Time.time-weatherOrigin,rain>.001f?rain:0,SceneLight.RainWetness);
   if(!overrideWetness)wetness=SceneLight.Weather.Film;
   Shader.SetGlobalFloat(keys[0],wetness);
   Shader.SetGlobalFloat(keys[6],HVPreviewScope.Compact?1:0);
   Shader.SetGlobalFloat("_HV_StandingWater",SceneLight.Weather.Pools);
   Shader.SetGlobalFloat(keys[1],rain);Shader.SetGlobalFloat(keys[2],flow);
   Shader.SetGlobalFloat(keys[4],Mathf.Clamp(SceneLight.Weather.AirAge,0f,5f));
   Shader.SetGlobalFloat(keys[5],rain>.001f?SceneLight.Weather.AirRemaining:0);
   Shader.SetGlobalFloat(keys[3],alphaCoverage?1:0);
   float dusk=Mathf.Clamp01(Shader.GetGlobalFloat("_HV_Dusk"));
   if(sun)SceneLight.ApplyDay(sun,rain,dusk);
   RenderSettings.ambientLight=Color.Lerp(new Color(.41f,.48f,.55f),new Color(.22f,.24f,.44f),dusk);
   // Dry mist is composited from world height and camera depth before the AgX view.
   RenderSettings.fogDensity=.00095f*rain;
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
    effects=new HVDynamicFXManager(emit,drops,SceneLight,Index,Biomes);
    if(allowed!=null&&allowed.Count==0){status="樣區未載入近景地面，暫停植草";return;}
    status="檢查淨空遮罩與草叢";
    var banks=Resources.Load<TextAsset>("HVBankMeadow").bytes;
    var data=await Task.Run(()=>new HVMeadowData(b,ct,banks),ct);ct.ThrowIfCancellationRequested();
    held=new HVAssetCache.Lease(cache);var pending=new HVMeadowRenderer(data,ct);
    await pending.Load(b,held,template,gate,finish);ct.ThrowIfCancellationRequested();
    meadow=pending;status="天氣與地表已啟用";
   }catch(OperationCanceledException){}
   catch(Exception e){if(!ct.IsCancellationRequested){StopEffects();status=Fault=e.Message;Debug.LogException(e);}}
   finally{if(!ct.IsCancellationRequested){finish?.Invoke();loading=false;}}
  }
  void LateUpdate(){
   if(!UsingLook)return;Apply();
   Water?.SetEye(view.transform.position);
   try{
    var world=HVWorldStreamer.Active;bool streaming=world&&world.Running;
    if(!streaming||!world.InteriorView)
     meadow?.Render(view,density,!streaming||world.CanReadEnvironment,allowed,streaming?world.GroundLoaded:null,mirror&&mirror.enabled?mirror:null);
    float eaves=SceneLight.Weather.Eaves;
    effects?.Render(view,rain,flow,streaming&&world.PhysicsReady,eaves);
   }catch(Exception e){StopEffects();status=Fault=e.Message;Debug.LogException(e);}
  }
  void StopEffects(){
   run?.Cancel();run?.Dispose();run=null;loading=false;
   effects?.Dispose();effects=null;meadow?.Release();meadow=null;held?.Dispose();held=null;allowed=null;
  }
  public void End(){
   coverage.Clear();
   Biomes?.Release();Biomes=null;SceneLight?.Release();SceneLight=null;
   reflectUntil=0;
   if(mirror){mirror.enabled=false;mirror.targetTexture=null;Destroy(mirror.gameObject);mirror=null;}
   if(reflectedLake){
    Shader.SetGlobalFloat("_HV_LakeActive",0);Shader.SetGlobalTexture("_HV_LakeMirror",null);
    reflectedLake.Release();Destroy(reflectedLake);reflectedLake=null;
   }
   Water?.Dispose();Water=null;
   groundColor=null;groundRoad=null;groundTracks=null;groundClearance=null;
   StopEffects();Index=null;status="等候載入";if(!changed)return;
   Shader.SetGlobalFloat("_HV_StandingWater",priorPool);
   Shader.SetGlobalVector("_HV_Probe",priorProbe);Shader.SetGlobalVector("_HV_ProbeExtent",priorExtent);
   changed=false;if(sun){sun.enabled=false;Destroy(sun.gameObject);}sun=null;
   if(view)view.clearFlags=priorClear;RenderSettings.skybox=priorSky;if(dome)Destroy(dome);dome=null;
   RenderSettings.sun=priorSun;RenderSettings.ambientMode=priorAmbient;RenderSettings.ambientLight=priorColor;
   Shader.SetGlobalTexture("_HV_Panorama",priorPanorama);
   Shader.SetGlobalTexture("_HV_CaveSky",priorCaveSky);
   Shader.SetGlobalTexture("_HV_Grain",priorGrain);
   if(caveSky)Destroy(caveSky);caveSky=null;
   if(grain)Destroy(grain);grain=null;
   RenderSettings.fog=priorFog;RenderSettings.fogMode=priorMode;RenderSettings.fogColor=priorFogColor;RenderSettings.fogDensity=priorDensity;
   for(int i=0;i<keys.Length;i++)Shader.SetGlobalFloat(keys[i],old[i]);Shader.SetGlobalVector("_HV_WindParams",wind);
  }
 }
}
