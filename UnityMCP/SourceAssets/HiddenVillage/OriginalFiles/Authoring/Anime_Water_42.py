"""Blender 4.2+ | 在 Scripting 開啟本檔，按 Run Script，切到材質預覽並播放時間軸。
圖片路徑可用 // 相對於 .blend。留白時會使用內建的星圖及中性水底。
重新執行會更新此腳本建立的四個平面與節點，不覆寫場景中同名的其他資料。
"""
import bpy
import math
from collections import defaultdict
from pathlib import Path

STAR_IMAGE_PATH = ""
BG_IMAGE_PATH = ""
TAG = "hidden_village_anime_water_v2"
BLACK, WHITE = (0, 0, 0, 1), (1, 1, 1, 1)

def owned(blocks, name, factory):
    for item in blocks:
        if item.get(TAG) == name:
            return item
    item = factory(name)
    item[TAG] = name
    return item

def node(g, kind, label):
    n = g.nodes.new(kind)
    n.label = label
    return n

def connect(g, source, target):
    if isinstance(source, bpy.types.NodeSocket):
        g.links.new(source, target)
    else:
        target.default_value = source

def driver(socket, expression, axis=None):
    # UI 中的 # 是「加入 Driver」的快速輸入符號，API 接收其後的算式。
    curve = socket.driver_add('default_value') if axis is None else socket.driver_add('default_value', axis)
    curve.driver.expression = expression

def reset_tree(g):
    if g.animation_data:
        g.animation_data_clear()
    g.nodes.clear()

def arrange(g):
    # 依連線自動分欄，同欄按節點種類保留足夠高度，可直接展開查看參數。
    depths = {}
    def walk(n, level):
        if depths.get(n, -1) >= level:
            return
        depths[n] = level
        for socket in n.inputs:
            for link in socket.links:
                walk(link.from_node, level + 1)
    for n in g.nodes:
        if not any(s.is_linked for s in n.outputs):
            walk(n, 0)
    heights = defaultdict(int)
    for n in g.nodes:
        col = depths.get(n, 0)
        n.width = 235 if n.type == 'VALTORGB' else 185
        n.location = (-col * 280, -heights[col])
        heights[col] += 525 if n.type in {'MAPPING','TEX_VORONOI','TEX_NOISE','TEX_IMAGE'} else 310

def math_op(g, op, a, b=None, label=""):
    n = node(g, 'ShaderNodeMath', label)
    n.operation = op
    connect(g, a, n.inputs[0])
    if b is not None:
        connect(g, b, n.inputs[1])
    return n.outputs[0]

def mapping(g, coord, label, scale=(1,1,1), loc=(0,0,0)):
    n = node(g, 'ShaderNodeMapping', label)
    connect(g, coord, n.inputs['Vector'])
    n.inputs['Scale'].default_value = scale
    n.inputs['Location'].default_value = loc
    return n

def noise(g, coord, scale, label):
    n = node(g, 'ShaderNodeTexNoise', label)
    n.noise_dimensions = '3D'
    n.normalize = False
    n.inputs['Scale'].default_value = scale
    n.inputs['Detail'].default_value = 2
    connect(g, coord, n.inputs['Vector'])
    return n.outputs['Fac']

def color_ramp(g, value, left, right, label, middle=None):
    n = node(g, 'ShaderNodeValToRGB', label)
    for element, (position, color) in zip(n.color_ramp.elements, (left, right)):
        element.position = position
        element.color = color
    if middle:
        n.color_ramp.elements.new(middle[0]).color = middle[1]
    n.color_ramp.interpolation = 'EASE'
    connect(g, value, n.inputs['Fac'])
    return n.outputs['Color']

def mix_color(g, mode, a, b, label):
    n = node(g, 'ShaderNodeMix', label)
    n.data_type = 'RGBA'
    n.blend_type = mode
    n.inputs[0].default_value = 1.0
    connect(g, a, n.inputs[6])
    connect(g, b, n.inputs[7])
    return n.outputs[2]

def split(g, v):
    n = node(g, 'ShaderNodeSeparateXYZ', '分離座標')
    connect(g, v, n.inputs[0])
    return n.outputs

def combine(g, x, y, z):
    n = node(g, 'ShaderNodeCombineXYZ', '合併座標')
    for socket, value in zip(n.inputs, (x,y,z)):
        connect(g, value, socket)
    return n.outputs[0]

def animation_group(fast=False):
    name = 'Vector_Animation_Fast' if fast else 'Vector_Animation'
    group = owned(bpy.data.node_groups, name, lambda s: bpy.data.node_groups.new(s, 'ShaderNodeTree'))
    reset_tree(group)
    if not list(group.interface.items_tree):
        for side in ('INPUT','OUTPUT'):
            group.interface.new_socket(name='Vector', in_out=side, socket_type='NodeSocketVector')
    inp = node(group, 'NodeGroupInput', '輸入')
    out = node(group, 'NodeGroupOutput', '輸出')
    x, y, z = split(group, inp.outputs['Vector'])[:3]
    coords = node(group, 'ShaderNodeTexCoord', '平面 UV；兩層獨立擾動').outputs['UV']
    settings = [(100 if fast else 5, .013 if fast else .08, 'frame/400'), (13, .04, 'frame/300')]
    for i, (scale, amount, expr) in enumerate(settings, 1):
        m = mapping(group, coords, f'第 {i} 層：僅沿紋理空間 Z 推移')
        driver(m.inputs['Location'], expr, 2)
        dy = noise(group, m.outputs[0], scale, f'第 {i} 層噪波')
        y = math_op(group, 'ADD', y, math_op(group, 'MULTIPLY', dy, amount))
    connect(group, combine(group, x, y, z), out.inputs['Vector'])
    arrange(group)
    return group

def wave_field(g, uv, group, fast):
    m = mapping(g, uv, '快速湧動／單向流' if fast else '平面 UV')
    if fast:
        driver(m.inputs['Location'], 'frame/100', 2)
        driver(m.inputs['Location'], 'frame/150', 1)
    n = node(g, 'ShaderNodeGroup', '不規則 Y 偏移')
    n.node_tree = group
    connect(g, m.outputs[0], n.inputs['Vector'])
    distances = []
    for feature in ('F1','SMOOTH_F1'):
        tex = node(g, 'ShaderNodeTexVoronoi', feature)
        tex.voronoi_dimensions = '3D' if fast else '2D'
        tex.feature = feature
        tex.inputs['Scale'].default_value = 15
        if feature == 'SMOOTH_F1':
            tex.inputs['Smoothness'].default_value = .57
        connect(g, n.outputs[0], tex.inputs['Vector'])
        distances.append(tex.outputs['Distance'])
    return math_op(g, 'SUBTRACT', *distances, label='胞元邊線：F1 減去平滑 F1')

def fallback_image(star):
    name = 'Water_Star_Atlas' if star else 'Water_Neutral_Background'
    w, h = (64,512) if star else (4,4)
    im = owned(bpy.data.images, name, lambda s: bpy.data.images.new(s,w,h,alpha=True))
    if star:
        # 八列圖冊各有不同星位。貼圖以整列跳轉，重複平鋪仍會逐格閃爍。
        data = []
        for y in range(h):
            row, ry = divmod(y,64)
            for x in range(w):
                dx = abs(x+.5-(17+((row*17)%31)))
                dy = abs(ry+.5-(17+((row*23)%31)))
                arms = max(0, 1-dx/2.0-dy/11, 1-dx/9-dy/1.5)
                core = max(0, 1-math.hypot(dx,dy)/3.0)
                a = min(1, max(arms,core))
                data.extend((a,a,a,1))
        im.colorspace_settings.name='Non-Color'
    else:
        # 柔光的中性灰：空路徑也能直接看到完整水底色。
        im.colorspace_settings.name='Non-Color'
        data=[.5,.5,.5,1]*(w*h)
    im.pixels.foreach_set(data)
    im.update()
    im.pack()
    return im

def image_node(g, path, star):
    n = node(g, 'ShaderNodeTexImage', '星星圖／STAR_IMAGE_PATH' if star else '水底圖／BG_IMAGE_PATH')
    file = Path(bpy.path.abspath(path)).expanduser() if path else None
    n.image = bpy.data.images.load(str(file), check_existing=True) if file and file.is_file() else fallback_image(star)
    n.extension = 'REPEAT'
    return n

def stars(g, window):
    m = mapping(g, window, '縮小星點；16:9 的大小修正', (14.22,8,1))
    x,y,z = split(g, m.outputs[0])[:3]
    clock = node(g, 'ShaderNodeValue', '每四格跳一次')
    driver(clock.outputs[0], 'frame/4')
    step = math_op(g,'CEIL',clock.outputs[0])
    y = math_op(g,'ADD',y,step)
    # 一個整數 UV 剛好會重複同一張圖；轉成八分之一圖高才會真的換格。
    y = math_op(g,'MULTIPLY',y,1/8)
    tex = image_node(g, STAR_IMAGE_PATH, True)
    connect(g, combine(g,x,y,z), tex.inputs[0])
    drift = mapping(g, window, '閃爍雲團')
    driver(drift.inputs['Location'],'frame/200',1)
    random = noise(g,drift.outputs[0],5.2,'稀疏噪波遮罩')
    gate = color_ramp(g,random,(.05,BLACK),(.43,WHITE),'擴大暗區')
    blink = mix_color(g,'MULTIPLY',tex.outputs['Color'],gate,'星圖 × 噪波')
    # Window 的 Z 取決於視圖，將遮罩壓在相機畫面平面並對準中央。
    lens = mapping(g,window,'球形視野遮罩',(1.70,1.45,0),(-.85,-.725,0))
    grad = node(g,'ShaderNodeTexGradient','中央亮、四周漸暗')
    grad.gradient_type='SPHERICAL'
    connect(g,lens.outputs[0],grad.inputs['Vector'])
    return mix_color(g,'MULTIPLY',blink,grad.outputs['Fac'],'局部星光')

def emission(g,color,strength,label):
    n=node(g,'ShaderNodeEmission',label)
    connect(g,color,n.inputs['Color'])
    n.inputs['Strength'].default_value=strength
    return n.outputs[0]

def mix_shader(g,fac,a,b,label):
    n=node(g,'ShaderNodeMixShader',label)
    for s,v in zip(n.inputs,(fac,a,b)):
        connect(g,v,s)
    return n.outputs[0]

def material(name,group,fast,top):
    m=owned(bpy.data.materials,'Mat_'+name,bpy.data.materials.new)
    m.use_nodes=True
    g=m.node_tree
    reset_tree(g)
    out=node(g,'ShaderNodeOutputMaterial','材質輸出')
    tc=node(g,'ShaderNodeTexCoord','平面與視窗座標')
    field=wave_field(g,tc.outputs['UV'],group,fast)
    if top:
        m.surface_render_method='BLENDED'
        if hasattr(m,'use_transparent_shadow'):
            m.use_transparent_shadow=False
        clear=node(g,'ShaderNodeBsdfTransparent','清透水面').outputs[0]
        mask=color_ramp(g,field,(.035,BLACK),(.115,WHITE),'水紋透明遮罩')
        tint=color_ramp(g,field,(.035,BLACK),(.115,WHITE),'藍白高光',(.075,(.055,.47,.89,1))) if fast else (.80,.94,1,1)
        result=mix_shader(g,mask,clear,emission(g,tint,2,'水紋發光'),'水面與亮紋')
        if fast:
            result=mix_shader(g,stars(g,tc.outputs['Window']),result,emission(g,WHITE,3,'白色星芒'),'視角星光')
    else:
        tint=color_ramp(g,field,(.035,(.14,.48,.65,1)),(.115,(.045,.25,.43,1)),'水底與水紋投影')
        if fast:
            bg=image_node(g,BG_IMAGE_PATH,False)
            connect(g,tc.outputs['UV'],bg.inputs[0])
            tint=mix_color(g,'SOFT_LIGHT',tint,bg.outputs['Color'],'背景柔光')
        result=emission(g,tint,1,'水底')
    connect(g,result,out.inputs['Surface'])
    arrange(g)
    return m

def plane(collection,name,x,z,mat):
    obj=owned(bpy.data.objects,name,lambda s:bpy.data.objects.new(s,bpy.data.meshes.new(s)))
    if collection.objects.get(obj.name) is None:
        collection.objects.link(obj)
    me=obj.data
    if not me.polygons:
        # 建立時直接設尺寸，物件縮放即為 (1,1,1)。
        me.from_pydata([(-2,-2,0),(2,-2,0),(2,2,0),(-2,2,0)],[],[(0,1,2,3)])
        me.update()
        layer=me.uv_layers.new(name='UVMap')
        for corner,uv in zip(layer.data,[(0,0),(1,0),(1,1),(0,1)]):
            corner.uv=uv
    obj.location=(x,0,z)
    obj.scale=(1,1,1)
    obj.visible_shadow=False
    me.materials.clear()
    me.materials.append(mat)

def bloom(scene):
    # 4.x 使用 Scene.node_tree；新版以 CompositorNodeTree 群組作為合成輸出。
    if hasattr(scene,'compositing_node_group'):
        g=scene.compositing_node_group
        if not g:
            g=bpy.data.node_groups.new('Water_Bloom','CompositorNodeTree')
            scene.compositing_node_group=g
        output=next((n for n in g.nodes if n.type=='GROUP_OUTPUT'),None)
        if not output:
            g.interface.new_socket(name='Image',in_out='OUTPUT',socket_type='NodeSocketColor')
            output=node(g,'NodeGroupOutput','合成輸出')
    else:
        scene.use_nodes=True
        g=scene.node_tree
        output=next((n for n in g.nodes if n.type=='COMPOSITE'),None) or node(g,'CompositorNodeComposite','合成輸出')
    source=output.inputs[0].links[0].from_socket if output.inputs[0].is_linked else None
    existing = source is not None and source.node.get(TAG)=='Bloom'
    if existing:
        n=source.node
    else:
        if source is None:
            source=node(g,'CompositorNodeRLayers','場景影像').outputs['Image']
        n=node(g,'CompositorNodeGlare','水面高光 Bloom')
        n[TAG]='Bloom'
    n.glare_type='BLOOM'
    # 保留發光端強度，僅降低散光強度以免白線整片過曝。
    strength=n.inputs.get('Strength')
    if strength:
        strength.default_value=.12
    elif hasattr(n,'mix'):
        n.mix=-.94
    if n.inputs.get('Threshold'):
        n.inputs['Threshold'].default_value=1.0
    else:
        n.threshold=1.0
    if existing:
        return
    n.location=(output.location.x-240,output.location.y)
    source.node.location=(min(source.node.location.x,n.location.x-260),source.node.location.y)
    connect(g,source,n.inputs[0])
    connect(g,n.outputs[0],output.inputs[0])

def main():
    scene=bpy.context.scene
    try:
        scene.render.engine='BLENDER_EEVEE_NEXT'
    except TypeError:
        scene.render.engine='BLENDER_EEVEE'
    scene.view_settings.view_transform='Standard'
    collection=owned(bpy.data.collections,'Anime Water • 示範',bpy.data.collections.new)
    if not scene.collection.children.get(collection.name):
        scene.collection.children.link(collection)
    for fast,x in [(False,-3.1),(True,3.1)]:
        group=animation_group(fast)
        for top,z in [(True,0),(False,-.05)]:
            name='Water_'+('Fast' if fast else 'Slow')+'_'+('Top' if top else 'Bottom')
            plane(collection,name,x,z,material(name,group,fast,top))
    bloom(scene)
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type=='VIEW_3D' and hasattr(area.spaces.active.shading,'use_compositor'):
                area.spaces.active.shading.use_compositor='ALWAYS'
    scene.frame_set(scene.frame_current)

if __name__=='__main__':
    main()
