from world import *
# Replay the source triangle partition. Reverse the GLB material grouping and indexing.
counts=collections.Counter();maxima=collections.defaultdict(float);exceptions=[];mats=set()
def measure(k,x):maxima[k]=max(maxima[k],float(x))
def decode(parts,p,a,mi,origin):
 index=0;back=[]
 for s in parts:
  path=out/s['path'];assert sha(path)==s['sha256']
  attr,ix,g=readglb(path);nv=len(attr['POSITION']);nt=sum(map(len,ix))
  assert nv==s['v']<65000 and nt==s['tri'] and set(attr)==set(a)|{'POSITION'}
  assert np.array_equal(g['nodes'][0].get('translation',[0,0,0]),yUp(origin))
  sel=mi[index:index+nt];cc=np.empty((nt,3),'i')
  for t,pr in zip(ix,g['materials']):
   assert t.max()<nv and t.min()>=0
   cc[sel==pr['extras']['sourceSlot']]=t
   mats.add(pr['name'])
  ids=cc.ravel();sl=slice(3*index,3*(index+nt));index+=nt
  for k,v in attr.items():
   z=v[ids];r=a[k][sl]if k in a else (p[sl]-origin).astype('f')
   if k in ('POSITION','NORMAL'):z=z[:,[0,2,1]]*np.array([1,-1,1],'f')
   assert np.isfinite(z).all() and np.array_equal(z,r),(path,k,np.max(abs(z-r)))
   if k=='POSITION':back.append(z.astype('d')+origin)
  counts['files']+=1;counts['triangles']+=nt;counts['vertices']+=nv;measure('meshVertices',nv)
 assert index==len(mi)
 z=np.vstack(back);measure('sourceToFileM',np.linalg.norm(z-p,axis=1).max())
 return z
def compare(r):
 o=obs[r['name']];i=o['id'];far=r['layer']in ['LOD1','LOD_Far']
 d=dict(np.load((T/'far'if far else md)/(i+'.npz')));v,a=raw_data(o,d,True)
 f=d['f'];vf=d['ix'][f]
 if np.linalg.det(np.asarray(o['mat'])[:3,:3])<0:f=f[:,[0,2,1]];vf=vf[:,[0,2,1]]
 seam={};measure('areaPartition',r['areaPartitionError'])
 for cell,ix,src,extra,wt,e in tile(v,vf,i):
  origin=fromcell(cell);p=np.concatenate([v[vf[ix].ravel()],extra]);mi=d['mi'][np.r_[ix,src]]
  for k in [0,1]:
   delta=p[:,k]-origin[k];on=abs(abs(delta)-64)<1e-8;p[on,k]=origin[k]+64*np.sign(delta[on])
  aa=channels(a,f[ix],f[src],wt)
  z=decode([s for s in r['parts']if P(s['path']).parent.name==cell],p,aa,mi,origin)
  if not len(src):continue
  # Pair original-face crossings by dimension, boundary and orthogonal cell. Do not average authored hard edges.
  for ax in (0,1):
   other=1-ax
   for sign in (-1,1):
    edge=origin[ax]+sign*64
    take=np.flatnonzero(abs(p[-len(extra):,ax]-edge)<1e-9)
    if not len(take):continue
    ids=src[take//3];jj=take+len(p)-len(extra)
    key=(ax,int(edge),int(origin[other]));xyz=z[jj];vals=np.hstack([a1[jj]for a1 in aa.values()])
    L=np.lexsort((xyz[:,2],xyz[:,other],ids));ids=ids[L];xyz=xyz[L];vals=vals[L]
    ok=np.r_[True,(np.diff(ids)!=0)|np.any(np.diff(xyz,axis=0)!=0,axis=1)]
    ids=ids[ok];xyz=xyz[ok];vals=vals[ok]
    if key not in seam:seam[key]=ids,xyz,vals;continue
    b,x,y=seam.pop(key)
    if not np.array_equal(ids,b):
     common=np.intersect1d(ids,b);u=np.isin(ids,common);w=np.isin(b,common)
     counts['touchOnly']+=len(ids)-u.sum()+len(b)-w.sum()
     if not np.array_equal(ids[u],b[w]):
      # Vertex with a near-zero component that rounds onto the plane can occur twice on one side.
      for face in common:
       ll=xyz[ids==face];rr=x[b==face];lv=vals[ids==face];rv=y[b==face]
       dd=np.linalg.norm(ll[:,None]-rr[None],axis=2)
       mx=max(dd.min(1).max(),dd.min(0).max())
       measure('seamPositionM',mx)
       if mx>=1.e-5:exceptions.append([i,cell,key,int(face),mx])
       for a2,b2 in ((lv,rv[dd.argmin(1)]),(rv,lv[dd.argmin(0)])):
        measure('seamNormal',np.linalg.norm(a2[:,:3]-b2[:,:3],axis=1).max())
        if a2.shape[1]>3:measure('seamOtherAttributes',abs(a2[:,3:]-b2[:,3:]).max())
       counts['matched']+=max(len(ll),len(rr))
      continue
     xyz=xyz[u];vals=vals[u];x=x[w];y=y[w]
    if len(x):
     counts['matched']+=len(x);measure('seamPositionM',np.linalg.norm(x-xyz,axis=1).max());measure('seamNormal',np.linalg.norm(vals[:,:3]-y[:,:3],axis=1).max())
     if vals.shape[1]>3:measure('seamOtherAttributes',abs(vals[:,3:]-y[:,3:]).max())
 for a1,_,_ in seam.values():counts['touchOnly']+=len(a1)
for j,r in enumerate(get('world')):
 compare(r)
 if j%100==0:print(j,dict(maxima),len(exceptions),flush=True)
for i,m in read(cfg/'Prototype_Catalog.json')['models'].items():
 if m['kind']!='GLB':continue
 o=obs[m['name']];d=readmesh(i);v,a=raw_data(o,d);f=d['f'].ravel()
 decode(m['parts'],v[d['ix'][f]],{k:q[f]for k,q in a.items()},d['mi'],np.zeros(3))
save('geocheck',dict(counts=counts,maximum=maxima,unmatched=exceptions,materials=sorted(mats)))
print(dict(maxima),counts,len(exceptions))
