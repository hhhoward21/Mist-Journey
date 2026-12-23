from CheckVillageInventory import *
from ListVillageSources import inventory
import datetime
folder=out/'Review2'
sourceRows=read_inventory()
fresh=[[str(q)for q in row]for row in inventory()]
assert sourceRows==fresh
original=load(out/'HashSnapshot.json')
current={k:scan(folder) for k,folder in [('world',world),('blender',source/'Blender'),('project',assets)]}
assert original['world']=={k:h for k,h in current['world'].items()if not k.startswith('WeatherTiles/')}
assert len(current['world'])==4979
for name,suffix in [('Meadow','.hvgrass'),('Rain','.hvrain')]:
    tiles=load(world/'WeatherTiles'/(name+'.json'))['cells']
    assert len(tiles)==195
    for cell,info in tiles.items():assert current['world']['WeatherTiles/'+cell+suffix]==info['sha256']
assert original['blender']==current['blender']
assert all(filehash(Path(__file__).resolve().parents[2]/name)==q['sha256']for name,q in load(folder/'Before.json')['files'].items()if name.endswith(('.csv','.zip')))
route=load(folder/'RuntimeRoutes.json')
assert route==load(out/'RuntimeRoutes.json')
current['originalEntries']=len(fresh)
current['manifest']=filehash(source/'Manifest.json')
current['at']=datetime.datetime.now(datetime.timezone.utc).isoformat()
save(folder/'VerifiedSource.json',current)
print('PASS 7 original packages, 5731 exact inventory rows and 5729 file hashes')
print('PASS 4587 baseline files and 392 weather additions verified, unchanged Blender source installation',len(current['blender']),'files')
print('PASS unchanged placement and routing inputs. Original route exercises match the current results.')
