from io_mesh import *
# Independent check for centre-ray gaps. Test all current real triangle layers and all L0 instance source triangles without the physics filter.
m=get('collision');points=np.array([j[2]for j in m['exceptions']]);B=points[:,[0,2,1]]*[-1,-1,1]
hits=collections.defaultdict(list)
def inspect(p,tri,name,ids):
 for i in ids:
  point=B[i];v=p[tri];z=v[:,:,:2]-point[:2]
  sel=((z.min(1)<=.00001)&(z.max(1)>=-.00001)).all(1)
  if not sel.any():continue
  for a,b,c in v[sel]:
   r=b-a;s=c-a;normal=np.cross(r,s)
   if abs(normal[2])<1e-12:continue
   uv=np.linalg.solve(np.stack([r[:2],s[:2]],1),point[:2]-a[:2]);h=a[2]+uv[0]*r[2]+uv[1]*s[2]
   if min(uv.min(),1-uv.sum())>-1.e-5 and point[2]-10<=h<point[2]:
    hits[i].append((name,float(point[2]-h),float(abs(normal[2])/np.linalg.norm(normal))))
for n in get('visible'):
 o=obs[n];m0=np.array(o['mat']);b=np.array(o['bbox']);mid=m0[:3,:3]@b.mean(0)+m0[:3,3];rad=abs(m0[:3,:3])@(b[1]-b[0])/2
 ix=np.where((abs(B[:,:2]-mid[:2])<=rad[:2]+.00001).all(1))[0]
 if len(ix):
  d=readmesh(o['id']);inspect(d['p']@m0[:3,:3].T+m0[:3,3],d['ix'][d['f']],n,ix)
cat=read(cfg/'Prototype_Catalog.json')['models'];F=read(cfg/'Instance_Families.json');M=np.fromfile(stream/'WorldMatrices.f32','<f4').reshape(-1,3,4);C=np.array([[-1,0,0],[0,0,1],[0,-1,0]],float)
refs=collections.defaultdict(list)
for fp in stream.glob('*_Instances.json'):
 for rows in read(fp)['cells'].values():
  for k,pt,j,*rest in rows:refs[k].append(j)
for k,indices in refs.items():
 f=F['families'][k];model=f['LOD'][0];b=np.array(cat[model]['boundsB']);ms=M[indices];A=C.T@ms[:,:,:3]@C;pos=ms[:,:,3]@C;mid=A@b.mean(0)+pos;rad=abs(A)@((b[1]-b[0])/2)
 ix,iy=np.where((abs(B[None,:,:2]-mid[:,None,:2])<=rad[:,None,:2]+.00001).all(2))
 if len(ix):
  d=readmesh(model)
  for j in np.unique(ix):inspect(d['p']@A[j].T+pos[j],d['ix'][d['f']],F['hosts'][f['host']]['name'],iy[ix==j])
extra=[dict(point=record[0],route=record[1],xyz=record[2],surfaces=sorted(hits[i],key=lambda q:q[1])[:16])for i,record in enumerate(m['exceptions'])]
save('gap',extra)
for e in extra:print(e['point'],e['route'],e['surfaces'][:2])
