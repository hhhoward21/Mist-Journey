using System;
using System.IO;
using UnityEditor;
using UnityEngine;
namespace HiddenVillage.EditorTools {
 public sealed class HVControlPanelWindow:EditorWindow {
  [MenuItem("Hidden Village/Start Here - E3D")]
  public static void Open(){
   var w=GetWindow<HVControlPanelWindow>();w.titleContent=new GUIContent("隱村  E-3D");w.minSize=new Vector2(390,470);w.Show();
  }
  public static string Root{
   get{
    string env=Environment.GetEnvironmentVariable("HV_BUNDLE_PATH");
    return EditorPrefs.GetString("HiddenVillage.E3A.Folder",String.IsNullOrEmpty(env)?Path.GetFullPath(Path.Combine(Application.dataPath,"..","..","HV_Assembled")):env);
   }
  }
  static readonly string[] Shots={"A1    跨谷水橋","A2    水運儀象台","B1    村落書院","B2    茶園梯田","C1    東北巨木林","C2    活樹根橋","對照    靜湖與船屋"};
  static readonly int[] Index={0,6,1,2,3,4,5};
  int pilot;Vector2 scroll;
  void OnInspectorUpdate(){if(EditorApplication.isPlaying)Repaint();}
  void OnGUI(){
   scroll=EditorGUILayout.BeginScrollView(scroll);
   EditorGUILayout.LabelField("0    外部資料與預檢",EditorStyles.boldLabel);
   EditorGUILayout.HelpBox(Root,MessageType.None);
   if(GUILayout.Button("設定資料夾、驗證五包組裝結果與小切片"))HVControlPanel.OpenPanel();
   if(!EditorApplication.isPlaying&&GUILayout.Button("開啟預覽場景，接著按 Play"))EditorApplication.delayCall+=HVSetup.Open;
   var w=HVWorldStreamer.Active;var telemetry=w?w.GetComponent<HVRuntimeTelemetryExporter>():null;
   bool active=w&&w.Running;
   EditorGUILayout.LabelField("1    近場 3 × 3 與完整相依地標",EditorStyles.boldLabel);
   pilot=EditorGUILayout.Popup("起點",pilot,Shots);
   using(new EditorGUI.DisabledScope(!w||active||telemetry&&telemetry.Saving)){
    if(GUILayout.Button("只啟動指定試點"))w.Launch(Root,Index[pilot],true);
    EditorGUILayout.LabelField("2    全村與天氣",EditorStyles.boldLabel);
    if(GUILayout.Button("啟動全村動態串流"))w.Launch(Root,Index[pilot]);
   }
   if(w){
    EditorGUILayout.HelpBox(w.Stats,MessageType.Info);
    if(w.RecentIssue.Length!=0)EditorGUILayout.HelpBox(w.RecentIssue,MessageType.Warning);
    if(w.Limited)EditorGUILayout.HelpBox("固定試點，僅中心格開放步行。換點前請停止串流。",MessageType.Info);
    if(active&&GUILayout.Button("停止串流並卸載"))w.StopWorld();
   }else EditorGUILayout.HelpBox("請在 HV_Preview 按 Play。",MessageType.Info);
   if(GUILayout.Button("天氣、風場、草地與診斷材質"))HVWeatherWindow.Open();
   if(GUILayout.Button("樹種熱替換、混種與還原"))HVTreeWindow.Open();
   if(GUILayout.Button("路線傳送與步行控制"))HVStreamWindow.Open();
   EditorGUILayout.LabelField("3    E-4 實機巡檢",EditorStyles.boldLabel);
   if(telemetry){
    using(new EditorGUI.DisabledScope(!active||w.World==null||w.Limited||telemetry.Busy||telemetry.Saving||w.Trees.Busy)){
     if(GUILayout.Button("快速巡檢    七機位與六個水岸點"))telemetry.StartAudit(false);
     if(GUILayout.Button("完整巡檢    加測 44 條路線與 128 個門口"))telemetry.StartAudit(true);
    }
    if(telemetry.Busy&&GUILayout.Button("取消並保留部分結果"))telemetry.Cancel();
    EditorGUILayout.HelpBox(telemetry.Saving?"寫入報告中，請等候完成再退出 Play":telemetry.Status,MessageType.Info);
    if(!String.IsNullOrEmpty(telemetry.Output))EditorGUILayout.HelpBox(telemetry.Output,MessageType.None);
   }
   if(GUILayout.Button("顯示本機報告資料夾")){
    Directory.CreateDirectory(HVRuntimeTelemetryExporter.OutputFolder);EditorUtility.RevealInFinder(HVRuntimeTelemetryExporter.OutputFolder);
   }
   EditorGUILayout.EndScrollView();
  }
 }
}
