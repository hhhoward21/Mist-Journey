using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HiddenVillage.EditorTools {
 public sealed class HVStreamWindow : EditorWindow {
  static readonly string[] Labels={"A  跨谷水橋","B  村落與書院","B2  適配茶籬","C  東北遺跡","D  活樹根橋","E  靜湖與船屋"};
  string path,notice="可在編輯模式依 Scene 相機檢查分區，或進入 Play 實際串流。";
  int pilot,route;string[] routes;
  Vector2 scroll;
  HVStreamPlan plan;CancellationTokenSource load;
  [MenuItem("Hidden Village/World Streaming")]
  public static void Open(){
   var w=GetWindow<HVStreamWindow>();w.titleContent=new GUIContent("隱村   E-3B");w.minSize=new Vector2(375,480);w.Show();
  }
  void OnEnable(){SceneView.duringSceneGui+=Overlay;RefreshPath();}
  void OnDisable(){SceneView.duringSceneGui-=Overlay;Drop();}
  void OnFocus(){RefreshPath();}
  void RefreshPath(){
   string env=Environment.GetEnvironmentVariable("HV_BUNDLE_PATH");
   string folder=EditorPrefs.GetString("HiddenVillage.E3A.Folder",String.IsNullOrEmpty(env)?Path.GetFullPath(Path.Combine(Application.dataPath,"..","..","HV_Assembled")):env);
   if(folder!=path){Drop();path=folder;}
  }
  void Drop(){load?.Cancel();load=null;plan=null;SceneView.RepaintAll();}
  void OnInspectorUpdate(){if(EditorApplication.isPlaying||plan!=null)Repaint();}
  async void Inspect(){
   Drop();var pending=new CancellationTokenSource();load=pending;var ct=load.Token;string root=path;notice="正在背景驗證外部資料…";
   try{
    var w=await Task.Run(()=>new HVLandmarkAndWaterManager(new HVBundle(root,true,ct)),ct);
    ct.ThrowIfCancellationRequested();plan=new HVStreamPlan(w);SceneView.RepaintAll();
    notice="Scene 內青色為物理圈，綠色為近景地形，灰色為遠景底層。只顯示分區線框。";
   }catch(OperationCanceledException){}
   catch(Exception e){if(!ct.IsCancellationRequested){notice=e.Message;Debug.LogException(e);}}
   finally{if(load==pending)load=null;pending.Dispose();if(this)Repaint();}
  }
  void Overlay(SceneView scene){
   if(plan==null||EditorApplication.isPlaying||!scene.camera||Event.current.type!=EventType.Repaint)return;
   var camera=scene.camera;var pos=camera.transform.position;
   plan.Evaluate(pos.x,pos.y,pos.z,pos.x,pos.z,camera.fieldOfView,_=>true);
   var old=Handles.color;
   try{
    foreach(var tile in plan.world.tiles.Values){
     bool close=plan.goal["Terrain/"+tile.key].level==0;
     bool physical=plan.goal.ContainsKey("P/"+tile.key);
     Handles.color=physical?Color.cyan:close?new Color(.35f,.9f,.45f,.8f):new Color(.55f,.63f,.72f,.38f);
     var center=new Vector3(-128*tile.x-64,0,-128*tile.z-64);
     Handles.DrawWireCube(center,new Vector3(127,.2f,127));
     if(physical)Handles.Label(center,tile.key);
    }
   }finally{Handles.color=old;}
  }
  void OnGUI(){
   if(GUILayout.Button("E-3D    分區試載、樹種與巡檢"))HVControlPanelWindow.Open();
   if(GUILayout.Button("E-3C    天氣與材質"))HVWeatherWindow.Open();
   scroll=EditorGUILayout.BeginScrollView(scroll);
   EditorGUILayout.LabelField("隱村    /    E-3B    ·    128 m 世界串流",EditorStyles.boldLabel);
   EditorGUILayout.HelpBox(path,MessageType.None);
   if(GUILayout.Button("設定路徑與開啟 E-3A 小樣區面板"))HVControlPanel.OpenPanel();
   if(!EditorApplication.isPlaying){
    EditorGUILayout.HelpBox(notice,MessageType.Info);
    if(plan==null&&load==null&&GUILayout.Button("預檢並在 Scene 顯示分區"))Inspect();
    if(plan!=null)EditorGUILayout.HelpBox($"近景地形 {plan.nearTerrain} 格   實例 {plan.liveCells} 格   物理 {plan.physics} 格",MessageType.None);
    if((plan!=null||load!=null)&&GUILayout.Button("關閉分區預覽"))Drop();
    if(GUILayout.Button("開啟預覽場景，接著請按 Play"))EditorApplication.delayCall+=HVSetup.Open;
   }else{
    var app=HVWorldStreamer.Active;
    if(!app&&HVPreview.Active&&GUILayout.Button("為既有 E-3A 預覽場景啟用串流元件")){
     var go=HVPreview.Active.gameObject;
     if(!go.GetComponent<HVExplorer>())go.AddComponent<HVExplorer>();
     go.AddComponent<HVWorldStreamer>().template=HVPreview.Active.diagnostic;
    }
    if(!app)EditorGUILayout.HelpBox("請開啟 HV_Preview 或在既有場景啟用串流元件。",MessageType.Info);
    else{
     EditorGUILayout.HelpBox(app.Stats,MessageType.Info);
     if(app.RecentIssue.Length>0)EditorGUILayout.HelpBox(app.RecentIssue,MessageType.Warning);
     app.protectTerrainBorders=EditorGUILayout.Toggle("接縫保守模式（較耗記憶體）",app.protectTerrainBorders);
     pilot=EditorGUILayout.Popup("起點",pilot,Labels);
     if(!app.Running){
      if(GUILayout.Button("啟動全村動態串流")){Drop();routes=null;app.Launch(path,pilot);}
     }else{
      if(app.World!=null&&!app.Limited){
       var explorer=app.GetComponent<HVExplorer>();
       if(GUILayout.Button("前往選定起點"))explorer.Pilot(pilot);
       if(routes==null)routes=app.World.routeNames.ToArray();
       route=EditorGUILayout.Popup("路線",route,routes);
       if(GUILayout.Button("飛至路線起點"))explorer.Route(route);
       if(GUILayout.Button("切換步行或飛行   F"))explorer.Walk();
       EditorGUILayout.HelpBox(explorer.Message,MessageType.None);
      }
      if(GUILayout.Button("停止串流並卸載"))app.StopWorld();
     }
    }
   }
   EditorGUILayout.HelpBox("Play 模式請在 Game 操作。右鍵轉向，WASD 移動，Q / E 升降，Shift 加速。材質切換請先停止串流。",MessageType.None);
   EditorGUILayout.EndScrollView();
  }
 }
}
