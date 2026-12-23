"""Independent record-level recomputation using the frozen HVC3 format. No Unity packages."""
from pathlib import Path
import hashlib,json,sys,struct,collections,zipfile
a=Path(sys.argv[1]); v=Path(sys.argv[2])
rd=lambda p:json.loads(p.read_bytes())
cs=rd(v);b=a/'E3_Binary';fam=rd(b/'Global_String_and_Family_Table.json')['families']
roles=rd(b/'Handoff.json')['swapRoles'];slots=rd(a/'E2/Config/Tree_Species_Swap_Map.json')['slots']
hist=collections.Counter();choices=[0,0,0];rows=[];used=set();full=0
for cell in sorted((b/'Cells').glob('*.hvcell')):
 data=cell.read_bytes();n=struct.unpack_from('<I',data,16)[0];off=struct.unpack_from('<I',data,28)[0];matOffset=struct.unpack_from('<I',data,32)[0]
 for i in range(n):
  f,point,r,seed,proxy,sign,aux,size=struct.unpack_from('<8I',data,off+i*32)
  assert r not in used;used.add(r)
  info=fam[f];slot=info['swapSlot']
  p=matOffset+i*48;rows.append((r,data[p:p+48]))
  assert seed==int.from_bytes(hashlib.sha256(f"{info['host']}/{point}".encode()).digest()[:4],'little')
  if info['category']!='Tree':continue
  role=roles[slot]['role'];hist[role]+=1
  if role not in ('TREE_SLOT','CHERRY_TREE'):continue
  full+=1;mask=0xffffffff;x=seed^((slots[slot]['seed']*0x9e3779b9)&mask)
  x=((x^(x>>16))*0x7feb352d)&mask;x=((x^(x>>15))*0x846ca68b)&mask;x^=x>>16
  choices[0 if x<2**30 else 1 if x<3*2**30 else 2]+=1
assert len(used)==257271 and full==cs['wholeTreeRows'] and choices==cs['choices']
restored=b''.join(x for i,x in sorted(rows))
assert restored==(a/'E2/Streaming/WorldMatrices.f32').read_bytes()
assert hist['CHERRY_TREE']==150 and len([k for k in cs['bySlot'] if k.startswith('Cherry_')])==10
print(json.dumps(dict(roleRows=hist,matrixSHA=hashlib.sha256(restored).hexdigest(),byteEqual=True,seedChecks=len(rows),choices=choices,rejected=len(cs['bad']),fixtureOnly=True),indent=2))
