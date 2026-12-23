"""Small diagnostic slices. Do not instantiate the complete village from an Editor menu."""
from hv_common import *
def build(a,d):
 S=read(a/'E1/Surface_Index.json');T=read(d/'Global_String_and_Family_Table.json')
 owned=read(d/'Render_Ownership_Manifest.json')['files'];geo=read(d/'Vertex_Channel_Manifest.json')['files']
 m={v['id']:v for v in T['models']};families=T['families'];refs=read(d/'Handoff.json')['pilots']
 pilots=[];pilotsum=[]
 def add(name,anchor,eye,target,filterFn,radius,cap=32,only=None,lod=1):
  files=sorted({p['path']for r in S for p in r['parts']if r['layer']in ('Near','Surface') and filterFn(r,p,owned[p['path']]['cell'])})
  check(files and all(owned[p]['visible']for p in files),'empty pilot '+name)
  raw=(d/'Cells'/(anchor+'.hvcell')).read_bytes()
  n,_,_,io,mo=struct.unpack_from('<5I',raw,16)
  w=np.frombuffer(raw,'<f4',12*n,mo).reshape(n,3,4);ids=np.frombuffer(raw,'<u4',n*8,io).reshape(n,8)
  dist=np.linalg.norm(w[:,:,3]-target,axis=1);picks=[]
  for i in np.argsort(dist,kind='stable'):
   family=families[int(ids[i,0])]
   if dist[i]>radius or len(picks)>=cap:break
   if only and not only(family):continue
   if family['viewLimit'] and np.linalg.norm(w[i,:,3]-eye)>family['viewLimit']:continue
   if family['tri'][lod]>76000:continue
   picks.append(int(i))
  allpaths=set(files)
  for i in picks:allpaths.update(m[families[int(ids[i,0])]['LOD'][lod]]['paths'])
  nbytes=sum((a/p).stat().st_size for p in allpaths)
  check(nbytes<96000000 and len(allpaths)<250,'diagnostic slice too large')
  pilots.append(dict(name=name,cell=anchor,eye=eye,target=target,files=files,rows=picks,level=lod))
  pilotsum.append(dict(name=name,cell=anchor,staticUris=len(files),instances=len(picks),uniqueMeshes=len(allpaths),sourceBytes=nbytes))
 add('A  跨谷水橋','1_4',[-100,51,-575],[-191,4,-617],lambda r,p,c:r['kind']=='Valley_Aqueduct'or r['water']=='aqueduct'or (r['kind']=='Horizon_Shell'and c in ('1_4','1_5')),100)
 add('B  村落與書院','1_0',[-196,52,-5],[-148,10,-56],lambda r,p,c:c=='1_0' and (r['source']=='O0987' or r['name'].startswith(('ThreeStoreyArchive','Academy Wings'))),85)
 add('B2  適配茶籬','-4_2',[465,9,-338],[464,5,-351],lambda r,p,c:c=='-4_2'and r['source']=='O0987',18,32,lambda f:f['host']in ('O2179','O2180','O2181'))
 add('C  東北遺跡','6_1',[-758,50,-67],[-836,26,-146],lambda r,p,c:r['source']in ('O1277','O0863')or (r['source']=='O0987'and c in ('6_1','6_0')),120,48,lambda f:f['category']=='Tree')
 add('D  活樹根橋','4_-4',[-620,25,450],[-620,9,405],lambda r,p,c:r['kind']=='Root_Bridge'or (r['source']=='O0987' and c in ('4_-4','5_-4')),75)
 add('E  靜湖與船屋','3_-6',[-427,19,715],[-446,1,751],lambda r,p,c:c=='3_-6' and (r['source']=='O0987' or r['water']=='lake' or any(i in r['name'].lower()for i in ['dock','boat','pier','quay','landing','shoal','jetty'])),64)
 check(len(pilots[2]['rows'])>0,'no tea')
 write(d/'Diagnostic_Slices.json',dict(note='Bounded diagnostic subsets, not E3B streaming. LOD1 for representatives by default.',pilots=pilots,summary=pilotsum))
 return pilotsum
