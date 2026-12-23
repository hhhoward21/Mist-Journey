"""Independent section reader. Compare on-disk fields to the frozen E2 source."""
from hv_common import *
def decode(buf,x,y):
 check(len(buf)>=128,'header truncated')
 sig,version,size,cx,cy=struct.unpack_from('<4sHHii',buf)
 check((sig,version,size,cx,cy)==(b'HVC3',1,128,x,y),'version or coordinates')
 n,b,bo,io,mo,to,eo,le,total,s1,s2,s3=struct.unpack_from('<12I',buf,16)
 check(n<=257271 and b<=n and bo==128 and io==bo+b*48 and mo==io+n*32 and to==mo+n*48 and eo==to+n*16 and eo+le==total==len(buf) and (s1,s2,s3)==(32,48,16),'bad layout')
 check(buf[64:96]==hashlib.sha256(buf[:64]+bytes(32)+buf[96:]).digest(),'cell checksum')
 return (np.frombuffer(buf,'<u4',8*n,io).reshape(n,8),np.frombuffer(buf,'<f4',12*n,mo).reshape(n,3,4),np.frombuffer(buf,'<f4',4*n,to).reshape(n,4),memoryview(buf)[eo:],[struct.unpack_from('<6I6f',buf,128+i*48) for i in range(b)])
def validate(a,d):
 models,fi,cc,reg,M=load_data(a);T=read(d/'Global_String_and_Family_Table.json')
 keys=[v['key']for v in T['families']];modelsById=['']+[q['id']for q in T['models']]
 check(set(cc)==set(T['cells'])=={p.stem for p in (d/'Cells').glob('*.hvcell')},'missing or extra cell')
 check(len(set(keys))==len(keys)==len(fi['families']),'family dictionary')
 check(set(modelsById[1:])==set(models),'prototype dictionary')
 for f in T['families']:
  source=fi['families'][f['key']]
  check(all(source[q]==f[q] for q in source) and [modelsById[i]for i in f['models']]==source['LOD']and f['viewLimit']==fi['hosts'][source['host']]['viewLimit'],'family mismatch')
 src=[None]*len(M);counts=Counter();ident=set();pos=set();mask=np.zeros(len(M),'?');back=np.empty_like(M)
 for table,cells in tables(a):
  for cell,rows in cells.items():
   counts[table]+=len(rows)
   for row in rows:
    uid=(fi['families'][row[0]]['host'],row[1]);check(uid not in ident and 0<=row[2]<len(M)and src[row[2]]is None,uid);ident.add(uid);src[row[2]]=(cell,row)
 check(counts=={'Tree':59877,'Flora':133702,'Arch_and_Rock':63692},counts)
 nB=0;biggest=0;empty=[];largest=b'';coll=0;attributes=0;ct=Counter();maxTint=0
 for cell,stats in T['cells'].items():
  x,y=map(int,cell.split('_'));raw=(d/'Cells'/(cell+'.hvcell')).read_bytes()
  check(sha(raw)==stats['sha256'],cell)
  ids,mats,color,aux,batches=decode(raw,x,y);n=len(ids);check(n==stats['count']==sum(cc[cell]['records'].values())and len(batches)==stats['batches'],cell)
  if not n:empty.append(cell)
  if len(raw)>len(largest):largest=raw;testcell=(x,y)
  if n:maxTint=max(maxTint,float(color.max()))
  idx=ids[:,2];check(len(set(idx.tolist()))==n and not mask[idx].any(),cell);mask[idx]=True;back[idx]=mats
  expect=np.ones((n,4),'f');offset=0
  for j,(fam,point,mrow,seed0,proxy,negative,start,size) in enumerate(ids.tolist()):
   original,row=src[mrow];k,pt,j0,p,q,s,*attrs=row;h=fi['families'][k]['host'];hc=fi['hosts'][h]
   check(keys[fam]==k and original==cell and pt==point and j0==mrow and math.floor(-p[0]/128)==x and math.floor(-p[2]/128)==y,('identity',cell,j))
   check(seed0==seed(h,point) and modelsById[proxy]==reg['instanceFamilyToPrototype'].get(k,''),'seed/collider')
   coll+=int(proxy!=0)
   check(offset==start and (start+size)<=len(aux),'extra range')
   check(list(struct.unpack_from('<10d',aux,offset))==p+q+s,'TRS')
   offset+=80
   for col,vs,layout in zip(hc['extraColumns'],attrs,T['hosts'][h]['extraLayout'],strict=True):
    check(layout['name']==col and layout['length']==len(vs),'field schema')
    typ='q'if isinstance(vs[0],int)else 'd'
    check((layout['dtype']=='i64')==(typ=='q') and list(struct.unpack_from('<'+typ*len(vs),aux,offset))==vs,'extra values')
    if col in ('instance_tint','B41_pigment'):expect[j]=vs;ct[col]+=1
    attributes+=1;offset+=8*len(vs)
   check(offset==start+size,'row length')
  check(offset==len(aux)and np.array_equal(expect,color),'extra or tint mismatch')
  start=0;ds=np.linalg.det(mats[:,:,:3].astype('d'))
  for k,sign,first,count,prox,sub,*box in batches:
   check(first==start and 0<count<=511 and first+count<=n,'batch span')
   sl=slice(first,first+count);block=ids[sl];w=mats[sl].astype('d')
   check(np.all(block[:,0]==k)and np.all(block[:,4]==prox)and np.all(block[:,5]==sign)and np.all((ds[sl]<0)==sign),'batch key')
   uv=np.floor(-w[:,[0,2],3]/32).astype('i')%4;check(np.all(uv[:,0]+4*uv[:,1]==sub),'subcell')
   b=np.asarray(T['families'][k]['localUnityBounds'])
   choices=np.indices((2,2,2)).reshape(3,-1).T;corners=b[choices,np.arange(3)]
   vertices=corners@w[:,:,:3].transpose(0,2,1)+w[:,None,:,3]
   check(np.all(vertices>=np.array(box[:3])-1e-8)and np.all(vertices<=np.array(box[3:])+1e-8),'batch AABB')
   nB+=1;biggest=max(biggest,count);start+=count
  check(start==n,'missing batch')
 check(mask.all() and back.tobytes()==M.tobytes()and len(empty)==5,'matrix order or cells')
 edge=[-256.00001,-256.,-128.0001,-128.,-.0001,0.,.0001,127.99999,128.,128.0001]
 check([math.floor(-v/128)for v in edge]==[2,2,1,1,0,0,-1,-1,-1,-2],'grid boundary')
 tests=[]
 for name,bad in [('truncated',largest[:-1]),('version',largest[:4]+b'\x02\0'+largest[6:]),('corrupt',largest[:-1]+bytes([largest[-1]^1])),('wrongCell',largest)]:
  try:decode(bad,*(testcell if name!='wrongCell'else (99,-9)))
  except ValueError:tests.append(name);continue
  raise AssertionError(name)
 testlin=np.array([np.diag([-1.,2.,1]),np.diag([1.e-10,1.,1.])]);check((np.linalg.det(testlin)<0).tolist()==[True,False],'synthetic signs')
 return dict(cells=len(cc),populated=len(cc)-len(empty),pureStatic=sorted(empty),instances=len(ident),counts=counts,batches=nB,maxBatch=biggest,colliderRows=coll,tinted=ct,maxTint=maxTint,extraFields=attributes,byteEqual=True,matrixMaxError=float(np.max(abs(M-back))),sourceSHA=sha(M.tobytes()),restoredSHA=sha(back.tobytes()),rejected=tests,syntheticNegativeAndTinyPositive=True,gridBoundaryTests=len(edge),validatedBounds=nB)
