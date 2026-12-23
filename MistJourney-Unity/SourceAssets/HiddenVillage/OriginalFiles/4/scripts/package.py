from core import *
from zipfile import ZipFile,ZIP_DEFLATED
manifest=read(out/'Dependency_Manifest.json')
for i,p in enumerate(manifest['distribution']):
 if sys.argv[1:]and str(i+1)not in sys.argv[1:]:continue
 dest=out/p;name='E2' if i else 'E1';cache=T/(name+'.payload.zip')
 token=hs(json.dumps({n:h for n,h in manifest['internal'].items() if n.startswith(name+'/')},sort_keys=True).encode())
 if not cache.exists()or not (T/(name+'.digest')).exists()or (T/(name+'.digest')).read_text()!=token:
  with ZipFile(cache,'w',ZIP_DEFLATED,compresslevel=6)as z:
   for n,h in manifest['internal'].items():
    if not n.startswith(name+'/'):continue
    assert sha(out/n)==h
    z.write(out/n,n)
  (T/(name+'.digest')).write_text(token)
 import shutil
 shutil.copyfile(cache,dest)
 with ZipFile(dest,'a',ZIP_DEFLATED,compresslevel=6)as z:
  extra=list((out/'scripts').glob('*.py'))+list((out/'scripts').glob('*.cpp'))+list((out/'scripts').glob('*.sh')) if not i else list((out/'Validation').glob('*'))+list(out.glob('*unity_bundle.py'))+[out/'Dependency_Manifest.json']
  if (out/'README_E2.md').exists():extra.append(out/'README_E2.md')
  for f in sorted(extra):z.write(f,f.relative_to(out).as_posix())
 with ZipFile(dest)as z:
  assert z.testzip() is None and len(set(z.namelist()))==len(z.namelist())
  assert not any(x.endswith(('.png','.jpg','.bin','.blend'))for x in z.namelist())
 assert dest.stat().st_size<350000000
 print(dest,sha(dest),dest.stat().st_size,flush=True)
