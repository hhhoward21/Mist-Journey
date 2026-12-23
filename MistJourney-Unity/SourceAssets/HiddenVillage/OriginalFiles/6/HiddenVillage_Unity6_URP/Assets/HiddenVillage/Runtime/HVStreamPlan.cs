using System;
using System.Collections.Generic;
namespace HiddenVillage {
 public enum HVTaskKind { Scene,Physics,Instances,Prototype }
 public sealed class HVRequest {
  public string key;
  public int level,model;
  public double priority;
  public HVSite site;
  public HVTile tile;
  public string[] files=Array.Empty<string>();
  public HVTaskKind kind;
  public bool Allowed(Func<string,bool> live,int completed,bool stale){
   return site==null?!stale&&files.Length==completed:site.CanCommit(completed,files.Length,live,stale);
  }
 }
 // The editor inspector, live scheduler and command-line regression use this identical planner.
 public sealed class HVStreamPlan {
  public readonly HVLandmarkAndWaterManager world;
  readonly Dictionary<string,int> last=new Dictionary<string,int>();
  public readonly Dictionary<string,HVRequest> goal=new Dictionary<string,HVRequest>();
  public int physics,nearTerrain,liveCells,herbs;
  public HVStreamPlan(HVLandmarkAndWaterManager w){world=w;}
  public string pilotCell{get;private set;}
  public readonly HashSet<string> pilotTiles=new HashSet<string>(),pilotSites=new HashSet<string>();
  public void Pin(int index,double x,double z){
   pilotCell=HVRules.Key(x,z);pilotTiles.Clear();pilotSites.Clear();
   foreach(var t in world.tiles.Values)if(HVRules.InRing(t.x,t.z,HVRules.Coord(x),HVRules.Coord(z)))pilotTiles.Add(t.key);
   void Add(string key){
    if(!pilotSites.Add(key))return;
    foreach(string dependency in world.sites[key].requires)Add(dependency);
   }
   void Land(string name)=>Add("Landmarks_and_Horizon/"+name);
   void Water(string name)=>Add("Water_Systems/"+name);
   switch(index){
    case 0:case 6:Land("Valley_Aqueduct");Land("Water_Clock");Water("stream_pool");Water("river");break;
    case 1:Land("Archive_and_Tower");Land("Sakura_Avenue");Land("Organ_Bell_Tower");Water("stream_pool");break;
    case 2:Water("stream_pool");Water("travertine");break;
    case 3:Land("Northeast_Ruins_and_Grove");Land("Tree_Frames");Water("waterfall");Water("stream_pool");break;
    case 4:Land("Root_Bridge");Land("Tree_Frames");Water("river");break;
    case 5:Land("Island_Chapel");Water("lake");break;
    default:throw new ArgumentOutOfRangeException(nameof(index));
   }
   HVIO.Check(pilotTiles.Contains(pilotCell),"Pilot outside world");
  }
  public void Reset(){last.Clear();goal.Clear();}
  public void Evaluate(double x,double y,double z,double px,double pz,double fov,Func<string,bool> ready,double staticRadius=285,bool protectBorders=false){
   goal.Clear();physics=nearTerrain=liveCells=herbs=0;
   int cx=HVRules.Coord(px),cz=HVRules.Coord(pz);
   double tileRadius=Math.Min(3200,660*1.08/HVRules.Fov(fov)+16);
   foreach(var s in world.sites.Values){
    if(pilotCell!=null&&!(s.terrain?pilotTiles.Contains(s.key):pilotSites.Contains(s.name)))continue;
    double d=s.water?0:s.Distance(x,y,z);
    int history=last.TryGetValue(s.name,out var old)?old:-1;
    int level=pilotCell!=null||s.water?0:!ready(s.name)?1:HVRules.Near(d,s.mid,s.band,history)?0:1;
    last[s.name]=level;
    if(s.terrain&&level==0)nearTerrain++;
    var set=level==0?s.near:s.terrain&&protectBorders?s.guarded:s.far;
    goal.Add(s.name,new HVRequest{key=s.name,level=level==1&&protectBorders&&s.terrain?2:level,site=s,files=set,
     priority=s.water?20:s.terrain?30+d*.68+(level==0?0:10):44+Math.Min(d,480)*.45});
   }
   foreach(var t in world.tiles.Values){
    if(pilotCell!=null&&!pilotTiles.Contains(t.key))continue;
    double d=HVRules.TileRange(t.x,t.z,x,z);
    if(pilotCell!=null||HVRules.InRing(t.x,t.z,cx,cz)){
     string key="P/"+t.key;physics++;
     goal.Add(key,new HVRequest{kind=HVTaskKind.Physics,key=key,tile=t,priority=HVRules.TileRange(t.x,t.z,px,pz)*.065});
    }
    if(pilotCell!=null||d<=tileRadius){
     string key="I/"+t.key;liveCells++;
     goal.Add(key,new HVRequest{kind=HVTaskKind.Instances,key=key,tile=t,priority=25+d*.51});
    }
    string wk="W/"+t.key;
    if((pilotCell!=null||d<=staticRadius+(ready(wk)?32:0))&&t.world.Length!=0)goal.Add(wk,new HVRequest{key=wk,files=t.world,priority=28+d*.51,tile=t});
    if(t.herb0.Length>0){
     string key="H/"+t.key;int level=HVRules.Herb(d,t.mid,t.end,last.TryGetValue(key,out var age)?age:-1);last[key]=level;
     if(level<2){herbs++;goal.Add(key,new HVRequest{key=key,level=level,tile=t,priority=42+d*.62,files=level==0?t.herb0:t.herb1});}
    }
   }
  }
 }
}
