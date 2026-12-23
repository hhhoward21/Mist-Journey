"""Stream reference rows into a readable audit without changing source content."""
from CheckVillageInventory import *
import struct,io
cols=['原始矩陣列號（從 0 起）','分區','分區列號','家族編號','類別','族名','來源點','原型 ID','碰撞原型','Unity X','Unity Y','Unity Z','矩陣 12 項逐值核對']
target=out/'HiddenVillage-Placement-Audit.zip'
matrix=(world/'E2/Streaming/WorldMatrices.f32').read_bytes()
table=load(world/'E3_Binary/Global_String_and_Family_Table.json')
profile=load(resources/'HVBiomes.json')
earlier=load(out/'RuntimeRoutes.json')
seen=bytearray(257271);total=0;fct=collections.Counter()
with zipfile.ZipFile(target,mode='w',compression=zipfile.ZIP_DEFLATED,compresslevel=6)as archive:
    with archive.open('WorldPlacements.csv','w')as dest,io.TextIOWrapper(dest,encoding='utf-8-sig',newline='')as text:
        writer=csv.writer(text);writer.writerow(cols)
        for key,h in table['cells'].items():
            raw=(world/'E3_Binary/Cells'/(key+'.hvcell')).read_bytes()
            assert hashlib.sha256(raw).hexdigest()==h['sha256']
            n=struct.unpack_from('<I',raw,16)[0]
            assert n==h['count']
            meta,m=struct.unpack_from('<2I',raw,28)
            for i in range(n):
                f,s,id0,seed,proxy=struct.unpack_from('<5I',raw,meta+32*i)
                assert not seen[id0];seen[id0]=1;fct[f]+=1;total+=1
                active=raw[m+48*i:m+48*i+48]
                assert active==matrix[48*id0:48*id0+48]
                md=struct.unpack('<12f',active)
                v=table['families'][f]
                writer.writerow([id0,key,i,f,v['category'],v['species'],s,' / '.join(dict.fromkeys(v['LOD'])),table['models'][proxy-1]['id'] if proxy else '',md[3],md[7],md[11],'通過'])
    assert total==len(seen) and all(seen) and all(earlier['familyRows'][k]==v for k,v in fct.items())
    for file in ['Exercise.log','RuntimeRoutes.json','HiddenVillage-7-Sources.csv','HiddenVillage-Usage.csv','HiddenVillage-Details.csv']:
        archive.write(out/file,file)
with zipfile.ZipFile(target)as f:
    assert f.testzip() is None
    with f.open('WorldPlacements.csv')as stream:assert sum(1 for _ in csv.reader(io.TextIOWrapper(stream,encoding='utf-8-sig')))==total+1
print('All 12 matrix values and 257271 unique source row indices verified',len(fct),target,target.stat().st_size)
