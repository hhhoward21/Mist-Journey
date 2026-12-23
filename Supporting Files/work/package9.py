from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED
from sys import argv
root=Path("UnityMCP")
def bundle(filename, folder, files, required, prefix=''):
    with ZipFile(filename,'w',compression=ZIP_DEFLATED,compresslevel=5) as z:
        for f in sorted(files):
            if f.is_file():
                z.write(f,prefix+f.relative_to(folder).as_posix())
    with ZipFile(filename,'r') as z:
        assert z.testzip()==None
        for path in required: assert prefix+path in z.namelist(),path
        print(filename,Path(filename).stat().st_size,len(z.namelist()))
if 'project' in argv:
    paths=[f for name in ('Assets','Packages','ProjectSettings') for f in (root/name).rglob('*')]
    bundle('MistJourney-CloseUp-Unity.zip',root,paths,['Assets/Scenes/TitleScreen.unity','Assets/Scenes/SampleScene.unity','Assets/GameScreen/AdventurePlayer.cs','Assets/GameScreen/AdventureView.cs','Assets/GameScreen/AdventureView.cs.meta','Assets/GameScreen/AdventureHud.cs','Assets/GameScreen/Resources/Journey/JiaHao.fbx','Assets/GameScreen/Resources/Journey/JiaHao.fbx.meta','Assets/GameScreen/Resources/Journey/Traveller.shader','Assets/GameScreen/Resources/Journey/ActionTravel.json','Assets/GameScreen/Resources/Journey/Wheel.png','Assets/GameScreen/Resources/Journey/Pose5.png','Assets/GameScreen/Resources/Journey/upper_body.jpg','Packages/manifest.json','ProjectSettings/EditorBuildSettings.asset'],'UnityMCP/')
if 'windows' in argv:
    folder=root/'Builds/MistJourney-CloseUp'
    paths=[f for f in folder.rglob('*') if not any('DoNotShip' in p or 'BackUpThisFolder' in p for p in f.parts) and f.suffix not in ('.pdb','.log')]
    bundle('MistJourney-CloseUp-Windows.zip',folder,paths,['MistJourney.exe','UnityPlayer.dll','MistJourney_Data/globalgamemanagers','MistJourney_Data/level0','MistJourney_Data/level1','MistJourney_Data/resources.assets'],'MistJourney/')









