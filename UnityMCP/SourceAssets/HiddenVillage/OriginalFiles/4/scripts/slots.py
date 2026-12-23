from io_mesh import *
order=read(hist/'Sources/B3_GN_Order.json');assert len(br)==483
result=[];used=get('variants');cfgs=aud['controls']
redir={}
for d in aud['bank']['entries'].values():
 for name in d['prototype']:
  if name.startswith('B3.Field'):redir[name.split('.')[1]]=[name]+[x['name'] for x in d['levels']]
for host,el in cfgs.items():
 pn=obs[host]['props'].get('B3_field');old=next(h for h in hh if h['object']==host)
 if not pn and ('Field'+str(old['source'])) in order:pn='Field'+str(old['source'])
 if pn and el['kind']=='derived':redir[pn]=el['variants'][0][1:]
def detail(r):
 k=r['asset'];i=int(r['collection'][-1]);n=r['object'];o=obs[n];assert int(r['triangles'])==o['tri'] and order[int(r['actualPick'])]==k
 fn='Models/'+k+'_LOD'+str(i)+'.gltf';path=B3/fn
 z,ix,g=oldmesh(path);oldtri=sum(len(f)for f in ix)
 s=dict(name=n,model=k,lod=i,pickIndex=int(r['actualPick']),storedIndex=int(r['storedIndex']),tri=o['tri'],oldTri=oldtri,oldVertices=len(z['POSITION']),old=fn,gltfSHA=sha(path),binSHA=sha(path.with_suffix('.bin')),status='EMPTY_RESERVED',redirect=redir.get(k,[None]*3)[i],sourceMaterials=o['materials'])
 if not o['tri']:return s
 d=readmesh(o['id']);verts=d['ix'][d['f']]
 s['status']='OVERRIDE_GEOMETRY'
 s['topologyMatch']=len(d['p'])==len(z['POSITION'])and np.array_equal(np.vstack(ix),verts)
 s['sourceTrianglesSHA']=hs(np.ascontiguousarray(verts,dtype='i'))
 if not s['topologyMatch']:return s
 v,a=raw_data(o,d);a['NORMAL']=yUp(a['NORMAL'])
 if not o['uv']:a['TEXCOORD_0']=np.broadcast_to(np.array([0,1],'f'),(len(d['ix']),2))
 e={'POSITION':float(abs(yUp(d['p'])-z['POSITION']).max())}
 for name,x in a.items():
  if name in z:e[name]=float(abs(x-z[name][d['ix']]).max())
 s['maxDelta']=e;s['semanticChannels']=sorted(a)
 s['channelSchemaMatch']=set(a)==(set(z)-{'POSITION'})
 mi=d['mi'];end=np.cumsum([0]+[len(f) for f in ix])
 s['slotMap']=[sorted(set(mi[l:h].tolist()))for l,h in zip(end,end[1:])]
 s['drawMaterials']=[o['materials'][slt[0]]if slt and slt[0]<len(o['materials'])else 'Builtin|Unassigned' for slt in s['slotMap']]
 s['sourceChannelSHA']=hs(b''.join(np.ascontiguousarray(a[u]).tobytes() for u in sorted(a)))
 match=s['channelSchemaMatch']and all(len(q)==1 for q in s['slotMap'])and all(x<=dict(POSITION=.000123,TEXCOORD_0=.000123,NORMAL=.0046,COLOR_0=.0066).get(ch,1e-6)for ch,x in e.items())
 if match and not (k.startswith('Field') and k in redir):
  s['status']='REUSE_WITH_LOCAL_SPLIT' if s['oldVertices']>=65000 else 'REUSE_B3_UNITY'
 return s
# Measured E1 maximum-scale recovery errors from the full first-pass readback.
scaleRejected=['B3.Camphor_Crown.L2', 'B3.Field1304.L0', 'B3.Field1304.L2', 'B3.Field1305.L0', 'B3.Field1305.L2', 'B3.Grove_1A.L2', 'B3.Grove_1B.L2', 'B3.Grove_2A.L2', 'B3.Grove_2B.L2', 'B3.Grove_3A.L2', 'B3.Grove_3B.L2', 'B3.Grove_4A.L2', 'B3.Grove_4B.L2', 'B3.Grove_5A.L2', 'B3.Grove_5B.L2']
for r in br:
 s=detail(r)
 if s['name'] in scaleRejected:
  s.update(status='OVERRIDE_GEOMETRY',reason='B3 quantisation amplified by the current instance scale exceeds 0.5 mm')
 result.append(s)
 if len(result)%60==0:print(len(result),flush=True)
assert sum(r['oldTri']!=r['tri']for r in result)==81
print(collections.Counter(r['status'] for r in result));print('redirect',sorted(redir))
save('slots',result);save('redirect',redir)
