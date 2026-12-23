"""Use only published source and installed assembly. Never infer a draw from file presence."""
from ListVillageSources import source, root, out, digest
import os,csv,json,collections,hashlib,zipfile,concurrent.futures
from pathlib import Path
def load(f):return json.loads(f.read_text('utf-8-sig'))
def save(target,o):target.write_text(json.dumps(o,ensure_ascii=False,indent=1),encoding="utf-8")
def read_inventory():
    with (out/'HiddenVillage-7-Sources.csv').open(encoding='utf-8-sig',newline='')as f:
        rows=list(csv.reader(f))[1:]
        assert sum(bool(x[7]) for x in rows)==5729 and len(rows)==5731
        return rows
world=root/'HV_Assembled'
assets=root/'Assets/HiddenVillage'
resources=assets/'Resources'
build=root/'Builds/MistJourney-HiddenVillage/MistJourney_Data'
stream=build/'StreamingAssets/HV_Assembled'
def filehash(f):return digest(f.open('rb'))
def scan(folder):
    paths=[f for f in folder.rglob('*')if f.is_file()]
    with concurrent.futures.ThreadPoolExecutor(max_workers=5) as pool:
        return {f.relative_to(folder).as_posix():h for f,h in zip(paths,pool.map(filehash,paths))}
if __name__=='__main__':
    rows=read_inventory()
    hashes={'world':scan(world),'compiled':scan(stream),'project':scan(assets),'blender':scan(source/'Blender')}
    hashes['binary']={n:filehash(build/n) for n in ['Managed/Assembly-CSharp.dll','resources.assets','level0','level1'] if (build/n).is_file()}
    print('entries',{k:len(v)for k,v in hashes.items()})
    print('assembly matches latest build',hashes['compiled']==hashes['world'])
    blob=(build/'resources.assets').read_bytes()
    hashes['embedded']={f.name:filehash(f)for f in resources.iterdir()if f.is_file() and f.suffix in {'.json','.bytes'} and f.read_bytes() in blob}
    print('embedded',list(hashes['embedded']))
    save(out/'HashSnapshot.json',hashes)
    for i in range(1,8):
        group=[r[7]for r in rows if int(r[0][2])==i and r[7]]
        print(i,len(group),{k:sum(h in set(v.values()) for h in group)for k,v in hashes.items()})
