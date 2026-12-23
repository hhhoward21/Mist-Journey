// Editor-only, invoked in memory with Unity CLI while playing TitleScreen.
// The test redirects saves before loading the real game scene.
using System;
using System.IO;
using System.Collections;
using System.Globalization;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using HiddenVillage;
using Obj=UnityEngine.Object;

public static class CheckVillageLive {
 const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
 const BindingFlags Static=BindingFlags.Static|BindingFlags.NonPublic;
 static readonly string work=Path.GetFullPath(Path.Combine(Application.dataPath,"../../checks/SourceRestore"));
 static string folder;
 static object Get(object x,string key)=>x.GetType().GetField(key,Private|BindingFlags.Public)?.GetValue(x)??x.GetType().GetProperty(key,Private|BindingFlags.Public)?.GetValue(x);
 static void Log(string s)=>File.AppendAllText(Path.Combine(folder,"live.log"),s+"\n");
 static void Check(bool test,string message){if(!test)throw new Exception(message);}
 public static string Start(string job){
  Check(Application.isPlaying&&SceneManager.GetActiveScene().name=="TitleScreen","Use an isolated Play session on the title.");
  Check(job=="After"||job=="Before"||job=="Grid"||job=="Proof"||job=="Motion"||job=="Optics"||job=="LightBefore"||job=="LightAfter"||job=="SurfaceBefore"||job=="SurfaceAfter","Unknown test");
  folder=Path.Combine(work,job); Directory.CreateDirectory(folder);
  File.WriteAllText(Path.Combine(folder,"live.log"),DateTime.UtcNow.ToString("O")+" "+Application.unityVersion+"\n");
  var t=typeof(AdventurePlayer).Assembly.GetType("JourneySave");
  var isolated=Path.Combine(work,"ScratchSaves");
  t.GetField("directory",Static).SetValue(null,isolated);
  var save=t.GetMethod("Read").Invoke(null,new object[]{0});
  Check(save!=null&&(bool)t.GetField("village").GetValue(save),"Existing isolated village checkpoint required");
  t.GetField("Pending",Static).SetValue(null,save);
  Log("Continue from isolated village checkpoint");
  Check((string)t.GetField("directory",Static).GetValue(null)==isolated,"Save isolation");
  void Loaded(Scene s,LoadSceneMode m){
   if(s.name!="SampleScene")return;
   SceneManager.sceneLoaded-=Loaded;
   var streamer=Obj.FindAnyObjectByType<HVWorldStreamer>();
   streamer.StartCoroutine(Run(streamer,job));
  }
  SceneManager.sceneLoaded+=Loaded;
  SceneManager.LoadSceneAsync("SampleScene");
  return folder;
 }
 static void Capture(RenderTexture src,string name){
  var old=RenderTexture.active; RenderTexture.active=src;
  var tex=new Texture2D(src.width,src.height,TextureFormat.RGB24,false);
  tex.ReadPixels(new Rect(0,0,src.width,src.height),0,0);
  File.WriteAllBytes(Path.Combine(folder,name+".png"),tex.EncodeToPNG());
  Obj.Destroy(tex); RenderTexture.active=old;
 }
 static string[] View(string name,Vector3 pos,Vector3 target,float fov,int x,int z){
  return new[]{name,pos.x.ToString(),pos.y.ToString(),pos.z.ToString(),(target.x-pos.x).ToString(),(target.y-pos.y).ToString(),(target.z-pos.z).ToString(),"0","1","0",fov.ToString(),"0",x+"_"+z,(-128*x-64).ToString(),(-128*z-64).ToString()};
 }
 static IEnumerator CheckTravellers(AdventurePlayer motor,Camera cam,RenderTexture rt){
  var scale=Time.timeScale;
  var pet=WingCompanion.Summon();
  try{
   Time.timeScale=0;
   foreach(var actor in new[]{motor.gameObject,pet.gameObject}){
    bool hero=actor==motor.gameObject;
    string name=hero?"Hero":"Wing";
    if(!hero)pet.Place(motor.transform.position+cam.transform.right*1.25f+Vector3.up*1.2f,motor.ViewYaw);
    var bodies=actor.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r=>r.enabled&&!r.forceRenderingOff).ToArray();
    Check(bodies.Length>0&&bodies.All(r=>r.shadowCastingMode==ShadowCastingMode.On&&r.receiveShadows&&r.sharedMaterials.All(m=>m.shader.name=="Journey/Traveller"&&m.FindPass("ShadowCaster")>=0)),"Casting "+name);
    yield return null;yield return null;Capture(rt,name);
    foreach(var r in bodies)r.shadowCastingMode=ShadowCastingMode.Off;
    yield return null;yield return null;Capture(rt,name+"-no-cast");
    foreach(var r in bodies)r.shadowCastingMode=ShadowCastingMode.On;
    Log($"{name} shadows on {bodies.Length} skinned renderers");
   }
   var heroMeshes=motor.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r=>r.enabled&&!r.forceRenderingOff).ToArray();
   foreach(var r in heroMeshes)r.shadowCastingMode=ShadowCastingMode.Off;
   yield return null;yield return null;Capture(rt,"Wing-no-hero");
   foreach(var r in heroMeshes)r.shadowCastingMode=ShadowCastingMode.On;
   RenderSettings.sun.enabled=false;
   yield return null;yield return null;Capture(rt,"Wing-no-sun");
  }finally{RenderSettings.sun.enabled=true;Time.timeScale=scale;Obj.Destroy(pet.gameObject);}
 }
 static void ValidateMotion(){
  var method=typeof(HVWorldStreamer).Assembly.GetType("HiddenVillage.HVWheelMotion").GetMethod("Motion");
  var cases=File.ReadAllLines(Path.Combine(work,"After/drivers.tsv")).Select(x=>x.Split('\t')).GroupBy(r=>r[0]);
  Check(cases.Count()==4,"Driver count");
  foreach(var group in cases){
   float error=0;
   foreach(var r in group){
    float F(int i)=>float.Parse(r[i],CultureInfo.InvariantCulture);
    var m=(Matrix4x4)method.Invoke(null,new object[]{r[0],double.Parse(r[1],CultureInfo.InvariantCulture)});
    var pt=m.MultiplyPoint3x4(new Vector3(F(2),F(3),F(4)));
    error=Mathf.Max(error,Vector3.Distance(pt,new Vector3(F(5),F(6),F(7))));
   }
   Log($"Driver {group.Key} samples {group.Count()} error {error:F8}");
   Check(group.Count()==64&&error<.0003f,"Driver drift "+group.Key);
  }
 }
 static IEnumerator Run(HVWorldStreamer w,string job){
  var cam=w.GetComponent<Camera>();var hud=Obj.FindAnyObjectByType<AdventureHud>();
  var motor=Obj.FindAnyObjectByType<AdventurePlayer>();
  var look=w.GetComponent<HVAtmosphere>();
  if(job=="Motion")ValidateMotion();
  var start=Time.realtimeSinceStartup;int next=0;
  while(!(bool)Get(hud,"exploring")||!w.Settled){
   var elapsed=Time.realtimeSinceStartup-start;
   if(elapsed>=next){Log($"Load {elapsed:F2} {w.LiveCount} pending {w.Pending} missing {w.Missing} failures {w.failures} {w.RecentIssue}");next+=10;}
   Check(elapsed<600&&w.failures==0&&look.Fault==null,"Arrival failure");yield return null;
  }
  Log($"Arrival in {Time.realtimeSinceStartup-start:F2} real seconds");
  Log($"Ready {w.World.bundle.root} {motor.transform.position:F3} {w.Stats} {look.Status}");
  Check(w.World.bundle.root==Path.GetFullPath(Path.Combine(Application.dataPath,"../HV_Assembled")),"Wrong world");
  var canvas=hud.GetComponentInChildren<Canvas>();
  var rt=new RenderTexture(job=="Grid"?256:960,job=="Grid"?256:540,24,RenderTextureFormat.ARGB32);
  cam.targetTexture=rt;cam.aspect=(float)rt.width/rt.height;yield return null;yield return null;
  Capture(rt,"Bridge");
  motor.enabled=false;
  if(job=="LightAfter")yield return CheckTravellers(motor,cam,rt);
  motor.ShowWorldCharacters(false);hud.enabled=false;canvas.enabled=false;
  var volume=Obj.FindAnyObjectByType<Volume>();
  var tone=VolumeManager.instance.stack.GetComponent<Tonemapping>();
  Log($"Sun {RenderSettings.sun.intensity} post {cam.GetUniversalAdditionalCameraData().renderPostProcessing} tone {tone?.mode.value} volume {volume?.weight}");
  Log("Pipeline "+GraphicsSettings.currentRenderPipeline.name+" AgX "+string.Join(",",Resources.FindObjectsOfTypeAll<Material>().Where(m=>m.shader&&m.shader.name.Contains("AgX")).Select(m=>m.shader.name)));
  var rain=canvas.GetComponentsInChildren<Slider>(true).SingleOrDefault(s=>s.name=="Rainfall");
  if(job!="Before")Check(rain&&rain.value==0&&look.rain==0,"Rainfall control or source defaults missing");
  var lines=File.ReadAllLines(Path.Combine(work,"../ZoneCompare/views.tsv")).Select(x=>x.Split('\t')).ToArray();
  string[] baseline={"lake-11-shore","b4-16-lake-chapel-shore","b4-11-village-lane-eye-level","b3-01-giant-rimwood-forest","b2-05-veiled-grotto-front","b3-11-western-sakura-avenue","b2-02-sluice-to-waterwheel"};
  var views=job=="Grid"?lines.Where(r=>r[0].StartsWith("G")):job=="After"?lines.Where(r=>!r[0].StartsWith("G")):baseline.Select(n=>lines.First(r=>r[0]==n));
  bool lighting=job=="LightBefore"||job=="LightAfter";
  if(lighting)views=new[]{
   lines.First(r=>r[0]=="b4-16-lake-chapel-shore"),
   lines.First(r=>r[0]=="b4-11-village-lane-eye-level"),
   View("NurseryGlass",new Vector3(112,6.4f,184),new Vector3(96,3.8f,198),45,-1,-2),
   lines.First(r=>r[0]=="b4-14-iron-and-glass"),
   lines.First(r=>r[0]=="b3-01-giant-rimwood-forest"),
   lines.First(r=>r[0]=="b3-11-western-sakura-avenue"),
   lines.First(r=>r[0]=="b2-05-veiled-grotto-front")
  };
  if(job=="SurfaceBefore"||job=="SurfaceAfter")views=new[]{
   lines.First(r=>r[0]=="b4-07-cliff-plankway-pavilion"),
   lines.First(r=>r[0]=="b1-02-canyon-strata"),
   lines.First(r=>r[0]=="b2-08-canyon-river"),
   lines.First(r=>r[0]=="b3-10-central-mother-tree"),
   lines.First(r=>r[0]=="b4-13-mother-tree-ruins"),
   lines.First(r=>r[0]=="b3-01-giant-rimwood-forest"),
   new[]{"CanalTop","-576","112","-192","0","-1","0","0","0","1","55","0","4_1","-576","-192"},
   View("CanalEye",new Vector3(-576,8,-192),new Vector3(-576,7.76f,-193),55,4,1)
  };
  if(job=="Optics")views=new[]{
   View("Chapel",new Vector3(16,42,630),new Vector3(-503,-5,647),13,-1,-5),
   View("ChapelHigh",new Vector3(16,82,680),new Vector3(-503,-5,647),13,-1,-6),
   View("BridgeFar",new Vector3(-870,42,630),new Vector3(-310,-5,608),13,5,-5),
   View("BridgeHigh",new Vector3(-870,82,680),new Vector3(-310,-5,608),13,5,-6)
  };
  if(job=="Motion")views=new[]{
   lines.First(r=>r[0]=="b4-14-iron-and-glass"),
   View("NurseryGlass",new Vector3(112,6.4f,184),new Vector3(96,3.8f,198),45,-1,-2),
   View("YoungTrees",new Vector3(364,15,710),new Vector3(366,0,735),48,-3,-6),
   View("ClockWheel",new Vector3(-144,6.5f,-449),new Vector3(-148,5.8f,-457),45,1,3),
   View("MillWheel",new Vector3(-661,9,277),new Vector3(-678,6,287),51,5,-3),
   View("MillSide",new Vector3(-669,14,269),new Vector3(-678,6,287),51,5,-3),
   View("LakeCards",new Vector3(-402,243,721),new Vector3(-425,-5,635),53,3,-6),
   View("EastBank",new Vector3(-410,1.7f,620),new Vector3(-285,-3,598),48,3,-5),
   View("WestBank",new Vector3(-424,1.7f,620),new Vector3(-507,-3,655),48,3,-5),
   View("FromSurface",new Vector3(-450,-4.92f,638),new Vector3(-503,-2,654),52,3,-5),
   View("BelowSurface",new Vector3(-450,-6.6f,638),new Vector3(-502,-2,655),52,3,-5),
   View("FarLake",new Vector3(-870,19,630),new Vector3(-295,-4,607),28,5,-5),
   lines.First(r=>r[0]=="b2-03-travertine-pools")
  };
  var stats=Path.Combine(folder,"views.tsv");
  File.WriteAllText(stats,"view\tcell\tready\tpending\tmissing\tfailures\tinstances\tstatic\tphysics\tcache\tseconds\tpetals\teffects\tmirrorOnly\n");
  var diagnostics=new System.Collections.Generic.HashSet<string>();
  foreach(var r in views){
   float F(int i)=>float.Parse(r[i],CultureInfo.InvariantCulture);
   Vector3 V(int i)=>new Vector3(F(i),F(i+1),F(i+2));
   var pos=V(1);var anchor=new Vector3(F(13),pos.y,F(14));
   w.GameplayAnchor=()=>anchor;
   cam.transform.SetPositionAndRotation(pos,Quaternion.LookRotation(V(4),V(7)));
   cam.fieldOfView=F(10);cam.orthographic=F(11)>0;if(cam.orthographic)cam.orthographicSize=F(11);
   w.Jumped();start=Time.realtimeSinceStartup;
   int stable=0;
   while(stable<4){
    yield return null;
    stable=w.Settled&&w.ReadyAt(anchor)?stable+1:0;
    if(Time.realtimeSinceStartup-start>240||w.failures>0||look.Fault!=null)break;
   }
   string id=r[0];var fx=(HVDynamicFXManager)Get(look,"effects");
   if(id=="b4-14-iron-and-glass"||id=="NurseryGlass"||id=="YoungTrees"){
    string target=id=="NurseryGlass"?"A|B4 Glass • Material_353 ":id=="YoungTrees"?"A|Material_360 ":"A|B4 Glass • Material_385 ";
    float opacity=id=="NurseryGlass"?.30f:id=="YoungTrees"?1:.52f;
    var panels=Resources.FindObjectsOfTypeAll<Material>().Where(m=>m.name.StartsWith(target)).ToArray();
    Check(panels.Length>0&&panels.All(m=>Mathf.Approximately(m.GetFloat("_SourceAlpha"),opacity)&&m.GetFloat("_ZWrite")==0&&m.renderQueue==3000&&!m.GetShaderPassEnabled("ShadowCaster")),"Transparency "+id);
    Log($"Alpha {id} {opacity:F2}");
   }
   var renderer=Get(w,"rendererHV");
   if(job!="Before"&&job!="Grid"){
    foreach(var mat in Resources.FindObjectsOfTypeAll<Material>()){
     if(!mat.name.StartsWith("A|"))continue;
     if(mat.name.StartsWith("A|B2 wet · ")||mat.name.StartsWith("A|B41 • Continuous fibre")||mat.name.StartsWith("A|West falls limestone"))
      diagnostics.Add($"{mat.name} {mat.shader.name} {mat.GetVector("_Response"):F3} {mat.GetVector("_B2Contact"):F3}");
     if(mat.name.StartsWith("A|Material_530 ")||mat.name.StartsWith("A|Material_531 ")||mat.name.StartsWith("A|Material_386 "))
      diagnostics.Add($"{mat.name} {mat.shader.name} {mat.GetVector("_FX"):F3} {mat.renderQueue} {mat.GetTexture("_BaseMap")?.name}");
    }
    File.WriteAllLines(Path.Combine(folder,"materials.txt"),diagnostics.OrderBy(s=>s));
   }
   File.AppendAllText(stats,$"{id}\t{r[12]}\t{w.Settled}\t{w.Pending}\t{w.Missing}\t{w.failures}\t{w.ActiveInstances}\t{w.StaticCount}\t{w.ActivePhysicsCells}\t{w.CacheBytes}\t{Time.realtimeSinceStartup-start:F2}\t{Get(fx,"PetalCount")}\t{fx.Count}\t{Get(renderer,"mirrorOnly")}\n");
   Check(w.Settled&&w.ReadyAt(anchor)&&w.failures==0&&look.Fault==null,"Failed "+id+" "+w.Stats+" "+w.RecentIssue);
   Capture(rt,id);
   if((job=="SurfaceBefore"||job=="SurfaceAfter")&&id=="b4-07-cliff-plankway-pavilion"){
    var live=Resources.FindObjectsOfTypeAll<Material>().Where(m=>m.HasProperty("_SourceEmission")&&m.name.Contains(" / ")).ToArray();
    var restore=live.Select(m=>m.GetVector("_SourceEmission")).ToArray();
    var codes=live.Select(m=>int.TryParse(m.name.Substring(m.name.LastIndexOf('/')+1),out int i)?i+1:0).ToArray();
    File.WriteAllLines(Path.Combine(folder,"materials.tsv"),live.Select((m,i)=>codes[i]+"\t"+m.name));
    var scale=Time.timeScale;
    try{
     Time.timeScale=0;
     for(int bit=-1;bit<10;bit++){
      for(int j=0;j<live.Length;j++)if(live[j])
       live[j].SetVector("_SourceEmission",bit>=0&&(codes[j]&(1<<bit))!=0?new Vector4(1,0,1,1):Vector4.zero);
      yield return null;yield return null;Capture(rt,"Mask"+bit);
     }
    }finally{
     Time.timeScale=scale;
     for(int j=0;j<live.Length;j++)if(live[j])live[j].SetVector("_SourceEmission",restore[j]);
    }
   }
   if(lighting){
    var sun=RenderSettings.sun;
    var pipeline=(UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
    var timeScale=Time.timeScale;
    var shadows=sun.shadows;
    var reflection=Get(look,"mirror") as Camera;
    var rendererData=UnityEditor.AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/HiddenVillage/Settings/HV_Renderer.asset");
    var ao=rendererData.rendererFeatures.FirstOrDefault(f=>f is ScreenSpaceAmbientOcclusion);
    Log($"{id} sun {sun.name} {sun.intensity} {sun.transform.forward:F4} shadows {shadows} strength {sun.shadowStrength} soft {pipeline.supportsSoftShadows} distance {pipeline.shadowDistance} atlas {pipeline.mainLightShadowmapResolution} main {cam.GetUniversalAdditionalCameraData().renderShadows} mirror {reflection&&reflection.enabled&&reflection.GetUniversalAdditionalCameraData().renderShadows} area {look.SceneLight.ActiveDiscs}");
    if(job=="LightAfter"){
     Log($"Offscreen {id} {Get(renderer,"offscreenCasters")} AO {ao&&ao.isActive}");
     Check(sun&&sun.enabled&&sun.shadows==LightShadows.Soft&&pipeline.supportsSoftShadows&&ao&&ao.isActive,"Lighting incomplete");
     if(reflection&&reflection.enabled)Check(reflection.GetUniversalAdditionalCameraData().renderShadows,"Unlit mirror");
    }
    try{
     Time.timeScale=0;
     yield return null;yield return null;Capture(rt,id);
     if(job=="LightAfter"){
      ao.SetActive(false);
      yield return null;yield return null;Capture(rt,id+"-no-ao");
      ao.SetActive(true);
     }
     sun.shadows=LightShadows.None;
     yield return null;yield return null;Capture(rt,id+"-no-shadow");
     if(job=="LightAfter")Check(w.Missing==0,"Models lost during shadow switch "+id);
     sun.enabled=false;
     yield return null;yield return null;Capture(rt,id+"-no-sun");
     if(job=="LightAfter")Check(w.Missing==0,"Models lost during daylight switch "+id);
    }finally{sun.enabled=true;sun.shadows=shadows;Time.timeScale=timeScale;if(job=="LightAfter")ao.SetActive(true);}
    yield return null;yield return null;
   }
   if(job=="Optics"){
    var key=id.StartsWith("Chapel")?"A|Material_530 ":"A|Material_531 ";
    var cards=Resources.FindObjectsOfTypeAll<Material>().Where(m=>m.name.StartsWith(key)).ToArray();
    Log($"{id} lake {Shader.GetGlobalFloat("_HV_LakeActive")} mats {cards.Length}");
    var originals=cards.Select(m=>m.GetTexture("_BaseMap")).ToArray();
    var tag=new Texture2D(1,1,TextureFormat.RGBA32,false);
    tag.SetPixel(0,0,Color.magenta);tag.Apply();
    foreach(var m in cards)m.SetTexture("_BaseMap",tag);
    yield return null;yield return null;
    Capture(rt,id+"Mask");
    for(int i=0;i<cards.Length;i++)cards[i].SetTexture("_BaseMap",originals[i]);
    Obj.Destroy(tag);
   }
   if(id=="lake-11-shore"&&Get(look,"reflectedLake") is RenderTexture mirror){
    Capture(mirror,"Mirror");
    Log($"Mirror {Get(renderer,"mirrorOnly")} extra, meadow {Get(Get(look,"meadow"),"Reflected")}");
   }
   if(id=="ClockWheel"||id=="MillWheel"){
    string wheel=id=="ClockWheel"?"O1108":"O1398";
    var axle=GameObject.Find(wheel+" axle").transform;
    var colliders=axle.GetComponentsInChildren<MeshCollider>();
    var rot=axle.rotation;var t0=Time.timeAsDouble;
    while(Time.timeAsDouble-t0<.8)yield return null;
    float degrees=Quaternion.Angle(rot,axle.rotation);
    double expected=(Time.timeAsDouble-t0)*(wheel=="O1108"?.31:Math.PI/12)*180/Math.PI;
    Log($"{wheel} pivot {axle.position:F5} angle {degrees:F5} expected {expected:F5} faces {colliders.Sum(c=>c.sharedMesh.triangles.Length/3)}");
    Check(Math.Abs(degrees-expected)<1.5&&colliders.Length==2&&colliders.All(c=>c.enabled),"Wheel contacts");
    Capture(rt,id+"Turn");
   }
   if(id=="LakeCards"){
    Log("Lake fallback "+Shader.GetGlobalFloat("_HV_LakeActive"));
    Check(Shader.GetGlobalFloat("_HV_LakeActive")==0,"Cards when mirror active");
   }
   if(id=="BelowSurface"){
    var point=cam.transform.position;
    Check(look.Water.Sample(point,out float top,out float bottom)&&point.y<top&&point.y>bottom,"No swim depth at sampled point");
    var hits=Physics.RaycastAll(new Vector3(point.x,top+.3f,point.z),Vector3.down,1,(1<<8)|(1<<9));
    Log($"Swim surface {top} bed {bottom} camera {point.y} false floors {hits.Length}");
    Check(hits.Length==0,"Solid reflection plane");
   }
   if(id=="b3-11-western-sakura-avenue"){
    for(int i=0;i<15;i++)yield return null;
    Capture(rt,"PetalMotion");
    Log($"Petal sources {look.Biomes.petals.Count} visible {Get(fx,"PetalCount")}");
    if(job=="Proof"){
     Check(look.Biomes.petals.Count>0&&fx.PetalCount>0,"Missing blossoms");
     rain.value=100;
     int splashes=0,contacts=0,drops=0;
     var weather=look.SceneLight.Weather;
     for(int i=0;i<50;i++){
      yield return null;
      contacts+=fx.ContactCount;splashes+=fx.SplashCount;drops+=fx.LeafDropCount;
     }
     Capture(rt,"Rain");
     Log($"Rain {look.rain} particles {fx.Count} drops {drops} contacts {contacts} splashes {splashes} wet {weather.Film} pools {weather.Pools} eaves {weather.Eaves}");
     Check(look.rain==1&&weather.Film>0&&weather.Pools>0&&weather.Eaves>0&&contacts>0&&splashes>0&&drops>0,"Rainfall effects");
     rain.value=0;for(int i=0;i<8;i++)yield return null;
     Capture(rt,"RainStopped");
     Log($"Rain {look.rain} residual {weather.AirRemaining} wet {weather.Film} pools {weather.Pools} eaves {weather.Eaves}");
     Check(look.rain==0&&weather.Eaves>0&&weather.Eaves<1&&weather.Pools>0,"Rainfall tail");
    }
   }
   if(job=="Before"&&volume&&id!="lake-11-shore"){
    volume.weight=0;yield return null;yield return null;
    Capture(rt,id+"-noVolume");volume.weight=1;
   }
  }
  Log("PASS "+views.Count()+" views");
  cam.targetTexture=null;rt.Release();Obj.Destroy(rt);
 }
}
