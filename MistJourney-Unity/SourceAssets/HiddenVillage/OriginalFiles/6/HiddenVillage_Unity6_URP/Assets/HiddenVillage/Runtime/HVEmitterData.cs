using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using Newtonsoft.Json.Linq;
namespace HiddenVillage {
 public sealed class HVEmitterData {
  public struct Sample {
   public int group;public bool rain,eave;public float x,y,z,vx,vy,vz,gx,gy,gz,rx,ry,rz,rate,phase,span,density;
   public bool At(float time,float amount,out float u){
    float cycles=time*rate+phase;u=cycles-(float)Math.Floor(cycles);
    if((rain||eave)&&(amount<=0||density>amount))return false;
    return u<=span;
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
     var q=new Sample{group=group,rain=pair.Name=="Rain_Field",eave=pair.Name=="AW_EaveDrops",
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
