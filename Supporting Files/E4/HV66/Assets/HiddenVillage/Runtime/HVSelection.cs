using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace HiddenVillage {
 // Contains no Unity calls. This is the same plan used by the command-line check and the preview.
 public sealed class HVSelection {
  public sealed class Item {
   public string path;
   public int row=-1;
  }
  public List<Item> items=new List<Item>();
  public HVCellReader cell;
  public float[] eye, target;
  public string label;
  public string[] Paths=>items.Select(p=>p.path).Distinct(StringComparer.Ordinal).ToArray();
  static float[] Vector(JToken token) {
   var v=token.Values<float>().ToArray();
   HVIO.Check(v.Length==3&&v.All(HVIO.Finite),"Bad reference point");return v;
  }
  public static HVSelection Choose(HVBundle b,int pilot,string modelId=null) {
   var r=new HVSelection();
   if(modelId!=null){
    var model=b.table["models"].FirstOrDefault(m=>String.Equals((string)m["id"],modelId,StringComparison.OrdinalIgnoreCase));
    HVIO.Check(model!=null,"Missing prototype "+modelId);
    r.label=modelId;
    foreach(string path in model["paths"].Values<string>())r.items.Add(new Item{path=path});
    var lo=Vector(model["bounds"][0]);var hi=Vector(model["bounds"][1]);
    r.target=lo.Zip(hi,(x,y)=>(x+y)*.5f).ToArray();float span=Math.Max(.05f,lo.Zip(hi,(x,y)=>y-x).Max());
    r.eye=new float[]{r.target[0]+span*1.1f,r.target[1]+span*.62f,r.target[2]-span*1.45f};
   } else {
    var source=HVIO.Json(Path.Combine(b.root,"E3_Binary","Diagnostic_Slices.json"));
    var s=source["pilots"][pilot];r.label=(string)s["name"];r.cell=b.Cell((string)s["cell"]);
    r.eye=Vector(s["eye"]);r.target=Vector(s["target"]);
    foreach(string path in s["files"].Values<string>()){
     HVIO.Check((bool)b.route[path]["visible"],"Invalid visible surface "+path);
     r.items.Add(new Item{path=path});
    }
    int lod=(int)s["level"];var seen=new HashSet<int>();
    foreach(int i in s["rows"].Values<int>()){
     HVIO.Check(seen.Add(i)&&i>=0&&i<r.cell.records.Length,"Invalid pilot row");
     var family=b.table["families"][r.cell.records[i].family];
     var model=b.table["models"][(int)family["models"][lod]-1];
     HVIO.Check((string)model["id"]==(string)family["LOD"][lod],"Unresolved LOD");
     foreach(string path in model["paths"].Values<string>())r.items.Add(new Item{path=path,row=i});
    }
    HVIO.Check(r.Paths.Length==(int)source["summary"][pilot]["uniqueMeshes"],"Pilot mesh count");
   }
   HVIO.Check(r.items.Count>0&&r.items.Count<=512&&r.Paths.Length<=128&&r.Paths.All(x=>b.geometry[x]!=null),"Unsafe preview selection");
   return r;
  }
 }
}
