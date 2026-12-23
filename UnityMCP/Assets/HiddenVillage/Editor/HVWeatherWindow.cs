using UnityEditor;
using UnityEngine;
namespace HiddenVillage.EditorTools {
 public sealed class HVWeatherWindow:EditorWindow {
  [MenuItem("Hidden Village/Weather and Materials")]
  public static void Open(){
   var w=GetWindow<HVWeatherWindow>();w.titleContent=new GUIContent("隱村   E-3C");w.minSize=new Vector2(365,430);w.Show();
  }
  void OnInspectorUpdate(){if(EditorApplication.isPlaying)Repaint();}
  void OnGUI(){
   var env=HVAtmosphere.Active;
   if(!EditorApplication.isPlaying||!env){EditorGUILayout.HelpBox("在 HV_Preview 場景按 Play 後，從 Control Panel 或 World Streaming 載入樣區。",MessageType.Info);return;}
   var p=HVPreview.Active;var w=HVWorldStreamer.Active;
   bool locked=(p&&(p.Loading||p.Showing))||(w&&w.Running);
   using(new EditorGUI.DisabledScope(locked)){
    env.useLook=EditorGUILayout.Toggle("E-3C 正式材質",env.useLook);
    env.alphaCoverage=EditorGUILayout.Toggle("Alpha-to-Coverage",env.alphaCoverage);
   }
   EditorGUILayout.HelpBox("先卸載或停止串流即可切回 E-3B 診斷模式。只有啟用 MSAA 時才建議開啟覆蓋率選項。",MessageType.None);
   env.rain=EditorGUILayout.Slider("降雨",env.rain,0,1);
   env.overrideWetness=EditorGUILayout.Toggle("手動設定表面濕潤度",env.overrideWetness);
   using(new EditorGUI.DisabledScope(!env.overrideWetness))
    env.wetness=EditorGUILayout.Slider("表面濕潤度",env.wetness,0,1);
   env.degrees=EditorGUILayout.Slider("風向角（X → Z）",env.degrees,-180,180);
   env.force=EditorGUILayout.Slider("風力",env.force,0,2);
   env.speed=EditorGUILayout.Slider("風速",env.speed,0,4);
   env.flow=EditorGUILayout.Slider("流速",env.flow,0,4);
   env.density=EditorGUILayout.Slider("程序草密度",env.density,0,1);
   if(GUILayout.Button("乾燥無風")){env.overrideWetness=false;env.rain=env.wetness=env.force=0;env.flow=1;}
   if(GUILayout.Button("強風與降雨")){env.overrideWetness=true;env.rain=1;env.wetness=1;env.force=1.15f;env.speed=2;}
   if(GUILayout.Button("恢復預覽預設")){env.overrideWetness=false;env.rain=env.wetness=0;env.force=.65f;env.speed=1.4f;env.flow=1;env.density=.38f;env.degrees=-170.74f;}
   EditorGUILayout.HelpBox(env.Status,MessageType.Info);
   EditorGUILayout.HelpBox("雨滴僅使用全村近場已載入的玩家碰撞表面估計遮蔽。樣區無屋頂碰撞。",MessageType.Warning);
  }
 }
}
