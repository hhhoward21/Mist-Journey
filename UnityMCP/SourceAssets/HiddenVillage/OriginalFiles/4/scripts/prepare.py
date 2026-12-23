from pathlib import Path as P
import zipfile,json,hashlib,sys
src=P('src');tmp=P('tmp');tmp.mkdir(exist_ok=True);src.mkdir(exist_ok=True)
for s in ['E1','E2/Config','E2/Streaming','E2/Materials','Validation']:(P('out')/s).mkdir(exist_ok=True,parents=True)
keys=['4E1_Scene','4A_Shared','4B_Nature','B3_Unity','4B_Scene'];files={}
def sha(p):
 with p.open('rb')as f:return hashlib.file_digest(f,'sha256').hexdigest()
for i,k in enumerate(keys):
 p=next(P('Review').glob('*'+k+'*.zip'));z=zipfile.ZipFile(p)
 files[p.name]={'sha256':sha(p),'bytes':p.stat().st_size}
 if i==0:aud=json.loads(z.read('Validation/B4_4E1_LOD_Audit.json'))
 if i in (1,2,4):assert aud['inputs'][p.name]['sha256']==sha(p)
 for n in z.namelist():
  if i==4 and not n.startswith('Validation/'):continue
  z.extract(n,[src,src,src,tmp/'B3',tmp/'hist'][i])
 print(k,flush=True)
(tmp/'sources.json').write_text(json.dumps(files))
