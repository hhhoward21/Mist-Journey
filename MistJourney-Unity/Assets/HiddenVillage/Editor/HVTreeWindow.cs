using System;
using System.Linq;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
namespace HiddenVillage.EditorTools {
 public sealed class HVTreeWindow:EditorWindow {
  [MenuItem("Hidden Village/Tree Species Swapper")]
  public static void Open(){
   var w=GetWindow<HVTreeWindow>();w.titleContent=new GUIContent("隱村  樹種");w.minSize=new Vector2(390,540);w.Show();
  }
  HVBundle bundle;JObject doc,slots,roles;
  string root,folder,notice="讀取 98 個槽位前，請先設定外部資料夾。";string[] labels,names;
  int index;Vector2 scroll;bool reading,invalid;
  string Config=>Path.Combine(folder,HVTreeRules.ConfigName);
  void OnInspectorUpdate(){if(EditorApplication.isPlaying||reading)Repaint();}
  async void ReadMap(){
   if(reading)return;reading=true;bundle=null;
   try{
    root=HVControlPanelWindow.Root;folder=HVTreeRules.Folder(root);
    var b=await Task.Run(()=>new HVBundle(root,false));
    roles=(JObject)b.handoff["swapRoles"];slots=HVTreeRules.Slots(b);
    names=slots.Properties().Select(p=>p.Name).OrderBy(x=>!HVTreeRules.Whole((string)roles[x]["role"])).ThenBy(x=>x,StringComparer.Ordinal).ToArray();
    labels=names.Select(x=>(HVTreeRules.Whole((string)roles[x]["role"])?"":"[鎖定] ")+x).ToArray();
    index=0;bundle=b;LoadUser();
   }catch(Exception ex){notice=ex.Message;}
   finally{reading=false;if(this)Repaint();}
  }
  void LoadUser(){
   invalid=true;doc=null;
   doc=File.Exists(Config)?HVTreeRules.Parse(File.ReadAllText(Config)):JObject.Parse("{'schema':1,'slots':{}}");
   HVIO.Check((int?)doc["schema"]==1&&doc["slots"] is JObject,"請檢查外部 JSON");
   notice="已讀取。尚未套用任何變更。";invalid=false;
  }
  async void Validate(bool save){
   if(reading)return;reading=true;
   try{
    string json=doc.ToString();var current=bundle;
    var result=await Task.Run(()=>HVTreeRules.Build(current,folder,json,CancellationToken.None));
    if(save){
     Directory.CreateDirectory(folder);
     string tmp=Config+"."+Guid.NewGuid().ToString("N")+".tmp";
     File.WriteAllText(tmp,json);
     if(File.Exists(Config))File.Replace(tmp,Config,Config+"."+DateTime.UtcNow.Ticks+".bak");else File.Move(tmp,Config);
    }
    notice=(save?"已儲存設定。":"結構檢查通過。")+$" 共 {result.slots.Count} 槽，預估 {result.estimate/1048576f:F1} MiB。貼圖解碼在 Play 檢查。";
   }catch(Exception ex){notice=ex.Message;}
   finally{reading=false;if(this)Repaint();}
  }
  void Options(string key){
   var map=(JObject)doc["slots"];var row=map[key];
   if(row==null){
    if(GUILayout.Button("為此槽建立混種清單（先保留原樹）"))
     map[key]=JObject.Parse("{'choices':[{'key':'original','weight':1}]}");
    return;
   }
   var a=(JArray)row["choices"];
   if(GUILayout.Button("移除此槽設定，恢復原樹")){map.Property(key).Remove();return;}
   row["heightScale"]=EditorGUILayout.FloatField("槽位高度倍率",(float?)row["heightScale"]??(float)slots[key]["heightScale"]);
   for(int i=0;i<a.Count;i++){
    JObject v=(JObject)a[i];bool original=(string)v["key"]=="original";
    EditorGUILayout.LabelField(original?"原樹":"自訂品種 "+(i+1),EditorStyles.boldLabel);
    v["weight"]=EditorGUILayout.FloatField("權重",(float?)v["weight"]??1);
    if(!original){
     v["key"]=EditorGUILayout.TextField("代號",(string)v["key"]??"");
     bool own=EditorGUILayout.Toggle("獨立高度倍率",v["heightScale"]!=null);
     if(own)v["heightScale"]=EditorGUILayout.FloatField("倍率",(float?)v["heightScale"]??(float)row["heightScale"]);
     else v.Property("heightScale")?.Remove();
     for(int j=0;j<3;j++){
      string k="L"+j;
      v[k]=EditorGUILayout.TextField(k,(string)v[k]??"");
      if(GUILayout.Button("選擇 "+k+"  GLB")){
       Directory.CreateDirectory(folder);
       string p=EditorUtility.OpenFilePanel("選擇新樹",folder,"glb");
       if(!String.IsNullOrEmpty(p)){
        string basePath=Path.GetFullPath(folder)+Path.DirectorySeparatorChar;
        p=Path.GetFullPath(p);
        if(p.StartsWith(basePath,StringComparison.OrdinalIgnoreCase))v[k]=p.Substring(basePath.Length).Replace('\\','/');
        else notice="請將模型放在上方指定的外部樹木資料夾。";
       }
      }
     }
    }
    if(GUILayout.Button("移除此選項 "+(i+1))){a.RemoveAt(i);break;}
   }
   if(!a.Any(q=>(string)q["key"]=="original")&&GUILayout.Button("加入原樹"))a.Add(new JObject{{"key","original"},{"weight",1}});
   if(GUILayout.Button("新增一組外部樹木"))a.Add(new JObject{{"key","variant_"+Guid.NewGuid().ToString("N").Substring(0,6)},{"weight",1}});
   EditorGUILayout.HelpBox("只換單一品種時，請移除 original 選項。高度倍率與權重必須大於零。",MessageType.Info);
  }
  void OnGUI(){
   scroll=EditorGUILayout.BeginScrollView(scroll);
   var w=HVWorldStreamer.Active;bool live=w&&w.World!=null;
   bool guided=live&&w.GetComponent<HVExplorer>().Guided;
   using(new EditorGUI.DisabledScope(reading)){
    if(GUILayout.Button("讀取原始映射與本機設定（放棄未儲存編輯）"))ReadMap();
    if(bundle!=null){
     EditorGUILayout.HelpBox(folder,MessageType.Info);
     if(GUILayout.Button("開啟新樹資料夾")){Directory.CreateDirectory(folder);EditorUtility.RevealInFinder(folder);}
     index=EditorGUILayout.Popup("槽位",index,labels);
     string k=names[index];var spec=slots[k];string role=(string)roles[k]["role"];
     EditorGUILayout.HelpBox(role+"   "+String.Join(" / ",spec["models"].Values<string>())+"   高 "+((double)spec["heightM"]).ToString("F2")+" m",MessageType.None);
     if(!HVTreeRules.Whole(role))EditorGUILayout.HelpBox("此槽屬於受保護組件，不可替換整株。",MessageType.Warning);
     else if(!invalid){
      try{Options(k);}catch(Exception ex)when(!(ex is ExitGUIException)){invalid=true;notice=ex.Message;}
     }
     if(!invalid){
      if(GUILayout.Button("只驗證設定與三層模型"))Validate(false);
      if(GUILayout.Button("驗證並儲存外部設定"))Validate(true);
      using(new EditorGUI.DisabledScope(!live||guided||live&&w.World.bundle.root!=bundle.root)){
       if(GUILayout.Button("Play  套用目前清單"))w.Trees.Reload(folder,doc.ToString());
       if(GUILayout.Button("Play  重讀磁碟設定並套用")){
        try{LoadUser();w.Trees.Reload(folder,doc.ToString());}catch(Exception e){notice=e.Message;}
       }
      }
     }
    }
   }
   EditorGUILayout.HelpBox(reading?"讀取或驗證中":notice,MessageType.Info);
   if(live){
    EditorGUILayout.HelpBox(w.Trees.Message+"   本幀外部樹 "+w.Trees.Drawn,MessageType.Info);
    using(new EditorGUI.DisabledScope(guided))if(GUILayout.Button("立即還原全部原樹，保留設定檔"))w.Trees.Restore();
   }else EditorGUILayout.HelpBox("熱替換需先按 Play 並啟動試點或全村串流。",MessageType.Info);
   EditorGUILayout.EndScrollView();
  }
 }
}
