using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Newtonsoft.Json.Linq;
namespace HiddenVillage {
 public static class HVTreeRules {
  public const string ConfigName="Tree_Species_User_Overrides.json";
  public static string Folder(string root)=>Path.Combine(Path.GetDirectoryName(Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar)),"HV_UserTrees");
  public static bool Whole(string role)=>role=="TREE_SLOT"||role=="CHERRY_TREE";
  public sealed class Choice {
   public string name;public bool original;public double end;
   public HVTreeGlb[] trees=new HVTreeGlb[3];
   public double[] scales=new double[3],offsets=new double[3];
  }
  public sealed class Slot {
   public uint seed;public double total;public Choice[] options;
   public int Select(uint pointSeed){
    uint u=Mix(seed,pointSeed);double x=(u+.5)*(total/4294967296d);
    for(int i=0;i<options.Length;i++)if(x<options[i].end)return i;
    return options.Length-1;
   }
  }
  public sealed class Plan {
   public readonly Dictionary<string,Slot> slots=new Dictionary<string,Slot>(StringComparer.Ordinal);
   public readonly Dictionary<string,HVTreeGlb> trees=new Dictionary<string,HVTreeGlb>(StringComparer.Ordinal);
   public string digest;public long estimate;
  }
  // HVC3 seed = little-endian low 32 bits of SHA256(UTF8(hostId + "/" + sourcePoint)).
  public static uint Mix(uint seed,uint source){
   unchecked{uint x=source^(seed*0x9e3779b9u);x^=x>>16;x*=0x7feb352du;x^=x>>15;x*=0x846ca68bu;return x^(x>>16);}
  }
  public static JObject Slots(HVBundle b){
   var slots=(JObject)HVIO.Json(Path.Combine(b.root,"E2/Config/Tree_Species_Swap_Map.json"))["slots"];
   var roles=(JObject)b.handoff["swapRoles"];int count=0;
   foreach(var p in slots.Properties()){
    var v=p.Value;var h=roles[p.Name];
    HVIO.Check(h!=null&&JToken.DeepEquals(h["models"],v["models"])&&(double)h["heightM"]==(double)v["heightM"]&&(double)h["baseY"]==(double)v["baseY"],"Tree slot mismatch "+p.Name);
    if(Whole((string)h["role"]))count++;
   }
   foreach(var f in b.table["families"]){
    string k=(string)f["swapSlot"];if(k==null)continue;
    HVIO.Check((string)f["category"]=="Tree"&&JToken.DeepEquals(f["LOD"],slots[k]["models"]),"Family mapping "+k);
   }
   HVIO.Check(slots.Count==98&&count==67,"Unknown swap map");return slots;
  }
  public static JObject Parse(string json)=>JObject.Parse(json,new JsonLoadSettings{DuplicatePropertyNameHandling=DuplicatePropertyNameHandling.Error});
  static double Number(JToken value,double fallback){
   if(value==null)return fallback;
   HVIO.Check(value.Type==JTokenType.Integer||value.Type==JTokenType.Float,"Use numeric values");
   double x=(double)value;HVIO.Check(x>0&&x<=1000000,"Value must be positive and finite");return x;
  }
  public static void Fit(double height,double baseY,double newHeight,double newBaseY,double multiplier,out double s,out double y){
   s=height/newHeight*multiplier;y=baseY-newBaseY*s;
   HVIO.Check(newHeight>1e-5&&s>0&&HVIO.Finite((float)s)&&HVIO.Finite((float)y)&&Math.Abs((float)newBaseY*(float)s+(float)y-baseY)<.0005,"Unsafe height or anchor precision");
  }
  static string ModelFile(string dir,string path){
   HVIO.Check(path!=null&&path.EndsWith(".glb",StringComparison.OrdinalIgnoreCase),"Need all three GLB paths");
   string rel=path.Replace('\\','/');
   HVIO.Check(!rel.Split('/').Any(s=>s==""||s=="."||s==".."),"Use a relative model path");
   string file=HVIO.PathIn(dir,rel);
   string p=dir;
   foreach(string segment in rel.Split('/')){
    p=Path.Combine(p,segment);
    HVIO.Check((File.GetAttributes(p)&FileAttributes.ReparsePoint)==0,"No symbolic links inside the tree directory");
   }
   return file;
  }
  public static Plan Build(HVBundle b,string folder,string json,CancellationToken ct){
   var table=Slots(b);var doc=Parse(json);var plan=new Plan();
   HVIO.Check((int?)doc["schema"]==1&&doc["slots"] is JObject&&doc.Properties().All(p=>p.Name=="schema"||p.Name=="slots"),"Expected override schema 1 and slots");
   var hashes=new List<string>{json};
   foreach(var prop in ((JObject)doc["slots"]).Properties()){
    ct.ThrowIfCancellationRequested();
    string k=prop.Name;var src=table[k];var v=(JObject)prop.Value;
    HVIO.Check(src!=null&&Whole((string)b.handoff["swapRoles"][k]["role"]),"Protected or unknown slot "+k);
    HVIO.Check(v.Properties().All(q=>q.Name=="choices"||q.Name=="heightScale"),"Unknown option in "+k);
    var options=(JArray)v["choices"];var slot=new Slot{seed=(uint)src["seed"]};
    double inherited=Number(v["heightScale"],Number(src["heightScale"],1));
    HVIO.Check(options!=null&&options.Count>0&&options.Count<=32,"Expected 1 to 32 choices");
    var keys=new HashSet<string>(StringComparer.Ordinal);var choices=new List<Choice>();
    foreach(JObject row in options){
     string name=(string)row["key"];
     HVIO.Check(!string.IsNullOrWhiteSpace(name)&&keys.Add(name),"Missing or repeated choice key in "+k);
     var a=new Choice{name=name,original=name=="original"};
     HVIO.Check(row.Properties().All(p=>p.Name=="key"||p.Name=="weight"||!a.original&&new[]{"L0","L1","L2","heightScale"}.Contains(p.Name)),"Unexpected fields in "+k+"/"+name);
     double multiplier=Number(row["heightScale"],inherited);slot.total+=Number(row["weight"],1);a.end=slot.total;
     if(!a.original)for(int level=0;level<3;level++){
      ct.ThrowIfCancellationRequested();string file=ModelFile(folder,(string)row["L"+level]);
      if(!plan.trees.TryGetValue(file,out var model)){
       model=HVTreeGlb.Read(file,ct);plan.estimate+=model.cost;
       HVIO.Check(plan.estimate<=256L*1024*1024,"Combined tree budget exceeded");
       plan.trees.Add(file,model);hashes.Add(model.hash);
      }
      a.trees[level]=model;
      Fit((double)src["heightM"],(double)src["baseY"],model.Height,model.min[1],multiplier,out a.scales[level],out a.offsets[level]);
     }
     choices.Add(a);
    }
    slot.options=choices.ToArray();plan.slots.Add(k,slot);
   }
   plan.digest=HVIO.Hash(System.Text.Encoding.UTF8.GetBytes(string.Join("\n",hashes)));return plan;
  }
  public sealed class Binding {
   public HVFamily[] families;
   public readonly List<(Choice choice,int level)> external=new List<(Choice,int)>();
   public Binding(HVBundle b,Plan plan){
    var rows=b.table["families"];families=rows.Select(x=>new HVFamily(x)).ToArray();
    for(int i=0;i<families.Length;i++){
     string k=(string)rows[i]["swapSlot"];if(k==null||!plan.slots.TryGetValue(k,out var slot))continue;
     var f=families[i];Union(f,slot);
     var keys=new int[slot.options.Length,3];
     for(int j=0;j<slot.options.Length;j++)for(int l=0;l<3;l++){
      var opt=slot.options[j];
      if(opt.original)keys[j,l]=f.ids[l];
      else{external.Add((opt,l));keys[j,l]=-external.Count;}
     }
     f.renderKey=(seed,l)=>keys[slot.Select(seed),l];
    }
   }
  }
  public static void Union(HVFamily f,Slot slot){
   for(int j=0;j<3;j++){
    double lo=f.centre[j]-f.extent[j],hi=f.centre[j]+f.extent[j];
    foreach(var opt in slot.options)if(!opt.original)for(int l=0;l<3;l++){
     double y=j==1?opt.offsets[l]:0;
     lo=Math.Min(lo,opt.trees[l].min[j]*opt.scales[l]+y);hi=Math.Max(hi,opt.trees[l].max[j]*opt.scales[l]+y);
    }
    f.centre[j]=(hi+lo)*.5;f.extent[j]=(hi-lo)*.5;
   }
  }
 }
}
