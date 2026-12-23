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
    {"soil","_SoilMap"},{"mask","_RoadMap"},{"ground","_GroundMap"}};
  static float B(JToken b)=>(bool)b?1f:0f;
  public static async Task<Material> Resolve(HVAtmosphere look,HVAssetCache.Lease lease,HVBundle b,string path,int draw,bool instanced,CancellationToken ct,Func<CancellationToken,Task> gate,Action finish){
   var map=look.Index;int ix=(int)map.routes[path][draw];var v=map.variants[ix];
   string family=(string)v["family"],key="C/"+ix+(instanced?"/i":"/s")+(look.alphaCoverage?"/msaa":"");
   if(family=="Hidden")throw new InvalidOperationException("Hidden source requested for rendering "+path);
   var maps=(JObject)v["maps"];
   // Each lease also acquires the dependencies of a reused material.
   var image=new Dictionary<string,Texture2D>();
   foreach(var slot in maps.Properties()){
    var source=b.inventory["images"][(string)slot.Value];
    image.Add(texNames[slot.Name],await HVAssetCache.Texture(lease,b,source,ct,gate,finish));
    ct.ThrowIfCancellationRequested();
   }
   var held=lease.Find<Material>(key);if(held){foreach(var i in image)held.SetTexture(i.Key,i.Value);return held;}
   if(gate!=null)await gate(ct);ct.ThrowIfCancellationRequested();
   var shader=look.For(family);
   return lease.Put(key,4096,()=>{
    var material=new Material(shader){enableInstancing=instanced,name=(string)v["key"]+" / "+ix};
    foreach(var i in image)material.SetTexture(i.Key,i.Value);
    var rgb=v["color"];var scale=v["scale"];
    if(v["staticTint"] is JArray t)material.SetVector("_Tint",new Vector4((float)t[0],(float)t[1],(float)t[2],(float)t[3]));
    material.SetVector("_BaseColor",new Vector4((float)rgb[0],(float)rgb[1],(float)rgb[2],1));
    material.SetVector("_AxisScale",new Vector4((float)scale[0],(float)scale[1],(float)scale[2],0));
    var q=map.bounds;material.SetVector("_GroundBounds",new Vector4(q[0],q[1],1/(q[2]-q[0]),1/(q[3]-q[1])));
    string mode=(string)v["projection"];
    material.SetVector("_Flags",new Vector4(B(v["cover"]),B(v["sun"]),mode=="Box"?1:mode=="Ground"?2:0,B(v["local"])));
    material.SetVector("_Maps",new Vector4(maps["normal"]==null?0:1,maps["rough"]==null?0:1,maps["height"]==null?0:1,0));
    material.SetVector("_Response",new Vector4((float)v["rough"],(float)v["metal"],v["hydro"]==null?0:B(v["hydro"]),0));
    material.SetVector("_Plant",new Vector4((int)v["wind"],(float)v["low"],(float)v["height"],0));
    material.SetFloat("_Cutoff",(float)v["cut"]);material.SetFloat("_A2C",look.alphaCoverage&&family!="Water"?1:0);
    if(family=="Water"){
     float[] x=HVSurfaceIndex.WaterProfiles[(string)v["profile"]];
     material.SetVector("_Shallow",new Vector4(x[0],x[1],x[2],B(v["foam"])));
     material.SetVector("_Deep",new Vector4(x[3],x[4],x[5],x[6]));
     material.SetVector("_Water",new Vector4((int)v["flow"],x[7],x[8],x[9]));
    }
    return material;
   });
  }
 }
}
