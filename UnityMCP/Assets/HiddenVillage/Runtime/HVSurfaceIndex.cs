using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using Newtonsoft.Json.Linq;
namespace HiddenVillage {
 // AW4 stores its stop time in frames and separate decay durations for film, puddles and eaves.
 public sealed class HVWeatherState {
  readonly bool live;
  readonly float puddleTime,eaveTime,dryingSpeed;
  float lastRain,stop,remaining;
  public float Film{get;private set;}
  public float Pools{get;private set;}
  public float Eaves{get;private set;}
  public float AirAge{get;private set;}=float.PositiveInfinity;
  public float AirRemaining=>AirAge>=0&&AirAge<=3?remaining:0;
  public HVWeatherState(JObject settings,JObject scene){
   live=(bool)settings["AW4_Live"];
   float frame=(float)scene["frame"],fps=(float)scene["fps"],dry=(float)settings["AW_DryStart"];
   HVIO.Check(fps>0,"Invalid Blender framerate");
   stop=dry<0?float.PositiveInfinity:(dry-frame)/fps;
   remaining=(float)settings["AW_Residual"];
   puddleTime=(float)settings["AW_PuddleDuration"];eaveTime=(float)settings["AW_EaveDuration"];
   dryingSpeed=(float)settings["AW_DryingSpeed"];
  }
  public void Evaluate(float seconds,float rain,float wetness){
   if(live&&rain>0)stop=float.PositiveInfinity;
   if(live&&lastRain>0&&rain<=0){remaining=lastRain;stop=seconds;}
   lastRain=rain;float age=seconds-stop;AirAge=age;
   float Tail(float duration)=>Math.Max(rain,age<0?0:remaining*Math.Max(0,1-age/Math.Max(.001f,duration)));
   Film=rain<=0?0:wetness*Tail(200f/Math.Max(.00001f,dryingSpeed));
   Pools=rain<=0?0:wetness*Tail(puddleTime);Eaves=Tail(eaveTime);
  }
 }
 // Same contract is validated by the headless audit and by Unity when selecting an external bundle.
 public sealed class HVSurfaceIndex {
  public readonly JObject routes,effects,emitters,sourceImages;public readonly JArray variants;
  public readonly float[] bounds;
  public readonly string specHash,finishHash,waterInputHash;
  public static readonly Dictionary<string,float[]> WaterProfiles=new Dictionary<string,float[]>{
   // shallow rgb, deep rgb, extinction, current speed, wave slope, fall strength
   {"lake",new[]{.27f,.55f,.48f,.027f,.20f,.235f,.72f,.092f,.014f,0}},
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
   effects=(JObject)data["effects"];emitters=(JObject)data["emitters"];sourceImages=(JObject)data["sourceImages"];
   HVIO.Check(effects?.Count==9&&emitters?.Count==8&&sourceImages!=null,"Incomplete source bindings");
   finishHash=(string)data["finishHash"];
   waterInputHash=(string)data["waterInputHash"];
   HVIO.Check(waterInputHash?.Length==64,"Missing water graph checksum");
   HVIO.Check(finishHash?.Length==64&&data["finishGroups"] is JObject groups&&groups.Count==30,"Missing finish graphs");
   variants=(JArray)data["variants"];routes=(JObject)data["routes"];specHash=(string)data["sourceSpecSHA"];
   bounds=data["maskBounds"].SelectMany(v=>v.Values<float>()).ToArray();
   HVIO.Check(routes.Count==4179&&bounds.Length==4&&bounds[2]>bounds[0]&&bounds[3]>bounds[1],"Surface index mismatch");
  }
  public void Verify(HVBundle b){
   HVIO.Check(specHash==HVIO.FileHash(Path.Combine(b.root,"E2/Materials/Material_Rebuild_Spec.json")),"Wrong E2 material spec");
   var ids=new HashSet<int>();
   var waterIds=new Dictionary<int,string>();
   var wetLayers=new HashSet<string>();var leaves=new HashSet<string>();var pigments=new HashSet<string>();
   foreach(var v in variants){
    string family=(string)v["family"];
    if(family=="Water"){
     int program=(int?)v["waterProgram"]??0;
     HVIO.Check(program>0&&program<=24&&(!waterIds.TryGetValue(program,out string prev)||prev==(string)v["key"]),"Wrong source water program");
     waterIds[program]=(string)v["key"];
    }
    if(family=="Lit"||family=="Meadow"||family=="Foliage"){
     var p=v["surface"];
     HVIO.Check(p is JObject&&p["_Finish"] is JArray&&p["_Finish"].Count()==4,"Invalid E2 parameters "+v["key"]);
     int index=(int)p["_Finish"][0];
     HVIO.Check(index>=0&&index<=30&&index==((int?)v["finish"]??0),"Wrong finish graph "+v["key"]);
     if(index>0)ids.Add(index);
     if((int)p["_Finish"][1]==6){
      float blend=(float)p["_Finish"][3];
      HVIO.Check(blend>0&&blend<=1,"Invalid source tint alpha");
      pigments.Add((string)v["key"]);
     }
     if(p["_AWSoak"]!=null){
      var layer=p["_AWSoak"];int kind=(int)layer[0];
      HVIO.Check(layer.Count()==4&&kind>=1&&kind<=6&&(kind!=1||p["_AWSoil"]?.Count()==4)&&(kind!=6||p["_AWTile"]?.Count()==4),"Invalid weather coefficients");
      wetLayers.Add((string)v["key"]);
     }
     if(p["_HVLeafPass"]!=null){
      HVIO.Check(p["_HVLeafPass"].Count()==4&&(float)p["_HVLeafPass"][3]>0,"Invalid leaf transmission");
      leaves.Add((string)v["key"]);
     }
    }
   }
   HVIO.Check(ids.Count==30,"Incomplete finish coverage");
   HVIO.Check(waterIds.Count==24&&wetLayers.Count==28&&leaves.Count==13,"Incomplete source optics or weather coverage");
   HVIO.Check(pigments.Count==144,"Incomplete source tint coverage");
   foreach(var entry in b.geometry.Properties()){
    var m=entry.Value["materials"];var route=routes[entry.Name];
    HVIO.Check(route!=null&&m.Count()==route.Count(),"Surface slots "+entry.Name);
    for(int j=0;j<m.Count();j++){
     int id=(int)route[j];HVIO.Check(id>=0&&id<variants.Count,"Invalid variant "+entry.Name);
     var item=variants[id];string family=(string)item["family"];
     HVIO.Check(family=="Effects"||family=="Hidden"||family=="Lit"||family=="Foliage"||family=="Water"||family=="Meadow","Unknown shader family");
     HVIO.Check(family!="Hidden"||!(bool)b.route[entry.Name]["visible"],"Hidden route on visible mesh");
     if((int)entry.Value["flow"]==1)HVIO.Check((int)item["wind"]==0,"Flow used as wind");
     HVIO.Check((string)item["key"]==(string)m[j],"Surface key "+entry.Name);
     string sourceKey=(string)item["key"];
     if(family=="Effects")HVIO.Check((string)b.route[entry.Name]["domain"]=="Carrier"&&effects[sourceKey]!=null,"Unregistered effect "+entry.Name);
     if(family!="Hidden"&&sourceImages[sourceKey] is JArray refs){
      var mapped=new HashSet<string>(((JObject)item["maps"]).Properties().Select(p=>(string)p.Value));
      HVIO.Check(refs.Values<string>().All(mapped.Contains),"Incomplete material inputs "+sourceKey);
     }
     if((string)item["family"]=="Water")HVIO.Check(WaterProfiles.ContainsKey((string)item["profile"]),"Missing profile");
     foreach(var tag in ((JObject)item["maps"]).Properties())HVIO.Check(b.inventory["images"][(string)tag.Value]!=null,"No image "+tag.Value);
    }
   }
  }
 }
}
