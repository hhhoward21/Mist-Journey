"""Read-only build verification. Source imports and a launcher timestamp cannot pass this test."""
from CheckVillageInventory import *
import sys
path=build.parent/'MistJourney.exe'
assert path.is_file() and path.stat().st_size>600000
current=scan(world)
packed=scan(stream)
lost=sorted(current.keys()-packed.keys())
different=sorted(k for k in current.keys()&packed.keys() if current[k]!=packed[k])
dll=(build/'Managed/Assembly-CSharp.dll').read_bytes()
labels=['HVBiomes','HVRainMap','AccessPriority','Throughfall','SplashCount','LeafDropCount','HVMeadowData','HVWorldStreamer','HVAgXFeature','AdventurePlayer']
absent=[k for k in labels if k.encode('utf8')not in dll]
absent.extend(k for k in ('_HV_RainAge','_HV_RainResidual') if k.encode('utf-16le')not in dll)
shaders=[f.read_bytes()for f in build.glob('sharedassets*.assets')]
absent.extend(k for k in ('_AW_SourceLayer','waterProgram')if k.encode('utf-16le')not in dll)
shaderInputs=['_AWSoak','_AWSoil','_AWTile','_HVLeafPass','_HVLeafRamp','_AW_SourceLayer']
noShaders=[k for k in shaderInputs if not any(k.encode('ascii') in q for q in shaders)]
main=(build/'resources.assets').read_bytes()
resource=['HVBiomes.json','HVSceneLight.json','HVSurfaceIndex.json','HVAgX.bytes','HVWater.bytes']
noresource=[k for k in resource if (resources/k).read_bytes()not in main]
print('StreamingAssets',len(packed),'source',len(current),'missing',len(lost),'different',len(different))
print('Missing program symbols',absent,'missing embedded resources',noresource)
print('Missing player shader properties',noShaders)
if lost or different or absent or noresource or noShaders:
    print('This build does not match the current revision.');sys.exit(2)
assert sum(k.endswith('.hvgrass')for k in packed)==195 and sum(k.endswith('.hvrain')for k in packed)==195
print('PASS full stream hashes, latest game assembly symbols, serialized source profiles and AgX')
