from core import *
from scipy.spatial.transform import Rotation
from scipy.spatial import cKDTree
VARS=get('variants');X=get('storedcounts');Y=get('teacounts');Z=get('fullcounts');lim=get('disarmed')
cat=read(cfg/'Prototype_Catalog.json');al=cat['aliases'];models=cat['models']
maps=read(cfg/'B3_Slot_Override_Manifest.json');order=maps['pickOrder'];slots={s['name']:s for s in maps['slots']}
classes={key:k for k,arr in read(B3/'Materials/AssetFamilies.json').items() for key in arr}
data=collections.defaultdict(lambda:collections.defaultdict(list));hosts={};types={};stats=[];swaps={};fx=[];counts=collections.Counter();exc=[];offset=0
C=np.array([[-1,0,0],[0,0,1],[0,-1,0]],float)
fbin=(stream/'WorldMatrices.f32').open('wb')
def family(n,proto,grp):
 co=aud['controls'].get(n);pick=None;key=proto;klass='Flora'
 if co:
  sel=next((a for a in co['variants']if a[0]==proto),co['variants'][0]);assert len(co['variants'])==1 or sel[0]==proto
  tags=sel[1:]
 elif proto in slots:
  s=slots[proto];pick=s['pickIndex'];key=s['model'];tags=['B3.'+key+'.L'+str(j)for j in range(3)]
  if classes.get(key)in ['喬木','枝端','巨木葉團','櫻花']:klass='Tree'
  if classes.get(key)=='岩石':klass='Arch_and_Rock'
 elif grp.startswith('15_'):
  tags=[proto[:-1]+str(j)for j in (0,1,1)]
  if proto.startswith(('B41.pine','B41.laurel')):klass='Tree'
  key=tags[0]
 else:
  tags=[proto]*3
  if grp.startswith(('08_','14_','06_')):klass='Arch_and_Rock'
  if re.search('zelkova|cypress trunks|island .*tree|tree trunk|tree branching|pine trunk',n,re.I):klass='Tree'
  if re.search('bamboo culm',n,re.I):klass='Flora'
 ids=[al[t]for t in tags];token='|'.join(ids)
 if klass=='Tree':
  k=key if not key.endswith(' • prototype')else n
  spec=models[ids[0]];bb=np.array(spec['boundsB']);h=bb[1,2]-bb[0,2]
  swaps[k]=dict(slot=pick,category=classes.get(key,'component'),models=ids,paths=[[z['path']for z in models[i]['parts']] if 'parts'in models[i]else ['B3/'+models[i]['old']] for i in ids],boundsUnity=bbox(unity(bb)),heightM=h,pivotUnity=[0,0,0],baseY=bb[0,2],heightScale=1,seed=78442,choices=[dict(key='original',weight=1,models=ids)])
  key=k
 return dict(species=key,category=klass,LOD=ids,names=tags,tri=[models[i]['tri'] for i in ids],uniqueLevels=len(set(ids)),pickIndex=pick,proxy=al.get('COL.'+key),breaks=([co['near'],co['far']]if co else None))
for h in hh:
 n=h['object'];o=obs[n];i=o['id'];grp=o['group'][0];c=int(h['count'])
 st=dict(id=i,name=n,raw=c,stored=X.get(n,0),tea=Y.get(n,0),unculled=Z.get(n,0),cameraLimitM=lim.get(n))
 stats.append(st)
 if n not in VARS:
  if not o['hidden'][0] and not o['hidden'][1] or re.search('Spray|Rain_Field|AW_EaveDrops|B2_Drip_Drops',n):
   fx.append(n);st['reason']='FX_RENDER_ONLY'
  else:st['reason']='DISABLED_HISTORY'
  counts[st['reason']]+=c;continue
 d=dict(np.load(T/(i+'.npz')));M=d['mat'].astype(float);p=dict(np.load(T/('pt'+i+'.npz')));Q=np.array(o['mat']);wp=p['position']@Q[:3,:3].T+Q[:3,3]
 idx=np.arange(c);nv=len(M)
 if n=='BroadleafPlantain_Stems':idx=np.delete(idx,2237);st['realized']=[2237]
 if np.max(abs(wp[idx]-M[:,:3,3]))>1e-4:
  dist,idx=cKDTree(wp).query(M[:,:3,3]);assert len(set(idx))==nv,(n,len(set(idx)),nv)
 err=np.max(abs(wp[idx]-M[:,:3,3]));assert err<1e-4 and len(idx)==nv==Z[n]
 st.update(reason='ACTIVE',bijective=True,maxPointErrorM=err,coincident=c-len(np.unique(wp,axis=0)))
 names=json.loads(h['prototype']);keys=[]
 for j,(orig,mesh,t)in enumerate(VARS[n]):
  proto=orig if orig!=n else names[0]
  a=family(n,proto,grp)
  if 'B3_asset'in p:
   sel=p['B3_asset'][idx[d['ix']==j]].ravel();assert np.all(sel==a['pickIndex']);counts['verifiedPicks']+=len(sel)
  assert int(t) in a['tri'],(n,t,a)
  key=i+'-'+str(j);a.update(host=i,observed=orig,observedMesh=mesh,observedTriangles=t)
  types[key]=a;keys.append(key)
 lin=C@M[:,:3,:3]@C.T;tr=unity(M[:,:3,3]);scale=np.linalg.norm(lin,axis=1);neg=np.linalg.det(lin)<0;scale[neg,0]*=-1
 R=lin/scale[:,None,:];rot=Rotation.from_matrix(R);q=rot.as_quat();rec=rot.as_matrix()*scale[:,None,:]
 counts['signed']+=int(sum(neg));st['trsMaxCoefficientError']=float(np.max(abs(rec-lin)))
 attrs=sorted(k for k in p if k not in ['position','scale','rotation']and not k.endswith(('_angles','_scale','_turn','_size')))
 vals=[p[k][idx].tolist() for k in attrs]
 hosts[i]=dict(name=n,group=grp,props=o['props'],extraColumns=attrs,viewLimit=lim.get(n),types=keys,offset=offset,count=nv)
 positions=tr.tolist();quats=q.tolist();sizes=scale.tolist()
 arr=np.concatenate([lin,tr[:,:,None]],axis=2).astype('<f4');fbin.write(arr.tobytes())
 for u,(x,y,z) in enumerate(M[:,:3,3]):
  key=keys[d['ix'][u]];cat=types[key]['category'];cell=grid(x,y)
  data[cat][cell].append([key,int(idx[u]),offset+u,positions[u],quats[u],sizes[u]]+[v[u]for v in vals])
 offset+=nv
fbin.close()
print(counts,offset,len(fx),fx[:10],flush=True)
assert counts['FX_RENDER_ONLY']==9833 and counts['DISABLED_HISTORY']==64672 and offset==257271
for cat,cc in data.items():
 dump(stream/(cat+'_Instances.json'),dict(format=2,units='Unity metres, XYZW. UID = host ID / sourcePoint. WorldMatrices.f32 rows are authoritative, no second X reflection.',columns=['family','sourcePoint','matrixRow','position','rotation','scale','...extraColumns in host order, source domains'],total=sum(map(len,cc.values())),cells=cc))
dump(cfg/'Instance_Families.json',dict(hosts=hosts,families=types,matrixFile='E2/Streaming/WorldMatrices.f32',layout='Little endian 3x4 float32 row major Unity world, 48 bytes per record. Local glTF converted to Unity by one X reflection.',fallback='Repeated IDs mean hold previous available level. Never replace a missing species.'))
dump(cfg/'Tree_Species_Swap_Map.json',dict(rule='Original local pivot. Other choices use baseY compensation, referenceHeight/newHeight * heightScale, hash(seed,host,sourcePoint) for mix. Preserve parent crowns and collider identity unless separately reviewed. Resolve paths via Resolved_Models.',slots=swaps))
save('fx',fx);save('stats',stats);save('instresults',dict(counts=counts,total=offset,types=len(types),hosts=len(hosts),byTable={k:sum(map(len,cc.values())) for k,cc in data.items()}))
