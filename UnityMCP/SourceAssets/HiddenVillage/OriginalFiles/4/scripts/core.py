from pathlib import Path as P
import json,csv,numpy as np,hashlib,collections,os,sys,re,math,io,gzip
T=P('tmp');out=P('out');E1=out/'E1';E2=out/'E2';stream=E2/'Streaming';cfg=E2/'Config';V=out/'Validation';B3=T/'B3/Unity';hist=T/'hist/Validation';md=T/'mesh'
def read(p):return json.loads(P(p).read_bytes())
def get(k):return read(T/(k+'.json'))
def conv(x):return x.tolist()if isinstance(x,(np.ndarray,np.generic)) else str(x)
def dump(p,d):
 p=P(p);p.parent.mkdir(parents=True,exist_ok=True);p.write_text(json.dumps(d,ensure_ascii=False,allow_nan=False,default=conv,separators=(',',':')))
def save(k,x):dump(T/(k+'.json'),x)
def rows(k):return list(csv.DictReader((hist/'data'/(k+'.csv')).open(encoding='utf-8-sig')))
def sha(p):
 with P(p).open('rb')as f:return hashlib.file_digest(f,'sha256').hexdigest()
def hs(x):return hashlib.sha256(x).hexdigest()
def readmesh(k):return dict(np.load(md/(k+'.npz')))
def grid(x,y):return '%d_%d'%(math.floor(x/128),math.floor(y/128))
def fromcell(k):return np.array([int(a)*128+64 for a in k.split('_')]+[0.],float)
def yUp(p):return p[..., [0,2,1]]*np.array([1,1,-1],p.dtype)
def unity(p):return p[..., [0,2,1]]*np.array([-1,1,-1],p.dtype)
def unit(p):return p/np.maximum(1e-22,np.linalg.norm(p,axis=-1,keepdims=True))
def bbox(p):return [p.min(0).tolist(),p.max(0).tolist()]
def attrs(g,buf):
 arrays=[]
 for ac in g['accessors']:
  v=g['bufferViews'][ac['bufferView']];dtype=np.dtype({5126:'f',5125:'I',5123:'H',5122:'h',5121:'B',5120:'b'}[ac['componentType']]);size={'VEC2':2,'VEC3':3,'VEC4':4,'SCALAR':1}[ac['type']]
  a=np.ndarray((ac['count'],size),dtype,buf,v.get('byteOffset',0)+ac.get('byteOffset',0),(v.get('byteStride',size*dtype.itemsize),dtype.itemsize))
  if ac.get('normalized'):a=np.maximum(a.astype('f')/np.iinfo(dtype).max,-1)
  arrays.append(a)
 return arrays
def oldmesh(path):
 g=read(path);buf=(path.parent/g['buffers'][0]['uri']).read_bytes();arr=attrs(g,buf)
 prim=g['meshes'][0]['primitives'];return {k:arr[i]for k,i in prim[0]['attributes'].items()},[arr[p['indices']].reshape(-1,3)for p in prim],g
br=rows('B3_order');cs=rows('Object_Census');hh=rows('Point_hosts')
aud=read('src/Validation/B4_4E1_LOD_Audit.json')
if (T/'objects.json').is_file():
 obs=get('objects');byid={o['id']:n for n,o in obs.items()}
def land(n,o):
 i=o['props'].get('source_node',-1)
 if i in [24,25,26,27,28,29,30,31,32,428,429,430,431,432,433,1301,1302,1303,1699,1700]:return 'Horizon_Shell'
 if 1309<=i<=1359:return 'Valley_Aqueduct'
 if 1222<=i<=1246:return 'Water_Clock'
 if 1189<=i<=1205 or 279<=i<=293:return 'Organ_Bell_Tower'
 if 1510<=i<=1544:return 'Island_Chapel'
 if 0<=i<=8 or i in [606,610] or 1207<=i<=1220:return 'Archive_and_Tower'
 if i in [319,323] or 260<=i<=278:return 'Northeast_Ruins_and_Grove'
 if i in [598,599,600,1009]:return 'Tree_Frames'
 if 1261<=i<=1265:return 'Root_Bridge'
 if i==670:return 'Sakura_Avenue'
 if 1247<=i<=1260:return 'Mirror_Bridge'
 return ''
def water(n,o):
 i=o['props'].get('source_node',-1)
 m=' '.join(str(s)for s in o['materials']).lower()
 if not ('AW4_sunblock' in str(o['attributes']) or any(s in m for s in ['village water','water /','waterfall','foam','travertine film','wet curtain','whitewater','cascade','water surface']) or re.search(r'(^Aqueduct water|^Translucent waterfall|^Water filament|^West canyon river|^Clock tailrace|^Headwater runnel|^Summit tarn|^Spring pool|^Quiet freshwater|^Main pool|^Millrace moving|^CentralJet|^Rain pools|^Surface rings|^LakeWater|thin water|water veil)',n,re.I)):return ''
 if 1324<=i<=1354:return 'aqueduct'
 if 1222<=i<=1246:return 'water_clock'
 if i==1306:return 'river'
 if 35<=i<=56 or re.search('fall|curtain|cascade|waterfall',n,re.I):return 'waterfall'
 if 'travert' in n.lower() or 'calcite' in n.lower() or 1060<=i<=1140:return 'travertine'
 if 'lake'in n.lower() or 'lake'in m:return 'lake'
 return 'stream_pool'
