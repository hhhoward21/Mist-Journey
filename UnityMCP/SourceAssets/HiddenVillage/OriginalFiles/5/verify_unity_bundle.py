"""Run with Python 3.10+ and NumPy. Verifies an assembled E2 data folder outside Assets."""
from pathlib import Path
import sys,struct,json,hashlib,numpy as np,collections
def require(b,msg):
 if not b:raise ValueError(str(msg))
def load(p):return json.loads(Path(p).read_bytes())
def save(p,d):Path(p).write_text(json.dumps(d,ensure_ascii=False,indent=1),encoding='utf-8')
def digest(p):
 h=hashlib.sha256()
 with open(p,'rb')as f:
  for s in iter(lambda:f.read(1048576),b''):h.update(s)
 return h.hexdigest()
def arrays(g,b):
 A=[]
 for a in g['accessors']:
  v=g['bufferViews'][a['bufferView']];dtype=np.dtype({5120:'i1',5121:'u1',5122:'<i2',5123:'<u2',5125:'<u4',5126:'<f4'}[a['componentType']])
  w={'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4}[a['type']];off=a.get('byteOffset',0);size=w*dtype.itemsize;st=v.get('byteStride',size)
  require(off+st*(a['count']-1)+size<=v['byteLength']and v.get('byteOffset',0)+v['byteLength']<=len(b),'buffer bounds')
  x=np.ndarray((a['count'],w),dtype,b,off+v.get('byteOffset',0),(st,dtype.itemsize))
  require(np.isfinite(x).all(),'NaN');A.append(x)
 return A
def geom(path):
 if path.suffix=='.glb':
  data=path.read_bytes();hdr=struct.unpack_from('<4sIII4s',data);n=hdr[3];require(hdr[:3]==(b'glTF',2,len(data))and hdr[-1]==b'JSON',path)
  g=json.loads(data[20:20+n]);b=data[28+n:];require(0<=len(b)-g['buffers'][0]['byteLength']<=3,path)
 else:
  g=load(path);b=(path.parent/g['buffers'][0]['uri']).read_bytes();require(len(b)==g['buffers'][0]['byteLength'],path)
  for z in g.get('images',[]):require((path.parent/z['uri']).is_file(),z['uri'])
 return g,arrays(g,b)
def verify(root):
 root=Path(root);man=load(root/'Dependency_Manifest.json');res=load(root/'Resolved_Models.json')
 for n,h in man['internal'].items():require(digest(root/n)==h,n)
 for n,h in res['resolvedHashes'].items():require(digest(root/n)==h,n)
 cfg=root/'E2/Config';streams=root/'E2/Streaming'
 m=load(root/'E2/Materials/Material_Rebuild_Spec.json');imgs=m['images'];materials=m['materials']
 for z in imgs.values():require(digest(root/z['file'])==z['sha256'],z['file'])
 for k,v in materials.items():require(set(v.get('images',[]))<=imgs.keys(),k)
 count=collections.Counter();byPath={};biggest=0;maxPath=''
 for ext in ['*.glb','*.gltf']:
  for p in sorted(root.rglob(ext)):
   g,A=geom(p);require(g['asset']['version']=='2.0'and len(g['meshes'])==1,p)
   parts=g['meshes'][0]['primitives'];nv=0;nt=0
   for j in set(pr['attributes']['POSITION']for pr in parts):nv+=len(A[j])
   require(0<nv<65000,p)
   if nv>biggest:biggest=nv;maxPath=p.relative_to(root).as_posix()
   for pr in parts:
    idx=A[pr['indices']];sz=len(A[pr['attributes']['POSITION']])
    require(idx.size%3==0 and idx.max()<sz and idx.min()>=0 and all(len(A[j])==sz for j in pr['attributes'].values()),p)
    nt+=idx.size//3
    if ext=='*.glb':require(g['materials'][pr['material']]['name']in materials,p)
   byPath[p.relative_to(root).as_posix()]=(nv,nt);count['vertices']+=nv;count['triangles']+=nt;count['meshes']+=1
 cat=load(cfg/'Prototype_Catalog.json');models=cat['models'];resolved=res['models'];seen=set()
 for k,v in models.items():
  refs=resolved[k];require(sum(byPath[n][1]for n in refs)==v['tri'],(k,v['name']));seen.update(refs)
  for mk in v.get('drawMaterials',[]):require(mk in materials,mk)
 for r in load(root/'E1/Surface_Index.json'):
  for s in r['parts']+r['colliders']:
   n=s['path'];require(byPath[n]==(s['v'],s['tri']),n);seen.add(n)
 require(set(byPath)==seen,'unreferenced geometry '+str((set(byPath)-seen).__len__()))
 fam=load(cfg/'Instance_Families.json');cells=load(streams/'Chunks_Index.json')['cells'];ids=set();indices=set()
 for k,f in fam['families'].items():require(len(f['LOD'])==3 and all(i in resolved for i in f['LOD']),k)
 for p in sorted(streams.glob('*_Instances.json')):
  z=load(p);n=0
  for cell,rows in z['cells'].items():
   require(cell in cells,cell);n+=len(rows)
   for k,idx,mr,*other in rows:
    f=fam['families'][k];ids.add((f['host'],idx));indices.add(mr)
  require(n==z['total'],p);count['instances']+=n
 require(len(ids)==count['instances']==257271 and indices==set(range(len(ids)))and (streams/'WorldMatrices.f32').stat().st_size==48*len(ids),'instance coverage')
 for s in load(cfg/'B3_Slot_Override_Manifest.json')['slots']:
  require(s['resolved']in models or s['status']=='EMPTY_RESERVED',s['name'])
 for f in load(root/'E1/Colliders/Registry.json')['instanceFamilyToPrototype'].values():require(f in models,f)
 require(len(load(root/'E1/Colliders/Registry.json')['treeProxies'])==82,'missing proxies')
 for h in load(root/'E1/Landmarks_and_Horizon/Landmark_Dependencies.json')['groups'].values():require(set(h['near']+h['far'])<=seen,'landmark parts')
 for z in cells.values():require(set(z['files']+z['physics'])<=seen,'cell')
 count.update(dict(maxMeshVertices=biggest,prototypeIDs=len(resolved),gridCells=len(cells),resolvedTextureFiles=len(list((root/'Textures').iterdir()))+len(list((root/'B3/Textures').glob('*'))),localFrameParts=sum(len(resolved[k])for k in res['split']),splitSources=len(res['split'])))
 a=dict(measured=dict(count),maxPath=maxPath,missing_textures=0,missing_prototypes=0,unresolved_instance_references=0,missing_materials=0,dependency_missing=0,unity_editor='Not run. Unity 實機效能留待 E-4 驗證')
 save(root/'Verification.json',a);print(json.dumps(a,ensure_ascii=False));return a
if __name__=='__main__':verify(sys.argv[1]if len(sys.argv)>1 else 'HV_Assembled')
