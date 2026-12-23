using System;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace HiddenVillage {
 public static class HVSurfaceBinder {
  static readonly Dictionary<string,string> texNames=new Dictionary<string,string>{
    {"albedo","_BaseMap"},{"rough","_RoughMap"},{"normal","_DetailNormal"},{"height","_HeightMap"},
    {"soil","_SoilMap"},{"mask","_RoadMap"},{"ground","_GroundMap"},
    {"tracks","_TrackMap"},{"clearance","_ClearMap"},{"gravel","_GravelMap"},{"gravelHeight","_GravelHeight"},
    {"gravelRough","_GravelRough"},{"barkA","_BarkA"},{"barkB","_BarkB"}};
  public static void ApplyEffect(Material material,JToken profile){
   HVIO.Check(profile is JObject,"Missing source effect");
   foreach(var pair in ((JObject)profile).Properties()){
    var p=pair.Value;
    material.SetVector(pair.Name,new Vector4((float)p[0],(float)p[1],(float)p[2],(float)p[3]));
   }
  }
  static float B(JToken b)=>(bool)b?1f:0f;
  public static async Task<Material> Resolve(HVAtmosphere look,HVAssetCache.Lease lease,HVBundle b,string path,int draw,bool instanced,CancellationToken ct,Func<CancellationToken,Task> gate,Action finish){
   var map=look.Index;int ix=(int)map.routes[path][draw];var v=map.variants[ix];
   string family=(string)v["family"],key="C/"+ix+(instanced?"/i":"/s");
   if(family=="Hidden")throw new InvalidOperationException("Hidden source requested for rendering "+path);
   var maps=(JObject)v["maps"];
   string source=(string)b.route[path]["source"];
   bool terrain=(string)b.route[path]["domain"]=="Terrain";
   // The pool, central plume and spray share materials with other village waters.
   int fountain=source switch{"O1399"=>1,"O1047"=>2,"O1168"=>3,"O1051"=>4,"O1169"=>5,"O1170"=>6,"O2257"=>-1,_=>0};
   if(fountain!=0)key+="/fountain"+fountain;
   bool vegetationChannels=false;
   foreach(var channel in b.geometry[path]["channels"])if((string)channel=="TEXCOORD_4"){vegetationChannels=true;break;}
   if(vegetationChannels)key+="/plantChannels";
   if(terrain)key+="/terrain";
   string name=(string)v["key"];
   bool lake=source=="O1884"&&name=="A|B2 · lake";
   bool estuary=source=="O0946"&&name=="A|B2 · estuary";
   if(lake||estuary){
    maps=new JObject(maps);maps["albedo"]="A|Image_21";
    key+=lake?"/lake":"/estuary";
   }
   bool bark=name.Contains("B3 bark ")||name.StartsWith("A|B41 • Continuous fibre ")&&maps["albedo"]!=null;
   bool limestone=name.EndsWith("West falls limestone • Color");
   bool contact=name.StartsWith("A|B2 wet · ");
   int reflection=name=="A|Material_386"?6:name=="A|Material_530"?7:name=="A|Material_531"?8:0;
   bool wood=bark||name.Contains("|B3 wood ");
   bool textured=maps["albedo"]!=null&&(family=="Foliage"&&name.Contains("|B3 ")||name.Contains("|B3 natrock "));
   bool bank=family=="Lit"&&HVAssetCache.IsBank(source);
   bool levee=source=="O1939"&&(name=="A|Material_223"||name=="A|Material_225"||
    name=="A|Material_227"||name=="A|Material_229"||name=="A|Material_231");
   bool stone=name.Contains("|B3 rock plain ");
   bool cave=path.Contains("/-7_0/")&&(source=="O1934"||source=="O1936"||source=="O1937"||source=="O1928");
   if(cave){
    key+="/chamber/"+source;
    bool paving=source=="O1934";
    maps=new JObject{
     ["albedo"]=paving?"A|gravel_floor_diff_2k.jpg":"A|cliff_side_diff_2k.jpg",
     ["height"]=paving?"A|gravel_floor_disp_2k.png":"A|cliff_side_disp_2k.png",
     ["rough"]=paving?"A|gravel_floor_rough_2k.jpg":"A|cliff_side_rough_2k.jpg"};
   }
   int detail=limestone?9:stone?8:wood?6:source=="O1686"?7:bank?1:
    source=="O0822"||source=="O0823"||source=="O0821"?2:source=="O1340"?3:
    source=="O1939"&&name=="A|Material_231"?5:0;
   // Only the natural water bodies in HVWater.bytes have a bed and shoreline.
   bool bounded=family=="Water"&&!(bool)v["foam"]&&(
    source=="O1884"||source=="O1976"||source=="O0946"||source=="O1859"||source=="O1164"||
    source=="O1923"||source=="O1771"||source=="O1695"||source=="O1800"||source=="O1990"||
    source=="O1603"||source=="O1604"||source=="O1837"||source=="O1396"||source=="O1397"||
    source=="O1399"||source=="O1652"||source=="O1623"||source=="O1759"||source=="O1772"||
    source=="O1256"||source=="O1853"||source=="O1156");
   if(bounded)key+="/basin";
   if(source=="O1990")key+="/wetlandDrain";
   if(detail!=0)key+="/"+detail;
   if(bank||detail==5||detail==7){
    maps=new JObject(maps);
    if(detail==7)maps["soil"]="A|cliff_side_diff_2k.jpg";
    else{
     if(maps["albedo"]==null)maps["albedo"]=bank?"A|cliff_side_diff_2k.jpg":"A|gravel_floor_diff_2k.jpg";
     if(maps["height"]==null)maps["height"]="A|cliff_side_disp_2k.png";
    }
   }
   if(family=="Meadow"||levee)maps=new JObject(maps){["clearance"]="A|GrassMask_Clearance.png"};
   if(levee){
    key+="/levee";
    maps["ground"]="A|CampusGround_Albedo.png";
    maps["mask"]="A|RoadSoilCoverage.png";
    maps["tracks"]="A|RoadWheelTracks.png";
    maps["soil"]="A|brown_mud_03_diff_2k.jpg";
    maps["gravel"]="A|gravel_floor_diff_2k.jpg";
   }
   // Each lease also acquires the dependencies of a reused material.
   var image=new Dictionary<string,Texture2D>();
   foreach(var slot in maps.Properties()){
    var info=b.inventory["images"][(string)slot.Value];
    var shared=look.SharedGround((string)info["sha256"]);
    image.Add(texNames[slot.Name],shared?shared:await HVAssetCache.Texture(lease,b,info,ct,gate,finish));
    ct.ThrowIfCancellationRequested();
   }
   bool canyon=family=="Lit"&&maps["gravelRough"]!=null&&(detail==7||detail==0)&&(int)v["surface"]["_Finish"][0]==0;
   if(canyon){
    image["_DetailNormal"]=Resources.Load<Texture2D>("Stonework/CliffNormal");
    image["_RoughMap"]=Resources.Load<Texture2D>("Stonework/CliffRough");
   }
   var held=lease.Find<Material>(key);if(held){foreach(var i in image)held.SetTexture(i.Key,i.Value);return held;}
   if(gate!=null)await gate(ct);ct.ThrowIfCancellationRequested();
   var shader=reflection!=0||fountain>1?look.drops:look.For(family);
   return lease.Put(key,4096,()=>{
    var material=new Material(shader){enableInstancing=instanced,name=(string)v["key"]+" / "+ix};
    // Keep blades depth-writing and shadowed, but draw after opaque SSAO and before water.
    if(family=="Meadow")material.renderQueue=(int)UnityEngine.Rendering.RenderQueue.GeometryLast+1;
    if(fountain!=0){
     var p=HVDynamicFXManager.Fountain;
     material.SetVector("_Fountain",new Vector4(p.x,p.y,p.z,fountain));
     if(fountain>1){
      material.renderQueue=fountain==5?3008:3006;
      return material;
     }
    }
    if(family=="Effects"){ApplyEffect(material,map.effects[name]);return material;}
    foreach(var i in image)material.SetTexture(i.Key,i.Value);
    if(reflection!=0){
     material.SetVector("_FX",new Vector4(reflection,0,0,0));
     material.renderQueue=3001;
     return material;
    }
    if(family!="Water")material.SetVector("_Layers",new Vector4(!levee&&maps["tracks"]!=null?1:0,maps["gravelRough"]!=null?1:0,
     maps["barkA"]!=null?1:0,levee?-1:family=="Foliage"&&maps["ground"]!=null?1:0));
    if(family!="Water"){
     ApplyEffect(material,v["surface"]);
     // Materials without a source finish never need the procedural building and cliff graphs.
     int finishId=(int)v["surface"]["_Finish"][0];
     if(family=="Lit"&&finishId==0&&detail==0&&name.StartsWith("A|CampusGround")&&maps["tracks"]!=null)
      material.EnableKeyword("HV_LOAM");
     else if(canyon)
      material.EnableKeyword("HV_SANDSTONE");
     else if(family=="Lit"&&finishId==30&&detail==6&&maps["albedo"]!=null)
      material.EnableKeyword("HV_FIBRE");
     else if(family=="Foliage"&&finishId==20)
      material.EnableKeyword("HV_OAK_Z");
     else if(family=="Lit"&&finishId==1&&maps["gravelRough"]!=null)
      material.EnableKeyword("HV_AQUEDUCT");
     else if(family=="Lit"&&finishId!=0)
      material.EnableKeyword(finishId switch {
       1 or 4 or 6 or 23 or 26 =>"HV_ARCH_STONE",
       2 or 3 or 12 or 27 or 30 =>"HV_PLANTS",
       5 or 11 or 13 or 15 or 24 =>"HV_METAL",
       8 or 9 or 10 or 16 or 17 =>"HV_WALL",
       14 or 18 or 19 or 20 or 29 =>"HV_OAK",
       7 or 21 or 22 or 25 or 28 =>"HV_ROOF",
       _=>throw new InvalidOperationException("Unknown finish "+finishId)
      });
     else if(family=="Lit"&&finishId==0&&maps["gravelRough"]!=null)
      material.EnableKeyword("HV_BANK");
     else if(family=="Lit"&&finishId==0&&detail==0&&!levee&&(string)v["projection"]=="UV"&&
      maps.Count==(maps["albedo"]!=null?1:0)&&(float)v["cut"]==0)
      material.EnableKeyword("HV_PLAIN_UV");
     else if(family=="Lit"&&finishId==0&&detail!=6&&detail!=8)
      material.EnableKeyword("HV_BASE_SURFACE");
     if(v["emission"] is JArray e)material.SetVector("_SourceEmission",new Vector4((float)e[0],(float)e[1],(float)e[2],(float)e[3]));
    }
    var rgb=v["color"];var scale=v["scale"];
    if(v["staticTint"] is JArray t)material.SetVector("_Tint",new Vector4((float)t[0],(float)t[1],(float)t[2],(float)t[3]));
    // B3's preview colour is a fallback. The image and vertex pigment already carry the colour.
    material.SetVector("_BaseColor",wood||textured||stone||maps["barkA"]!=null||name=="A|B2 wet · Material_75"?Vector4.one:new Vector4((float)rgb[0],(float)rgb[1],(float)rgb[2],1));
    var axis=new Vector4((float)scale[0],(float)scale[1],(float)scale[2],0);
    if(bark){
     axis=new Vector4(.35f,.18f,.35f,0);
     material.SetVector("_BaseColor",name.EndsWith("B3 bark pine")?new Vector4(.165f,.081f,.041f,1):new Vector4(.174f,.108f,.062f,1));
    }
    if(limestone)axis=new Vector4(.078125f,.078125f,.078125f,0);
    if(maps["gravelRough"]!=null)axis=new Vector4(1/1.4f,1/1.4f,1/1.4f,name.StartsWith("A|B3 Weathering ")?1:0);
    if(cave){
     float pitch=source=="O1934"?.27f:.19f;
     axis=new Vector4(pitch,pitch,pitch,0);
     material.SetVector("_BaseColor",source=="O1934"?new Vector4(.64f,.68f,.7f,1):new Vector4(.52f,.62f,.7f,1));
    }
    material.SetVector("_AxisScale",axis);
    var q=map.bounds;material.SetVector("_GroundBounds",new Vector4(q[0],q[1],1/(q[2]-q[0]),1/(q[3]-q[1])));
    string mode=cave||bank||detail==5||maps["gravelRough"]!=null?"Box":(string)v["projection"];
    material.SetVector("_Flags",new Vector4(B(v["cover"]),B(v["sun"]),mode=="Box"?1:mode=="Ground"?2:0,B(v["local"])));
    material.SetVector("_Maps",new Vector4(maps["normal"]==null?0:1,maps["rough"]==null?0:1,maps["height"]==null?0:1,bounded?1:0));
    float rough=(float)v["rough"];
    if(contact){
     material.SetVector("_B2Contact",new Vector4(.57f,.66f,.64f,.205f));
     rough=name.EndsWith("Material_29")?.45f:name.EndsWith("Material_350")?.72f:.92f;
    }
    material.SetVector("_Response",new Vector4(rough,(float)v["metal"],v["hydro"]==null?0:B(v["hydro"]),detail));
    material.SetVector("_Plant",new Vector4((int)v["wind"],(float)v["low"],(float)v["height"],terrain?1:vegetationChannels?-1:0));
    material.SetFloat("_Cutoff",(float)v["cut"]);
    if(family=="Meadow"||family=="Foliage"||(float)v["cut"]>0)look.TrackCoverage(material);
    // Only these three non-water materials use blended Principled alpha in E2.
    float opacity=name=="A|B4 Glass • Material_353"?.30f:name=="A|B4 Glass • Material_385"?.52f:name=="A|Material_360"?1:0;
    if(opacity>0){
     material.SetFloat("_SourceAlpha",opacity);material.SetFloat("_A2C",0);
     material.SetFloat("_SrcBlend",(int)UnityEngine.Rendering.BlendMode.SrcAlpha);
     material.SetFloat("_DstBlend",(int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
     material.SetFloat("_ZWrite",0);material.renderQueue=(int)UnityEngine.Rendering.RenderQueue.Transparent;
     material.SetShaderPassEnabled("ShadowCaster",false);material.SetShaderPassEnabled("DepthOnly",false);
    }
    if(family=="Water"){
     look.SceneLight.SetWater(material,name);
     // O1990 and the lake share a tile. Draw the higher channel last, independent of the camera.
     if(source=="O1990")material.renderQueue=3002;
     bool guided=!(bool)v["foam"]&&name!="A|B2 · spill"&&name!="A|B2 · waterfall"&&name!="A|B2 · weir";
     material.SetShaderPassEnabled("HVWaterSurfaceB2",guided);
     int waterProgram=(int?)v["waterProgram"]??0;
     HVIO.Check(waterProgram>0&&waterProgram<=24,"Missing source water program for "+name);
     material.SetFloat("_AW_SourceLayer",waterProgram);
     if(waterProgram==3&&(string)v["profile"]=="travertine")material.SetFloat("_WeirMist",1);
     if(waterProgram==18)material.EnableKeyword("HV_RIVER");
     else if(waterProgram==9)material.EnableKeyword("HV_LAKE");
     else if(waterProgram==21)material.EnableKeyword("HV_RUNOFF");
     // The calcite outflow overlaps the lake. Match absorption across that join.
     float[] x=HVSurfaceIndex.WaterProfiles[estuary?"lake":(string)v["profile"]];
     if(lake||estuary)material.SetVector("_Response",new Vector4(.074f,0,B(v["hydro"]),lake?1:2));
     material.SetVector("_Shallow",new Vector4(x[0],x[1],x[2],B(v["foam"])));
     material.SetVector("_Deep",new Vector4(x[3],x[4],x[5],x[6]));
     material.SetVector("_Water",new Vector4((int)v["flow"],x[7],x[8],name=="A|B2 · plunge"?0:x[9]));
    }
    return material;
   });
  }
 }
}
