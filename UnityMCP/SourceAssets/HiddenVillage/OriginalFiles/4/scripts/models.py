from io_mesh import *
slots=get('slots');order=read(hist/'Sources/B3_GN_Order.json')
def listproto():
 selected=set()
 for k,h in aud['controls'].items():
  for v in h['variants']:selected.update(v[1:])
 for r in hh:
  if r['object'] not in getall or r['object']in aud['controls']:continue
  selected.update(json.loads(r['prototype']))
  for v in getall[r['object']]:
   if v[0]!=r['object']:selected.add(v[0])
 for n,o in obs.items():
  if o['kind']=='MESH'and any(c.startswith(('GrassTufts','13_B3_Collision','B41 • Fitted','B4_Prototypes')) for c in o['group']) and o['tri']:selected.add(n)
 return selected
getall=get('variants');sel=listproto();models={};aliases={};seen={};byname={q['name']:q for q in slots}
for n in sorted(sel|set(byname)):
 if n not in obs:raise ValueError(n)
 o=obs[n];k=o['id'];s=byname.get(n)
 if not o.get('tri'):
  assert s and s['status']=='EMPTY_RESERVED',n
  continue
 coll=n.startswith('COL.');mats=o['materials'];tag='Physics' if coll else ('B3'if s else 'Derived'if n.startswith('HVE1_')else 'Nature'if n.startswith('NV2_')else 'Detail')
 base=dict(name=n,library=o['lib'],tri=o['tri'],boundsB=o['bbox'],family=tag,materials=mats,UV=o['uv'],color=o['color'])
 if s and s['status'].startswith('REUSE'):
  spec=dict(**base,kind=s['status'],old=s['old'],sha=s['binSHA'],gltfSHA=s['gltfSHA'],drawMaterials=s['drawMaterials'])
  models[k]=spec;aliases[n]=k;continue
 d=readmesh(k);v,a=raw_data(o,d);f=d['f'].ravel();pt=v[d['ix'][f]]
 attr={u:q[f]for u,q in a.items()}
 label=hashlib.sha256(json.dumps([mats,list(attr),o['uv'],tag=='Physics']).encode())
 for data in [pt,d['mi'],*attr.values()]:label.update(np.ascontiguousarray(data))
 sig=label.hexdigest()
 if sig in seen:aliases[n]=seen[sig];continue
 path=(E1/'Colliders'/'Tree_Proxies' if coll else E2/'Prototypes'/tag)/k
 parts=write_model(path,pt,attr,d['mi'],mats,dict(id=k,prototype=n,uv=o['uv']))
 spec=dict(**base,kind='GLB',parts=parts,digest=sig,channels=list(attr))
 models[k]=spec;aliases[n]=k;seen[sig]=k
 if len(models)%100==0:print(len(models),n,flush=True)
for s in slots:
 s['assetID']=aliases.get(s['name'])
 if s['redirect']:
  s['resolved']=aliases[s['redirect']]
  s['effectiveRoute']='REDIRECT_DERIVED' if s['name']!=s['redirect'] else s['status']
 else:s['effectiveRoute']=s['status'];s['resolved']=s['assetID']
print('models',len(models),len(aliases),len(sel))
dump(cfg/'Prototype_Catalog.json',dict(models=models,aliases=aliases))
dump(cfg/'B3_Slot_Override_Manifest.json',dict(pickOrder=order,slots=slots,scope='Original slots are preserved. Redirects are for the current non-tree hosts. Never instantiate an empty or redirected historical slot.',matching='Indexed topology and draw ranges. B3 exporter quantization envelope per channel. Current Blender material identifiers control binding, not legacy preview materials.',thresholds={'positionMaxAxis':.000123,'normalMaxAxis':.0046,'uv':.000123,'linearColor':.0066,'dataUV':1e-6}))
