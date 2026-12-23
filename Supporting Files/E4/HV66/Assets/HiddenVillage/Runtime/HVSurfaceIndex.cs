using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using Newtonsoft.Json.Linq;
namespace HiddenVillage {
 // Same contract is validated by the headless audit and by Unity when selecting an external bundle.
 public sealed class HVSurfaceIndex {
  public readonly JObject routes;public readonly JArray variants;
  public readonly float[] bounds;
  public readonly string specHash;
  public static readonly Dictionary<string,float[]> WaterProfiles=new Dictionary<string,float[]>{
   // shallow rgb, deep rgb, extinction, current speed, wave slope, fall strength
   {"lake",new[]{.12f,.42f,.39f,.019f,.102f,.16f,.24f,.25f,.027f,0}},
   {"river",new[]{.16f,.44f,.43f,.018f,.118f,.154f,.37f,1.28f,.054f,0}},
   {"travertine",new[]{.42f,.78f,.67f,.047f,.35f,.34f,.83f,.34f,.024f,0}},
   {"indigo",new[]{.086f,.31f,.48f,.012f,.035f,.184f,1.04f,.23f,.021f,0}},
   {"aqueduct",new[]{.18f,.48f,.41f,.035f,.16f,.19f,.96f,.94f,.034f,0}},
   {"water_clock",new[]{.19f,.45f,.42f,.035f,.16f,.185f,.92f,1.53f,.064f,.27f}},
   {"stream_pool",new[]{.19f,.52f,.41f,.032f,.172f,.19f,.69f,.76f,.034f,0}},
   {"waterfall",new[]{.45f,.76f,.81f,.13f,.395f,.48f,.83f,2.21f,.079f,1}}
  };
  public HVSurfaceIndex(string json){
   var data=JObject.Parse(json);
   HVIO.Check((string)data["version"]=="B4.4E3C","Unknown surface index");
   variants=(JArray)data["variants"];routes=(JObject)data["routes"];specHash=(string)data["sourceSpecSHA"];
   bounds=data["maskBounds"].SelectMany(v=>v.Values<float>()).ToArray();
   HVIO.Check(routes.Count==4179&&bounds.Length==4&&bounds[2]>bounds[0]&&bounds[3]>bounds[1],"Surface index mismatch");
  }
  public void Verify(HVBundle b){
   HVIO.Check(specHash==HVIO.FileHash(Path.Combine(b.root,"E2/Materials/Material_Rebuild_Spec.json")),"Wrong E2 material spec");
   foreach(var entry in b.geometry.Properties()){
    var m=entry.Value["materials"];var route=routes[entry.Name];
    HVIO.Check(route!=null&&m.Count()==route.Count(),"Surface slots "+entry.Name);
    for(int j=0;j<m.Count();j++){
     int id=(int)route[j];HVIO.Check(id>=0&&id<variants.Count,"Invalid variant "+entry.Name);
     var item=variants[id];string family=(string)item["family"];
     HVIO.Check(family=="Hidden"||family=="Lit"||family=="Foliage"||family=="Water"||family=="Meadow","Unknown shader family");
     HVIO.Check(family!="Hidden"||!(bool)b.route[entry.Name]["visible"],"Hidden route on visible mesh");
     if((int)entry.Value["flow"]==1)HVIO.Check((int)item["wind"]==0,"Flow used as wind");
     HVIO.Check((string)item["key"]==(string)m[j],"Surface key "+entry.Name);
     if((string)item["family"]=="Water")HVIO.Check(WaterProfiles.ContainsKey((string)item["profile"]),"Missing profile");
     foreach(var tag in ((JObject)item["maps"]).Properties())HVIO.Check(b.inventory["images"][(string)tag.Value]!=null,"No image "+tag.Value);
    }
   }
  }
 }
}
