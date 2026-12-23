from pathlib import Path
import sys,struct,collections,csv,re,hashlib,zipfile,datetime,json
sys.path.insert(0,str(Path.cwd()/'UnityMCP/SourceAssets/HiddenVillage'))
from CheckVillageInventory import *
a=Path(__file__).resolve().parent
def read(n):
 with (a/n).open(encoding='utf-8-sig',newline='')as h:return list(csv.reader(h))[1:]
def write(n,head,rows):
 rows=list(rows)
 with (a/n).open('w',encoding='utf-8-sig',newline='')as h:
    w=csv.writer(h);w.writerow(head);w.writerows(rows)
 assert len(read(n))==len(rows)
tab=load(world/'E3_Binary/Global_String_and_Family_Table.json')
mats=(world/'E2/Streaming/WorldMatrices.f32').read_bytes()
hosts=load(world/'E2/Config/Instance_Families.json')['hosts']
families=tab['families']; rowids=[None]*257271; names=collections.Counter()
for cat in ['Tree','Flora','Arch_and_Rock']:
 d=load(world/f'E2/Streaming/{cat}_Instances.json')
 for key,rows in d['cells'].items():
  for x in rows:
   assert not rowids[x[2]]
   rowids[x[2]]=(cat,key,x)
   names[cat]+=1
 assert names[cat]==d['total']
print('E2',names,flush=True)
seen=set();bad=collections.Counter();col=collections.Counter();tints=collections.Counter();fc=collections.Counter();cells=[]
for f in sorted((world/'E3_Binary/Cells').glob('*.hvcell')):
 b=f.read_bytes()
 n,nb,_,met,mat,tint,extras=struct.unpack_from('<7I',b,16)
 local=collections.Counter()
 for i in range(n):
  fid,number,row,seed,collider,sign,off,size=struct.unpack_from('<8I',b,met+i*32)
  assert row not in seen
  seen.add(row)
  cat,key,x=rowids[row]
  fam=families[fid]; hid=fam['host'];host=hosts[hid];assert fam['key']==x[0] and f.stem==key and x[1]==number and cat==fam['category'],(row,fam['key'],x[0],key,number,x[1],cat,fam['category'])
  local[cat]+=1;fc[fid]+=1
  assert b[mat+i*48:mat+(i+1)*48]==mats[row*48:(row+1)*48]
  offset=extras+off
  assert struct.pack('<10d',*x[3],*x[4],*x[5])==b[offset:offset+80]
  offset+=80
  fields=tab['hosts'][hid]['extraLayout'];assert len(fields)==len(x)-6 and [v['name'] for v in fields]==host['extraColumns']
  for j,v in enumerate(fields):
   nm=v['name'];col[nm]+=1;data=x[6+j]
   bb=struct.pack('<'+str(v['length'])+('q'if v['dtype']=='i64'else 'd'),*data)
   assert bb==b[offset:offset+len(bb)],(nm,x[2])
   offset+=len(bb)
   if nm in ['instance_tint','B41_pigment']:
    if struct.pack('<4f',*data)!=b[tint+i*16:tint+(i+1)*16]:bad[nm]+=1
    if tuple(data)!=(1,1,1,1):tints[nm]+=1
  assert offset==extras+off+size
 cells.append([f.stem,n,nb,local['Tree'],local['Flora'],local['Arch_and_Rock'],filehash(f)])
assert len(seen)==257271 and len(fc)==531 and len(cells)==195
assert [fc[i]for i in range(531)]==load(a/'RuntimeRoutes.json')['familyRows']
write('Cells.csv',['分區','放置筆數','批次','樹木','植物','建築及岩石','分區 SHA-256'],cells)
print('PASS 257271 unique source rows, cell, family, sourcePoint, matrix, quaternion, position, scale, all extra values',sum(col.values()))
print('non-white',tints,'different',bad)
print('extra fields',col)
save(a/'extras.json',dict(names=names,cols=col,bad=bad,nonwhite=tints))

