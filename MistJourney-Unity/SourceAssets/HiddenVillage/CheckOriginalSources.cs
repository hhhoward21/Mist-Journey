// Unity CLI entry CheckOriginalSources.Run in Edit Mode. Nothing is added to a scene.
using System;
using System.IO;
using System.Reflection;
using System.Linq;
using UnityEngine;
using UnityEditor;
using HiddenVillage;
using Obj=UnityEngine.Object;

public static class CheckOriginalSources {
 const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
 public static string Run(){
  HVIO.Check(!Application.isPlaying,"Expected Edit Mode");
  var type=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType("HiddenVillage.EditorTools.HVOriginalSources")).First(t=>t!=null);
  var window=ScriptableObject.CreateInstance(type);
  string folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../checks/SevenComplete"));
  object Get(string key)=>type.GetField(key,flags).GetValue(window);
  try{
   var rows=(string[][])Get("catalog");
   var standby=File.ReadAllLines(Path.Combine(folder,"../SourceRestore/After/standby.txt")).ToHashSet();
   var select=type.GetMethod("Select",flags);
   int models=0,images=0,meshes=0,swatches=0,links=0;
   long faces=0;
   using var output=new StreamWriter(Path.Combine(folder,"previews.tsv"));
   output.WriteLine("group\tid\tpath\twidth\tpixelsHigh\ttriangles");
   foreach(var row in rows){
    var mode=row[0];
    if(mode=="Meshes"?!standby.Contains(row[2]):mode!="Models"&&mode!="Images"&&mode!="Materials")continue;
    select.Invoke(window,new object[]{row});
    HVIO.Check(Get("error")==null,row[2]+" "+Get("error"));
    if(mode=="Materials"){
     if(row[1]=="Physics|Solid")continue;
     HVIO.Check(Get("baseColor") is Color,row[1]);
     swatches++;
     var names=(string[])Get("inputs");
     if(names.Length>0){
      var sources=(ILookup<string,string[]>)Get("imageSources");
      HVIO.Check((Texture2D)Get("image")&&names.All(n=>sources[n].Count()==1),row[1]);
      links+=names.Length;
     }
    }else if(mode=="Images"){
     var img=(Texture2D)Get("image");
     HVIO.Check(img&&img.width>0&&img.height>0,row[2]);
     output.WriteLine($"{mode}\t{row[1]}\t{row[2]}\t{img.width}\t{img.height}\t");
     images++;
    }else{
     var p=(Editor)Get("preview");
     var mesh=(Mesh)p.target;
     var total=Enumerable.Range(0,mesh.subMeshCount).Sum(i=>(long)mesh.GetIndexCount(i)/3);
     HVIO.Check(total>0&&mesh.vertexCount>0,row[2]);
     if(mode=="Models"){
      HVIO.Check(mesh.name==row[1]||mesh.name.StartsWith(row[1]+" "),mesh.name);
      models++;faces+=total;
     }else meshes++;
     output.WriteLine($"{mode}\t{row[1]}\t{row[2]}\t\t\t{total}");
    }
   }
   HVIO.Check(rows.Length==14446&&models==247&&faces==1326281&&images==188&&meshes==372,"Unexpected source counts");
   HVIO.Check(swatches==1306&&links==619,"Missing material source");
   string result=$"PASS {rows.Length} catalog rows, {models} models, {faces} triangles, {images} images, {meshes} mesh previews, {swatches} base colors, {links} image inputs";
   File.WriteAllText(Path.Combine(folder,"previews.log"),result);
   return result;
  }finally{Obj.DestroyImmediate(window);}
 }
}
