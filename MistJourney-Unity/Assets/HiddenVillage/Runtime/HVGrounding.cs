using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace HiddenVillage {
 // Keep the immutable E1/E2 source transforms for collision and selection. Compute
 // placement from the actual lowest vertex of each rotated scan, once per load.
 sealed class HVGrounding {
  readonly Dictionary<int,Matrix4x4[]> placements=new();
  readonly HashSet<int> excluded=new();
  readonly Dictionary<string,List<Contact>> queries=new();
  readonly List<Rock> rocks=new();
  sealed class Contact { public Vector3 at;public float height=float.NegativeInfinity; }
  sealed class Rock {
   public Matrix4x4[] poses;
   public int row;
   public Contact centre;
   public Contact[] feet=new Contact[3];
  }
  sealed class Totals {
   public int count,adjusted,removed,floating;
   public float min=float.PositiveInfinity,max=float.NegativeInfinity;
   public void Count(bool keep,float low,float high){
    count++;
    if(!keep){removed++;return;}
    adjusted++;
    if(low<-.2f)floating++;
    min=Mathf.Min(min,low);max=Mathf.Max(max,high);
   }
   public override string ToString()=>$"total={count} corrected={adjusted} rejected={removed} remainingOver20cm={floating} embed={min:F4}..{max:F4}m";
  }
  readonly Totals all=new(),canyon=new();
  int herbs,inlet;
  public string Report=>$"World {all}\nCanyon {canyon}\nSubmerged terrestrial plants excluded={herbs}, inlet={inlet}";
  public Matrix4x4 Pose(int row,int lod)=>placements[row][lod];
  public void Filter(HVCellReader cell){
   for(int j=0;j<cell.records.Length;j++)if(excluded.Contains(cell.records[j].matrixRow))
    (cell.excluded??=new bool[cell.records.Length])[j]=true;
  }
  Contact Point(Vector3 at){
   var c=new Contact{at=at};
   string key=HVRules.Key(at.x,at.z);
   if(!queries.TryGetValue(key,out var list))queries.Add(key,list=new List<Contact>());
   list.Add(c);return c;
  }
  static int Bin(float n)=>Mathf.FloorToInt(n*.25f);
  // Vertical barycentric intersections against the same decoded triangles as HVPhysicsPlan.
  static void Project(HVLandmarkAndWaterManager world,string key,List<Contact> probes,CancellationToken stop){
   if(!world.tiles.TryGetValue(key,out var tile))return;
   var bins=new Dictionary<(int,int),List<Contact>>();
   foreach(var p in probes){
    var bin=(Bin(p.at.x),Bin(p.at.z));
    if(!bins.TryGetValue(bin,out var set))bins.Add(bin,set=new List<Contact>());
    set.Add(p);
   }
   foreach(string path in tile.physics){
    string id=(string)world.bundle.route[path]["source"];
    if(id=="O1108"||id=="O1398")continue;
    var g=world.bundle.Model(path,stop);
    g.FitShore(id);
    var xyz=g.attributes["POSITION"].data;
    Vector3 V(int i)=>new Vector3(xyz[3*i]+g.translation[0],xyz[3*i+1]+g.translation[1],xyz[3*i+2]+g.translation[2]);
    foreach(var d in g.draws){
     var t=d.indices;
     for(int k=0;k<t.Length;k+=3){
      var a=V(t[k]);var b=V(t[k+1]);var c=V(t[k+2]);
      var u=b-a;var v=c-a;var n=Vector3.Cross(u,v);
      if(n.y<=0||n.y*n.y<.52f*n.sqrMagnitude)continue; // Only upward supports up to 44 degrees.
      var lo=Vector3.Min(a,Vector3.Min(b,c));var hi=Vector3.Max(a,Vector3.Max(b,c));
      for(int x=Bin(lo.x);x<=Bin(hi.x);x++)for(int z=Bin(lo.z);z<=Bin(hi.z);z++){
       if(!bins.TryGetValue((x,z),out var list))continue;
       foreach(var p in list){
        var w=p.at-a;
        float s=(w.z*v.x-w.x*v.z)/n.y,r=(w.x*u.z-w.z*u.x)/n.y;
        if(s<-.00001f||r<-.00001f||s+r>1.00001f)continue;
        float y=a.y+s*u.y+r*v.y;
        if(y<=p.at.y+.62f&&y>p.height)p.height=y;
       }
      }
     }
    }
   }
  }
  public Task Prepare(HVLandmarkAndWaterManager world,HVWaterVolume water,CancellationToken stop){
   var scans=new Dictionary<string,Vector3[]>();
   foreach(var mesh in Resources.LoadAll<Mesh>("Stonework/Scans"))
    scans[mesh.name=="Scans"?"A010":mesh.name]=mesh.vertices;
   var beds=HVStonework.Beds();
   return Task.Run(()=>{
    Matrix4x4[] Plan(string id,int row,Vector3 centre,Vector3 size,uint seed){
     float Rand(){seed^=seed<<13;seed^=seed>>17;seed^=seed<<5;return (seed&0xffff)/65536f;}
     seed^=(uint)(centre.x*7919)^(uint)(centre.z*9277)^0x85ebca6bu;
     var rotation=Quaternion.Euler(7*Rand()-3.5f,360*Rand(),7*Rand()-3.5f);
     var span=Vector3.Scale(size,new Vector3(.82f+.4f*Rand(),.82f+.4f*Rand(),.82f+.4f*Rand()));
     var tr=Matrix4x4.TRS(centre,rotation,span);
     var record=new Rock{row=row,poses=new Matrix4x4[3],centre=Point(centre)};
     for(int k=0;k<3;k++){
      var vertices=scans[id+k];
      float bottom=float.PositiveInfinity;Vector3 sole=default;
      foreach(var v in vertices){
       float h=tr.m10*v.x+tr.m11*v.y+tr.m12*v.z;
       if(h<bottom){bottom=h;sole=v;}
      }
      record.feet[k]=Point(tr.MultiplyPoint3x4(sole));
      record.poses[k]=tr;
     }
     rocks.Add(record);
     return record.poses;
    }
    foreach(var b in beds){
     b.poses=new Matrix4x4[b.rocks.Length][];
     for(int j=0;j<b.rocks.Length;j++)b.poses[j]=Plan(HVStonework.PebbleName(j),-1,b.rocks[j].center,b.rocks[j].size,(uint)j);
    }
    foreach(var tile in world.tiles.Values){
     stop.ThrowIfCancellationRequested();
     var cell=world.bundle.Cell(tile.key);var a=cell.matrices;
     for(int j=0;j<cell.records.Length;j++){
      var row=cell.records[j];var f=world.families[row.family];int p=j*12;
      if(f.terrestrial&&water!=null){
       // The transform is the centre for laurel, the base for most B3 plants.
       var pivot=new Vector3(a[p+3],a[p+7],a[p+11]);
       var root=pivot+new Vector3(a[p+1],a[p+5],a[p+9])*(float)(f.centre[1]-f.extent[1]);
       if(water.Drowned(root)){
        excluded.Add(row.matrixRow);herbs++;
        if((root-new Vector3(-595,-5,515)).sqrMagnitude<95*95)inlet++;
       }
      }
      if(f.stone==null)continue;
      Vector3 Axis(int i)=>new Vector3(a[p+i],a[p+4+i],a[p+8+i]);
      var c=Axis(3);var span=Vector3.zero;
      for(int h=0;h<3;h++){var axis=Axis(h);c+=axis*(float)f.centre[h];span[h]=2*axis.magnitude*(float)f.extent[h];}
      placements.Add(row.matrixRow,Plan(f.stone,row.matrixRow,c,span,row.seed));
     }
    }
    Parallel.ForEach(queries,new ParallelOptions{CancellationToken=stop,MaxDegreeOfParallelism=3},pair=>Project(world,pair.Key,pair.Value,stop));
    foreach(var r in rocks){
     var loc=r.centre.at;float lo=float.PositiveInfinity,hi=float.NegativeInfinity;
     bool keep=r.feet[0].at.y-r.centre.height<=2.5f;
     for(int j=0;j<3&&keep;j++){
      var foot=r.feet[j];float gap=foot.at.y-foot.height;
      if(gap>2.5f||Mathf.Abs(foot.height-r.centre.height)>1.8f){keep=false;break;}
      r.poses[j].m13-=gap+.115f;
      float embed=foot.height-(foot.at.y+r.poses[j].m13-loc.y);
      lo=Mathf.Min(lo,embed);hi=Mathf.Max(hi,embed);
     }
     if(!keep){
      if(r.row>=0)excluded.Add(r.row);
      System.Array.Clear(r.poses,0,3);
     }
     all.Count(keep,lo,hi);
     if(Dry(loc))canyon.Count(keep,lo,hi);
    }
    queries.Clear();rocks.Clear();
   },stop);
  }
  public static bool Dry(Vector3 p)=>p.y< -80||p.z< -512&&p.z>= -640&&p.x>384&&p.x<=512;
 }
}
