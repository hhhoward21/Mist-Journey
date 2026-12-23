using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif
namespace HiddenVillage {
 [DefaultExecutionOrder(-1000)]
 public sealed class HVPreviewScope : MonoBehaviour {
  public RenderPipelineAsset pipeline;
  RenderPipelineAsset prior;
  AnisotropicFiltering originalFiltering;
  #if UNITY_EDITOR
  bool priorAsync;
  #endif
  UniversalRenderPipelineAsset local;
  internal static bool SharedGPU{get;private set;}
  public enum Profile { Balanced,High,Performance }
  public static Profile Quality{get;private set;}=Profile.Balanced;
  internal static bool Compact=>Quality!=Profile.High;
  public static int TravelSpeed{get;private set;}=1;
  bool applied;
  Camera view;
  int frames,tier,stable;
  float seconds,noticeUntil;
  void OnEnable(){
   if(!Application.isPlaying||!pipeline)return;
   prior=QualitySettings.renderPipeline;
   originalFiltering=QualitySettings.anisotropicFiltering;
   SharedGPU=SystemInfo.graphicsDeviceVendorID==0x8086&&SystemInfo.graphicsDeviceName.Contains("UHD");
   if(pipeline is UniversalRenderPipelineAsset urp){
    local=Instantiate(urp);local.hideFlags=HideFlags.HideAndDontSave;
    view=GetComponent<Camera>();
    #if UNITY_EDITOR
    priorAsync=UnityEditor.ShaderUtil.allowAsyncCompilation;
    UnityEditor.ShaderUtil.allowAsyncCompilation=UnityEditor.EditorSettings.asyncShaderCompilation;
    #endif
    SetQuality(Profile.Balanced,false);
   }
   QualitySettings.renderPipeline=local?local:pipeline;
   applied=true;
  }
  public void SetQuality(Profile value,bool notify=true){
   if(!local)return;
   Quality=value;tier=stable=frames=0;seconds=0;
   bool high=value==Profile.High;
   // Avoid forcing high anisotropy on every layer of triplanar rock and foliage.
   QualitySettings.anisotropicFiltering=!high&&originalFiltering==AnisotropicFiltering.ForceEnable?
    AnisotropicFiltering.Enable:originalFiltering;
   local.mainLightShadowmapResolution=high?4096:value==Profile.Balanced?2048:1024;
   local.msaaSampleCount=high?4:1;
   if(TryGetComponent<HVAtmosphere>(out var sky))sky.alphaCoverage=high;
   local.shadowCascadeCount=high?4:value==Profile.Balanced?3:2;
   local.cascade4Split=new Vector3(.105f,.27f,.55f);
   // Match the two-sided ground casters. Excess normal offset shadows the opposite bank.
   local.shadowDepthBias=.62f;local.shadowNormalBias=.38f;
   SetRange();
   noticeUntil=notify?Time.unscaledTime+3:0;
  }
  void SetRange(){
   bool balanced=Quality==Profile.Balanced;
   local.renderScale=balanced?(SharedGPU?(tier==0?.58f:tier==1?.54f:.50f):(tier==0?.75f:tier==1?.68f:.60f)):Quality==Profile.High?1f:.50f;
   local.shadowDistance=balanced?105-10*tier:Quality==Profile.High?190:68;
   local.cascade3Split=new Vector2(12,35)/local.shadowDistance;
   local.cascade2Split=20/local.shadowDistance;
  }
  public static string QualityName=>Quality==Profile.High?"高畫質":Quality==Profile.Balanced?"平衡":"效能";
  public void CycleQuality()=>SetQuality((Profile)(((int)Quality+1)%3));
  public bool HideNotice { get; set; }
  GUIStyle notice;
  void OnGUI(){
   bool info=Time.unscaledTime<noticeUntil;
   if(HideNotice||!local||!info&&TravelSpeed==1||Event.current.type!=EventType.Repaint)return;
   notice??=new GUIStyle(GUI.skin.label){font=TitleMenu.VillageFont,alignment=TextAnchor.MiddleCenter,normal={textColor=new Color(1,.9f,.67f)}};
   int width=Mathf.Min(info?354:158,Screen.width-28);
   notice.fontSize=info?Mathf.Clamp(width/21,11,15):14;
   var area=new Rect(Screen.width-width-20,Screen.height-124,width,34);
   GUI.DrawTexture(area,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color32(9,25,26,230),0,0);
   GUI.DrawTexture(area,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color32(205,181,127,255),1,0);
   string speed=$"F7 移動倍率 {TravelSpeed}×";
   GUI.Label(area,info?$"{speed}    |    F8 畫質：{QualityName} ({Mathf.RoundToInt(local.renderScale*100)}%)":speed,notice);
  }
  void Update(){
   if(!local||!view||!view.enabled||view.targetTexture||!HVWorldStreamer.Active||HVWorldStreamer.Active.GameplayAnchor==null){
    stable=frames=0;seconds=0;return;
   }
   #if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
   bool travel=Keyboard.current?.f7Key.wasPressedThisFrame??false;
   bool quality=Keyboard.current?.f8Key.wasPressedThisFrame??false;
   #else
   bool travel=Input.GetKeyDown(KeyCode.F7),quality=Input.GetKeyDown(KeyCode.F8);
   #endif
   float dusk=Mathf.Clamp01(Shader.GetGlobalFloat("_HV_Dusk"));
   local.shadowDepthBias=Mathf.Lerp(.62f,.49f,dusk);
   local.shadowNormalBias=Mathf.Lerp(.38f,.52f,dusk);
   if(travel){TravelSpeed=TravelSpeed==1?3:TravelSpeed==3?8:1;noticeUntil=Time.unscaledTime+3;}
   if(quality)CycleQuality();
   if(Quality!=Profile.Balanced)return;
   seconds+=Mathf.Min(.07f,Time.unscaledDeltaTime);
   if(++frames<8)return;
   float fps=frames/seconds;
   stable=tier>0&&fps>39?stable+frames:0;
   int next=fps<26?2:fps<31?Mathf.Min(2,tier+1):stable>=40?tier-1:tier;
   frames=0;seconds=0;
   if(next==tier)return;
   stable=0;tier=next;
   SetRange();
  }
  void OnDisable(){
   stable=frames=tier=0;seconds=0;
   if(applied&&QualitySettings.renderPipeline==(local?local:pipeline)){
    QualitySettings.anisotropicFiltering=originalFiltering;
    QualitySettings.renderPipeline=prior;
   }
   #if UNITY_EDITOR
   if(local)UnityEditor.ShaderUtil.allowAsyncCompilation=priorAsync;
   #endif
   if(local)Destroy(local);
   if(applied){SharedGPU=false;Quality=Profile.Balanced;TravelSpeed=1;}
   applied=false;
  }
 }
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
 public static class HVPreviewInput {
  static UnityEngine.InputSystem.Controls.KeyControl Button(KeyCode k){
   var b=Keyboard.current;if(b==null)return null;
   switch(k){
    case KeyCode.A:return b.aKey;case KeyCode.D:return b.dKey;case KeyCode.W:return b.wKey;case KeyCode.S:return b.sKey;
    case KeyCode.F:return b.fKey;case KeyCode.R:return b.rKey;case KeyCode.E:return b.eKey;case KeyCode.Q:return b.qKey;
    case KeyCode.LeftShift:return b.leftShiftKey;default:return null;
   }
  }
  public static bool GetKey(KeyCode k)=>Button(k)?.isPressed??false;
  public static bool GetKeyDown(KeyCode k)=>Button(k)?.wasPressedThisFrame??false;
  public static Vector3 mousePosition=>Mouse.current==null?Vector3.zero:(Vector3)Mouse.current.position.ReadValue();
  public static Vector2 mouseScrollDelta=>Mouse.current==null?Vector2.zero:Mouse.current.scroll.ReadValue()/120f;
  public static bool GetMouseButton(int b)=>b==1&&(Mouse.current?.rightButton.isPressed??false);
  public static bool GetMouseButtonDown(int b)=>b==1&&(Mouse.current?.rightButton.wasPressedThisFrame??false);
 }
#endif
}
