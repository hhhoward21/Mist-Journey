"""Production format and full read-back gate for frozen B4.4E2 data."""
from hv_common import *
import tempfile,shutil,argparse,time
from hv_contracts import probes,routing
from hv_cells import compile_cells
from hv_pilots import build as pilots
from hv_roundtrip import validate
def check_files(d):
 j=read(d/'Manifest.json')
 check(j.get('generator')=='B4.4E3A' and j.get('schema')==1,'Unknown E3 manifest')
 want={p.relative_to(d).as_posix()for p in d.rglob('*') if p.is_file() and p.name!='Manifest.json' and p.suffix in ('.json','.hvcell')}
 check(set(j['files'])==want and len(want)==203,'missing or unexpected E3 files')
 for name,h in j['files'].items():
  file=d/name
  check(file.is_file()and filehash(file)==h,('corrupt or missing',name))
 return j
def run(root,audit,only):
 a=root.resolve();dest=a/'E3_Binary';v=read(a/'Verification.json')
 check(not any(v[k]for k in ['missing_textures','missing_prototypes','missing_materials','dependency_missing','unresolved_instance_references']),'E2 source check failed')
 check(not any(p.lower()in ('assets','resources','packages')for p in a.parts),'Use external folder')
 if only:
  check_files(dest);print(json.dumps(validate(a,dest),default=lambda o:o.tolist()));return
 old=None
 if dest.exists():
  check((dest/'Manifest.json').is_file() and read(dest/'Manifest.json').get('generator')=='B4.4E3A','E3_Binary exists and is not managed here')
  old=a/('E3_Previous_'+str(time.time_ns()))
 temp=Path(tempfile.mkdtemp(prefix='.compiling_',dir=a))
 try:
  print('1/4  Compiling binary cells',flush=True);b=compile_cells(a,temp)
  print('2/4  Verifying all rows',flush=True);r=validate(a,temp)
  print('3/4  Geometry and material contracts',flush=True);u=routing(a,temp)
  check(u['vertices']==v['measured']['vertices'] and u['triangles']==v['measured']['triangles'],'full assembly totals')
  print('4/4  Replay and seal',flush=True);p=probes(a,temp,audit)
  result=dict(stage='B4.4E-3A',offline='PASS',unityEditor='NOT_RUN',assembly=v,production=b,roundtrip=r,contracts=u,probes=p,pilotSubsets=pilots(a,temp))
  write(temp/'B4_4E3A_Binary_Compile_Audit.json',result)
  files={f.relative_to(temp).as_posix():filehash(f) for f in sorted(temp.rglob('*'))if f.is_file()}
  write(temp/'Manifest.json',dict(generator='B4.4E3A',schema=1,sourceSHA=filehash(a/'E2/Streaming/WorldMatrices.f32'),files=files))
  check_files(temp)
  if old:dest.rename(old)
  try:temp.rename(dest)
  except BaseException:
   if old and not dest.exists():old.rename(dest)
   raise
  if old:print('Previous generated data kept at',old)
  print('PASS:',r['cells'],'cells,',r['instances'],'placements,',u['files'],'meshes')
 finally:
  if temp.exists():shutil.rmtree(temp)
if __name__=='__main__':
 ap=argparse.ArgumentParser();ap.add_argument('folder',type=Path);ap.add_argument('--audit',type=Path,required=True,help='Frozen E2 Prototypes ZIP');ap.add_argument('--verify-only',action='store_true')
 args=ap.parse_args();run(args.folder,args.audit,args.verify_only)
