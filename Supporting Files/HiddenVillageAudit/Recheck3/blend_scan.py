"""Read-only Blender datablock catalogue. Link only materials, no scene evaluation or source writes."""
from pathlib import Path
import bpy,json,csv
src=Path.cwd()/'UnityMCP/SourceAssets/HiddenVillage'
out=Path(__file__).resolve().parent
lib=src/'Blender'
records=[]; imgs=[]; drivers=[]; channels=[]
for path in sorted(lib.rglob('*.blend')):
    with bpy.data.libraries.load(str(path),link=True) as (available,target):
        for field in ('objects','collections','materials','meshes','images','node_groups','worlds','lights','lightprobes','cameras','actions','curves'):
            names=getattr(available,field,[])
            for name in names: records.append([path.name,field,name])
        target.materials=available.materials[:]
        target.images=available.images[:]
    for mat in target.materials:
        if not mat or not mat.node_tree:continue
        visited=set()
        def scan(tree):
            if tree in visited:return
            visited.add(tree)
            if tree.animation_data:
                for d in tree.animation_data.drivers:
                    drivers.append([path.name,mat.name,tree.name,d.data_path,d.array_index,d.driver.expression,
                      '|'.join(v.name+'='+str(v.targets[0].data_path)for v in d.driver.variables)])
            for item in tree.nodes:
                if item.type in ('VERTEX_COLOR','UVMAP','ATTRIBUTE'):
                    channels.append([path.name,mat.name,tree.name,item.name,item.type,
                      getattr(item,'layer_name',getattr(item,'uv_map',getattr(item,'attribute_name','')))])
                if hasattr(item,'image') and item.image:
                    im=item.image
                    imgs.append([path.name,mat.name,im.name,Path(im.filepath).name,tree.name,item.name,any(o.is_linked for o in item.outputs),item.mute])
                if hasattr(item,'node_tree')and item.node_tree:scan(item.node_tree)
        scan(mat.node_tree)
catalog=[('BlenderBlocks.csv',['Blender file','group','name'],records),('BlenderImages.csv',['Blender file','material','image','file','group','node','linked','muted'],imgs)]
catalog.extend([('BlenderDrivers.csv',['Blender file','material','tree','data path','index','expression','variables'],drivers),
                ('BlenderChannels.csv',['Blender file','material','tree','node','type','attribute'],channels)])
for name,columns,rows in catalog:
    with (out/name).open('w',encoding='utf-8-sig',newline='')as f:
        writer=csv.writer(f);writer.writerow(columns);writer.writerows(rows)
    print('TRACE',name,len(rows),flush=True)

with (out/'AllImages.csv').open('w',encoding='utf-8-sig',newline='') as f:
 w=csv.writer(f)
 w.writerow(['file','image','path','users','packed','file name'])
 for im in bpy.data.images:
    w.writerow([im.library.name if im.library else '',im.name,im.filepath,im.users,bool(im.packed_file),Path(im.filepath).name])
print('IMAGE COUNT',len(bpy.data.images))
