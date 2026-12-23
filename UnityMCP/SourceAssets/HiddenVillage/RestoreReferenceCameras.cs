// Editor-only source cameras. The game continues to use the player's camera.
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using HiddenVillage;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class RestoreReferenceCameras {
 const string PathInProject="Assets/HiddenVillage/Editor/HVReferenceCameras.prefab";
 public static string Run(){
  var original=SceneManager.GetActiveScene();
  HVIO.Check(!Application.isPlaying&&!original.isDirty&&original.name=="TitleScreen","Expected clean TitleScreen");
  string folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../checks/SourceRestore/After"));
  var rows=File.ReadAllLines(Path.Combine(folder,"cameras.tsv")).Select(s=>s.Split('\t')).ToArray();
  HVIO.Check(rows.Length==47&&rows.All(r=>r.Length==13)&&rows.Select(r=>r[0]).Distinct().Count()==47,"Original lens data");
  float F(string[] r,int i)=>float.Parse(r[i],CultureInfo.InvariantCulture);
  Vector3 V(string[] r,int i)=>new Vector3(F(r,i),F(r,i+1),F(r,i+2));
  if(!File.Exists(PathInProject)){
   var temporary=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
   try{
    if(SceneManager.GetActiveScene()!=temporary)SceneManager.SetActiveScene(temporary);
    HVIO.Check(SceneManager.GetActiveScene()==temporary,"Cannot isolate reference cameras");
    var holder=new GameObject("HVReferenceCameras");
    holder.SetActive(false);
    foreach(var r in rows){
     var go=new GameObject(r[0]);
     go.transform.SetParent(holder.transform,false);
     go.transform.SetPositionAndRotation(V(r,1),Quaternion.LookRotation(V(r,4),V(r,7)));
     var cam=go.AddComponent<Camera>();
     cam.enabled=false;
     cam.fieldOfView=F(r,10);
     cam.nearClipPlane=F(r,11);cam.farClipPlane=F(r,12);
    }
    PrefabUtility.SaveAsPrefabAsset(holder,PathInProject,out var ok);
    HVIO.Check(ok,"Camera prefab save failed");
   }finally{
    SceneManager.SetActiveScene(original);
    EditorSceneManager.CloseScene(temporary,true);
   }
  }
  var asset=AssetDatabase.LoadAssetAtPath<GameObject>(PathInProject);
  HVIO.Check(!asset.activeSelf&&asset.transform.childCount==47,"Reference prefab");
  foreach(var r in rows){
   var cam=asset.transform.Find(r[0]).GetComponent<Camera>();
   HVIO.Check(!cam.enabled&&Mathf.Abs(cam.fieldOfView-F(r,10))<.0001f&&
    (cam.transform.position-V(r,1)).magnitude<.0005f&&(cam.transform.forward-V(r,4)).magnitude<.00001f&&
    (cam.transform.up-V(r,7)).magnitude<.00001f&&Mathf.Approximately(cam.nearClipPlane,F(r,11))&&
    Mathf.Approximately(cam.farClipPlane,F(r,12)),r[0]);
  }
  HVIO.Check(SceneManager.GetActiveScene()==original&&!original.isDirty,"Title changed");
  string result="PASS 47 inactive reference cameras, position, rotation, 16:9 vertical FOV and clipping";
  File.WriteAllText(Path.Combine(folder,"cameras.log"),result);
  return result;
 }
}
