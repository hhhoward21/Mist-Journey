from io_mesh import *
from scipy.spatial.transform import Rotation
cat=read(cfg/'Prototype_Catalog.json');models=cat['models'];I=read(cfg/'Instance_Families.json');fam=I['families'];hosts=I['hosts'];reg=read(E1/'Colliders/Registry.json')
C=np.array([[-1,0,0],[0,0,1],[0,-1,0]],float)
M=np.fromfile(stream/'WorldMatrices.f32','<f4').reshape(-1,3,4)
cc={};groups={};totals=collections.Counter();W=get('world')
def cell(k):
 return cc.setdefault(k,dict(origin=unity(fromcell(k)),static=collections.Counter(),files=[],physics=[],instanced=[0,0,0],records=collections.Counter(),bounds=[],dependencies=set(),families=set()))
for r in W:
 g=r['base'] if r['base'].startswith(('Water','Landmarks'))else ''
 for iscol,parts in enumerate([r['parts'],r['colliders']]):
  for p in parts:
   k=P(p['path']).parent.name;c=cell(k);b=unity(np.array(p['boundsB']));c['bounds'].extend(b)
   if iscol:c['physics'].append(p['path']);continue
   c['files'].append(p['path']);c['static'][r['layer']]+=p['tri'];totals[r['layer']]+=p['tri']
   if g:
    c['dependencies'].add(g);h=groups.setdefault(g,dict(cells=set(),bounds=[],near=[],far=[],sources=set()))
    h['cells'].add(k);h['bounds'].extend(b);h['sources'].add(r['source'])
    h['far'if r['layer']=='LOD_Far'else 'near'].append(p['path'])
nearOnly={r['source']for r in W if r['layer']=='Near'}-{r['source']for r in W if r['layer']=='LOD_Far'}
for g,h in groups.items():
 water=g.startswith('Water');h['bounds']=bbox(np.array(h['bounds']));h['cells']=sorted(h['cells']);h['sources']=sorted(h['sources'])
 if not water:h['far']+=[p for p in h['near'] if P(p).name.split('_')[0]in nearOnly]
 h.update(policy='Keep contiguous surface resident'if water else 'Atomic near/far replacement. Keep far until entire near group available. No overlap or collider on far. Shared URIs are held once.',nearM=None if water else (420 if 'Horizon' in g else 256),hysteresisM=32)
groups['Landmarks_and_Horizon/Valley_Aqueduct']['requires']=['Water_Systems/aqueduct']
groups['Landmarks_and_Horizon/Water_Clock']['requires']=['Water_Systems/water_clock']
dump(E1/'Landmarks_and_Horizon/Landmark_Dependencies.json',dict(groups=groups,structuralFrames=reg['structuralFrames'],indexedLandmarks=len(read(B3/'Streaming/Landmark_Trees.json')),spawnFromHistoricalTables=False))
dump(E1/'Surface_Index.json',W)
# Reload all streaming rows. Assert uniqueness in the host-point domain and exact binary reconstruction.
maxe=0;maxm=0;mxw=0;ids=set();matrixrows=np.zeros(len(M),bool);familysample={};pickCounts=collections.Counter()
B={}
for k,f in fam.items():
 box=np.vstack([unity(np.array(models[i]['boundsB'])) for i in f['LOD']]);l=box.min(0);u=box.max(0);B[k]=[(l+u)/2,(u-l)/2]
for fp in sorted(stream.glob('*_Instances.json')):
 data=read(fp)
 for k,rows in data['cells'].items():
  c=cell(k);c['records'][fp.stem]+=len(rows);ix=np.array([r[2]for r in rows]);assert not matrixrows[ix].any();matrixrows[ix]=True
  p=np.array([r[3]for r in rows]);q=np.array([r[4]for r in rows]);s=np.array([r[5]for r in rows]);recon=Rotation.from_quat(q).as_matrix()*s[:,None,:]
  w=M[ix];maxm=max(maxm,float(np.max(abs(recon-w[:,:,:3]))));maxe=max(maxe,float(np.max(abs(p-w[:,:,3]))))
  local=np.array([B[r[0]]for r in rows]);mids=np.einsum('ijk,ik->ij',w[:,:,:3],local[:,0])+p;rad=np.einsum('ijk,ik->ij',abs(w[:,:,:3]),local[:,1]);c['bounds'].extend([(mids-rad).min(0),(mids+rad).max(0)])
  tri=np.zeros(3,'int64')
  for key,point,index,t,rot,scale,*extra in rows:
   f=fam[key];h=f['host'];uid=(h,point);assert uid not in ids and grid(-t[0],-t[2])==k
   ids.add(uid);tri+=f['tri'];c['families'].add(key)
   if f['pickIndex'] is not None:
    pickCounts[f['species']]+=1
    if key not in familysample or max(scale)>familysample[key][0]:familysample[key]=(max(scale),index)
  c['instanced']=(np.array(c['instanced'])+tri).tolist()
assert len(ids)==len(M) and matrixrows.all()
sourceError=0
for i,h in hosts.items():
 ar=np.load(T/(i+'.npz'))['mat'].astype('d');w=M[h['offset']:h['offset']+h['count']]
 assert np.array_equal(w[:,:,:3],C@ar[:,:3,:3]@C.T)and np.array_equal(w[:,:,3],unity(ar[:,:3,3]))
# Trace the actual indexed vertices across material partitions. Corner positions are compared to the current local source.
tested={};samples=0;worst=None;per=[]
for key,(_,j) in familysample.items():
 f=fam[key]
 for k in f['LOD']:
  if k not in tested:
   m=models[k];d=readmesh(k);src=d['p'][d['ix'][d['f']]];x=[];y=[]
   if 'parts' in m:
    pos=0
    for pr in m['parts']:
     a,fl,g=readglb(out/pr['path']);nt=sum(map(len,fl))
     for indices,mat in zip(fl,g['materials']):
      x.append(a['POSITION'][indices]);y.append(yUp(src[pos:pos+nt][d['mi'][pos:pos+nt]==mat['extras']['sourceSlot']]))
     pos+=nt
   else:
    a,fl,g=oldmesh(B3/m['old']);x=[a['POSITION'][np.vstack(fl)]];y=[yUp(src)]
   diff=(np.vstack(x).astype('d')-np.vstack(y)).reshape(-1,3)*[-1,1,1]
   tested[k]=diff
  diff=tested[k];e=float(np.linalg.norm(diff@M[j,:,:3].T,axis=1).max());samples+=len(diff)
  per.append([key,k,j,e])
  if e>mxw:mxw=e;worst=[key,k,j]
for k,c in cc.items():
 x,y=map(int,k.split('_'));c['bounds']=bbox(np.array(c['bounds']));c['dependencies']=sorted(c['dependencies']);c['families']=sorted(c['families']);c['neighbors']=[f'{x+i}_{y+j}' for i in (-1,0,1)for j in (-1,0,1)if i*i+j*j and f'{x+i}_{y+j}'in cc]
 if c['static']['LOD0'] or c['static']['LOD1']:
  c['herb']=dict(ratio=c['static']['LOD1']/max(1,c['static']['LOD0']),midM=50,cullM=120)
dump(stream/'Chunks_Index.json',dict(sizeM=128,cell='floor(-UnityX / 128)_floor(-UnityZ / 128). File node translation already includes tile origin.',space='Unity world',bounds='All source LOD boxes, static vertices and proxy chunks. Static and instanced budgets never summed across levels.',cells=cc))
save('itrace',dict(cells=len(cc),layers=totals,unique=len(ids),matrixSHA=sha(stream/'WorldMatrices.f32'),sourceMatrixError=sourceError,maxPositionM=maxe,rotationScaleMaxCoefficient=maxm,worldVertexSamples=samples,worldVertexErrorM=mxw,worst=worst,picks=pickCounts,perFamilyPick=per,herbRatios={k:v['herb']['ratio']for k,v in cc.items()if 'herb'in v}))
print(len(cc),len(ids),maxe,maxm,mxw,worst,samples)
