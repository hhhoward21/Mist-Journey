from io_mesh import *
import ctypes as ct,subprocess
subprocess.run(['g++','-O3','-fPIC','-shared',str(P(__file__).parent/'clip.cpp'),'-o',str(T/'clip.so')],check=True)
cl=ct.CDLL(str((T/'clip.so').resolve())).clip;cl.restype=ct.c_long;cl.argtypes=[ct.c_void_p,ct.c_long,ct.c_void_p,ct.c_long]
def tile(v,f,source):
 # Treat the authored archive thin faces within ten nanometres of a plane consistently before clipping.
 if source in ("O1862","O1867"):v[abs(v[:,1])<1.e-8,1]=0.
 xy=v[:,:2].astype('d');cells=np.floor(xy/128).astype('i')
 keys=cells[:,0]*65536+cells[:,1];faces=keys[f];a=faces[:,0]
 diff=np.any(faces!=a[:,None],axis=1);idx=np.flatnonzero(diff)
 easy=np.flatnonzero(~diff);a=a[easy]
 split=np.empty((0,18),'d');e=0
 if len(idx):
  xyz=np.ascontiguousarray(v[f[idx]],'d');cap=len(idx)*4+100
  while True:
   split=np.empty((cap,18),'d');num=cl(xyz.ctypes.data,len(idx),split.ctypes.data,cap)
   if num>=0:break
   cap*=2
  split=split[:num];t=split[:,3:].reshape(-1,3,5)[:,:,3:];u=t[:,1]-t[:,0];w=t[:,2]-t[:,0]
  e=np.max(abs(np.bincount(split[:,0].astype(int),weights=u[:,0]*w[:,1]-u[:,1]*w[:,0],minlength=len(idx))-1))
  assert e<1.e-8,e
 labels=np.concatenate((a,(split[:,1]*65536+split[:,2]).astype(int)))
 order=np.argsort(labels,kind='stable');div=np.flatnonzero(np.diff(labels[order]))+1
 for rows in np.split(order,div):
  if len(rows)==0:continue
  label=int(labels[rows[0]]);x=(label+32768)//65536;y=label-x*65536;cell='%d_%d'%(x,y)
  sub=rows[rows>=len(a)]-len(a);ix=easy[rows[rows<len(a)]]
  part=split[sub];src=idx[part[:,0].astype(int)]
  pts=part[:,3:].reshape(-1,3,5);uv=pts[:,:,3:];weights=np.concatenate([1-uv.sum(2,keepdims=True),uv],2)
  yield cell,ix,src,pts[:,:,:3].reshape(-1,3),weights,e
def channels(a,ids,src,wt):
 new={}
 for k,r in a.items():
  c=r[ids.ravel()]
  if len(src):
   t=np.matmul(wt,r[src]).reshape(-1,r.shape[1])
   if k=='NORMAL':
    t=unit(t);t[np.linalg.norm(t,axis=1)<.01]=[0,0,1]
   if k=='_V77_NODE':t=np.rint(t)
   c=np.concatenate([c,t.astype('f')])
  new[k]=c
 return new
def collision(n,o,w):
 k=o['props'].get('source_node',-1);mat=o['materials'];group=o['group'][0];npick=max(len(mat),1)
 allow=np.ones(npick,bool)
 if not group.startswith(('01_','02_','03_','04_','05_')):return allow*False
 # Survey confirmed mixed-name stone and roadbed surfaces. The root bridge uses exact oak planks instead of a second overlapping simplified collider.
 if k==1261 or n in ['Graded limestone hillside and tapered grass shoulders','Inclined ashlar piers and crowned lintel','Waterworn rock shoulders and planted banks']:return allow
 if k in [1263,1009,323,598,599,600]:return allow*False
 if w and len(mat)<=1:return allow*False
 if re.search('petiole|reed|alder|gravel bars|leaf|leaves|fern|citrus|foliage|moss cushion|flower|grass|wild |vines|ivy|plume|shrub|cattail|branch|grove|crown|sprig|plant|twigs|canopy tree|haze|mist|spray|livestock|splash|lichen|panicle|floating|foam|pool reflection|steam|globe|lantern|bamboo winnowing|flakes|cloth|ripples|streamer|moss, rubble|wind-stirred|wisps|glint|rock fissures|gravel pebbles|pebbles and fine|impostor',n,re.I) and len(mat)<4:return allow*False
 for i,m in enumerate(mat):
  if re.search(r'water /|B2 ·|liquid|waterfall|foam|curtain|leaf|leaves|plant|bloom|grass|wildflower|B42|mist|ripple|rain|foliage|spray|fluid|glow|grass|dew|petal|B3 bark|B3 wood',m or '',re.I):allow[i]=False
 return allow
def run(name,far=False):
 o=obs[name];i=o['id'];kind=land(name,o);w=water(name,o);grp=o['group'][0];herb=grp.startswith('16_');dynamic=grp.startswith(('B2','AW_B2','09_'))
 if far and name not in reduced:return
 if herb:base='B42_Flora_Chunks';typ='LOD1'if far else 'LOD0'
 elif dynamic:base='World_Chunks_128m';typ='SystemCarrier'
 elif w:base='Water_Systems/'+w;typ='Surface'
 elif kind:base='Landmarks_and_Horizon/'+kind;typ='LOD_Far'if far else 'Near'
 else:base='World_Chunks_128m';typ='Near'
 d=dict(np.load((T/'far' if far else md)/(i+'.npz')))
 v,a=raw_data(o,d,True);f=d['f'];vf=d['ix'][f]
 if np.linalg.det(np.asarray(o['mat'])[:3,:3])<0:f=f[:,[0,2,1]];vf=vf[:,[0,2,1]]
 mat=o['materials'];allowed=collision(name,o,w)
 info=dict(source=i,name=name,kind=kind,water=w,base=base,layer=typ,original=len(f),tri=0,parts=[],colliders=[],areaPartitionError=0,cellCounts={})
 for cell,ix,src,extra,wt,e in tile(v,vf,i):
  ps=np.concatenate([v[vf[ix].ravel()],extra]);mi=d['mi'][np.r_[ix,src]];aa=channels(a,f[ix],f[src],wt)
  origin=fromcell(cell)
  # Use the exact same origin lattice and clamped coordinates for both sides.
  for k in [0,1]:
   delta=ps[:,k]-origin[k]
   assert max(abs(delta))<64.00001
   on=abs(abs(delta)-64)<1e-8
   ps[on,k]=origin[k]+64*np.sign(delta[on])
  if len(extra):
   rr=ps[-len(extra):];m=(np.min(abs(abs(rr[:,:2]-origin[:2])-64),axis=1)<1e-9)
   # Store the actual two-sided cut witnesses separately for independent readback.
   for dim in (0,1):
    test=abs(abs(rr[:,dim]-origin[dim])-64)<1e-9
    if not np.any(test):continue
    orig=np.repeat(src,3)[test];pv=rr[test];nr=aa['NORMAL'][-len(extra):][test]
    witnesses.append((cell,dim,orig,pv,nr))
  rec=dict(id=i,cell=cell,layer=typ,originalName=name,uv=o['uv'])
  path=E1/base/cell/(i+'_'+typ)
  parts=write_model(path,ps,aa,mi,mat,rec,origin)
  info['tri']+=len(mi);info['parts']+=parts;info['cellCounts'][cell]=len(mi);info['areaPartitionError']=max(info['areaPartitionError'],float(e))
  if not far and allowed.any():
   take=allowed[np.minimum(mi,len(allowed)-1)]
   if 'atv77_node'in d and name.startswith('Innovation Hall Ruin'):
    take&=~np.isin(d['atv77_node'][d['poly'][np.r_[ix,src]],0],[319,320,321,322,324,325,383,384,415,416])
   cp=ps.reshape(-1,3,3)[take].reshape(-1,3)
   if len(cp):info['colliders']+=write_model(E1/'Colliders'/cell/i,cp,{},np.zeros(len(cp)//3,'i'),['Physics|Solid'],dict(id=i,cell=cell,layer='Solid'),origin)
 if witnesses:
  archive=np.vstack([np.column_stack((np.tile(list(map(int,cell.split('_'))),(len(src),1)),np.full(len(src),dim),src,pv,nr)) for cell,dim,src,pv,nr in witnesses])
  np.save(T/'witness'/(i+'_'+typ+'.npy'),archive)
 return info
reduced=get('reduced');(T/'witness').mkdir(exist_ok=True);(T/'chunks').mkdir(exist_ok=True)
if __name__=="__main__":
 for j,n in enumerate(sorted(get('visible'),key=lambda n:-obs[n]['tri'])):
  i=obs[n]['id'];mark=T/'chunks'/(i+'.json')
  if mark.exists() and '--redo'not in sys.argv:continue
  records=[]
  for far in [False,True]:
   witnesses=[];r=run(n,far)
   if r:records.append(r)
  dump(mark,records)
  if j%25==0 or j<8:print(j,n,[(r['tri'],len(r['parts']))for r in records],flush=True)
 save('world',[v for p in sorted((T/'chunks').glob('*.json'))for v in read(p)])
