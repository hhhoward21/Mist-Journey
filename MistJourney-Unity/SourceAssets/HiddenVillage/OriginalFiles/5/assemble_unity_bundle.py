"""Assemble outside Unity. Python 3.10+ with numpy. No Blender and no writes to input archives."""
from verify_unity_bundle import Path,json,np,require,load,save,digest,verify,geom
from zipfile import ZipFile
import argparse,copy,hashlib,shutil,os
def target(root,name):
 p=(root/name).resolve();require(root.resolve()in p.parents,name);p.parent.mkdir(parents=True,exist_ok=True);return p
def split(path):
 g,A=geom(path);base=path.stem;result=[]
 for pi,p in enumerate(g['meshes'][0]['primitives']):
  ids=A[p['indices']].reshape(-1)
  for off in range(0,len(ids),63000):
   raw=ids[off:off+63000];ix,inv=np.unique(raw,return_inverse=True);iv=inv.reshape(-1).astype('<u2')
   q=copy.deepcopy(g);q['accessors']=[];q['bufferViews']=[];q['meshes'][0]['primitives']=[];b=bytearray();part=path.with_name(base+'_%03d.gltf'%len(result));pb=part.with_suffix('.bin')
   def put(ar,source,name):
    k=len(q['accessors']);a=copy.deepcopy(g['accessors'][source]);a.pop('byteOffset',None);a.update(bufferView=k,count=len(ar))
    ar=np.ascontiguousarray(ar);r=ar.reshape(len(ar),-1).view('u1');pad=(-r.shape[1])%4 if name else 0
    if pad:r=np.pad(r,((0,0),(0,pad)))
    while len(b)%4:b.append(0)
    v=dict(buffer=0,byteOffset=len(b),byteLength=r.nbytes,target=34962 if name else 34963)
    if pad:v['byteStride']=r.shape[1]
    b.extend(r.tobytes())
    if not name:a['componentType']=5123
    if 'min'in a or 'max'in a:a['min']=ar.reshape(len(ar),-1).min(0).tolist();a['max']=ar.reshape(len(ar),-1).max(0).tolist()
    q['bufferViews'].append(v);q['accessors'].append(a);return k
   pr=copy.deepcopy(p);pr['attributes']={name:put(A[old][ix],old,name)for name,old in p['attributes'].items()}
   pr['indices']=put(iv,p['indices'],None)
   q['meshes'][0]['primitives']=[pr];q['buffers']=[dict(uri=pb.name,byteLength=len(b))]
   pb.write_bytes(b);save(part,q);gg,aa=geom(part);indices=aa[pr['indices']].ravel()
   for nm,ac in p['attributes'].items():require(np.array_equal(A[ac][raw],aa[pr['attributes'][nm]][indices]),(part,nm))
   result.append(part)
 return result
def main(folder,root):
 folder=Path(folder).resolve();root=Path(root).resolve();require(not root.exists(),'Choose an unused output directory')
 man=load(Path(__file__).with_name('Dependency_Manifest.json'));zips={}
 for n,v in man['archives'].items():
  f=folder/n;print('SHA-256',n,flush=True);require(digest(f)==v['sha256'],n)
 for n in [*man['archives'],*man['distribution']]:zips[n]=ZipFile(folder/n)
 root.mkdir(parents=True);seen={};legacy={}
 def unpack(z,n,k,h):
  path=target(root,k)
  require(not path.exists(),k)
  if h in seen:
   try:os.link(seen[h],path)
   except OSError:shutil.copyfile(seen[h],path)
  else:
   with z.open(n) as a,path.open('wb')as b:shutil.copyfileobj(a,b,1024*1024)
   require(digest(path)==h,k);seen[h]=path
 for n in man['distribution']:
  print('Payload',n,flush=True)
  for member in zips[n].namelist():
   if member in man['internal']:unpack(zips[n],member,member,man['internal'][member])
 for f in man['external']:unpack(zips[f['zip']],f['member'],f['path'],f['sha256'])
 for z in zips.values():z.close()
 for k,v in man['legacyTextures'].items():
  if not v['required']:continue
  p=root/v['canonical'];dst=target(root,'B3/Textures/'+k)
  if dst!=p:
   try:os.link(p,dst)
   except OSError:shutil.copyfile(p,dst)
  require(digest(dst)==v['sha256'],dst)
 cat=load(root/'E2/Config/Prototype_Catalog.json');resolved={};cuts=[]
 for k,m in cat['models'].items():
  if m['kind']=='GLB':resolved[k]=[s['path']for s in m['parts']];continue
  path=root/'B3'/m['old'];require(digest(path)==m['gltfSHA']and digest(path.with_suffix('.bin'))==m['sha'],k)
  if m['kind']=='REUSE_WITH_LOCAL_SPLIT':
   cuts.append(k);paths=split(path);path.unlink();path.with_suffix('.bin').unlink()
  else:paths=[path]
  resolved[k]=[p.relative_to(root).as_posix()for p in paths]
 hashes={f.relative_to(root).as_posix():digest(f)for d in ['B3','Textures']for f in (root/d).rglob('*')if f.is_file()}
 save(root/'Dependency_Manifest.json',man);save(root/'Resolved_Models.json',dict(models=resolved,split=cuts,resolvedHashes=hashes))
 return verify(root)
if __name__=='__main__':
 a=argparse.ArgumentParser();a.add_argument('--input',default='.');a.add_argument('--out',default='HV_Assembled');args=a.parse_args();main(args.input,args.out)
