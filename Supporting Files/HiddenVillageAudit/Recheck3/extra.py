from pathlib import Path
import sys,struct,collections,csv,re,hashlib,zipfile,datetime,json
sys.path.insert(0,str(Path.cwd()/'UnityMCP/SourceAssets/HiddenVillage'))
from CheckVillageInventory import *
a=Path(__file__).resolve().parent
def read(n):
 with (a/n).open(encoding='utf-8-sig',newline='')as h:return list(csv.reader(h))[1:]
def write(n,head,rows):
 rows=list(rows)
 with (a/n).open('w',encoding='utf-8-sig',newline='')as h:
    w=csv.writer(h);w.writerow(head);w.writerows(rows)
 assert len(read(n))==len(rows)
p=(source/'Tests/Exercise.cs').read_text(encoding='utf-8-sig').replace('x,z,60d','x,z,41d')
p=p.replace('tx.Evaluate(0,1,1);','''tx.Evaluate(0,(float)env["controls"]["AW_Rain"],(float)env["controls"]["AW_Wetness"]);
  Console.WriteLine($"Default Film={tx.Film} Pools={tx.Pools} Eaves={tx.Eaves} Air={tx.AirRemaining}");
  tx.Evaluate(0,1,1);''')
p=p.replace('int decoded=0;', '''var thresholds=new JArray();var reachable=new HashSet<string>();
  for(int k=0;k<w.families.Length;k++){
   var fam=w.families[k];var levels=new HashSet<int>();
   for(int j=0;j<=8000;j++){
    int l=fam.Level(j*.1,HVRules.Fov(41),-1,true);
    if(l==3)continue;
    levels.Add(l);
   }
   foreach(int l in levels)foreach(string f in w.paths[fam.ids[l]])reachable.Add(f);
   thresholds.Add(new JArray(levels.OrderBy(x=>x)));
  }
  foreach(var tuft in meadow.models)foreach(var part in tuft)reachable.Add(part);
  Console.WriteLine($"Reachable model paths {reachable.Count} / {models.Count} under LOD rules, FOV 41");
  File.WriteAllText(Path.Combine(outDir,"Lod.json"),new JObject{{"levels",thresholds},{"paths",new JArray(reachable.OrderBy(x=>x))}}.ToString());
  var trimmed=new System.Collections.Concurrent.ConcurrentBag<string>();int decoded=0;''')
p=p.replace('bundle.Model(f.Name);Interlocked.Increment(ref decoded);','''var geo=bundle.Model(f.Name);
   var prior=geo.draws.Select(d=>d.indices.Length).ToArray();
   geo.FitShore((string)bundle.route[f.Name]["source"]);
   for(int j=0;j<prior.Length;j++){
    var dr=geo.draws[j];
    if(prior[j]!=dr.indices.Length||dr.indices.Length==0)trimmed.Add(f.Name+";"+j+";"+dr.material+";"+(prior[j]/3)+";"+dr.indices.Length/3);
   }
   Interlocked.Increment(ref decoded);''')
p=p.replace('Check(decoded==4179','File.WriteAllLines(Path.Combine(outDir,"shore.txt"),trimmed.OrderBy(x=>x));Check(decoded==4179')
(a/'Exercise.cs').write_text(p,encoding='utf8')

