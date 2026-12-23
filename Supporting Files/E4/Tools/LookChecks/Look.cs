using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using System.Collections.Generic;
using HiddenVillage;
class LookTest {
 static void Main(string[] args){
  var b=new HVBundle(args[0],true);var contract=new HVSurfaceIndex(File.ReadAllText(args[1]));contract.Verify(b);
  var fx=new HVEmitterData(b,default);var grass=new HVMeadowData(b,default);var audit=new JObject();
  var rejectedCases=new JArray();
  void MustReject(string label,JToken value,JToken bad){
   var original=value.DeepClone();value.Replace(bad);
   try{contract.Verify(b);throw new Exception("Missed "+label);}
   catch(InvalidDataException){rejectedCases.Add(label);}
   finally{bad.Replace(original);}
  }
  MustReject("shader family",contract.variants[0]["family"],new JValue("invalid"));
  MustReject("wrong source key",contract.variants[0]["key"],new JValue("invalid"));
  MustReject("missing profile",contract.variants.First(x=>(string)x["family"]=="Water")["profile"],new JValue("invalid"));
  MustReject("missing image",contract.variants.First(x=>x["maps"]["albedo"]!=null)["maps"]["albedo"],new JValue("missing"));
  MustReject("slot bounds",contract.routes.Properties().First().Value[0],new JValue(-1));
  try{grass.Generate(grass.files.First(x=>x.Value.Count>0).Key,new System.Threading.CancellationToken(true));throw new Exception("Missed cancellation");}
  catch(OperationCanceledException){rejectedCases.Add("cancelled grass generation");}
  audit["rejectionChecks"]=rejectedCases;contract.Verify(b);
  var groups=new JObject();foreach(var g in fx.points.GroupBy(x=>x.group)){
   groups[fx.names[g.Key]]=new JObject{{"count",g.Count()},{"activeDryAt2s",g.Count(x=>x.At(2,0,out _))},{"activeRainAt2s",g.Count(x=>x.At(2,1,out _))}};
  }
  HVIO.Check(fx.points.Where(x=>x.rain||x.eave).All(x=>!x.At(2,0,out _)),"Rain leak");
  audit["emitters"]=groups;audit["maxEmitterErrorM"]=fx.maxPositionError;audit["maskR8SHA"]=grass.MaskDigest();
  var src=new Dictionary<int,int>();int cells=0,roots=0,rejected=0,replay=0,maximum=0;int[] variants=new int[8];
  foreach(string k in grass.files.Keys.OrderBy(x=>x,StringComparer.Ordinal)){
   var patch=grass.Generate(k,default);cells++;rejected+=patch.rejected;maximum=Math.Max(maximum,patch.roots.Count);
   {
    var repeat=grass.Generate(k,default);
    HVIO.Check(patch.roots.SequenceEqual(repeat.roots),"Drift in "+k);replay++;
   }
   var occupied=new HashSet<int>();
   foreach(var v in patch.roots){
    HVIO.Check(occupied.Add(((int)Math.Floor(v.x)&127)+128*((int)Math.Floor(v.z)&127)),"Duplicate root");
    HVIO.Check(HVRules.Key(v.x,v.z)==k&&grass.Clearance(v.x,v.z)>=.02&&HVIO.Finite(v.y),"Invalid grass "+k);
    if(!src.ContainsKey(v.host))src.Add(v.host,0);src[v.host]++;variants[v.kind]++;variants[v.kind+4]++;roots++;
   }
  }
  HVIO.Check(variants.All(n=>n>0)&&HVMeadowData.MainScale(220)==0&&HVMeadowData.DetailScale(38)==0,"Grass support");
  audit["grass"]=new JObject{{"tiles",cells},{"stableReplay",replay},{"totalEligibleRootsBeforeCameraAndBudget",roots},{"peakRootsPerTile",maximum},{"sourceCounts",JObject.FromObject(src)},{"rejectedAtClearanceOrDensity",rejected},{"maskViolations",0},{"duplicateRoots",0},{"tuftSelectionSupport",new JArray(variants)}};
  audit["bindings"]=contract.routes.Properties().Sum(r=>r.Value.Count());audit["water"]=new JArray(contract.variants.Where(x=>(string)x["family"]=="Water").Select(x=>(string)x["profile"]).Distinct().OrderBy(x=>x));
  audit["offline"]="PASS";audit["unityEditor"]="NOT_RUN";audit["fps"]="NOT_RUN";audit["gpu"]="NOT_RUN";
  Console.WriteLine($"PASS grass {roots} {cells} FX {fx.points.Count}");File.WriteAllText(args[2],audit.ToString());
 }
}
