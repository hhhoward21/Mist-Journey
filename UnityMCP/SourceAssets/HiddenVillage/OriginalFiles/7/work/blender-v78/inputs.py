from pathlib import Path
import zipfile,json,hashlib,sys,shutil
r=Path.cwd();t=r/'test';t.mkdir(exist_ok=True);dst=r/'base';out=r/'E';out.mkdir(exist_ok=True)
def sha(p):
 with p.open('rb') as f:return hashlib.file_digest(f,'sha256').hexdigest()
def locate(s):
 return next(p for folder in ['upload','inputs','.']for p in (r/folder).glob('*'+s))
zc=locate('B4.4B_Nature_Lib_C.zip');za=locate('B4.4B_Scene_Light.zip');zb=locate('B4.4A_Shared_Libs.zip')
with zipfile.ZipFile(za)as z:
 a=json.loads(z.read('Validation/B4_4B_Plant_Provenance_Audit.json'))
 if not (dst/'Hidden_Village_Scene_Light.blend').exists():z.extractall(dst)
s={}
for p in [za,zb,zc]:
 s[p.name]=dict(sha256=sha(p),bytes=p.stat().st_size);print(p,s[p.name],flush=True)
 if p==za:continue
 k='B'if p==zb else 'C';records=a[k+'_files']
 assert p.stat().st_size==a['packages'][k]['bytes']
 if k=='B':assert sha(p)==a['packages']['B']['sha256']
 with zipfile.ZipFile(p)as z:
  assert set(z.namelist())==set(records)
  for n,meta in records.items():
   file=dst/n
   if not file.is_file():z.extract(n,dst)
   assert sha(file)==meta['sha256'],n
   file.chmod(0o444)
   d=out/n;d.parent.mkdir(parents=True,exist_ok=True)
   if not d.exists():shutil.copy2(file,d)
   assert sha(d)==meta['sha256']
assert len(list((out/'textures').glob('*')))==140
s['master']=sha(dst/'Hidden_Village_Scene_Light.blend')
(t/'inputs.json').write_text(json.dumps(s,indent=1))
for d in ['Validation/Views','work/blender-v78']:(out/d).mkdir(exist_ok=True,parents=True)
print('All frozen dependencies verified')
a4=json.loads((dst/'Validation/data/B4_4A_Slim_Audit.json').read_text())['weather']
for key,val in [('images',{}),('clean',{'collider':a4['colliderBackupVerified']}),('weather',a4['objects'])]:
 (t/(key+'.json')).write_text(json.dumps(val))
