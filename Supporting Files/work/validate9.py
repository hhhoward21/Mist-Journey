import zipfile,pathlib,hashlib
from pathlib import Path
with zipfile.ZipFile('MistJourney-CloseUp-Unity.zip') as z:
    changed=[p for p in z.namelist() if Path(p).read_bytes()!=z.read(p)]
    print('changed since package',changed)
    s=z.read("UnityMCP/Assets/Scenes/SampleScene.unity").decode()
    for name in ['AdventureHud','AdventurePlayer']:
        guid=z.read("UnityMCP/Assets/GameScreen/"+name+".cs.meta").decode().split("guid: ")[1].splitlines()[0]
        assert guid in s
    for name in ['Dial','Satchel','North','Jump','Dash','Jog','StepLeft','StepRight','StepBack']:
        assert len(z.read("UnityMCP/Assets/GameScreen/Resources/Journey/"+name+".png"))>1000
    assert 'm_ClearFlags: 2' in s and 'm_BackGroundColor: {r: 0, g: 0, b: 0, a: 1}' in s
    assert 'gameScene: SampleScene' in z.read('UnityMCP/Assets/Scenes/TitleScreen.unity').decode()
    print('scene refs and controls verified')








