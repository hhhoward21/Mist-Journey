from pathlib import Path
src=Path('work/SampleScene.before').read_text(encoding='utf-8-sig')
src=src.replace('m_ClearFlags: 1','m_ClearFlags: 2').replace('m_BackGroundColor: {r: 0.19215687, g: 0.3019608, b: 0.4745098, a: 0}','m_BackGroundColor: {r: 0, g: 0, b: 0, a: 1}').replace('m_RenderPostProcessing: 1','m_RenderPostProcessing: 0').replace('field of view: 60','field of view: 41').replace('m_LocalPosition: {x: 0, y: 1, z: -10}','m_LocalPosition: {x: 1.52, y: 2.48, z: -5.35}').replace('m_LocalRotation: {x: 0, y: 0, z: 0, w: 1}', 'm_LocalRotation: {x: 0.1151, y: -0.13701, z: 0.016, w: 0.98373}',1)
extra=''
def header(kind,i,name):
    return f"""--- !u!{kind} &{i}
{name}:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
"""
def go(name,n,count,pos='0, y: 0, z: 0'):
    global src,extra
    extra+=header(1,n,'GameObject')+"""  serializedVersion: 6
  m_Component:
"""+''.join('  - component: {fileID: %d}\n'%(n+i+1) for i in range(count))+f"""  m_Layer: 0
  m_Name: {name}
  m_TagString: Untagged
  m_Icon: {{fileID: 0}}
  m_NavMeshLayer: 0
  m_StaticEditorFlags: 0
  m_IsActive: 1
"""+header(4,n+1,'Transform')+f"""  m_GameObject: {{fileID: {n}}}
  serializedVersion: 2
  m_LocalRotation: {{x: 0, y: 0, z: 0, w: 1}}
  m_LocalPosition: {{x: {pos}}}
  m_LocalScale: {{x: 1, y: 1, z: 1}}
  m_ConstrainProportionsScale: 0
  m_Children: []
  m_Father: {{fileID: 0}}
  m_LocalEulerAnglesHint: {{x: 0, y: 0, z: 0}}
"""
    src=src.rstrip()+'\n  - {fileID: %d}\n'%(n+1)
def script(n,idx,scriptid):
    return header(114,n+idx,'MonoBehaviour')+f"""  m_GameObject: {{fileID: {n}}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {scriptid}, type: 3}}
  m_Name: 
  m_EditorClassIdentifier: 
"""
def collider(kind,n,typ):
    return header(kind,n+2,typ)+f"""  m_GameObject: {{fileID: {n}}}
  m_Material: {{fileID: 0}}
  m_IncludeLayers:
    serializedVersion: 2
    m_Bits: 0
  m_ExcludeLayers:
    serializedVersion: 2
    m_Bits: 0
  m_LayerOverridePriority: 0
  m_IsTrigger: 0
  m_ProvidesContacts: 0
  m_Enabled: 1
"""
go('Adventure HUD',501000,2)
extra+=script(501000,2,'19b9700f17a0edd45851de2d552dbd59')+"""  menuFont: {fileID: 12800000, guid: 4154d98d0ff9aa041bbb8748f7c2fbca, type: 3}
  player: {fileID: 502001}
"""
go('Player - JiaHao',502000,3)
extra+=collider(143,502000,'CharacterController')+"""  serializedVersion: 3
  m_Height: 1.76
  m_Radius: 0.28
  m_SlopeLimit: 45
  m_StepOffset: 0.28
  m_SkinWidth: 0.025
  m_MinMoveDistance: 0
  m_Center: {x: 0, y: 0.88, z: 0}
"""
extra+=script(502000,3,'cc71b46980a60ad498501e5a8fd18183')+"""  hud: {fileID: 501002}
  sceneCamera: {fileID: 330585545}
  runSpeed: 3.8
  sprintSpeed: 6.25
  jumpHeight: 1.05
  gravity: 19
"""
go('Invisible Ground',503000,2,'0, y: -0.5, z: 49950')
extra+=collider(65,503000,'BoxCollider')+"""  serializedVersion: 3
  m_Size: {x: 100, y: 1, z: 100100}
  m_Center: {x: 0, y: 0, z: 0}
"""
src=src.replace('--- !u!1660057539',extra+'--- !u!1660057539')
Path('UnityMCP/Assets/Scenes/SampleScene.unity').write_text(src,encoding='utf-8')

