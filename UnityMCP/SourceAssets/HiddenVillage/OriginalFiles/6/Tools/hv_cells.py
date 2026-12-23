from hv_common import *
def compile_cells(a,d):
 m,F,cc,reg,M=load_data(a);resolved=read(a/'Resolved_Models.json')['models']
 swap=read(a/'E2/Config/Tree_Species_Swap_Map.json')['slots'];picks=read(a/'E2/Config/B3_Slot_Override_Manifest.json')
 check(len(picks['slots'])==483 and all(r['resolved']in m or r['status']=='EMPTY_RESERVED' for r in picks['slots']),'Unresolved slot')
 check(len(m)==len(resolved)==898 and set(m)==set(resolved),'Unresolved prototype')
 hosts=F['hosts'];families=F['families'];fk=sorted(families);idx={n:i for i,n in enumerate(fk)}
 keys=sorted(m);numbers={n:i+1 for i,n in enumerate(keys)}
 catalog=[dict(id=k,paths=resolved[k],triangles=m[k]['tri'],bounds=bounding(xyz(m[k]['boundsB'])),kind=m[k]['family']) for k in keys]
 mapping=reg['instanceFamilyToPrototype'];data=[];radii=[];proxy=[]
 for k in fk:
  family=families[k];h=hosts[family['host']];b=np.array(bounding(np.vstack([xyz(m[x]['boundsB']) for x in family['LOD']])))
  radii.append([b.mean(0),(b[1]-b[0])/2]);pid=numbers[mapping[k]] if k in mapping else 0
  proxy.append(pid)
  data.append(dict(**family,key=k,models=[numbers[x]for x in family['LOD']],viewLimit=h['viewLimit'],collider=pid,localUnityBounds=b,swapSlot=family['species']if family['species']in swap else None))
 bycell=collections.defaultdict(list);layout={};tints=Counter()
 for kind,tree in tables(a):
  for cell,rows in tree.items():
   check(cell in cc,cell)
   for row in rows:
    k,point,j,pos,rot,scale,*extra=row;fam=families[k];h=fam['host'];cols=hosts[h]['extraColumns']
    check(len(extra)==len(cols) and fam['category']==kind and len(pos)==3 and len(rot)==4 and len(scale)==3,(cell,k))
    if h not in layout:
     schema=[dict(name=n,length=len(v),dtype='i64'if type(v[0])is int else 'f64')for n,v in zip(cols,extra)]
     hosts[h]['extraLayout']=schema;layout[h]=struct.Struct('<10d'+''.join(('q'if s['dtype']=='i64'else 'd')*s['length'] for s in schema))
    buf=layout[h].pack(*pos,*rot,*scale,*(x for v in extra for x in v))
    tint=[1,1,1,1]
    for key,v in zip(cols,extra):
     if key in ('instance_tint','B41_pigment'):tint=v;tints[key]+=1
     if key=='B3_asset':check(v[0]==fam['pickIndex'],(h,k,v))
    bycell[cell].append((idx[k],point,j,seed(h,point),tint,buf))
 r=np.array(radii);proxy=np.array(proxy,'<u4');out=d/'Cells';out.mkdir()
 info={};counts=Counter();batchTotal=0;largest=0
 for key in sorted(cc):
  x,y=map(int,key.split('_'));rows=bycell[key];n=len(rows);batches=bytearray();aux=bytearray()
  packed=np.zeros((n,8),'<u4');tint=np.empty((n,4),'<f4')
  f=np.array([v[0]for v in rows],int);ids=np.array([v[2]for v in rows],int)
  w=M[ids].astype('d');det=np.linalg.det(w[:,:,:3]);neg=(det<0).astype(int)
  check(np.all(det!=0),('degenerate',key));counts['negative']+=int(neg.sum());counts['tinyValid']+=int(np.sum((abs(det)<1.e-6)&(det!=0)))
  c=-w[:,[0,2],3];check(np.all(np.floor(c/128)==np.array([x,y])),('grid',key))
  quadrant=np.floor(c/32).astype('i')%4;local=quadrant[:,0]+quadrant[:,1]*4
  order=np.lexsort((ids,local,neg,f))
  groups=(f*32+neg*16+local)[order];linear=w[:,:,:3]
  mid=np.einsum('ijk,ik->ij',linear,r[f,0])+w[:,:,3];rad=np.einsum('ijk,ik->ij',abs(linear),r[f,1])
  for block in np.split(np.arange(n),np.flatnonzero(np.diff(groups))+1):
   for q in range(0,len(block),511):
    sub=block[q:q+511];sel=order[sub];first=int(sel[0]);fam=f[first]
    lo=np.nextafter(np.min(mid[sel]-rad[sel],axis=0).astype('f'),-np.inf,dtype='f')
    hi=np.nextafter(np.max(mid[sel]+rad[sel],axis=0).astype('f'),np.inf,dtype='f')
    batches.extend(struct.pack('<6I6f',fam,int(neg[first]),int(sub[0]),len(sel),int(proxy[fam]),int(local[first]),*lo,*hi))
    largest=max(largest,len(sel))
  for j,i in enumerate(order):
   family,pt,mrow,stable,color,attrs=rows[i];packed[j]=[family,pt,mrow,stable,proxy[family],neg[i],len(aux),len(attrs)];tint[j]=color;aux.extend(attrs)
  check(np.isfinite(tint).all(),'invalid tint')
  nb=len(batches)//48;batchTotal+=nb;meta=128+len(batches);matrix=meta+n*32;color=matrix+n*48;attributes=color+n*16
  blob=bytearray(128)+batches+packed.tobytes()+M[ids[order]].tobytes()+tint.tobytes()+aux
  struct.pack_into('<4sHHii12I',blob,0,b'HVC3',1,128,x,y,n,nb,128,meta,matrix,color,attributes,len(aux),len(blob),32,48,16)
  blob[64:96]=hashlib.sha256(blob).digest()
  fn=out/(key+'.hvcell');fn.write_bytes(blob)
  info[key]=dict(count=n,batches=nb,bytes=len(blob),sha256=sha(blob),bounds=cc[key]['bounds'],neighbors=cc[key]['neighbors'],dependencies=cc[key]['dependencies'],herb=cc[key].get('herb'))
 table=dict(schema=1,space='Unity metres. DO NOT reflect matrices or add grid origin.',cellSize=128,subcellSize=32,models=catalog,families=data,hosts=hosts,cells=info,materialKeys=sorted(read(a/'E2/Materials/Material_Rebuild_Spec.json')['materials']),reservedSlots=[s for s in picks['slots']if s['status']=='EMPTY_RESERVED'],collisionRegistry='E1/Colliders/Registry.json',counts=dict(counts),tints=tints)
 write(d/'Global_String_and_Family_Table.json',table)
 return dict(batchCount=batchTotal,maxBatch=largest,counts=counts,tints=tints,bytes=sum(r['bytes']for r in info.values()))
