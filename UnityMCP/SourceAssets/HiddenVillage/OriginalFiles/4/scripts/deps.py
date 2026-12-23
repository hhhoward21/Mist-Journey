from core import *
from zipfile import ZipFile
sources=get('sources');packs={};external=[];textures={};lookup={}
for fname,s in sources.items():
 assert sha(P('Review')/fname)==s['sha256']
 if not any(k in fname for k in ('4A_Shared','4B_Nature','B3_Unity')):continue
 packs[fname]=s
 if 'B3_Unity'in fname:b3=fname;continue
 for n in ZipFile(P('Review')/fname).namelist():
  if n.startswith('textures/HV_'):
   digest=sha(P('src')/n);file='Textures/'+P(n).name
   external.append(dict(zip=fname,member=n,path=file,sha256=digest));textures[digest]=file
cat=read(cfg/'Prototype_Catalog.json');needed=set()
for k,m in cat['models'].items():
 if m['kind']=='GLB':continue
 p=B3/m['old'];g=read(p);needed.update(P(z['uri']).name for z in g.get('images',[]))
 for f in (p,p.with_suffix('.bin')):
  name=f.relative_to(B3).as_posix();external.append(dict(zip=b3,member='Unity/'+name,path='B3/'+name,sha256=sha(f)))
for f in sorted((B3/'Textures').glob('*')):
 key=sha(f);path=textures.get(key,'B3/Textures/'+f.name)
 lookup[f.name]=dict(sha256=key,required=f.name in needed,duplicate=key in textures,canonical=path)
 if f.name in needed and key not in textures:external.append(dict(zip=b3,member='Unity/Textures/'+f.name,path=path,sha256=key))
assert len(textures)==140 and len(lookup)==34 and sum(z['duplicate']for z in lookup.values())==7
internal={f.relative_to(out).as_posix():sha(f) for d in [E1,E2] for f in sorted(d.rglob('*')) if f.is_file()}
prefix='Hidden_Village_v78-B4.4E2_Unity_'
packs2=[prefix+'E1_World.zip',prefix+'E2_Prototypes_and_Instances.zip']
dump(out/'Dependency_Manifest.json',dict(version='B4.4E-2',archives=packs,distribution=packs2,external=external,legacyTextures=lookup,internal=internal))
print(len(internal),len(external),len(needed),sum(d['required']and not d['duplicate']for d in lookup.values()),len(list(out.rglob('*.glb'))))
