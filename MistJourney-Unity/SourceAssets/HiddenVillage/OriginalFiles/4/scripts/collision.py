from world import *
subprocess.run(['g++','-O3','-shared','-fPIC',str(P(__file__).with_name('probe.cpp')),'-o','tmp/probe.so'],check=True)
so=ct.CDLL(str(T/'probe.so'));ptr=ct.c_void_p;so.start.argtypes=[ct.c_int,ptr];so.test.argtypes=[ct.c_int,ptr,ct.c_int,ptr,ptr,ptr];so.support.argtypes=so.test.argtypes
Pth=P('src/work/blender-v78/assets')
rows=json.load(open(Pth/'routes.json'));pts=[];names=[];starts={};routes={}
def track(k,p):
 d=np.linalg.norm(np.diff(p,axis=0),axis=1);x=np.r_[0,np.cumsum(d)];u=np.linspace(0,x[-1],int(np.ceil(x[-1]/.18))+1)
 starts[k]=len(pts);interp=np.array([np.interp(u,x,a)for a in p.T]).T;pts.extend(interp);names.extend([k]*len(u));routes[k]=dict(samples=len(u),length=x[-1],interval=float(u[1]))
for k,p in rows.items():track(k,np.array(p)[:,[0,2,1]]*[1,-1,1])
base=len(pts)
for j,(p,n) in enumerate(json.load(open(Pth/'doors.json'))):
 p=np.array(p);n=np.array(n);track('door %03d'%j,np.array([p+2.17*n+[0,0,.11],p+.76*n+[0,0,.18]]))
items=np.array(pts);boxes=np.ascontiguousarray(np.c_[items-[0,0,.6425],np.tile([.36,.36,.9425],(len(items),1))],'d')
foot=boxes.copy()
sparse=np.arange(len(pts))
edge=np.vstack([foot+np.array([dx,dy,0,0,0,0]) for dx,dy in [(.12,0),(-.12,0),(0,.12),(0,-.12)]])
allboxes=np.ascontiguousarray(np.vstack([boxes,edge]));so.start(len(allboxes),allboxes.ctypes.data)
assert base==28994 and len(items)==30146
C=np.array([[-1,0,0],[0,0,1],[0,-1,0]],float)
H=np.zeros((2,len(allboxes)),np.int32);S=np.full(H.shape,-1.e6,'d')
def check(phase,p,t,W):
 p=np.ascontiguousarray(p,'f');t=np.ascontiguousarray(t,'i');W=np.ascontiguousarray(W,'d');args=(len(p),p.ctypes.data,len(t),t.ctypes.data,W.ctypes.data)
 so.test(*args,H[phase].ctypes.data);so.support(*args,S[phase].ctypes.data)
def glbp(s):
 path=out/s['path'];assert sha(path)==s['sha256']
 a,fs,g=readglb(path);p=a['POSITION'][:,[0,2,1]]*[1,-1,1];f=np.vstack(fs)
 assert f.max()<len(p)<65000 and s['tri']==len(f)
 W=np.eye(4);W[:3,3]=np.array(g['nodes'][0].get('translation',[0,0,0]))[[0,2,1]]*[1,-1,1]
 return p,f,W
total=collections.Counter();regs={};wc=get('world')
for r in wc:
 if not r['colliders']:continue
 n=r['name'];o=obs[n];i=o['id'];d=readmesh(i);f=d['ix'][d['f']]
 allow=collision(n,o,r['water']);take=allow[np.minimum(d['mi'],len(allow)-1)]
 if 'atv77_node'in d and n.startswith('Innovation Hall Ruin'):take&=~np.isin(d['atv77_node'][d['poly'],0],[319,320,321,322,324,325,383,384,415,416])
 check(0,d['p'],f[take],o['mat']);total['original']+=int(sum(take));regs[i]=dict(slots=np.flatnonzero(allow),chunks=[p['path'] for p in r['colliders']])
 for s in r['colliders']:
  check(1,*glbp(s));total['triangles']+=s['tri'];total['parts']+=1
print('static',total,flush=True)
cat=read(cfg/'Prototype_Catalog.json');F=read(cfg/'Instance_Families.json');M=np.fromfile(stream/'WorldMatrices.f32','<f4').reshape(-1,3,4)
refs=collections.defaultdict(list);driven={};frames={};options={};families=F['families']
for k,f in families.items():
 n=F['hosts'][f['host']]['name']
 if f['proxy']:driven[k]=f['proxy']
 elif f['category']=='Arch_and_Rock' and not n.startswith('B4 ') and re.search(r'bridge|deck|plank|paving|stone|ashlar|wall|tread|rail|platform|stair|cliff|abutment|board|post|column|floor|kerb|paver|step|riser|jetty|threshold|boulder|rock|pier|landing|beam|door|slab|granite|ledge|bed(ding)? |arch|voussoir|basalt|cobble|baluster|coping|quoin|stilt|arcade|entrance|gallery|block|truss|limestone',n,re.I) and not re.search('lantern|foliage|leaf|leaves|spray|grass|crown|flower|reed|needle|joint|cap tile|pebble',n,re.I):
  driven[k]=f['LOD'][0]
for file in stream.glob('*_Instances.json'):
 for cell,rows in read(file)['cells'].items():
  for k,source,index,*rest in rows:
   if k in driven:refs[driven[k]].append(index)
for model in [x for x in read(hist/'Sources/B3_GN_Order.json')if x.startswith('Frame')]:
 ix=int(model[5:]);match=next((r for r in wc if r['layer']=='Near' and obs[r['name']]['props'].get('source_node')==ix),None)
 if not match:
  assert ix in [320,321,322,324,325,383,384,415,416];match=next(r for r in wc if r['name'].startswith('Innovation Hall Ruin')and r['layer']=='Near')
 W=np.array(obs[match['name']]['mat']);c=cat['aliases'].get('COL.'+model)
 frames[model]=dict(visualSource=match['source'],spawnVisual=False,proxy=c,hostBlender=W,hostUnity=np.c_[C@W[:3,:3]@C.T,unity(W[:3,3])],source_node=ix)
 if c and ix!=1261:refs[c].append(W)
 if ix==1261:
  frames[model].update(proxyActive=False,collisionSource=match['source'],reason='Exact oak planks supersede the simplified deck proxy. Never enable both.')
  refs[c]=[]
assert len(frames)==17
for k,indices in refs.items():
 spec=cat['models'][k];d=readmesh(k);q=d['p'];f=d['ix'][d['f']];target=[]
 if 'parts' in spec:
  for s in spec['parts']:target.append(glbp(s)[:2])
 else:
  a,fl,g=oldmesh(B3/spec['old']);target.append((a['POSITION'][:,[0,2,1]]*[1,-1,1],np.vstack(fl)))
 target=[(np.ascontiguousarray(p,'f'),np.ascontiguousarray(f1,'i'))for p,f1 in target]
 options[k]=dict(model=spec['name'],placements=len(indices),isTreeProxy=spec['family']=='Physics')
 for j in indices:
  if isinstance(j,int):
   m=M[j];W=np.c_[C.T@m[:,:3]@C,C.T@m[:,3]]
  else:W=j
  check(0,q,f,W)
  for p,t in target:check(1,p,t,W)
print('instanced',len(refs),sum(map(len,refs.values())),flush=True)
feet=S.reshape(2,5,-1).max(1)
H=H[:,:len(items)];S=S[:,:len(items)]
def analyze(ids):
 a,b=H[:,ids]>0;u,v=S[:,ids];old=u> -1e5;new=v> -1e5;both=old&new
 return dict(footprintMissingBefore=int((feet[0,ids]<-1.e5).sum()),footprintMissingAfter=int((feet[1,ids]<-1.e5).sum()),footprintLost=int(((feet[1,ids]<-1.e5)&(feet[0,ids]>-1.e5)).sum()),samples=len(a),contactBefore=int(a.sum()),contactAfter=int(b.sum()),added=int((b&~a).sum()),lost=int((a&~b).sum()),supportBefore=int(old.sum()),supportAfter=int(new.sum()),lostSupport=int((old&~new).sum()),addedSupport=int((new&~old).sum()),maxSupportChangeM=float(max(abs(u[both]-v[both]),default=0)),deltaOverHalfMM=int((abs(u[both]-v[both])>.0005).sum()))
reg=dict(world=regs,structuralFrames=frames,registeredModels=options,instanceFamilyToPrototype=driven,treeProxies={n:k for n,k in cat['aliases'].items() if n.startswith('COL.')},physics='Near static only. Resolve per-instance proxies via source matrix row. Structural frame transforms are from current visual hosts and never spawn extra visuals. Weather-only mesh excluded. No water or leaves.')
dump(E1/'Colliders/Registry.json',reg)
results=dict(world=total,hosts=len(regs),proxies=len(reg['treeProxies']),registered=len(options),instances=sum(map(len,refs.values())),routes=analyze(np.arange(base)),doors=analyze(np.arange(base,len(items))),byPath={k:analyze(np.arange(j,j+routes[k]['samples']))for k,j in starts.items()},method='E1 eye path re-sampling and double SAT, half-extents .36 .36 .9425. Vertical support highest triangle 0.5 to 3m below eye, abs(normal.z) >= .3. Edge tolerance 5 micrometres. Footprint samples centre plus four +/-0.12m offsets. Offline collider set only. Pre-existing contacts are not Unity blockage classifications.')
results['noFootprint']=[[int(i),names[i],unity(items[i])]for i in np.flatnonzero(feet[1]< -1.e5)]
bad=(S[1]<-1.e5)|(np.abs(S[1]-S[0])>.0005)|((H[1]!=0)!=(H[0]!=0))
results['exceptions']=[[int(i),names[i],unity(items[i]),int(H[0,i]>0),int(H[1,i]>0),*[v if v> -1.e5 else None for v in S[:,i]]]for i in np.where(bad)[0]]
save('collision',results);print(results['routes'],results['doors'],len(results['exceptions']))
