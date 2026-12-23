from pathlib import Path
import sys
import bpy as b, ctypes as ct,os,numpy as np,json,collections,resource,subprocess,tempfile
P=Path(__file__).resolve().parent
sys.path.insert(0,str(P))
from common44 import *
temp=tempfile.TemporaryDirectory();lib=Path(temp.name)/'route.so'
subprocess.check_call(['g++','-O3','-shared','-fPIC',str(P/'b4_routes.cpp'),'-o',str(lib)])
so=ct.CDLL(str(lib));ptr=ct.c_void_p;so.start.argtypes=[ct.c_int,ptr];so.test.argtypes=[ct.c_int,ptr,ct.c_int,ptr,ptr,ptr]
rows=json.load(open(P/'assets/routes.json'));pts=[];names=[];starts={};routes={}
def track(k,p):
 d=np.linalg.norm(np.diff(p,axis=0),axis=1);x=np.r_[0,np.cumsum(d)];u=np.linspace(0,x[-1],int(np.ceil(x[-1]/.18))+1)
 starts[k]=len(pts);interp=np.array([np.interp(u,x,a)for a in p.T]).T;pts.extend(interp);names.extend([k]*len(u));routes[k]=dict(samples=len(u),length=x[-1],interval=float(u[1]))
for k,p in rows.items():track(k,np.array(p)[:,[0,2,1]]*[1,-1,1])
base=len(pts)
for j,(p,n) in enumerate(json.load(open(P/'assets/doors.json'))):
 p=np.array(p);n=np.array(n);track('door %03d'%j,np.array([p+2.17*n+[0,0,.11],p+.76*n+[0,0,.18]]))
items=np.array(pts);boxes=np.ascontiguousarray(np.c_[items-[0,0,.6425],np.tile([.36,.36,.9425],(len(items),1))],'d')
so.start(len(pts),boxes.ctypes.data)
meshCache={}
b.context.view_layer.update()
dg=b.context.evaluated_depsgraph_get()
counts=collections.Counter();hits=collections.defaultdict(set);total=collections.Counter()
# Bounds of each evaluated mesh under the full instance matrix. No node graph overrides.
libp=Path(temp.name)/'pass.cpp'
libp.write_text('''
#include "b4_routes.cpp"
extern "C" int nearBox(const double*v, const double*w){
 double p[3],q[3];
 for(int i=0;i<3;++i){
  p[i]=q[i]=w[4*i+3];
  for(int j=0;j<3;++j){double a=w[4*i+j]*v[j],b=w[4*i+j]*v[j+3];p[i]+=min(a,b);q[i]+=max(a,b);}
 }
 if ((q[0]-p[0])*(q[1]-p[1])>1300.)return 1;
 for(int x=cell(p[0]-.37);x<=cell(q[0]+.37);++x)for(int y=cell(p[1]-.37);y<=cell(q[1]+.37);++y){
   auto it=cells.find(hashxy(x,y));if(it==cells.end())continue;
   for(int k:it->second){ auto h=boxes[k].h,o=boxes[k].c;
    if(p[0]>o.x+h.x||q[0]<o.x-h.x||p[1]>o.y+h.y||q[1]<o.y-h.y||p[2]>o.z+h.z||q[2]<o.z-h.z)continue;
    return 1;
   }
 }
 return 0;
}''')
dest=str(libp)+'.so'
subprocess.check_call(['g++','-O3','-shared','-fPIC','-I',str(P),str(libp),'-o',dest])
so=ct.CDLL(dest);so.start.argtypes=[ct.c_int,ptr];so.test.argtypes=[ct.c_int,ptr,ct.c_int,ptr,ptr,ptr];so.test.restype=ct.c_int
so.nearBox.argtypes=[ptr,ptr];so.start(len(pts),boxes.ctypes.data)
ans=np.zeros(len(names),'i')
for it in dg.object_instances:
 if it.object.type!='MESH':continue
 o=it.object;host=it.parent.original if it.is_instance and it.parent else o.original
 name=host.name;m=o.data
 if not len(m.polygons):continue
 counts['instances' if it.is_instance else 'objects']+=1
 key=(m.as_pointer(),len(m.vertices),len(m.polygons))
 if key not in meshCache:
  v=raw(m.vertices,'co',3,'f').reshape(-1,3)
  tri=raw(m.loop_triangles,'vertices',3,'i').reshape(-1,3)
  box=np.ascontiguousarray(np.r_[v.min(0),v.max(0)],'d')
  assert np.isfinite(box).all()
  meshCache[key]=(v,tri,box)
 v,tri,box=meshCache[key];W=np.ascontiguousarray(it.matrix_world,'d')
 total[name]+=1
 if not so.nearBox(box.ctypes.data,W.ctypes.data):continue
 counts['narrow']+=1;counts['triangles']+=len(tri)
 ans.fill(0)
 if so.test(len(v),v.ctypes.data,len(tri),tri.ctypes.data,W.ctypes.data,ans.ctypes.data):
  hits[name].update(np.flatnonzero(ans).tolist())
k=sys.argv[-1]
summary=dict(scan=k,frame=S.frame_current,counts=counts,objects=total,routes=routes,samples=len(pts),walkPoints=base,doors=len(routes)-44,locations={n:sorted(ids)for n,ids in hits.items()},uniqueMeshes=len(meshCache),peakKiB=resource.getrusage(resource.RUSAGE_SELF).ru_maxrss)
dest=Path(sys.argv[-2]);dest.mkdir(exist_ok=True)
(dest/('Routes'+k+'.json')).write_text(json.dumps(summary,ensure_ascii=False))
print('COMPLETE',counts,len(total),len(hits),len(pts),summary['peakKiB'],flush=True)
