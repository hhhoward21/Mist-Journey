from pathlib import Path
import sys, time, datetime
sys.path.insert(0,str(Path.cwd()/'UnityMCP/SourceAssets/HiddenVillage'))
from CheckVillageInventory import *
from ListVillageSources import inventory,manifest
a=Path(__file__).resolve().parent
before=load(out/'Review2/VerifiedSource.json')
rows=inventory()
assert read_inventory()==[list(map(str,row)) for row in rows]
pack={}
for n,info in manifest.items():
  h=filehash(root.parent/n); assert h==info["sha256"]
  pack[n]=h
print('PASS 7 original ZIP hashes = project copies, CRC and SHA-256 verified for all file entries against previous list')
val=next(root.parent.glob('Hidden_Village*E4*zip'))
pack[val.name]=filehash(val)
with zipfile.ZipFile(val) as z:
    assert len({q.filename for q in z.infolist()})==len(z.infolist())
    for j,entry in enumerate(z.infolist(),1):
        assert entry.filename.startswith('Validation/') and not entry.is_dir()
        rows.append([f'E4-{j:04d}',val.name,entry.filename,Path(entry.filename).suffix[1:],entry.file_size,entry.compress_size,f'{entry.CRC:08X}',digest(z.open(entry)),pack[val.name]])
print('PASS E4',j,'audit records')
loc={'world':world,'stream':stream,'project':assets,'blender':source/'Blender'}
current={k:scan(path)for k,path in loc.items()}
assert current['world']==current['stream']
for k in ['world','project','blender']:
 print('vs previous',k,len(current[k]),'modified/new/deleted', [p for p in set(current[k])|set(before[k])if current[k].get(p)!=before[k].get(p)][:15])
print('test results identical',load(a/'RuntimeRoutes.json')==load(out/'Review2/RuntimeRoutes.json'))
for name,suffix in [('Meadow','.hvgrass'),('Rain','.hvrain')]:
 tiles=load(world/'WeatherTiles'/(name+'.json'))['cells']
 assert len(tiles)==195
 for cell,info in tiles.items():assert current['world']['WeatherTiles/'+cell+suffix]==info['sha256']
current['player']={str(f.relative_to(build)).replace('\\','/'):filehash(f)for f in [build/'Managed/Assembly-CSharp.dll',build/'level0',build/'level1',build/'resources.assets',*build.glob('sharedassets*.assets')]}
current['raw']=pack
current['at']=datetime.datetime.now(datetime.timezone.utc).isoformat()
current['ids']={k:len(v)for k,v in current.items()if isinstance(v,dict)}
print(current['ids'])
save(a/'hashes.json',current)
save(a/'rows.json',rows)
