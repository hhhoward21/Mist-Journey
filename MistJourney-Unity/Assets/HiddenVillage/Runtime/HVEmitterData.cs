using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using Newtonsoft.Json.Linq;
namespace HiddenVillage {
 public sealed class HVEmitterData {
  // All eight E2 geometry-node emitters use these three icosphere subdivisions.
  public static int Lod(float squaredDistance)=>squaredDistance<8*8?2:squaredDistance<30*30?1:0;
  public static (float[] positions,int[] triangles) Shape(int level){
   HVIO.Check(level>=0&&level<=2,"Unknown droplet subdivision");
   double phi=(1+Math.Sqrt(5))/2;
   var xyz=new List<float>();
   int Point(double x,double y,double z){
    double inverse=1/Math.Sqrt(x*x+y*y+z*z);int id=xyz.Count/3;
    xyz.Add((float)(x*inverse));xyz.Add((float)(y*inverse));xyz.Add((float)(z*inverse));return id;
   }
   Point(-1,phi,0);Point(1,phi,0);Point(-1,-phi,0);Point(1,-phi,0);
   Point(0,-1,phi);Point(0,1,phi);Point(0,-1,-phi);Point(0,1,-phi);
   Point(phi,0,-1);Point(phi,0,1);Point(-phi,0,-1);Point(-phi,0,1);
   int[] triangles={0,11,5,0,5,1,0,1,7,0,7,10,0,10,11,1,5,9,5,11,4,11,10,2,10,7,6,7,1,8,
                    3,9,4,3,4,2,3,2,6,3,6,8,3,8,9,4,9,5,2,4,11,6,2,10,8,6,7,9,8,1};
   for(int i=0;i<level;i++){
    var edges=new Dictionary<int,int>();
    int Mid(int a,int b){
     int key=(Math.Min(a,b)<<16)|Math.Max(a,b);
     if(edges.TryGetValue(key,out var idx))return idx;
     a*=3;b*=3;
     return edges[key]=Point(xyz[a]+xyz[b],xyz[a+1]+xyz[b+1],xyz[a+2]+xyz[b+2]);
    }
    var fine=new List<int>(4*triangles.Length);
    void Tri(int a,int b,int c){fine.Add(a);fine.Add(b);fine.Add(c);}
    for(int j=0;j<triangles.Length;j+=3){
     int a=triangles[j],b=triangles[j+1],c=triangles[j+2],ab=Mid(a,b),bc=Mid(b,c),ca=Mid(c,a);
     Tri(a,ab,ca);Tri(b,bc,ab);Tri(c,ca,bc);Tri(ab,bc,ca);
    }
    triangles=fine.ToArray();
   }
   return (xyz.ToArray(),triangles);
  }
  public struct Sample {
   public int group,index;public bool rain,eave;public float x,y,z,vx,vy,vz,gx,gy,gz,rx,ry,rz,rate,phase,span,density;
   public bool At(float time,float amount,out float u){
    float cycles=time*rate+phase;u=cycles-(float)Math.Floor(cycles);
    if((rain||eave)&&amount<=0||span<=0||u>=span)return false;
    u/=span;return true;
   }
  }
  public readonly List<Sample> points=new List<Sample>();
  public readonly List<string> names=new List<string>();
  public double maxPositionError;
  public HVEmitterData(HVBundle b,CancellationToken token){
   var fx=HVIO.Json(Path.Combine(b.root,"E2/Streaming/Dynamic_FX_Emitters.json"));
   foreach(var pair in ((JObject)fx["emitters"]).Properties()){
    var src=pair.Value;var pos=src["positionsUnity"];var a=src["pointsLocalBlender"];var w=src["worldUnity"];
    int group=names.Count;names.Add(pair.Name);
    foreach(var col in ((JObject)a).Properties())HVIO.Check(col.Value.Count()==pos.Count(),"Emitter column mismatch");
    var mat=w.SelectMany(row=>row.Values<double>()).ToArray();
    for(int i=0;i<pos.Count();i++){
     if((i&255)==0)token.ThrowIfCancellationRequested();
     double V(string k,int r,bool radius=false){
      int j=r*4;var v=a[k][i];double x=-(double)v[0],y=(double)v[2],z=-(double)v[1];
      return radius?Math.Sqrt(Math.Pow(x*mat[j],2)+Math.Pow(y*mat[j+1],2)+Math.Pow(z*mat[j+2],2)):x*mat[j]+y*mat[j+1]+z*mat[j+2];
     }
     for(int r=0;r<3;r++)maxPositionError=Math.Max(maxPositionError,Math.Abs(V("position",r)+mat[4*r+3]-(double)pos[i][r]));
     var q=new Sample{group=group,index=i,rain=pair.Name=="Rain_Field",eave=pair.Name=="AW_EaveDrops",
      x=(float)pos[i][0],y=(float)pos[i][1],z=(float)pos[i][2],rate=(float)a["rate"][i][0],phase=(float)a["phase"][i][0],span=(float)a["span"][i][0],
      density=a["density"]==null?(i+.5f)/pos.Count():(float)a["density"][i][0],
      vx=(float)V("motion",0),vy=(float)V("motion",1),vz=(float)V("motion",2),gx=(float)V("gravity",0),gy=(float)V("gravity",1),gz=(float)V("gravity",2),
      rx=(float)V("radius",0,true),ry=(float)V("radius",1,true),rz=(float)V("radius",2,true)};
     HVIO.Check(HVIO.Finite(q.x+q.y+q.z+q.rx+q.ry+q.rz+q.vx+q.vy+q.vz+q.gx+q.gy+q.gz+q.phase+q.rate+q.span+q.density)&&q.span>=0,"Bad emitter");
     points.Add(q);
    }
   }
   HVIO.Check(points.Count==9833&&names.Count==8&&maxPositionError<.0005,"Emitter source drift "+maxPositionError);
  }
 }
}
