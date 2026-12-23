using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace HiddenVillage.EditorTools {
 public sealed class HVOriginalSources:EditorWindow {
  [MenuItem("Hidden Village/Original Sources")]
  public static void Open(){
   var w=GetWindow<HVOriginalSources>();w.titleContent=new GUIContent("Original Sources");w.minSize=new Vector2(540,530);w.Show();
  }
  static string Root=>Path.GetFullPath(Path.Combine(Application.dataPath,"../SourceAssets/HiddenVillage"));
  static readonly string[] groups={"Models","Images","Meshes","Objects","Materials","Files","Shelter","Source"};
  string[][] catalog,rows;
  string[] current;
  string query="",error;
  int group,page;
  const int PageSize=8;
  Texture2D image;
  JToken materials;
  Color? baseColor;
  ILookup<string,string[]> imageSources;
  string[] inputs;
  int input;
  Editor preview;
  HVBundle bundle;
  Mesh mesh;
  void OnEnable(){
   try{
    catalog=File.ReadAllLines(Path.Combine(Root,"OriginalLibrary.tsv")).Select(s=>s.Split('\t')).ToArray();
    Filter();
   }catch(IOException ex){error=ex.Message;}
  }
  void OnDisable(){
   if(preview)DestroyImmediate(preview);
   if(mesh)DestroyImmediate(mesh);
   if(image)DestroyImmediate(image);
  }
  void Filter(){
   rows=catalog.Where(r=>r[0]==groups[group]&&r.Any(s=>s.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0)).ToArray();
   page=0;Select(null);
  }
  void Select(string[] row){
   OnDisable();current=row;error=null;baseColor=null;inputs=null;input=0;
   if(row==null)return;
   try{
    if(row[0]=="Models"||row[0]=="Shelter"){
     var original=AssetDatabase.LoadAssetAtPath<Mesh>(row[6]);
     HVIO.Check(original,"Missing original mesh "+row[1]);
     preview=Editor.CreateEditor(original);
    }else if(row[0]=="Meshes"){
     bundle??=new HVBundle(Path.Combine(Application.dataPath,"../HV_Assembled"),false);
     mesh=HVAssetCache.Upload(bundle.Model(row[2]),row[2]);
     mesh.hideFlags=HideFlags.HideAndDontSave;
     preview=Editor.CreateEditor(mesh);
    }else if(row[0]=="Materials"){
     if(materials==null){
      var all=(JObject)HVIO.Json(Path.Combine(Application.dataPath,"../HV_Assembled/E2/Materials/Material_Rebuild_Spec.json"))["materials"];
      all.Merge(HVIO.Json(Path.Combine(Root,"OriginalFiles/Authoring/Ground.json")));
      materials=all;
     }
     var source=materials[row[1]];
     if(source["base"] is JArray c)baseColor=new Color((float)c[0],(float)c[1],(float)c[2],(float)c[3]);
     inputs=source["images"].Values<string>().ToArray();
     if(inputs.Length==0)return;
     imageSources??=catalog.Where(r=>r[0]=="Images")
      .SelectMany(r=>r[3].Split("  |  ")[0].Split(" | ").Select(name=>(name,r)))
      .ToLookup(x=>x.name,x=>x.r);
     LoadImage(imageSources[inputs[0]].Single());
    }else if(row[0]=="Images")LoadImage(row);
   }catch(Exception ex){OnDisable();error=ex.Message;}
  }
  void LoadImage(string[] row){
   if(image)DestroyImmediate(image);
   using var zip=ZipFile.OpenRead(HVIO.PathIn(Root,row[4]));
   var entry=zip.GetEntry(row[5]);
   HVIO.Check(entry!=null&&entry.Length<128*1024*1024,"Original image missing or too large.");
   using var stream=entry.Open();
   using var bytes=new MemoryStream((int)entry.Length);
   stream.CopyTo(bytes);
   image=new Texture2D(2,2,TextureFormat.RGBA32,false){hideFlags=HideFlags.HideAndDontSave};
   HVIO.Check(image.LoadImage(bytes.ToArray(),true),"Image decode failed.");
  }
  void OnGUI(){
   if(error!=null)EditorGUILayout.HelpBox(error,MessageType.Warning);
   if(rows==null)return;
   EditorGUI.BeginChangeCheck();
   group=GUILayout.SelectionGrid(group,groups,4);
   query=EditorGUILayout.TextField("Search",query,EditorStyles.toolbarSearchField);
   if(EditorGUI.EndChangeCheck())Filter();
   EditorGUILayout.BeginHorizontal();
   using(new EditorGUI.DisabledScope(page==0))if(GUILayout.Button("Previous"))page--;
   GUILayout.Label($"{page*PageSize+(rows.Length>0?1:0)} – {Math.Min(rows.Length,(page+1)*PageSize)} of {rows.Length}");
   using(new EditorGUI.DisabledScope((page+1)*PageSize>=rows.Length))if(GUILayout.Button("Next"))page++;
   EditorGUILayout.EndHorizontal();
   for(int i=page*PageSize;i<Math.Min(rows.Length,(page+1)*PageSize);i++){
    var row=rows[i];
    if(GUILayout.Toggle(current==row,new GUIContent(row[1]+"   "+row[2],row[3]),"Button")&&current!=row)Select(row);
   }
   if(current==null){
    EditorGUILayout.HelpBox("Browse original models and images without placing them in the game. Search by source ID, name or path.",MessageType.Info);
    return;
   }
   EditorGUILayout.LabelField(current[1]+"   "+current[2],EditorStyles.wordWrappedLabel);
   EditorGUILayout.LabelField(current[3],EditorStyles.wordWrappedLabel);
   if(baseColor.HasValue){
    EditorGUILayout.LabelField("Original base color before shading");
    EditorGUI.DrawRect(GUILayoutUtility.GetRect(100,20),baseColor.Value.gamma);
   }
   if(inputs!=null&&inputs.Length>0){
    int selected=EditorGUILayout.Popup("Original image",input,inputs);
    if(selected!=input){
     input=selected;
     try{LoadImage(imageSources[inputs[input]].Single());error=null;}
     catch(Exception ex){error=ex.Message;}
    }
   }
   if(current[6].Length>0&&GUILayout.Button("Select Unity asset"))Selection.activeObject=AssetDatabase.LoadMainAssetAtPath(current[6]);
   if(current[7].Length>0){
    if(current[7].EndsWith(".prefab")){
     if(GUILayout.Button("Select original prefab"))Selection.activeObject=AssetDatabase.LoadMainAssetAtPath(current[7]);
    }else if(GUILayout.Button("Show source file"))EditorUtility.RevealInFinder(HVIO.PathIn(Path.GetFullPath(Path.Combine(Application.dataPath,"..")),current[7]));
   }
   if(current[4].Length>0&&GUILayout.Button("Show original ZIP"))EditorUtility.RevealInFinder(HVIO.PathIn(Root,current[4]));
   var rect=GUILayoutUtility.GetRect(100,100,GUILayout.ExpandWidth(true),GUILayout.ExpandHeight(true));
   if(preview)preview.OnInteractivePreviewGUI(rect,EditorStyles.helpBox);
   if(image)GUI.DrawTexture(rect,image,ScaleMode.ScaleToFit);
  }
 }
}
