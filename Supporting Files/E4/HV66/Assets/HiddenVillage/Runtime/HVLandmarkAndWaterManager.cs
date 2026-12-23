using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace HiddenVillage {
 public static class HVRules {
  public static int Coord(double x)=>(int)Math.Floor(-x/128d);
  public static string Key(double x,double z)=>Coord(x)+"_"+Coord(z);
  public static bool InRing(int x,int z,int a,int b)=>Math.Abs(x-a)<=1&&Math.Abs(z-b)<=1;
  public static double Gap(double a,double lo,double hi)=>Math.Max(0,Math.Max(lo-a,a-hi));
  public static double TileRange(int x,int z,double eyeX,double eyeZ){
   double a=Gap(eyeX,-128*(x+1),-128*x),b=Gap(eyeZ,-128*(z+1),-128*z);
   return Math.Sqrt(a*a+b*b);
  }
  public static bool Near(double d,double threshold,double band,int last){
   return last==0?d<threshold+band*.5:last==1?d<=threshold-band*.5:d<=threshold;
  }
  public static int Herb(double d,float mid,float end,int last){
   if(d>end+(last==0||last==1?2:last==2?-2:0))return 2;
   return Near(d,mid,4,last)?0:1;
  }
  public static double Fov(double vertical)=>Math.Tan(Math.Max(20,Math.Min(110,vertical))*Math.PI/360)/Math.Tan(Math.PI/6);
  public static bool Visible(float[] b,float[] planes,float pad=0){
   for(int i=0;i<24;i+=4){
    float x=planes[i],y=planes[i+1],z=planes[i+2];
    if(x*b[x>=0?3:0]+y*b[y>=0?4:1]+z*b[z>=0?5:2]+planes[i+3]<-pad)return false;
   }return true;
  }
  public static int Sign(double d)=>d<0?1:0;
 }
 public sealed class HVFamily {
  public Func<uint,int,int> renderKey;
  public readonly int[] ids;
  public readonly int collider;
  public readonly double[] centre=new double[3],extent=new double[3];
  public bool Within(HVCellReader c,int i,float[] planes,float pad=0){
   int p=i*12;float[] a=c.matrices;
   double Mid(int j)=>a[j]*centre[0]+a[j+1]*centre[1]+a[j+2]*centre[2]+a[j+3];
   double Rad(int j)=>Math.Abs(a[j])*extent[0]+Math.Abs(a[j+1])*extent[1]+Math.Abs(a[j+2])*extent[2];
   double x=Mid(p),y=Mid(p+4),z=Mid(p+8),u=Rad(p),v=Rad(p+4),w=Rad(p+8);
   for(int k=0;k<24;k+=4){
    double ix=planes[k],iy=planes[k+1],iz=planes[k+2];
    if(ix*x+iy*y+iz*z+planes[k+3]+Math.Abs(ix)*u+Math.Abs(iy)*v+Math.Abs(iz)*w<-.002-pad)return false;
   }return true;
  }
  public readonly string category;
  public readonly float first,second,limit,cull;
  public HVFamily(JToken f){
   for(int j=0;j<3;j++){
    double a=(double)f["localUnityBounds"][0][j],b=(double)f["localUnityBounds"][1][j];
    centre[j]=(a+b)*.5;extent[j]=(b-a)*.5;
   }
   ids=f["models"].Values<int>().ToArray();collider=(int)f["collider"];category=(string)f["category"];
   bool tree=category=="Tree",herb=category=="Flora",huge=((string)f["species"]??"").StartsWith("Grove_",StringComparison.Ordinal);
   float[] pair=f["breaks"] is JArray values?values.Values<float>().ToArray():null;
   first=pair!=null?pair[0]:tree?45:herb?28:55;
   second=pair!=null?pair[1]:tree?125:herb?85:145;
   limit=(float?)f["viewLimit"]??0;cull=huge?660:tree?450:herb?Math.Max(250,second+30):330;
   HVIO.Check(ids.Length==3&&first<second&&second<cull&&!(collider!=0&&herb),"Invalid family");
  }
  // last -1 is a cold start, 3 is hidden. Raw host limit is always authoritative.
  public int Level(double metres,double scale,int last){
   if(limit>0&&metres>limit)return 3;
   double d=metres*scale;
   if(d>cull*(last==3?.92:last>=0?1.08:1))return 3;
   if(d<=first*(last==0?1.08:last>0?.92:1))return 0;
   if(d<=second*(last==0||last==1?1.08:last>1?.92:1))return 1;
   return 2;
  }
 }
 public sealed class HVSite {
  public string name,key;public int x,z;
  public string[] near,far,guarded,requires=Array.Empty<string>();
  public double[] bounds;public float mid=420,band=32;
  public bool water,terrain;
  public double Distance(double px,double py,double pz){
   if(terrain)return HVRules.TileRange(x,z,px,pz);
   double a=HVRules.Gap(px,bounds[0],bounds[3]),b=HVRules.Gap(py,bounds[1],bounds[4]),c=HVRules.Gap(pz,bounds[2],bounds[5]);
   return Math.Sqrt(a*a+b*b+c*c);
  }
  public bool CanCommit(int ready,int expected,Func<string,bool> active,bool obsolete){
   return !obsolete&&ready==expected&&expected>0&&requires.All(active);
  }
 }
 public sealed class HVTile {
  public int x,z;public string key;public string[] world,physics,herb0,herb1;
  public float mid=50,end=120;public List<HVPhysicalRow> frames=new List<HVPhysicalRow>();
 }
 public sealed class HVLandmarkAndWaterManager {
  public readonly Dictionary<string,HVTile> tiles=new Dictionary<string,HVTile>();
  public readonly Dictionary<string,HVSite> sites=new Dictionary<string,HVSite>();
  public readonly HVFamily[] families;
  public readonly string[][] paths;
  public readonly string[] ids;
  public readonly HashSet<string> ground=new HashSet<string>();
  public readonly HVBundle bundle;
  public readonly int reservedNear,frameCount;
  public readonly Dictionary<string,int> modelNumbers=new Dictionary<string,int>();
  public readonly List<string> routeNames=new List<string>();
  public readonly List<float[]> starts=new List<float[]>();
  public static string[] Files(JToken list)=>list.Values<string>().Distinct(StringComparer.Ordinal).ToArray();
  public HVLandmarkAndWaterManager(HVBundle b){
   bundle=b;
   JObject Source(string s)=>HVIO.Json(HVIO.PathIn(b.root,s));
   var land=Source("E1/Landmarks_and_Horizon/Landmark_Dependencies.json");
   var reg=Source("E1/Colliders/Registry.json");var chunks=Source("E2/Streaming/Chunks_Index.json");
   var fx=Source("E2/Streaming/Dynamic_FX_Emitters.json");
   foreach(var p in ((JObject)fx["routesUnity"]).Properties()){
    routeNames.Add(p.Name);starts.Add(p.Value[0].Values<float>().ToArray());
   }
   HVIO.Check(!(bool)land["spawnFromHistoricalTables"]&&routeNames.Count==44,"Wrong source");
   var all=b.table["models"];paths=new string[all.Count()+1][];ids=new string[paths.Length];
   int index=0;
   foreach(var x in all){index++;ids[index]=(string)x["id"];paths[index]=Files(x["paths"]);modelNumbers.Add(ids[index],index);}
   families=b.table["families"].Select(q=>new HVFamily(q)).ToArray();
   for(int i=0;i<families.Length;i++){
    string k=(string)b.table["families"][i]["key"];
    HVIO.Check((string)reg["instanceFamilyToPrototype"][k]==ids[families[i].collider]&&ids[families[i].collider]!="O0896","Proxy mismatch "+k);
   }
   var auth=new HashSet<string>(((JObject)reg["world"]).Properties().SelectMany(q=>Files(q.Value["chunks"])));
   string Domain(string path)=>(string)b.route[path]["domain"];
   string Layer(string path)=>(string)b.route[path]["layer"];
   foreach(var p in ((JObject)chunks["cells"]).Properties()){
    var pair=p.Name.Split('_');var t=new HVTile{key=p.Name,x=int.Parse(pair[0]),z=int.Parse(pair[1])};tiles.Add(t.key,t);
    var files=Files(p.Value["files"]);
    t.physics=Files(p.Value["physics"]);
    HVIO.Check(t.physics.All(k=>auth.Remove(k)&&Domain(k)=="Physics"),"Collision coverage "+t.key);
    t.world=files.Where(k=>Domain(k)=="World"&&!k.Contains("_SystemCarrier_")).ToArray();
    t.herb0=files.Where(k=>Domain(k)=="B42"&&Layer(k)=="LOD0").ToArray();
    t.herb1=files.Where(k=>Domain(k)=="B42"&&Layer(k)=="LOD1").ToArray();
    if(t.herb0.Length>0){var herb=p.Value["herb"];t.mid=(float)herb["midM"];t.end=(float)herb["cullM"];HVIO.Check(t.herb1.Length>0,"B42 gap");}
    var terrain=files.Where(k=>Domain(k)=="Terrain").ToArray();
    var close=terrain.Where(k=>Layer(k)=="Near").ToArray();
    var far=terrain.Where(k=>Layer(k)=="LOD_Far").ToList();
    foreach(var part in close.GroupBy(k=>(string)b.route[k]["source"])){
     ground.Add(part.Key);
     if(!far.Any(k=>(string)b.route[k]["source"]==part.Key)){far.AddRange(part);reservedNear++;}
    }
    var shell=land["groups"]["Landmarks_and_Horizon/Horizon_Shell"];
    var site=new HVSite{name="Terrain/"+t.key,terrain=true,x=t.x,z=t.z,key=t.key,near=close,far=far.ToArray(),mid=(float)shell["nearM"],band=(float)shell["hysteresisM"]};
    bool Guard(string file)=>HVEdgeGuard.Keys.Contains(t.key+"/"+(string)b.route[file]["source"]);
    site.guarded=far.Where(f=>!Guard(f)).Concat(close.Where(Guard)).Distinct().ToArray();
    HVIO.Check(close.Length>0&&far.Count>0,"Terrain gap");sites.Add(site.name,site);
   }
   HVIO.Check(auth.Count==0&&tiles.Count==195&&reservedNear==5,"World coverage");
   foreach(var p in ((JObject)land["groups"]).Properties()){
    if(p.Name.EndsWith("/Horizon_Shell",StringComparison.Ordinal))continue;
    var g=p.Value;bool w=p.Name.StartsWith("Water_Systems/",StringComparison.Ordinal);
    var s=new HVSite{name=p.Name,near=Files(g["near"]),far=Files(g["far"]),water=w};
    if(g["requires"] is JArray req)s.requires=Files(req);
    if(!w){s.bounds=g["bounds"].SelectMany(v=>v.Values<double>()).ToArray();s.mid=(float)g["nearM"];s.band=(float)g["hysteresisM"];}
    HVIO.Check(s.near.Length>0&&(w||s.far.Length>0),"Empty group");sites.Add(p.Name,s);
   }
   foreach(var p in ((JObject)reg["structuralFrames"]).Properties()){
    var v=p.Value;string id=(string)v["proxy"];HVIO.Check(!(bool)v["spawnVisual"],"Historical visual");
    if(p.Name=="Frame1261"){HVIO.Check(!(bool)v["proxyActive"]&&id=="O0896"&&reg["world"]["O1246"]!=null,"Bridge guard");continue;}
    if(id==null||((bool?)v["proxyActive"]==false))continue;
    var mat=v["hostUnity"].SelectMany(r=>r.Values<float>()).ToArray();
    var k=HVRules.Key(mat[3],mat[11]);tiles[k].frames.Add(new HVPhysicalRow{model=modelNumbers[id],data=mat,layer=10,source=-1});frameCount++;
   }
   HVIO.Check(frameCount==11&&sites.Count==212,"Unexpected group inventory");
  }
 }
 public struct HVPhysicalRow {public int model,offset,layer,source;public float[] data;}
}
