"""Import the installed OCIO sRGB view transform verbatim as half-float numeric samples."""
from pathlib import Path
import hashlib, json, struct, re
p=Path(__file__).resolve().parents[2]
a=p/'Assets/HiddenVillage'
r=a/'Resources'
base=Path("C:/Program Files/Blender Foundation/Blender 5.3/5.3/datafiles/colormanagement")
source=base/'luts/AgX_Base_sRGB.cube'
cfg=(base/'config.ocio').read_text(encoding='utf-8')
assert 'AgX_Base_sRGB.cube, interpolation: tetrahedral' in cfg
assert 'vars: [-12.47393, 12.5260688117]' in cfg
def matrix(k):
    match=re.search(r'name: '+re.escape(k)+r'\s+.*?matrix: \[(.*?)\]',cfg,re.S)
    entries=[float(v) for v in match[1].split(',')]
    return [entries[4*j:4*j+3] for j in range(3)]
a1=matrix('Linear Rec.709')
a2=matrix('Linear FilmLight E-Gamut')
m=[row+[float(i==j)for j in range(3)]for i,row in enumerate(a1)]
for i in range(3):
    m[i]=[x/m[i][i]for x in m[i]]
    for j in range(3):
        if j!=i:m[j]=[x-y*m[j][i]for x,y in zip(m[j],m[i])]
conversion=[[sum(a2[j][l]*m[l][3+k] for l in range(3)) for k in range(3)]for j in range(3)]
assert all(abs(sum(row)-1)<.001 for row in conversion)
values=bytearray()
for line in source.read_text(encoding='utf-8').splitlines():
    if line.startswith('LUT_3D_SIZE'):assert int(line.split()[1])==57
    if re.match(r'^[-+.0-9]',line):values.extend(struct.pack('<4e',*map(float,line.split()),1))
assert len(values)==57**3*8
def update(f,data):
    if not f.exists() or f.read_bytes()!=data:f.write_bytes(data)
update(r/'HVAgX.bytes',values)
for name,original,guid in [('Resources/HVAgX.bytes','Resources/HVWater.bytes','7a31c6345291442aac88ae07b1b65324'),
    ('Runtime/HVAgXFeature.cs','Runtime/HVSceneLight.cs','2a1155c76a044b739bc8961b8c226ad0'),
    ('Shaders/HV_ViewAgX.shader','Shaders/HV_Sky.shader','55cf8a0047164610bf4ec31a5f26c378')]:
    target=a/(name+'.meta')
    if not target.exists():
        ref=(a/(original+'.meta')).read_text(encoding='utf-8-sig')
        update(target,re.sub('guid: [0-9a-f]+','guid: '+guid,ref,count=1).encode('utf-8'))
    assert guid in target.read_text()
report=dict(input=source.name,tableSHA=hashlib.sha256(source.read_bytes()).hexdigest(),binarySHA=hashlib.sha256(values).hexdigest(),matrix=conversion)
update(Path(__file__).with_name('AgXImport.json'),json.dumps(report,indent=2).encode())
print(report)

