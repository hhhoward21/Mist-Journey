from core import *
def raw_data(o,d,world=False):
 # Per Blender corner before welding, in Blender coordinates.
 v=d['p'].astype('d');ix=d['ix'];N=d['n'];q=np.array(o['mat'])
 if world:v=v@q[:3,:3].T+q[:3,3];N=unit(N@np.linalg.inv(q[:3,:3]))
 N=N.astype('f')
 N[np.linalg.norm(N,axis=1)<1e-10]=[0,0,1]
 a={'NORMAL':N}
 for j,label in enumerate(o['uv']):
  if 'uv'+str(j)not in d:continue
  u=d['uv'+str(j)].copy()
  if j==0 and 'flow'not in label.lower():u[:,1]=1-u[:,1]
  a['TEXCOORD_'+str(j)]=u
 layers={nm:dm for nm,tp,dm in o['attributes']}
 def project(x,name):
  dm=layers[name]
  if dm=='POINT':return x[ix]
  if dm=='CORNER':return x
  if dm=='FACE':
   arr=np.empty((len(ix),x.shape[1]),x.dtype);arr[d['f']]=x[d['poly']][:,None];return arr
 for j,k in enumerate(o['color']):
  if 'col'+str(j)not in d:continue
  x=project(d['col'+str(j)],k)
  if k in ('HV_Wind','HV_Mask') and x.shape[1]==4:
   # BYTE_COLOR data channels stored as original byte values in sRGB encoding.
   x=x.copy()
   if (k,'BYTE_COLOR','POINT') in [tuple(z)for z in o['attributes']]:
    rgb=x[:,:3];x[:,:3]=np.rint(np.where(rgb<.0031308,rgb*12.92,1.055*rgb**(1/2.4)-.055)*255)/255
   s=1 if k=='HV_Wind'else 3
   for i in [0,1]:a['TEXCOORD_'+str(s+i)]=x[:,i*2:i*2+2]
  else:
   a['COLOR_'+str(j) if k=='Color' or k=='Col' or k=='COLOR_0' else '_'+safe(k)]=x
   if j==0 and 'COLOR_0'not in a and k!='_WATERPATH':a['COLOR_0']=x
 for k in d:
  if not k.startswith('at'):continue
  name=k[2:]
  if name in ['sharp_edge','v77_node','instance_tint','scale','rotation','B4_axis','B41_fibre'] and name in ['sharp_edge','instance_tint','scale','rotation']:continue
  x=project(d[k],name)
  if x is not None and x.shape[1]<=4:a['_'+safe(name)]=x.astype('f',copy=False)
 if 'TEXCOORD_1'in a and 'TEXCOORD_0'not in a:a['TEXCOORD_0']=np.zeros((len(ix),2),'f')
 return v,a
def safe(n):return re.sub('[^A-Za-z0-9_]+','_',n).strip('_').upper()
def weld(ps,channels):
 d={'POSITION':ps.astype('f')};d.update({k:v.astype('f',copy=False)for k,v in channels.items()})
 f=np.ascontiguousarray(np.hstack(list(d.values())));f[f==0]=0
 if not np.isfinite(f).all():raise ValueError('non-finite')
 _,i,inv=np.unique(f.view('V'+str(f.shape[1]*4)).ravel(),return_index=True,return_inverse=True)
 return {k:v[i] for k,v in d.items()},inv.ravel().reshape(-1,3)
def write_model(path,ps,channels,mi,mat,meta,origin=(0,0,0),start=0):
 paths=[]
 if not len(ps):return paths
 if len(ps)>228000:
  for j in range(0,len(ps),228000):paths+=write_model(path,ps[j:j+228000],{k:u[j:j+228000]for k,u in channels.items()},mi[j//3:(j+228000)//3],mat,meta,origin,start+len(paths))
  return paths
 local=ps-np.asarray(origin);channels=channels.copy()
 if 'NORMAL'in channels:channels['NORMAL']=yUp(channels['NORMAL'])
 a,f=weld(yUp(local),channels)
 if len(a['POSITION'])>=65000:
  k=len(mi)//2
  if 'NORMAL'in channels:
   nn=channels['NORMAL'];channels['NORMAL']=nn[:,[0,2,1]]*np.array([1,-1,1],'f')
  for s,e in [(0,k),(k,len(mi))]:paths+=write_model(path,ps[3*s:3*e],{n:v[3*s:3*e]for n,v in channels.items()},mi[s:e],mat,meta,origin,start+len(paths))
  return paths
 fname=path.parent/(path.name+'_%03d.glb'%start)
 fname.parent.mkdir(parents=True,exist_ok=True)
 gl={'asset':{'version':'2.0','generator':'Hidden Village E2'},'scene':0,'scenes':[{'nodes':[0]}],'nodes':[{'mesh':0,'name':path.name}],'accessors':[],'bufferViews':[],'materials':[]}
 if np.any(origin):gl['nodes'][0]['translation']=yUp(np.array(origin,float)).tolist()
 bb=bytearray()
 def push(x,kind,target):
  x=np.ascontiguousarray(x);n=len(gl['accessors'])
  bb.extend(b'\0'*(-len(bb)%4));gl['bufferViews'].append(dict(buffer=0,byteOffset=len(bb),byteLength=x.nbytes,target=target));bb.extend(x.tobytes())
  ac=dict(bufferView=n,componentType=kind,count=len(x),type='SCALAR'if x.ndim==1 or x.shape[1]==1 else 'VEC%d'%x.shape[1])
  if n==0:ac['min'],ac['max']=bbox(x)
  gl['accessors'].append(ac)
  return n
 ids={k:push(x,5126,34962)for k,x in a.items()};pr=[]
 for ix in np.unique(mi):
  idx=len(pr);k=mat[ix] if ix<len(mat)and mat[ix] else 'Builtin|Unassigned'
  pr.append(dict(attributes=ids,material=idx,indices=push(f[mi==ix].astype('<H').ravel(),5123,34963)))
  gl['materials'].append(dict(name=k,extras={'sourceSlot':int(ix),'rebuildKey':k}))
 gl['meshes']=[dict(primitives=pr,extras=meta)];gl['buffers']=[dict(byteLength=len(bb))]
 jb=json.dumps(gl,ensure_ascii=False,separators=(',',':'),default=conv).encode();jb+=b' '*(-len(jb)%4);bb+=b'\0'*(-len(bb)%4)
 import struct
 with fname.open('wb')as file:
  file.write(struct.pack('<4sIII4s',b'glTF',2,28+len(jb)+len(bb),len(jb),b'JSON'));file.write(jb);file.write(struct.pack('<I4s',len(bb),b'BIN\0'));file.write(bb)
 paths.append(dict(path=fname.relative_to(out).as_posix(),tri=len(mi),v=len(a['POSITION']),boundsB=bbox(ps),materials=[r['name']for r in gl['materials']],sha256=sha(fname)))
 return paths
def readglb(path):
 import struct
 raw=P(path).read_bytes();mg,ver,sz,jlen,jm=struct.unpack_from('<4sIII4s',raw)
 assert sz==len(raw)and mg==b'glTF'and ver==2
 g=json.loads(raw[20:20+jlen]);bf=raw[28+jlen:];assert 0<=len(bf)-g['buffers'][0]['byteLength']<=3
 aa=attrs(g,bf);pp=g['meshes'][0]['primitives'];a={k:aa[i]for k,i in pp[0]['attributes'].items()};tri=[aa[p['indices']].reshape(-1,3)for p in pp];return a,tri,g
