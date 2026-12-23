from hv_common import *
from zipfile import ZipFile
def geometry(p):
 raw=p.read_bytes()
 if p.suffix=='.glb':
  tag,version,length,n,typ=struct.unpack_from('<4sIII4s',raw)
  check(tag==b'glTF'and version==2 and length==len(raw)and typ==b'JSON',p)
  g=json.loads(raw[20:20+n]);b=memoryview(raw)[28+n:]
 else:
  g=json.loads(raw);b=(p.parent/g['buffers'][0]['uri']).read_bytes()
 attrs=g['meshes'][0]['primitives'][0]['attributes'];pr=g['meshes'][0]['primitives']
 check(len(g['nodes'])==len(g['meshes'])==len(g['buffers'])==1 and all(x['attributes']==attrs for x in pr),p)
 def array(i):
  ac=g['accessors'][i];v=g['bufferViews'][ac['bufferView']]
  dtype=np.dtype({5120:'i1',5121:'u1',5122:'<i2',5123:'<u2',5125:'<u4',5126:'<f4'}[ac['componentType']]);s={'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4}[ac['type']]
  off=v.get('byteOffset',0)+ac.get('byteOffset',0);st=v.get('byteStride',dtype.itemsize*s)
  x=np.ndarray((ac['count'],s),dtype,b,off,(st,dtype.itemsize))
  return np.maximum(x.astype('<f4')/np.float32(np.iinfo(dtype).max),-1)if ac.get('normalized')else x
 return g,attrs,pr,array,sha(raw)
def vertex_info(p,owner,mats):
 g,attrs,pr,arr,digest=geometry(p);node=g['nodes'][0]
 tr=np.array(node.get('translation',[0,0,0]),'<f4');tr[0]*=-1
 labels=g['meshes'][0].get('extras',{}).get('uv',owner.get('uv',[]))
 flow=next((i for i,u in enumerate(labels)if 'flow metres'in u.lower()),-1)
 check(flow<0 or 'TEXCOORD_'+str(flow) in attrs,p)
 check('TEXCOORD_5'not in attrs,'UV5 already in use')
 keys=[];a=hashlib.sha256();a.update(tr.tobytes())
 for k,i in sorted(attrs.items()):
  v=arr(i).astype('<f4',copy=True)
  if k in ('POSITION','NORMAL','TANGENT'):v[:,0]*=-1
  if k=='TANGENT':v[:,3]*=-1
  if k=='TEXCOORD_0' and flow!=0:v[:,1]=1-v[:,1]
  check(np.all(np.isfinite(v)),p);a.update(v.tobytes())
 nv=g['accessors'][attrs['POSITION']]['count'];trigs=0
 for j,part in enumerate(pr):
  f=arr(part['indices']).reshape(-1,3)[:,[0,2,1]].astype('<i4')
  check(f.min()>=0 and f.max()<nv<65000,p);trigs+=len(f);a.update(f.tobytes())
  ix=part.get('material',0);slot=g['materials'][ix].get('extras',{}).get('rebuildKey')
  if slot is None:
   hints=owner.get('drawMaterials',[])
   slot=hints[ix] if ix<len(hints) else hints[j]
  check(slot in mats,('unknown material',slot,p));keys.append(slot)
 return dict(sha256=digest,binSHA=filehash(p.with_suffix('.bin')) if p.suffix=='.gltf' else None,unityDigest=a.hexdigest(),vertices=nv,triangles=trigs,translation=tr,flow=flow,uvNames=labels,channels=sorted(attrs),materials=keys,source=owner['source'],domain=owner['domain'],flipUV0='TEXCOORD_0'in attrs and flow!=0,aw4=['_AW4_COVER'in attrs,'_AW4_SUNBLOCK'in attrs])
def routing(a,d):
 table=read(d/'Global_String_and_Family_Table.json');cc=read(a/'E2/Streaming/Chunks_Index.json')['cells']
 models=read(a/'E2/Config/Prototype_Catalog.json')['models'];resolved=read(a/'Resolved_Models.json')['models']
 reg=read(a/'E1/Colliders/Registry.json')
 groups=read(a/'E1/Landmarks_and_Horizon/Landmark_Dependencies.json');S=read(a/'E1/Surface_Index.json')
 spec=read(a/'E2/Materials/Material_Rebuild_Spec.json');mats=spec['materials']
 files={};byGroup={};surface={u for cell in cc.values()for u in cell['files']};shared=set()
 for k,g in groups['groups'].items():
  if k.endswith('/Horizon_Shell'):mode='Terrain'
  elif k.startswith('Water_Systems/'):mode='Water'
  else:mode='Landmark'
  shared.update(set(g['near'])&set(g['far']))
  for n in set(g['near']+g['far']):
   check(n not in byGroup,n);byGroup[n]=(mode,k)
 check(set(byGroup)<=surface and len(byGroup)==1306 and len(shared)==33,'landmark coverage')
 def register(n,record):
  check(n not in files,n);files[n]=record
 for r in S:
  for p in r['parts']:
   n=p['path'];layer=r['layer'];group=None
   if n in byGroup:domain,group=byGroup[n]
   elif layer=='SystemCarrier':domain='Carrier'
   elif r['base']=='B42_Flora_Chunks':domain='B42'
   else:domain='World'
   register(n,dict(source=r['source'],domain=domain,group=group,layer=layer,cell=Path(n).parent.name,shared=n in shared,visible=domain!='Carrier',role=r['water'] or ('paddle_spill' if r['name'].startswith('Paddle spill ') else None)))
  for p in r['colliders']:
   register(p['path'],dict(source=r['source'],domain='Physics',cell=Path(p['path']).parent.name,visible=False))
 check(surface=={n for n,v in files.items() if v['domain']!='Physics'},'surface routing')
 check({p for c in cc.values()for p in c['physics']}=={n for n,v in files.items()if v['domain']=='Physics'},'collision routing')
 for k,v in models.items():
  for n in resolved[k]:
   register(n,dict(source=k,domain='Proxy' if v['family']=='Physics'else 'Prototype',visible=False,uv=v['UV'],drawMaterials=v.get('drawMaterials',v['materials'])))
 check(len(files)==4179,'geometry catalogue')
 frames=reg['structuralFrames'];check(not frames['Frame1261']['proxyActive']and not groups['spawnFromHistoricalTables']and len(reg['treeProxies'])==82,'frame registry')
 write(d/'Render_Ownership_Manifest.json',dict(files=files,terrain='Resident far shell. Switch only by tile with seam checks in E3B.',landmark='Switch complete dependency group. Keep intersecting URIs enabled.',water='Keep contiguous surfaces. Separate materials by source role.',frames=frames,spawnFromHistoricalTables=False,proxyCount=82))
 vertices={};flow={};used=collections.defaultdict(set);total=0;indices=0
 for n,owner in sorted(files.items()):
  p=a/n;v=vertex_info(p,owner,mats);vertices[n]=v;total+=v['vertices'];indices+=v['triangles']
  if v['flow']>=0:flow[v['source']]=v['flow']
  for key in v['materials']:used[key].add(v['source'])
 check(flow['O1976']==flow['O2287']==1 and len(flow)==61,flow)
 write(d/'Vertex_Channel_Manifest.json',dict(files=vertices,waterFlowBySource=flow,uv5=['_AW4_COVER','_AW4_SUNBLOCK'],convention='One X reflection for glTF only. UV0 flipped only for image data. Extra semantics retained in CPU data.'))
 images=spec['images'];physical={str(p.relative_to(a).as_posix()):filehash(p)for top in ['Textures','B3/Textures']for p in (a/top).glob('*')if p.is_file()}
 for key,v in images.items():check(physical[v['file']]==v['sha256'],key)
 check(len(physical)==144 and len(images)==166,'texture inventory')
 inventory={};derived={k for k,m in models.items()if m['family']=='Derived'};plantIDs=derived|{k for k,m in models.items()if m['family']=='Nature'}
 for f in table['families']:
  if f['category']in ('Tree','Flora'):plantIDs.update(f['LOD'])
 for k,m in mats.items():
  refs=m['images'];check(set(refs)<=images.keys(),k)
  graph=m.get('graph') or {};nodes=graph.get('nodes',{})
  # Only use a demonstrable base-colour image for the diagnostic preview. No guesses from arbitrary normal/mask textures.
  image=None
  for src,_,dst,socket in graph.get('links',[]):
   if 'base color' in socket.lower() and nodes.get(src,{}).get('image')in images:
    image=nodes[src]['image'];break
  inventory[k]=dict(category=m['category'],target=m['target'],sourceUses=len(m['usedBy']),base=m.get('base',[.5,.5,.5,1]),images=refs,previewImage=image,waterHosts=m['waterHosts'],plantParts=sorted(plantIDs&used[k]),status='NO_RENDER' if k in ['Builtin|Unassigned','Physics|Solid']else 'E3C_PENDING'if m['usedBy']else 'UNUSED')
 check(len(inventory)==1300 and sum(bool(z['sourceUses'])for z in inventory.values())==712,'material drift')
 check(len(derived)==88 and derived<=set.union(*used.values()),'derived coverage')
 write(d/'Material_Inventory.json',dict(materials=inventory,images=images,physicalFiles=physical,sourceSpec='E2/Materials/Material_Rebuild_Spec.json',note='E3A preview only. Determine wind by plant family and submesh usage. Do not force foliage on bark or stone.'))
 return dict(files=len(files),vertices=total,triangles=indices,sharedNearFar=len(shared),landmarkFilesInCellLists=len(byGroup),domain=Counter(o['domain']for o in files.values()),duplicateVisualOwners=0,flowSources=len(flow),flowUV1=sorted(k for k,v in flow.items()if v==1),materials=len(inventory),usedBy=sum(bool(x['sourceUses'])for x in inventory.values()),imageRefs=len(images),physical=len(physical),directPreviewImages=sum(bool(x['previewImage'])for x in inventory.values()),derivedPlantModels=len(derived))
def probes(a,d,audit):
 fx=read(a/'E2/Streaming/Dynamic_FX_Emitters.json');grass=read(a/'E2/Streaming/Grass_System_Data.json')
 with ZipFile(audit)as z:data=json.loads(z.read('Validation/B4_4E2_Export_Audit.json'))
 paths=[];labels=[];dest={};original=0
 for key,rows in fx['routesUnity'].items():
  v=np.array(rows);original+=len(v);cum=np.r_[0,np.cumsum(np.linalg.norm(np.diff(v,axis=0),axis=1))]
  samples=np.linspace(0,cum[-1],math.ceil(cum[-1]/.18)+1)
  dest[key]=dict(offset=len(paths),count=len(samples));labels.extend([key]*len(samples))
  paths.extend(np.column_stack([np.interp(samples,cum,c) for c in v.T]))
 ex=data['centreRayFollowup'];res=[]
 for q in ex:
  j=q['point'];err=np.linalg.norm(paths[j]-q['xyz'])
  check(err<1.e-6 and labels[j]==q['route'],j)
  res.append(dict(**q,routeSample=j-dest[q['route']]['offset'],offsetProbeHit=j!=11052,centerSupport=False,replayErrorM=float(err)))
 check(original==22878 and len(paths)==28994 and len(dest)==44 and len(res)==6 and len(fx['doorsUnity'])==128,'path drift')
 doors=[]
 for p,n in fx['doorsUnity']:
  p=np.array(p);n=np.array(n);doors.append(np.linspace(p+n*2.17+[0,.11,0],p+n*.76+[0,.18,0],9))
 write(d/'E4_Regression_Probes.json',dict(routes=dest,order=list(dest),globalIndexBase=0,routeSource='E2/Streaming/Dynamic_FX_Emitters.json',stepLimitM=.18,eyePoints=ex and res,doors=fx['doorsUnity'],doorSamplesUnity=doors,actualCapsuleTest='PENDING_E4'))
 controls=fx['worldControls'];candidates=['b4-01-grand-aqueduct-hero','b4-11-village-lane-eye-level','b4-13-mother-tree-ruins','b3-02-living-root-bridge','b3-06-lakeshore-willows-reeds']
 choices=[]
 for name,key,cell in zip(['水橋','村落','巨木遺跡','根橋','靜湖岸'],candidates,['1_4','1_0','6_1','4_-4','3_-6']):
  w=controls[key];choices.append(dict(name=name,source=key,cell=cell,eyeMatrix=w['unityMatrix'],lens=w['source']['lens'],sensor=w['source']['sensor']))
 attrs={k:dict(count=len(it['positionsUnity']),parameters=list(it['pointsLocalBlender']),worldUnity=it['worldUnity']) for k,it in fx['emitters'].items()}
 check(len(attrs)==8 and sum(g['count']for g in attrs.values())==9833 and len(grass['prototypes'])==8,'FX mapping')
 carriers=set(fx['systemCarrier'])|{grass['source']['id']}
 routes=read(d/'Render_Ownership_Manifest.json')
 check(len(carriers)==17 and {r['source']for r in routes['files'].values()if r['domain']=='Carrier'}==carriers,'carrier membership')
 check(all(any(r['source']==k and r['visible'] for r in routes['files'].values())for k in ['O0987','O0687']),'grass visual hosts')
 slots=read(a/'E2/Config/Tree_Species_Swap_Map.json')['slots']
 policy={'巨木葉團':'GIANT_FOLIAGE','枝端':'CROWN_TIP','喬木':'TREE_SLOT','櫻花':'CHERRY_TREE','component':'COMPONENT_REVIEW'}
 roles={key:dict(sourceCategory=v['category'],role=policy[v['category']],models=v['models'],heightM=v['heightM'],baseY=v['baseY'],activeOverride=False)for key,v in slots.items()}
 check(len(routes['frames'])==17 and len(roles)==98,'frame or swap slot inventory')
 write(d/'Handoff.json',dict(swapRoles=roles,structuralFrames=list(routes['frames']),allSystemCarriers=sorted(carriers),pilots=choices,fx=attrs,carriers=fx['systemCarrier'],rainContact=fx['rainContact'],unityRainGeometryAvailable=False,grass=grass['prototypes'],grassSource=grass['source']['id'],base=grass['baseSource'],userOverrides='Tree_Species_User_Overrides.json',heightRule='T_y = slot.baseY - newBaseY*s, M*T*S. Inherit choice scale from slot; never treat branch components as full trees.'))
 return dict(routes=44,original=original,resampled=len(paths),doors=len(doors),doorSamples=len(doors)*9,exceptionIDs=[e['point']for e in res],maxErrorM=max(e['replayErrorM']for e in res),weatherGeometry='NOT_EXPORTED',fxPoints=9833)
