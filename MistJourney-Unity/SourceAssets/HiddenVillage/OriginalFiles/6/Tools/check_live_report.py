"""Review completeness of a real local E-4 report. Does not classify performance or traversal as passing."""
import sys,json
from pathlib import Path
def check(r):
 problems=[]
 def need(ok,msg):
  if not ok:problems.append(msg)
 need(r.get("status")=="COMPLETED","incomplete or cancelled")
 need(r.get("tool")=="B4.4E-3D" and r.get("version")=="B4.4E-4","version")
 need(len(r.get("fixed",[]))==7 and len(set(q.get("location") for q in r.get("fixed",[])))==7,"station repetitions")
 for q in r.get("fixed",[]):
  need(q.get("status")=="MEASURED" and q.get("frames",0)>=r.get("sampleFrames",120) and (q.get("fps")or 0)>0,"missing fixed samples")
 need(sorted(q.get("index",-1) for q in r.get("historical",[]))==[5197,5240,11052,11053,11169,11195],"historical IDs")
 for q in r.get("historical",[]):need(isinstance(q.get("foot"),bool)and isinstance(q.get("centre"),bool),"historical test incomplete")
 need(r.get("loadFailures")==0,"asset load failures")
 need(r.get("overrideSHA")==r.get("endOverride"),"tree configuration changed")
 if r.get("full"):
  probe=json.loads((Path(__file__).resolve().parents[1]/'Validation/Contracts/E4_Regression_Probes.json').read_bytes())
  groups=r.get("groups",{})
  for k,t in probe['routes'].items():need(groups.get(k,{}).get("examined")==t["count"],k)
  for i in range(128):need(groups.get("Door/"+str(i),{}).get("examined")==9,"door "+str(i))
  need(r.get("physicsCoverageComplete")==True,"missing physics")
  need(sum(q.get('frames',0)for q in r.get('travelByCell',{}).values())==30146,"moving samples")
 return dict(coverageProblems=problems,full=r.get("full"),reviewWarnings=r.get('issues',[]),probeExceptions=len(r.get("probeExceptions",[])),manualReviewRequired=True)
if __name__=='__main__':
 r=check(json.loads(Path(sys.argv[1]).read_bytes()));print(json.dumps(r,ensure_ascii=False,indent=2));sys.exit(bool(r['coverageProblems']))
