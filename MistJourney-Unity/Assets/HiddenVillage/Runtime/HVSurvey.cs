using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
namespace HiddenVillage {
 // Optical positions, including eye height. Global sample IDs are zero-based.
 public sealed class HVSurvey {
  public sealed class Row {
   public string name;public int index,local;public double[] p;
   public string Tile=>HVRules.Key((float)p[0],(float)p[2]);
  }
  public readonly List<Row> routes=new List<Row>(),doors=new List<Row>(),edges=new List<Row>();
  public readonly Dictionary<int,JToken> legacy=new Dictionary<int,JToken>();
  public readonly List<Shot> views=new List<Shot>();
  public sealed class Shot {
   public string label;public double[] eye,target;
  }
  static double[] Vec(JToken p){
   var v=p.Values<double>().ToArray();HVIO.Check(v.Length==3&&v.All(x=>Math.Abs(x)<100000),"Invalid point");return v;
  }
  public static double Distance(double[] a,double[] b){
   double x=a[0]-b[0],y=a[1]-b[1],z=a[2]-b[2];return Math.Sqrt(x*x+y*y+z*z);
  }
  public static List<Shot> Views(HVBundle b,JObject fx){
   var list=new List<Shot>();
   foreach(var p in HVIO.Json(Path.Combine(b.root,"E3_Binary","Diagnostic_Slices.json"))["pilots"])
    list.Add(new Shot{label=(string)p["name"],eye=Vec(p["eye"]),target=Vec(p["target"])});
   var m=fx["worldControls"]["b4-04-waterclock-observatory"]["unityMatrix"];
   var eye=new double[3];var target=new double[3];
   for(int j=0;j<3;j++){eye[j]=(double)m[j][3];target[j]=eye[j]-(double)m[j][1]*25;}
   list.Add(new Shot{label="A2 水運儀象台",eye=eye,target=target});return list;
  }
  public HVSurvey(HVBundle b){
   var spec=HVIO.Json(Path.Combine(b.root,"E3_Binary","E4_Regression_Probes.json"));
   var fx=HVIO.Json(Path.Combine(b.root,"E2","Streaming","Dynamic_FX_Emitters.json"));
   views=Views(b,fx);int raw=0;
   HVIO.Check((int)spec["globalIndexBase"]==0&&(double)spec["stepLimitM"]==.18,"Wrong sample scheme");
   foreach(var key in spec["order"].Values<string>()){
    var rows=fx["routesUnity"][key].Select(Vec).ToArray();raw+=rows.Length;
    var dist=new double[rows.Length];for(int i=1;i<rows.Length;i++)dist[i]=dist[i-1]+Distance(rows[i-1],rows[i]);
    double total=dist[rows.Length-1];int last=(int)Math.Ceiling(total/.18);
    var r=spec["routes"][key];HVIO.Check(last>0&&last+1==(int)r["count"]&&routes.Count==(int)r["offset"],"Resample drift "+key);
    int seg=0;for(int j=0;j<=last;j++){
     double s=j==last?total:total/last*j;
     while(seg+2<rows.Length&&dist[seg+1]<=s)seg++;
     double u=s==total?1:(s-dist[seg])/(dist[seg+1]-dist[seg]);var point=new double[3];
     for(int k=0;k<3;k++)point[k]=rows[seg][k]+(rows[seg+1][k]-rows[seg][k])*u;
     routes.Add(new Row{p=point,name=key,local=j,index=routes.Count});
    }
   }
   foreach(var e in spec["eyePoints"]){
    int id=(int)e["point"];var q=routes[id];legacy.Add(id,e);edges.Add(q);
    HVIO.Check(q.name==(string)e["route"]&&q.local==(int)e["routeSample"]&&Distance(q.p,Vec(e["xyz"]))<1e-6,"Bad shoreline probe "+id);
   }
   int door=0;foreach(var group in spec["doorSamplesUnity"]){
    int j=0;foreach(var point in group)doors.Add(new Row{p=Vec(point),name="Door/"+door,local=j++,index=doors.Count});
    HVIO.Check(j==9,"Door count");door++;
   }
   HVIO.Check(door==128&&views.Count==7&&spec["order"].Count()==44&&raw==22878&&routes.Count==28994&&legacy.Keys.OrderBy(x=>x).SequenceEqual(new[]{5197,5240,11052,11053,11169,11195}),"Survey mismatch");
  }
 }
}
