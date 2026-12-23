from common44 import *
import csv
T=Path('test');V=Path('base/Validation');IDX=V/'data';E=Path('E')
def rows(fn):return list(csv.DictReader((IDX/fn).open(encoding='utf-8-sig')))
def catalog():
 objects={o['object']:o for o in rows('Object_Census.csv')};hosts={}
 for h in rows('Point_hosts.csv'):
  name=h['object'];rec=objects[name];grp=json.loads(rec['collection'])[0];count=int(h['instances'])
  if not count:continue
  if rec['category']=='1' and grp[:2]in [str(x)for x in range(17,24)]:kind='C'
  elif rec['category']=='2' and grp.startswith(('06_','07_')):kind='derived'
  elif name.startswith('B41 • tea')and name.endswith('fitted sprays'):kind='fitted'
  else:continue
  src=json.loads(h['prototype']);act=json.loads(h['byEval']);pname=next(iter(act));tri=int(objects[pname]['triangles'])
  hosts[name]=dict(kind=kind,src=src,active=act,tri=tri,n=count,id=h['id'],cost=count*tri)
 return hosts
def sourceSig(m):
 return [sha(raw(m.vertices,'co',3)),sha(raw(m.loop_triangles,'vertices',3,'i')),sha(raw(m.polygons,'material_index',1,'i')),sha(raw(m.corner_normals,'vector',3)),sha(raw(m.uv_layers[0].data,'uv',2))if m.uv_layers else '',[s.name if s else None for s in m.materials]]
def cameraSetup(j,settings):
 if j!=6:return D.objects[settings['cameras'][j-1]]
 from mathutils import Vector
 # Test-only observer. This camera is never saved or linked to the production file.
 cam=D.objects.new('E1 Tea garden survey',D.cameras.new('Tea review lens'))
 S.collection.objects.link(cam);cam.data.lens=settings['tea']['lens'];cam.data.clip_end=2400
 cam.location=settings['tea']['eye']
 cam.rotation_euler=(Vector(settings['tea']['look'])-cam.location).to_track_quat('-Z','Y').to_euler()
 return cam
def setmode(mode):
 if mode!='B':
  S['HV_Flora_LOD_Mode']=int(mode=='A');S.update_tag()
 return update()
