using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace HiddenVillage.EditorTools {
 [InitializeOnLoad]
 public static class HVSetup {
  const string AssetsRoot="Assets/HiddenVillage/";
  const string Settings=AssetsRoot+"Settings/";
  public const string SceneFile=AssetsRoot+"Scenes/HV_Preview.unity";
  static HVSetup(){EditorApplication.delayCall+=AutoSetup;}
  static void AutoSetup(){
   if(Application.isBatchMode||EditorApplication.isPlayingOrWillChangePlaymode||File.Exists(SceneFile))return;
   if(EditorApplication.isUpdating||EditorApplication.isCompiling){EditorApplication.delayCall+=AutoSetup;return;}
   try{Ensure();}catch(Exception e){Debug.LogException(e);}
  }
  static T Get<T>(string path,Func<T> build) where T:UnityEngine.Object{
   var item=AssetDatabase.LoadAssetAtPath<T>(path);
   if(item)return item;
   if(File.Exists(path))throw new IOException("Existing file does not match expected type "+path);
   item=build();AssetDatabase.CreateAsset(item,path);return item;
  }
  [MenuItem("Hidden Village/Setup or check preview project")]
  public static void Ensure(){
   if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Exit Play Mode first.");
   if(!AssetDatabase.IsValidFolder(AssetsRoot+"Settings"))AssetDatabase.CreateFolder("Assets/HiddenVillage","Settings");
   if(!AssetDatabase.IsValidFolder(AssetsRoot+"Scenes"))AssetDatabase.CreateFolder("Assets/HiddenVillage","Scenes");
   var shader=Shader.Find("Hidden Village/Diagnostic");
   if(!shader)throw new InvalidOperationException("Diagnostic shader is missing. Check the Console.");
   var renderer=Get(Settings+"HV_Renderer.asset",()=>ScriptableObject.CreateInstance<UniversalRendererData>());
   var pipeline=Get(Settings+"HV_Pipeline.asset",()=>UniversalRenderPipelineAsset.Create(renderer));
   pipeline.useSRPBatcher=true;pipeline.supportsCameraDepthTexture=true;pipeline.supportsCameraOpaqueTexture=true;
   pipeline.shadowDistance=240;pipeline.shadowCascadeCount=4;pipeline.mainLightShadowmapResolution=4096;EditorUtility.SetDirty(pipeline);
   if(QualitySettings.activeColorSpace!=ColorSpace.Linear)throw new InvalidOperationException("HV needs Linear color space.");
   AssetDatabase.SaveAssetIfDirty(pipeline);
   var material=Get(Settings+"HV_Diagnostic.mat",()=>new Material(shader));
   AssetDatabase.SaveAssetIfDirty(material);
   if(!File.Exists(SceneFile)){
    var old=SceneManager.GetActiveScene();
    var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
    try{
     SceneManager.SetActiveScene(scene);
     var go=new GameObject("HV Diagnostic Camera");go.tag="MainCamera";
     var cam=go.AddComponent<Camera>();cam.backgroundColor=new Color(.28f,.4f,.52f);
     cam.clearFlags=CameraClearFlags.SolidColor;cam.fieldOfView=59;cam.farClipPlane=3000;
     go.AddComponent<HVPreviewScope>().pipeline=pipeline;
     go.AddComponent<HVAtmosphere>().Wire();
     go.AddComponent<HVPreview>().diagnostic=material;
     go.AddComponent<HVRuntimeTelemetryExporter>();go.AddComponent<HVExplorer>();go.AddComponent<HVWorldStreamer>().template=material;
     if(!EditorSceneManager.SaveScene(scene,SceneFile))throw new IOException("Could not save "+SceneFile);
    } finally {
     if(old.IsValid())SceneManager.SetActiveScene(old);
     EditorSceneManager.CloseScene(scene,true);
    }
   }
   Debug.Log("[HV] Preview setup ready. Use Hidden Village / Start Here - E3D.");
  }
  [MenuItem("Hidden Village/Open preview scene")]
  public static void Open(){
   if(EditorApplication.isPlayingOrWillChangePlaymode)return;
   if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
   Ensure();EditorSceneManager.OpenScene(SceneFile,OpenSceneMode.Single);
  }
 }
}
