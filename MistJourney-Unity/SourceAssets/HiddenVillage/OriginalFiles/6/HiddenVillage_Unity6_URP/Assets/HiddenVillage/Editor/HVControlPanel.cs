using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace HiddenVillage.EditorTools {
 public sealed class HVControlPanel:EditorWindow {
  const string Pref="HiddenVillage.E3A.Folder";
  static readonly string[] Sites={"A    跨谷水橋","B    村落與書院","B2  適配茶籬","C    東北遺跡","D    活樹根橋","E    靜湖與船屋"};
  string root,model="O0187",cell="1_4",message="請先執行 Prepare_Windows.cmd，再選取組裝資料夾。";
  Vector2 scroll;
  CancellationTokenSource check;
  [MenuItem("Hidden Village/Control Panel")]
  public static void OpenPanel(){
   var w=GetWindow<HVControlPanel>();w.titleContent=new GUIContent("隱村   E-3A");w.minSize=new Vector2(365,430);w.Show();
  }
  static string DefaultRoot(){
   string env=Environment.GetEnvironmentVariable("HV_BUNDLE_PATH");
   if(!String.IsNullOrEmpty(env))return env;
   return Path.GetFullPath(Path.Combine(Application.dataPath,"..","..","HV_Assembled"));
  }
  void OnEnable(){root=EditorPrefs.GetString(Pref,DefaultRoot());}
  void OnDisable(){check?.Cancel();check=null;}
  void OnInspectorUpdate(){if(check!=null||EditorApplication.isPlaying)Repaint();}
  async void Verify(bool full){
   if(check!=null)return;
   var job=new CancellationTokenSource();check=job;var ct=job.Token;
   string path=root,key=cell.Trim();message=full?"正在檢查外部檔案及 195 格內容…":"正在檢查 "+key;
   try{
    var result=await Task.Run(()=>{
     var b=new HVBundle(path,full,ct);
     if(!full){
      var c=b.Cell(key);
      return $"格 {key}   ·   {c.records.Length:N0} 筆放樣   ·   {c.batches.Length:N0} 批   ·   屬性區 {c.extra.Length:N0} bytes";
     }
     int n=0,groups=0;
     foreach(var p in ((Newtonsoft.Json.Linq.JObject)b.table["cells"]).Properties()){
      ct.ThrowIfCancellationRequested();var c=b.Cell(p.Name);n+=c.records.Length;groups+=c.batches.Length;
     }
     HVIO.Check(n==257271&&groups==24071,"Cell totals mismatch");
     return $"預檢通過   ·   {b.geometry.Count:N0} 個網格   ·   {n:N0} 筆放樣   ·   {groups:N0} 批";
    },ct);
    if(!ct.IsCancellationRequested){message=result;Debug.Log("[HV] "+result);}
   }catch(OperationCanceledException){message="預檢已取消";}
    catch(Exception e){message=e.Message;Debug.LogException(e);}
   finally{if(check==job)check=null;job.Dispose();if(this)Repaint();}
  }
  void OnGUI(){
   if(GUILayout.Button("E-3D    分區試載、樹種與巡檢"))HVControlPanelWindow.Open();
   if(GUILayout.Button("E-3C    天氣與材質"))HVWeatherWindow.Open();
   scroll=EditorGUILayout.BeginScrollView(scroll);
   if(GUILayout.Button("E-3B    全村串流與路線測試"))HVStreamWindow.Open();
   EditorGUILayout.LabelField("隱村    /    E-3A    ·    外部資料",EditorStyles.boldLabel);
   EditorGUILayout.HelpBox(root,MessageType.None);
   using(new EditorGUI.DisabledScope(check!=null)){
    if(GUILayout.Button("選取 HV_Assembled 資料夾")){
     string path=EditorUtility.OpenFolderPanel("選取 HV_Assembled",root,"");
     if(!String.IsNullOrEmpty(path)){root=path;EditorPrefs.SetString(Pref,path);}
    }
    if(GUILayout.Button("使用預設路徑或 HV_BUNDLE_PATH")){EditorPrefs.DeleteKey(Pref);root=DefaultRoot();}
    if(GUILayout.Button("預檢與重驗外部檔案"))Verify(true);
    cell=EditorGUILayout.TextField("格號",cell);
    if(GUILayout.Button("只讀這一格的統計"))Verify(false);
   }
   if(check!=null&&GUILayout.Button("取消預檢"))check.Cancel();
   EditorGUILayout.HelpBox(message,MessageType.Info);
   EditorGUILayout.Space();
   EditorGUILayout.LabelField("小範圍定位    /    一次顯示一處",EditorStyles.boldLabel);
   if(!EditorApplication.isPlaying){
    EditorGUILayout.HelpBox("開啟預覽場景後按 Play，再從此處挑選一個樣區。",MessageType.None);
    if(GUILayout.Button("開啟預覽場景")){EditorApplication.delayCall+=HVSetup.Open;}
   }
   var preview=HVPreview.Active;
   if(EditorApplication.isPlaying&&!preview)EditorGUILayout.HelpBox("請先停止 Play，再開啟 HV_Preview 場景。",MessageType.Warning);
   using(new EditorGUI.DisabledScope(!preview||check!=null)){
    for(int i=0;i<Sites.Length;i++)if(GUILayout.Button(Sites[i]))preview.Show(root,i);
    model=EditorGUILayout.TextField("模型 ID",model);
    if(GUILayout.Button("檢查單一模型"))preview.Show(root,-1,model.Trim());
    if(GUILayout.Button("重設視角"))preview.ResetCamera();
    if(GUILayout.Button("取消載入"))preview.Cancel();
    if(GUILayout.Button("卸載樣區"))preview.Clear();
   }
   if(preview)EditorGUILayout.HelpBox(preview.Status+"\n"+preview.Stats,MessageType.Info);
   EditorGUILayout.HelpBox("Game 內按右鍵拖曳旋轉，滾輪縮放，R 復位。樣區僅含選定部件。詳細訊息請看 Console 的 [HV] 記錄。",MessageType.None);
   EditorGUILayout.EndScrollView();
  }
 }
}
