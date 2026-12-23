"""Spatially distribute original leaf clusters in three dimensions before edge collapse."""
import numpy as np,json
from scipy.sparse.csgraph import connected_components
from scipy.sparse import coo_matrix
p=json.load(open('test/plan.json'))
for src,n in p['derived'].items():
 if not n['bush']:continue
 d=np.load('test/raw%02d.npz'%n['id']);v=d['v'];f=d['f'];mat=d['mat'];L=len(v)
 c,g=connected_components(coo_matrix((np.ones(len(f)*3),(f.ravel(),f[:,[1,2,0]].ravel())),(L,L)),directed=False)
 cc=g[f[:,0]];sizes=np.bincount(cc,minlength=c)
 area=np.linalg.norm(np.cross(v[f[:,1]]-v[f[:,0]],v[f[:,2]]-v[f[:,0]]),axis=1)
 centers=np.array([np.bincount(g,weights=axis)/np.maximum(np.bincount(g),1) for axis in v.T]).T
 weight=np.bincount(cc,area,minlength=c)
 m=np.array([np.bincount(cc,weights=(mat==i),minlength=c) for i in range(max(mat)+1)]).argmax(0)
 seed=set(g[np.r_[v.argmin(0),v.argmax(0)]])
 for i in set(mat):seed.add(np.argmax(np.bincount(cc,weights=area*(mat==i),minlength=c)))
 for j in [1,2]:
  az=n['tri']==74267
  limit=([0,410,86] if az else ([0,962,186] if c>2000 else [0,600,118]))[j]
  chosen=np.zeros(c,bool);dist=np.full(c,1e10)
  def mark(i):
   chosen[i]=True
   z=centers-centers[i];np.minimum(dist,np.einsum('ij,ij->i',z,z),out=dist)
  for i in sorted(seed):mark(i)
  w=(weight/weight.max())**.45
  for i in range(limit-len(seed)):mark(np.argmax(dist*w))
  gain=np.ones(c)
  for i in set(m):
   sel=(m==i)&chosen
   if not sel.any():continue
   boost=(weight[m==i].sum()/weight[sel].sum())**.48
   gain[sel]=min(boost,1.65 if j==1 else 2.75)
  gain[sizes>400]=1
  new=centers[g]+(v-centers[g])*gain[g,None]
  new=np.clip(new,v.min(0),v.max(0))
  # Keep the six original extreme vertices.
  ex=np.r_[v.argmin(0),v.argmax(0)];new[ex]=v[ex]
  np.savez('test/crown%02d-%d.npz'%(n['id'],j),co=new.astype('f'),keep=chosen[g])
  print(n['id'],j,limit,sizes[chosen].sum())
