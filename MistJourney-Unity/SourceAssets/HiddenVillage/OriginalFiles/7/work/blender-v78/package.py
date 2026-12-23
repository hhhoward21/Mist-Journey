from pathlib import Path
import zipfile,json,hashlib
E=Path('E')
out=Path('out');out.mkdir(exist_ok=True)
file=out/'Hidden_Village_v78-B4.4E1_Scene_Light.zip'
def add(p):
 n=p.relative_to(E).as_posix()
 assert not (n.startswith('textures/')or (n.startswith('lib/')and n!='lib/Hidden_Village_Derived_LOD.blend'))
 z.write(p,n,compress_type=zipfile.ZIP_STORED if p.suffix in ['.png','.blend']else zipfile.ZIP_DEFLATED,compresslevel=7 if p.suffix not in ['.png','.blend'] else None)
with zipfile.ZipFile(file,'w') as z:
 add(E/'Hidden_Village_Scene_Light.blend');add(E/'lib/Hidden_Village_Derived_LOD.blend')
 for folder in ['Validation','work/blender-v78']:
  for path in sorted((E/folder).rglob('*')):
   if path.is_file()and path.suffix in ['.md','.json','.png','.html','.tpl','.cpp','.sh','.py']and '__pycache__'not in path.parts:add(path)
with zipfile.ZipFile(file) as z:
 assert z.testzip()is None
 meta=json.loads(z.read('Validation/B4_4E1_LOD_Audit.json'))
 for name,field in [('Hidden_Village_Scene_Light.blend','master'),('lib/Hidden_Village_Derived_LOD.blend','bankFile')]:
  assert hashlib.sha256(z.read(name)).hexdigest()==meta[field]['sha256']
 assert len([x for x in z.namelist() if x.endswith('.png')])==14
 assert len([x for x in z.namelist() if x.endswith('.blend')])==2
 print(len(z.namelist()),file.stat().st_size,hashlib.sha256(file.read_bytes()).hexdigest(),flush=True)
 assert file.stat().st_size<110000000
