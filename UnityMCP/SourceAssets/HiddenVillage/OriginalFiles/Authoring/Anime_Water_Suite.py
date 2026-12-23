# -*- coding: utf-8 -*-
"""
隱村｜動漫水效 3.0  •  Blender 4.2+ EEVEE
隱村 B2.2 實景版。保留附件的八組水效。全村流向修正另由 flow_sections.py 建置。
請在副本工作。程式不儲存檔案；重跑會更新本腳本產生的材質、粒子和示範模型。
B2 場景保留既有相機、色彩管理與合成。場景自訂屬性 AW_Rain 控雨、AW_Style 控制動漫水色。
"""

MODE = 'B2'  # v78-B2.2 增補版。原始 AUTO 版在 Water_Suite_v3_Source。
DEMO_TOUR = True  # 示範模式自動建立 8 個鏡位標記，每組 48 幀
RAIN_LEVEL = None  # None 保留現值；指定 0.0～1.0 會在執行時覆寫
STYLE_LEVEL = None  # B2 同上，0 為原水面著色，1 為最強動漫效果
RAIN_STREAKS = 5400  # B2 雨場以目前場景相機為中心
SPIN_WATERWHEELS = True  # 只驅動接觸水流的兩座水輪
import bpy
import os
import math
import random
from array import array

# ── 最常調整的選項 ──────────────────────────────────────────────────────────
# 可填 r"D:\Water\stars.png" 或 "//textures/stars.png"（相對於已儲存的 .blend）。
# 留空時會保留上次手動指定的影像。初次執行會產生可替換的星星與中性底圖。
STAR_IMAGE_PATH = r""
BG_IMAGE_PATH = r""
WATER_SIZE = 6.0  # 每組水面的邊長（公尺）
GAP = 0.32  # 左右兩組的間距
CENTER_XY = (0.0, 4.32)  # 兩組的共同中心，避開原點的預設立方體
BOTTOM_Z = -0.05
AUTO_FRAME = True  # 僅在目前的 3D 視窗框選水面，配合 DEMO_TOUR 切到相機視圖
STAR_TILES = 2.55  # 畫面橫向重複次數，越大則星星越小
WATERFALL_HEIGHT = 54.0  # 瀑布高差。調整時會等比例縮放整組
WATERFALL_ORIGIN = (76, 6, 0)  # 水潭落點，與原本兩組水面分開
SPRAY_COUNT = 820  # 即時幾何水滴實例總數
SHOW_DEMO_SCENERY = True  # 控制第 03 組的示範岩壁與植被
USE_WATERFALL_CAMERA = False  # True 會指定瀑布相機為場景的渲染相機
TAG = "_anime_water_eevee_role"
BLACK = (0.0, 0.0, 0.0, 1.0)
WHITE = (1.0, 1.0, 1.0, 1.0)


# ── 節點小工具 ───────────────────────────────────────────────────────────────
def own(data, role, create):
    """依標記重用自己的資料，遇到他人同名資料由 Blender 自動另取名稱。"""
    for item in data:
        if item.library is None and item.get(TAG) == role:
            return item
    item = create()
    item[TAG] = role
    return item


def node(tree, kind, label, x, y, width=180):
    n = tree.nodes.new(kind)
    n.label = label
    n.name = label
    n.location = (x, y)
    n.width = width
    n.select = False
    return n


def connect(source, target):
    source.id_data.links.new(source, target)


def drive(socket, expression, axis=None):
    # 欄位輸入時的 # 是介面捷徑，寫入 Python Driver 時只放運算式。
    curve = socket.driver_add("default_value") if axis is None else socket.driver_add("default_value", axis)
    curve.driver.type = 'SCRIPTED'
    curve.driver.expression = expression


def mapping(t, src, label, x, y, scale=(1, 1, 1), offset=(0, 0, 0)):
    n = node(t, 'ShaderNodeMapping', label, x, y, 205)
    n.vector_type = 'POINT'
    n.inputs['Scale'].default_value = scale
    n.inputs['Location'].default_value = offset
    connect(src, n.inputs['Vector'])
    return n


def noise(t, src, label, x, y, scale, detail=2.0):
    n = node(t, 'ShaderNodeTexNoise', label, x, y, 195)
    n.noise_dimensions = '3D'
    n.normalize = False
    n.inputs['Scale'].default_value = scale
    n.inputs['Detail'].default_value = detail
    n.inputs['Roughness'].default_value = 0.46
    connect(src, n.inputs['Vector'])
    return n.outputs[0]  # Fac 在部分版本顯示為 Factor


def math_node(t, operation, label, x, y, a, b=None):
    n = node(t, 'ShaderNodeMath', label, x, y)
    n.operation = operation
    connect(a, n.inputs[0])
    if isinstance(b, (int, float)):
        n.inputs[1].default_value = b
    elif b is not None:
        connect(b, n.inputs[1])
    return n.outputs[0]


def ramp(t, src, label, x, y, stops):
    n = node(t, 'ShaderNodeValToRGB', label, x, y, 255)
    r = n.color_ramp
    r.interpolation = 'EASE'
    first, last = r.elements
    first.position, first.color = stops[0]
    last.position, last.color = stops[-1]
    for pos, color in stops[1:-1]:
        r.elements.new(pos).color = color
    connect(src, n.inputs[0])
    return n.outputs['Color']


def mix_color(t, mode, label, x, y, a, b, factor=1.0):
    n = node(t, 'ShaderNodeMix', label, x, y, 200)
    n.data_type = 'RGBA'
    n.blend_type = mode
    # 各型別共用 A、B、Result 名稱，依識別碼選到真正啟用的顏色插槽。
    ins = {s.identifier: s for s in n.inputs}
    ins['Factor_Float'].default_value = factor
    connect(a, ins['A_Color'])
    connect(b, ins['B_Color'])
    return next(s for s in n.outputs if s.identifier == 'Result_Color')


def emission(t, color, strength, label, x, y):
    n = node(t, 'ShaderNodeEmission', label, x, y)
    if isinstance(color, tuple):
        n.inputs['Color'].default_value = color
    else:
        connect(color, n.inputs['Color'])
    n.inputs['Strength'].default_value = strength
    return n.outputs[0]


def shader_mix(t, fac, a, b, label, x, y):
    n = node(t, 'ShaderNodeMixShader', label, x, y, 190)
    for i, src in enumerate((fac, a, b)):
        connect(src, n.inputs[i])
    return n.outputs[0]


# ── 共用的 Y 軸動畫。兩組各用一個版本，上下層共用同一份群組和驅動器。───────────
def vector_animation(fast):
    name = "Vector_Animation_Fast" if fast else "Vector_Animation"
    t = own(bpy.data.node_groups, name, lambda: bpy.data.node_groups.new(name, 'ShaderNodeTree'))
    t.animation_data_clear()
    t.nodes.clear()
    t.interface.clear()
    for side in ('INPUT', 'OUTPUT'):
        t.interface.new_socket(name="Vector", in_out=side, socket_type='NodeSocketVector')
    start = node(t, 'NodeGroupInput', '原始座標', -1140, 680)
    sep = node(t, 'ShaderNodeSeparateXYZ', '拆開 XYZ', -870, 680)
    end = node(t, 'NodeGroupOutput', '動畫座標', 1040, 680)
    xyz = node(t, 'ShaderNodeCombineXYZ', '僅改變 Y', 780, 680)
    connect(start.outputs[0], sep.inputs[0])
    for axis in ('X', 'Z'):
        connect(sep.outputs[axis], xyz.inputs[axis])
    y_value = sep.outputs['Y']
    uv = node(t, 'ShaderNodeTexCoord', '局部紋理座標', -1140, 100).outputs['UV']
    # 急流用較小位移配合高頻細節，避免把整條波紋打散。
    layers = [(100.0, 0.008) if fast else (4.0, 0.08), (9.0, 0.04)]
    for i, ((scale, amount), speed) in enumerate(zip(layers, (400, 300))):
        line = 140 - i * 600
        m = mapping(t, uv, f'第 {i + 1} 層｜Z 動畫', -870, line)
        drive(m.inputs['Location'], f"frame/{speed}", 2)
        f = noise(t, m.outputs[0], f'第 {i + 1} 層｜雜訊', -590, line, scale)
        dy = math_node(t, 'MULTIPLY', f'位移 × {amount}', -310, line, f, amount)
        y_value = math_node(t, 'ADD', f'加入第 {i + 1} 層位移', i * 340, 410 - i * 440, y_value, dy)
    connect(y_value, xyz.inputs['Y'])
    connect(xyz.outputs[0], end.inputs[0])
    return t


# ── 貼圖。範例星星用解析式畫出四角尖芒，封裝於 .blend，無外部檔案相依。────────
def fallback_image(star):
    name = "AW_Stars_Example" if star else "AW_Neutral_Gray"

    def generate():
        if not star:
            # 柔光的中性值為線性 0.5，載入其他底圖前不影響原本的水色。
            img = bpy.data.images.new(name, width=4, height=4, float_buffer=True)
            img.colorspace_settings.name = 'Non-Color'
            img.generated_color = (0.5, 0.5, 0.5, 1.0)
            return img
        size = 512
        img = bpy.data.images.new(name, width=size, height=size, alpha=False)
        img.colorspace_settings.name = 'Non-Color'
        pixels = array('f', BLACK) * (size * size)
        rng = random.Random(420)
        for j in range(4):
            for i in range(5):
                cx = int((i + rng.uniform(0.26, 0.74)) * size / 5)
                cy = int((j + rng.uniform(0.23, 0.77)) * size / 4)
                radius = rng.choice((10, 14, 17, 21, 25))
                for dy in range(-radius, radius + 1):
                    for dx in range(-radius, radius + 1):
                        d = math.sqrt(abs(dx) / (radius * 0.78)) + math.sqrt(abs(dy) / radius)
                        v = min(1.0, max(0.0, (1.06 - d) * 9.0))
                        k = 4 * ((cy + dy) * size + cx + dx)
                        pixels[k] = pixels[k + 1] = pixels[k + 2] = v
        img.pixels.foreach_set(pixels)
        img.update()
        img.pack()
        return img

    return own(bpy.data.images, name, generate)


def image_for(star, previous):
    path = STAR_IMAGE_PATH if star else BG_IMAGE_PATH
    if path.strip():
        full = bpy.path.abspath(os.path.expanduser(path))
        try:
            if not os.path.isfile(full):
                raise FileNotFoundError(full)
            return bpy.data.images.load(full, check_existing=True)
        except (RuntimeError, OSError) as exc:
            print(f"[Anime Water] 無法讀取 {full}，改用現有或範例貼圖。{exc}")
    return previous if previous is not None else fallback_image(star)


def image_node(t, src, image, star, x, y):
    label = '星芒｜黑底白星' if star else '水底｜背景貼圖'
    tex = node(t, 'ShaderNodeTexImage', label, x, y, 260)
    tex.name = 'STAR_IMAGE_PATH' if star else 'BG_IMAGE_PATH'
    tex.image = image
    tex.extension = 'REPEAT'
    tex.interpolation = 'Linear'
    connect(src, tex.inputs['Vector'])
    return tex.outputs['Color']


# ── 急流星光。上、中、下三列依序為階梯位移、隨機明暗、畫面中央的球形範圍。────
def star_mask(t, image, aspect):
    window = node(t, 'ShaderNodeTexCoord', '畫面座標｜跟隨視角', -1920, 1610).outputs['Window']
    # 若直接把整數加到重複平鋪的 UV，畫面會完全相同。
    # 合併後再換算到貼圖空間，讓每次跳躍跨越約 0.618 張圖。補償初始比例。
    step = 0.618033989
    sx = STAR_TILES / step
    m = mapping(t, window, '星星大小｜依輸出比例', -1650, 2330, (sx, sx / aspect, 1))
    sep = node(t, 'ShaderNodeSeparateXYZ', '拆出螢幕 Y', -1370, 2330)
    connect(m.outputs[0], sep.inputs[0])
    clock = node(t, 'ShaderNodeValue', '時間｜每 4 幀一跳', -1650, 1880).outputs[0]
    drive(clock, "frame/4")
    ticks = math_node(t, 'CEIL', '向上取整', -1370, 1910, clock)
    jump = math_node(t, 'ADD', 'Y ＋ 階梯值', -1120, 2110, sep.outputs['Y'], ticks)
    vec = node(t, 'ShaderNodeCombineXYZ', '重組畫面座標', -870, 2330)
    connect(sep.outputs['X'], vec.inputs['X'])
    connect(jump, vec.inputs['Y'])
    connect(sep.outputs['Z'], vec.inputs['Z'])
    st = node(t, 'ShaderNodeVectorMath', '避免整格平鋪重複', -615, 2330, 195)
    st.operation = 'SCALE'
    connect(vec.outputs[0], st.inputs[0])
    st.inputs['Scale'].default_value = step
    stars = image_node(t, st.outputs[0], image, True, -335, 2330)

    m = mapping(t, window, '明暗遮罩｜沿 Y 漂移', -1650, 1570, (aspect, 1, 1))
    drive(m.inputs['Location'], "frame/200", 1)
    n = noise(t, m.outputs[0], '隨機閃爍區域', -1220, 1570, 6.5)
    # 未正規化的雜訊有負值，色階的黑色端會排除整段負值。
    flicker = ramp(t, n, '加寬黑區｜控制密度', -800, 1570, [(0.026, BLACK), (0.165, WHITE)])
    scattered = mix_color(t, 'MULTIPLY', '星芒 × 隨機遮罩', 15, 1840, stars, flicker)

    # POINT 模式先縮放再平移。Window 的 (0.5, 0.5) 恰好移到球心。
    ax, ay = 1.48, 1.48 / aspect
    center = mapping(t, window, '置中｜球形範圍', -1650, 960, (ax, ay, 0.0), (-0.5 * ax, -0.5 * ay, 0))
    grad = node(t, 'ShaderNodeTexGradient', '球形漸層', -1220, 960)
    grad.gradient_type = 'SPHERICAL'
    connect(center.outputs[0], grad.inputs['Vector'])
    local = ramp(t, grad.outputs[1], '中心亮、邊緣淡出', -800, 960, [(0.24, BLACK), (0.61, WHITE)])
    return mix_color(t, 'MULTIPLY', '星芒 × 局部遮罩', 345, 1230, scattered, local)


# ── 水紋主幹。上下層採相同的動畫，水底偏移少許，讓正上方也能看見投影。─────────
def wave_distance(t, group, fast, top):
    uv = node(t, 'ShaderNodeTexCoord', '水面 UV', -1920, 65).outputs['UV']
    offset = (0, 0, 0) if top else (-0.005, 0.0 if fast else 0.004, 0)
    m = mapping(t, uv, '急流｜Y 流動、Z 湧動' if fast else '緩水｜平面座標', -1650, 65, offset=offset)
    if fast:
        # Y 有驅動器，故將水底的 Y 偏移改以負 X 投影為主，保持上下層同速。
        drive(m.inputs['Location'], "frame/150", 1)
        drive(m.inputs['Location'], "frame/100", 2)
    anim = node(t, 'ShaderNodeGroup', '波紋邊緣｜Y 擾動', -1370, 65, 200)
    anim.node_tree = group
    connect(m.outputs[0], anim.inputs['Vector'])
    distances = []
    for feature, y in [('F1', 320), ('SMOOTH_F1', -285)]:
        v = node(t, 'ShaderNodeTexVoronoi', '距離｜' + feature, -1070, y, 210)
        v.voronoi_dimensions = '3D' if fast else '2D'
        v.feature = feature
        v.distance = 'EUCLIDEAN'
        v.inputs['Scale'].default_value = 15.0
        v.inputs['Detail'].default_value = 0.0
        if feature == 'SMOOTH_F1':
            v.inputs['Smoothness'].default_value = 0.35 if fast else 0.414
        connect(anim.outputs[0], v.inputs['Vector'])
        distances.append(v.outputs['Distance'])
    diff = math_node(t, 'SUBTRACT', 'F1 − 平滑 F1', -775, 80, *distances)
    return diff


def material(group, fast, top, aspect):
    name = 'Mat_Water_' + ('Fast' if fast else 'Slow') + ('_Top' if top else '_Bottom')
    mat = own(bpy.data.materials, name, lambda: bpy.data.materials.new(name))
    if mat.node_tree is None:
        mat.use_nodes = True
    mat.use_transparent_shadow = False
    if top:
        mat.surface_render_method = 'BLENDED'
    mat.diffuse_color = (0.025, 0.48, 0.82, 1) if fast else (0.16, 0.73, 0.92, 1)
    t = mat.node_tree
    if fast:
        old = t.nodes.get('STAR_IMAGE_PATH' if top else 'BG_IMAGE_PATH')
        image = image_for(top, getattr(old, 'image', None))
    t.animation_data_clear()
    t.nodes.clear()
    diff = wave_distance(t, group, fast, top)

    if top:
        fac = ramp(
            t,
            diff,
            '水紋透明度｜黑透白亮',
            -510,
            265,
            [(0.022, BLACK), (0.063, WHITE)] if fast else [(0.018, BLACK), (0.054, WHITE)],
        )
        clear = node(t, 'ShaderNodeBsdfTransparent', '透明水面', -155, 10)
        clear.inputs['Color'].default_value = WHITE
        color = (0.83, 0.975, 1.0, 1.0)
        if fast:
            color = ramp(
                t,
                diff,
                '急流｜藍色過渡至白色',
                -510,
                -170,
                [(0.008, (0.015, 0.24, 0.65, 1)), (0.042, (0.058, 0.56, 1.0, 1)), (0.058, WHITE)],
            )
        foam = emission(t, color, 2.0, '波光｜強度 2', -155, -285)
        result = shader_mix(t, fac, clear.outputs[0], foam, '透明與亮紋', 120, 175)
        if fast:
            mask = star_mask(t, image, aspect)
            light = emission(t, WHITE, 3.0, '星光｜強度 3', 410, -60)
            result = shader_mix(t, mask, result, light, '疊上視角星光', 745, 400)
    else:
        stops = (
            [(0.006, (0.012, 0.315, 0.635, 1)), (0.055, (0.003, 0.145, 0.435, 1))]
            if fast
            else [(0.005, (0.106, 0.64, 0.825, 1)), (0.049, (0.018, 0.33, 0.61, 1))]
        )
        color = ramp(t, diff, '淡藍水底與深藍投影', -510, 180, stops)
        if fast:
            # 底圖使用獨立 UV，不跟著急流漂移。
            uv = node(t, 'ShaderNodeTexCoord', '固定水底 UV', -775, -425).outputs['UV']
            bg = image_node(t, uv, image, False, -510, -425)
            color = mix_color(t, 'SOFT_LIGHT', '背景柔光｜水底細節', -155, 85, color, bg)
        result = emission(t, color, 1.0, '水底｜不透明', 145, 105)
    out = node(
        t, 'ShaderNodeOutputMaterial', '材質輸出', 1020 if fast and top else 440, 400 if fast and top else 135
    )
    connect(result, out.inputs['Surface'])
    t.nodes.active = out
    return mat


# ── 幾何與顯示。直接寫入實際頂點尺寸，等同套用縮放，不依賴編輯器的作用中物件。────
def water_plane(col, mat, x, y, z):
    name = mat[TAG].removeprefix('Mat_')
    mesh = own(bpy.data.meshes, name, lambda: bpy.data.meshes.new(name))
    obj = own(bpy.data.objects, name, lambda: bpy.data.objects.new(name, mesh))
    if obj.name not in col.objects:
        col.objects.link(obj)
    if obj.mode != 'OBJECT':
        raise RuntimeError("請先將水面切回物件模式，再執行腳本。")
    h = WATER_SIZE / 2
    mesh.clear_geometry()
    mesh.from_pydata([(-h, -h, 0), (h, -h, 0), (h, h, 0), (-h, h, 0)], [], [(0, 1, 2, 3)])
    uv = mesh.uv_layers.new(name="Water_UV")
    for i, pair in enumerate(((0, 0), (1, 0), (1, 1), (0, 1))):
        uv.data[i].uv = pair
    mesh.materials.clear()
    mesh.materials.append(mat)
    mesh.update()
    obj.data = mesh
    obj.location = (x, y, z)
    obj.rotation_euler = (0, 0, 0)
    obj.scale = (1, 1, 1)
    obj.visible_shadow = False
    return obj


# ── 第三組｜瀑布。以下局部座標以水潭中心為原點，朝負 Y 流，Z 向上。───────────────
# 整體尺寸以 54 公尺為基準，縮放後依重力相似律調整時間。
from math import sin, cos, pi, sqrt, exp
from mathutils import Vector
import bmesh


def waterfall_material(role, transparent=False):
    name = 'Mat_Waterfall_' + role
    m = own(bpy.data.materials, name, lambda: bpy.data.materials.new(name))
    if m.node_tree is None:
        m.use_nodes = True
    m.use_transparent_shadow = False
    if transparent:
        m.surface_render_method = 'BLENDED'
    m.diffuse_color = (0.045, 0.59, 0.85, 1)
    t = m.node_tree
    t.animation_data_clear()
    t.nodes.clear()
    return m, t


def output_water(t, color, strength, x, y, alpha=None):
    light = emission(t, color, strength, '水色與發光強度', x, y)
    if alpha is not None:
        clear = node(t, 'ShaderNodeBsdfTransparent', '透明間隙', x, y + 240)
        light = shader_mix(t, alpha, clear.outputs[0], light, '控制可見度', x + 260, y + 180)
    out = node(t, 'ShaderNodeOutputMaterial', '輸出', x + 540 if alpha is not None else x + 260, y + 100)
    connect(light, out.inputs['Surface'])
    t.nodes.active = out


def aw_attribute(t, name, x, y, color=False):
    n = node(t, 'ShaderNodeAttribute', name, x, y)
    n.attribute_name = name
    return n.outputs[0 if color else 2]


def color_lerp(t, label, x, y, src, tint, mask):
    n = node(t, 'ShaderNodeMix', label, x, y, 205)
    n.data_type = 'RGBA'
    n.blend_type = 'MIX'
    ins = {v.identifier: v for v in n.inputs}
    connect(mask, ins['Factor_Float'])
    connect(src, ins['A_Color'])
    if isinstance(tint, tuple):
        ins['B_Color'].default_value = tint
    else:
        connect(tint, ins['B_Color'])
    return next(v for v in n.outputs if v.identifier == 'Result_Color')


def at_rate(sock, rate, axis=None):
    # 座標的 V 表示水滴飛行秒數。以秒為準，改變影格率後重跑即可。
    drive(sock, f'frame*({rate / FALL_FPS:.10f})', axis)


def curtain_mat(veil):
    m, t = waterfall_material('Veil' if veil else 'Curtain', True)
    uv = node(t, 'ShaderNodeTexCoord', 'U 橫向｜V 飛行時間', -1660, 240).outputs['UV']
    bands = []
    # V 隨時間向下移動，彎曲水簾會將等時間距轉換為逐漸變長的水絲。
    pitches = [(33, 1.9, 1.08), (104, 4.3, 1.15)] if veil else [(13, 1.1, 1), (51, 2.2, 0.94)]
    for i, (kx, ky, speed) in enumerate(pitches):
        y = 580 - i * 550
        mp = mapping(t, uv, ('寬水帶', '細水絲')[i], -1380, y, (kx, ky, 1), (0, 0, i * 8.7))
        at_rate(mp.inputs['Location'], -ky * speed, 1)
        bands.append(noise(t, mp.outputs[0], '直向流紋 ' + str(i + 1), -1090, y, 1, 1.5))
    fine = math_node(t, 'MULTIPLY', '細絲占比', -820, 30, bands[1], 0.64)
    flow = math_node(t, 'ADD', '兩道流速', -560, 450, bands[0], fine)
    base = math_node(t, 'ADD', '水絲明暗', -300, 450, flow, 0.46)
    edge = aw_attribute(t, 'sheet_width', -320, -500)
    if veil:
        # 只留下被拉長的白色水沫，其餘位置完全透明。
        lines = ramp(
            t, base, '白沫斷續閾值', -35, 450, [(0.68, BLACK), (0.785, (0.26,) * 3 + (1,)), (0.98, WHITE)]
        )
        alpha = math_node(t, 'MULTIPLY', '邊緣飛白', 300, 380, lines, edge)
        output_water(t, (0.84, 1.0, 1.0, 1), 1.24, 595, -100, alpha)
    else:
        color = ramp(
            t,
            base,
            '深藍水脈、青綠透光與白色流紋',
            -35,
            480,
            [
                (0.0, (0.012, 0.21, 0.45, 1)),
                (0.32, (0.018, 0.46, 0.72, 1)),
                (0.51, (0.067, 0.59, 0.84, 1)),
                (0.71, (0.26, 0.78, 0.957, 1)),
                (0.84, (0.72, 0.97, 1.0, 1)),
            ],
        )
        head = aw_attribute(t, 'aeration', -30, 70)
        color = color_lerp(t, '翻越崖頂與落水處的氣泡', 310, 450, color, (0.68, 0.925, 1, 1), head)
        alpha = math_node(t, 'MULTIPLY', '邊緣通透度', 310, -315, edge, 0.95)
        output_water(t, color, 0.965, 600, 345, alpha)
    return m


def pool_mat(aspect, star_image):
    m, t = waterfall_material('Pool')
    uv = node(t, 'ShaderNodeTexCoord', '潭面座標', -1920, -415).outputs['UV']
    dist = aw_attribute(t, 'shore_distance', -1630, 200)
    # 兩列雜訊分別打散波峰、切割水沫；座標在網格上連續。
    mp = mapping(t, uv, '漂浮水沫', -1630, -360, (17, 24, 1))
    at_rate(mp.inputs['Location'], 0.56, 1)
    at_rate(mp.inputs['Location'], 0.32, 2)
    turbulence = noise(t, mp.outputs[0], '波紋扭曲', -1340, -340, 1, 2.5)
    wiggle = math_node(t, 'MULTIPLY', '水沫寬度', -1080, -340, turbulence, 0.019)
    r = math_node(t, 'ADD', '離撞擊帶的距離', -845, 110, dist, wiggle)
    water = ramp(
        t,
        r,
        '離開水花後逐漸轉深',
        -540,
        450,
        [
            (0.01, (0.69, 0.985, 1, 1)),
            (0.14, (0.007, 0.67, 0.72, 1)),
            (0.42, (0.002, 0.34, 0.50, 1)),
            (1.0, (0.008, 0.095, 0.245, 1)),
        ],
    )
    # 距離單位為 30 m。波速約 3.6 m/s，波峰由落點向外傳播。
    freq = math_node(t, 'MULTIPLY', '波距', -540, 75, r, 50)
    tick = node(t, 'ShaderNodeValue', '波紋時間', -550, -175).outputs[0]
    at_rate(tick, 6.0)
    phase = math_node(t, 'SUBTRACT', '向外擴散', -275, 50, freq, tick)
    crest = math_node(t, 'SINE', '同心波峰', -30, 40, phase)
    peaks = ramp(t, crest, '波峰亮邊', 225, 35, [(0.932, BLACK), (0.99, WHITE)])
    fade = ramp(t, r, '波能衰減', -245, -325, [(0.075, WHITE), (0.7, BLACK)])
    gentle = math_node(t, 'MULTIPLY', '漣漪消散', 550, -30, peaks, fade)
    gentle = math_node(t, 'MULTIPLY', '水面反光', 800, -30, gentle, 0.68)
    color = color_lerp(t, '環形波紋', 1080, 400, water, (0.42, 0.985, 1, 1), gentle)
    # 較密的短波覆蓋潭面。低於閾值的部分不發光。
    small = mapping(t, uv, '潭面短波', -1630, -975, (36, 81, 1))
    at_rate(small.inputs['Location'], 0.8, 1)
    at_rate(small.inputs['Location'], 0.47, 2)
    n = noise(t, small.outputs[0], '碎光與泡沫', -1310, -975, 1, 1.4)
    froth = ramp(
        t,
        n,
        '細小浪尖',
        -1010,
        -975,
        [(0.22, BLACK), (0.40, (0.11, 0.11, 0.11, 1)), (0.68, (0.42, 0.56, 0.65, 1))],
    )
    color = color_lerp(t, '添加碎光', 1380, 400, color, (0.61, 0.96, 1, 1), froth)
    prior = set(t.nodes)
    glints = star_mask(t, star_image, aspect)
    # 星星專屬的一區整段上移，與水潭節點保有間距。
    for item in set(t.nodes) - prior:
        item.location.y += 250
    gleam = color_lerp(t, '視角星光', 1690, 490, color, (3, 3, 3, 1), glints)
    output_water(t, gleam, 1.0, 1990, 490)
    return m


def foam_mat():
    # 平滑法線加少量明暗階，避免密集白沫因發光而失去陰影。
    m, t = waterfall_material('Foam')
    g = node(t, 'ShaderNodeNewGeometry', '泡沫法線', -1150, 245)
    dot = node(t, 'ShaderNodeVectorMath', '左上方日光', -890, 245)
    dot.operation = 'DOT_PRODUCT'
    connect(g.outputs['Normal'], dot.inputs[0])
    dot.inputs[1].default_value = (-0.52, -0.06, 0.85)
    a = math_node(t, 'ADD', '背光補色', -625, 245, dot.outputs[1], 0.29)
    foam = ramp(
        t,
        a,
        '青藍陰影與泡沫高光',
        -370,
        245,
        [
            (0.0, (0.014, 0.255, 0.55, 1)),
            (0.25, (0.09, 0.55, 0.82, 1)),
            (0.43, (0.34, 0.79, 0.95, 1)),
            (0.51, (0.43, 0.84, 0.99, 1)),
            (0.84, (0.93, 0.996, 1.0, 1)),
            (1.0, (1.07, 1.12, 1.12, 1)),
        ],
    )
    output_water(t, foam, 0.985, -20, 156)
    return m


def mist_mat():
    m, t = waterfall_material('Mist', True)
    m.use_backface_culling = True
    coords = node(t, 'ShaderNodeTexCoord', '霧層座標', -1180, 360)
    p = mapping(t, coords.outputs['Object'], '上升與側風', -900, 390, (0.27, 0.38, 0.31))
    at_rate(p.inputs['Location'], -0.22, 0)
    at_rate(p.inputs['Location'], -0.38, 2)
    n = noise(t, p.outputs[0], '水霧濃淡', -615, 390, 1, 2.6)
    d = math_node(t, 'ADD', '霧氣厚度', -350, 390, n, 0.39)
    opacity = ramp(t, d, '薄霧透明度', -95, 390, [(0.02, BLACK), (0.8, (0.17, 0.17, 0.17, 1))])
    g = node(t, 'ShaderNodeNewGeometry', '表面法線與視線', -870, -220)
    dot = node(t, 'ShaderNodeVectorMath', '柔化外緣', -550, -240)
    dot.operation = 'DOT_PRODUCT'
    connect(g.outputs['Normal'], dot.inputs[0])
    connect(g.outputs['Incoming'], dot.inputs[1])
    soft = math_node(t, 'MULTIPLY', '消除輪廓硬邊', -235, -220, dot.outputs[1], dot.outputs[1])
    fac = math_node(t, 'MULTIPLY', '霧層遮罩', 260, 350, opacity, soft)
    output_water(t, (0.64, 0.905, 1, 1), 1.04, 540, -105, fac)
    return m


def batch_object(col, name, data):
    """只替換有本腳本標記的資料，手動複製並共用的舊網格仍可保留。"""
    obj = own(bpy.data.objects, name, lambda: bpy.data.objects.new(name, data))
    if obj.name not in col.objects:
        col.objects.link(obj)
    if obj.data != data:
        old = obj.data
        obj.data = data
        if old and old.users == 0 and old.get(TAG) == name:
            bpy.data.meshes.remove(old)
    return obj


def wf_mesh(col, root, name, mat, verts, faces, uv=None, attrs=None, colors=None, smooth=False):
    mesh = bpy.data.meshes.new(name)
    mesh[TAG] = name
    mesh.from_pydata(verts, [], faces)
    if uv is not None:
        layer = mesh.uv_layers.new(name='UV')
        layer.data.foreach_set('uv', array('f', (q for loop in mesh.loops for q in uv[loop.vertex_index])))
    if attrs:
        for key, values in attrs.items():
            is_vec = isinstance(values[0], (tuple, Vector))
            att = mesh.attributes.new(key, 'FLOAT_VECTOR' if is_vec else 'FLOAT', 'POINT')
            if is_vec:
                att.data.foreach_set('vector', array('f', (f for v in values for f in v)))
            else:
                att.data.foreach_set('value', array('f', values))
    if colors:
        att = mesh.color_attributes.new(name='AW_tint', type='FLOAT_COLOR', domain='CORNER')
        att.data.foreach_set(
            'color', array('f', (q for face, color in zip(faces, colors) for _ in face for q in color))
        )
    if smooth:
        mesh.polygons.foreach_set('use_smooth', [True] * len(mesh.polygons))
    mesh.materials.append(mat)
    mesh.update()
    obj = batch_object(col, name, mesh)
    mesh.name = name
    obj.parent = root
    obj.location = (0, 0, 0)
    obj.rotation_euler = (0, 0, 0)
    obj.scale = (1, 1, 1)
    obj.visible_shadow = False
    return obj


def wave_keys(obj, offset, speed):
    """兩個相差四分之一週期的形態鍵讓水簾、泡沫或霧團持續起伏。"""
    base = obj.shape_key_add(name='Basis', from_mix=False)
    for i, trig in enumerate(('sin', 'cos')):
        key = obj.shape_key_add(name='流動 ' + str(i + 1), from_mix=False)
        key.slider_min = -1
        data = array('f')
        for co in base.data:
            pos = co.co
            data.extend(pos + Vector(offset(*pos, i * pi / 2)))
        key.data.foreach_set('co', data)
        fc = key.driver_add('value')
        fc.driver.expression = f'{trig}(frame*{speed / FALL_FPS:.10f})'


def quad(faces, idx, stride):
    faces.append((idx - stride - 1, idx - stride, idx, idx - 1))


def curtain(col, root, veil):
    # 分為主瀑、兩側獨立小瀑與邊緣散水。水花位置與物理水滴採用相同彈道。
    verts, faces, uv, edge, air = [], [], [], [], []
    streams = [
        (-1.0, 18.8, 2.65, 0, 114),
        (-12.0, 1.95, 2.15, 1.5, 14),
        (10.9, 2.85, 2.26, 0.6, 20),
        (13.45, 0.76, 2.97, 3, 8),
        (-14.5, 0.63, 2.78, 6.2, 7),
    ]
    for center, width, speed, seed, nu in streams:
        for j in range(116):
            # 上游為淺灘；過堰後 z = 54 − ½gt²，水平方向保留離開岩緣時的速度。
            t = (j - 12) * 0.0335 if j >= 12 else -((12 - j) ** 1.62) * 0.135
            f = max(0, t) / 3.318
            for i in range(nu + 1):
                u = i / nu
                a = center + (u - 0.5) * width
                phase = 2.34 * a + seed
                bend = 0.54 * sin(0.8 * a + seed) + 0.15 * sin(phase) + 0.07 * cos(5.25 * a)
                flare = 1 - 0.074 * sin(pi * f) + 0.12 * f**4
                x = center + (a - center) * flare + 0.22 * sin(f * 5 + seed) + 0.14 * f * sin(phase)
                y = 8.8 - speed * t + bend * (0.46 + f) + 0.26 * f * sin(8 * f + a)
                z = 54 - 4.905 * max(0, t) ** 2 + 0.08 * cos(a * 1.3) + 0.045 * sin(phase * 2)
                if veil:
                    y -= 0.32 + 0.08 * cos(phase * 3)
                    z += 0.11
                    x += 0.075 * sin(phase + f * 5)
                verts.append((x, y, z))
                uv.append((a / 19.0 + 0.53 + 0.002 * sin(a * 5 + f * 5), t + 0.045 * bend))
                side = min(i, nu - i)
                edge.append(min(1.0, side / (3.2 if nu > 24 else 1.6)))
                air.append(min(1.0, 0.54 * exp(-(((t - 0.15) / 0.37) ** 2)) + 0.68 * f**14))
                if i and j:
                    quad(faces, len(verts) - 1, nu + 1)
    # 此方向的正面朝向相機與上游天空。
    obj = wf_mesh(
        col,
        root,
        'Waterfall_' + ('Veil' if veil else 'Curtain'),
        curtain_mat(veil),
        verts,
        [face[::-1] for face in faces],
        uv,
        {'sheet_width': edge, 'aeration': air},
    )

    def displacement(x, y, z, w):
        fall = max(0, 1 - z / 54)
        p = w + x * 1.52 + z * 0.14
        return (0.082 * sin(p) * (1 + fall), 0.115 * cos(p + 0.32 * x) * (1 + fall), 0.055 * sin(p + 1.1))

    wave_keys(obj, displacement, 2.1 if veil else 1.75)
    return obj


def plunge_pool(col, root, aspect, star_image):
    verts, faces, uv, dist = [], [], [], []
    for j in range(85):
        y = -36 + j * 0.62
        for i in range(121):
            x = (i - 60) * 0.65
            d = sqrt(max(0, abs(x + 0.6) - 6.9) ** 2 + (y - 0.05) ** 2)
            verts.append((x, y, 0.018 * sin(1.4 * x + y) * cos(2 * y)))
            uv.append((x / 76 + 0.5, (y + 36) / 52))
            dist.append(d / 30)
            if i and j:
                quad(faces, len(verts) - 1, 121)
    pool = wf_mesh(
        col, root, 'Waterfall_Pool', pool_mat(aspect, star_image), verts, faces, uv, {'shore_distance': dist}
    )

    def ripple(x, y, z, w):
        d = sqrt(max(0, abs(x + 0.6) - 6.9) ** 2 + (y - 0.05) ** 2)
        return (0, 0, 0.105 * exp(-0.095 * d) * sin(w - 1.66667 * d + 0.1 * sin(x)))

    wave_keys(pool, ripple, 6.0)
    return pool


def sphere_data(level):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=level, radius=1)
    bm.verts.index_update()
    shape = ([tuple(v.co) for v in bm.verts], [tuple(v.index for v in f.verts) for f in bm.faces])
    bm.free()
    return shape


def tint_mat(name):
    m, t = waterfall_material(name)
    color = aw_attribute(t, 'AW_tint', -380, 100, True)
    output_water(t, color, 1.0, -100, 100)
    return m


class Facets:
    """將同類細節合成一份網格，用逐面色彩保留動畫風格的明暗分界。"""

    def __init__(self):
        self.v, self.f, self.c = [], [], []
        self.shapes = {i: sphere_data(i) for i in (1, 2, 3)}

    def face(self, face, tint, gain=1.0):
        self.f.append(face)
        self.c.append(tuple(c * gain for c in tint[:3]) + (1,))

    def blob(self, center, radii, tint, quality=2):
        v, faces = self.shapes[quality]
        b = len(self.v)
        x, y, z = center
        w, d, h = radii
        self.v.extend((x + a * w, y + q * d, z + c * h) for a, q, c in v)
        for f in faces:
            if tint is None:
                self.f.append(tuple(b + i for i in f))
                continue
            nx, ny, nz = (sum(v[k][i] for k in f) / len(f) for i in range(3))
            lit = -0.46 * nx - 0.28 * ny + 0.81 * nz
            self.face(tuple(b + i for i in f), tint, 0.56 + max(-0.3, lit) * 0.68)

    def make(self, col, root, name, mat, smooth=False):
        return wf_mesh(col, root, name, mat, self.v, self.f, colors=self.c, smooth=smooth)


def splash(col, root):
    rng = random.Random(127)
    foam = Facets()
    # 大團白沫沿水簾底部聚集，較小的泡沫往四周散開。
    fleck = random.Random(482)
    for i in range(195):
        x = rng.uniform(-13.5, 13.5)
        side = 0.63 if abs(x) > 10.3 else 1
        y = rng.gauss(-0.62, 1.19)
        size = rng.uniform(0.39, 1.46) * side
        z = max(0, 1.53 - 0.56 * abs(y + 0.4)) * rng.uniform(0.3, 1.38) * side
        foam.blob((x, y, z), (size * 1.24, size * 1.05, size * 0.86), None)
        # 大泡沫的外輪廓由數顆小泡構成，破開連續圓頂。
        for _ in range(4):
            a, b = fleck.uniform(0, 2 * pi), fleck.uniform(0.16, 1.45)
            rad = size * fleck.uniform(0.22, 0.56)
            foam.blob(
                (x + size * 1.09 * cos(a) * cos(b), y + size * sin(a) * cos(b), z + size * 0.82 * sin(b)),
                (rad, 0.88 * rad, 0.94 * rad),
                None,
                1,
            )
    # 水簾反彈形成的短尖浪，尖端向外傾斜。
    for _ in range(64):
        x, y = fleck.uniform(-13, 13), fleck.uniform(-2.6, -0.5)
        z = fleck.uniform(0.16, 0.66)
        r, h = fleck.uniform(0.24, 0.53), fleck.uniform(1.0, 3.13)
        dx, dy = fleck.uniform(-1.55, 1.55), fleck.uniform(-1.81, -0.28)
        v0 = len(foam.v)
        for j in range(6):
            u = j / 5
            for k in range(7):
                a = 2 * pi * k / 7
                q = (1.04 - u) ** 1.26 * r * fleck.uniform(0.84, 1.22)
                foam.v.append((x + dx * u + q * cos(a), y + dy * u + q * sin(a), z + h * u * (1.3 - 0.3 * u)))
                if j:
                    b = v0 + 7 * j
                    n = (k + 1) % 7
                    foam.f.append((b - 7 + k, b - 7 + n, b + n, b + k))
        if fleck.random() < 0.48:
            foam.blob((x + dx, y + dy, z + h + 0.17), (0.085, 0.08, 0.185), None, 1)
    for i in range(290):
        x = rng.uniform(-14.8, 14.6)
        y = -rng.uniform(1.4, 5.8) + (abs(x) * 0.048)
        q = rng.uniform(0.065, 0.64)
        foam.blob((x, y, 0.02), (q * 1.7, q * 1.1, q * 0.72), None, 1)
    for i in range(105):
        x = rng.uniform(-10.0, 8.1) if i < 80 else rng.choice((-12, 11)) + rng.uniform(-0.97, 0.97)
        q = rng.uniform(0.11, 0.50)
        foam.blob(
            (x, 8.7 + 0.3 * sin(0.8 * x) + rng.uniform(-0.55, 0.65), 53.9),
            (q * 1.43, q * 1.8, q * 0.88),
            None,
            1,
        )
    obj = wf_mesh(col, root, 'Waterfall_Foam', foam_mat(), foam.v, foam.f, smooth=True)

    def bubble(x, y, z, w):
        k = 0.3 if z > 45 else (0.46 if z < 0.55 else min(1.65, 0.76 + z * 0.27))
        p = x * 1.68 + y * 1.37 + 0.49 * z + w
        return (k * 0.21 * sin(p), k * 0.26 * cos(p), k * 0.42 * sin(p + 0.41 * x))

    wave_keys(obj, bubble, 5.85)
    mist = Facets()
    for i in range(16):
        x = rng.uniform(-14.9, 14.9)
        mist.blob(
            (x, rng.uniform(-4.4, -1.8), rng.uniform(1.47, 5.21)),
            (rng.uniform(3.8, 7.5), 2.62, rng.uniform(2.36, 5.33)),
            None,
            3,
        )
    for x in (-11, -4, 2, 10):
        mist.blob((x, -4.51, 3.12), (5.6, 2.45, 2.95), None, 3)
    fog = wf_mesh(col, root, 'Waterfall_Mist', mist_mat(), mist.v, mist.f, smooth=True)

    def drift(x, y, z, w):
        return (0.74 * sin(w + 0.22 * x), 0.32 * cos(0.32 * x + w), 0.69 * cos(w + 0.35 * x + 0.4 * y))

    wave_keys(fog, drift, 1.28)


def spray(col, root):
    """幾何節點實例水滴。飛行相位 u 在 0 到 1 間，位移為 A·u + B·u²。"""
    m, t = waterfall_material('Spray')
    output_water(t, (0.87, 1, 1, 1), 1.62, 0, 140)
    rng = random.Random(315)
    pts, attrs = [], {k: [] for k in ('motion', 'gravity', 'rate', 'phase', 'radius')}
    for i in range(SPRAY_COUNT):
        if i < int(SPRAY_COUNT * 0.79):
            # 撞擊水潭的拋物線水花，細滴能飛得比大滴高。
            x = rng.uniform(-13.65, 13.2)
            y = rng.uniform(-1.98, 0.58)
            h = 0.65 + 6.15 * rng.random() ** 2.2
            secs = 2 * sqrt(2 * h / 9.81)
            a = (rng.uniform(-4.0, 4.0) * secs, rng.uniform(-4.15, 0.8) * secs, 4 * h)
            b = (0, 0, -4 * h)
            size = rng.uniform(0.028, 0.144) * (1.18 - 0.06 * h)
            stretch = rng.uniform(1.0, 2.28)
            pts.append((x, y, 0.02))
        else:
            # 從瀑布邊線分離的小水珠，採用與水簾相同的自由落體加速度。
            x = rng.choice((-14.6, -12.1, -10.0, 8.35, 11.2, 13.4)) + rng.uniform(-0.63, 0.63)
            secs = sqrt(108 / 9.81)
            a = (rng.uniform(-1.4, 1.4), rng.uniform(-12.4, -8.81), 0)
            b = (0, 0, -54)
            size = rng.uniform(0.026, 0.096)
            stretch = rng.uniform(1.85, 5.0)
            pts.append((x, 8.63, 54))
        for key, val in zip(
            attrs, (a, b, 1 / (secs * FALL_TIME), rng.random(), (size, size, size * stretch))
        ):
            attrs[key].append(val)
    obj = wf_mesh(col, root, 'Waterfall_Spray', m, pts, [], attrs=attrs)
    flight_nodes(obj, m, 'Waterfall_Droplets')


def flight_nodes(obj, m, name, windows=False, rain=False, track_camera=False):
    # 所有水珠由節點實例產生。windows 可為每一顆設定飛行長度與等待時間。
    t = own(bpy.data.node_groups, name, lambda: bpy.data.node_groups.new(name, 'GeometryNodeTree'))
    t.nodes.clear()
    t.interface.clear()
    for side in ('INPUT', 'OUTPUT'):
        t.interface.new_socket(name='Geometry', in_out=side, socket_type='NodeSocketGeometry')

    def read(key, x, y, vector=False):
        n = node(t, 'GeometryNodeInputNamedAttribute', key, x, y)
        n.data_type = 'FLOAT_VECTOR' if vector else 'FLOAT'
        n.inputs['Name'].default_value = key
        return n.outputs[0]

    def scaled(src, scale, label, x, y):
        n = node(t, 'ShaderNodeVectorMath', label, x, y)
        n.operation = 'SCALE'
        connect(src, n.inputs[0])
        connect(scale, n.inputs['Scale'])
        return n.outputs[0]

    inp = node(t, 'NodeGroupInput', '各水滴的出發位置', 90, 740)
    clock = node(t, 'GeometryNodeInputSceneTime', '秒數', -1640, 390).outputs['Seconds']
    cycles = math_node(t, 'MULTIPLY', '飛行次數', -1370, 390, clock, read('rate', -1640, 120))
    offset = math_node(t, 'ADD', '錯開起點', -1100, 390, cycles, read('phase', -1370, 80))
    u = math_node(t, 'FRACT', '單次飛行進度', -840, 390, offset)
    if windows:
        for v in list(t.nodes):
            if v != inp:
                v.location.x -= 550
        span = read('span', -1380, 60)
        u = math_node(t, 'DIVIDE', '佔空時間', -1100, 400, u, span)
        u = math_node(t, 'MINIMUM', '等待下次放水', -840, 400, u, 1)
    u2 = math_node(t, 'MULTIPLY', '進度平方', -585, 80, u, u)
    a = scaled(read('motion', -585, 670, True), u, '初速位移', -310, 530)
    b = scaled(read('gravity', -585, -180, True), u2, '重力位移', -310, 70)
    motion = node(t, 'ShaderNodeVectorMath', '合成彈道', -40, 455)
    motion.operation = 'ADD'
    connect(a, motion.inputs[0])
    connect(b, motion.inputs[1])
    pos = node(t, 'GeometryNodeSetPosition', '水滴位置', 350, 740)
    connect(inp.outputs[0], pos.inputs['Geometry'])
    connect(motion.outputs[0], pos.inputs['Offset'])
    radians = math_node(t, 'MULTIPLY', '相位角', -590, -460, u, pi)
    envelope = math_node(t, 'SINE', '首尾淡出', -310, -465, radians)
    gain = math_node(t, 'SQRT', '平滑水滴大小', -45, -465, envelope)
    size = scaled(read('radius', -40, -175, True), gain, '水珠尺寸', 310, -245)
    ico = node(t, 'GeometryNodeMeshIcoSphere', '單顆水滴', 290, 150)
    ico.inputs['Subdivisions'].default_value = 1
    sm = node(t, 'GeometryNodeSetMaterial', '水珠高光', 555, 130)
    sm.inputs['Material'].default_value = m
    connect(ico.outputs[0], sm.inputs['Geometry'])
    inst = node(t, 'GeometryNodeInstanceOnPoints', '水滴實例', 850, 700, 205)
    connect(sm.outputs[0], inst.inputs['Instance'])
    connect(pos.outputs[0], inst.inputs['Points'])
    if rain:
        rain_nodes(t, pos, inst, track_camera)
    connect(size, inst.inputs['Scale'])
    out = node(t, 'NodeGroupOutput', '動態水花', 1740 if track_camera else 1140, 700)
    connect(inst.outputs[0], out.inputs[0])
    mod = obj.modifiers.get(name) or obj.modifiers.new(name, 'NODES')
    mod.node_group = t


# ── 可獨立隱藏的示範景觀。只用頂點顏色，因此無須環境貼圖或額外燈光。───────────
def scenery(parent, root):
    name = 'Waterfall_Scenery'
    col = own(bpy.data.collections, name, lambda: bpy.data.collections.new(name))
    if col.name not in parent.children:
        parent.children.link(col)
    col.hide_render = col.hide_viewport = not SHOW_DEMO_SCENERY
    if not SHOW_DEMO_SCENERY:
        return
    rng = random.Random(566)
    uniform = rng.uniform
    rock, flora = Facets(), Facets()
    slate = [
        (0.065, 0.125, 0.177),
        (0.087, 0.15, 0.198),
        (0.052, 0.113, 0.163),
        (0.105, 0.17, 0.20),
        (0.069, 0.118, 0.177),
        (0.055, 0.095, 0.161),
    ]
    leaf = [
        (0.055, 0.27, 0.118),
        (0.14, 0.41, 0.092),
        (0.26, 0.55, 0.12),
        (0.024, 0.215, 0.107),
        (0.027, 0.31, 0.157),
    ]

    def pine(x, y, z, h, far=False):
        trunk = (0.14, 0.14, 0.12) if far else (0.064, 0.081, 0.076)
        flora.blob((x, y, z + h * 0.34), (h * 0.034, h * 0.034, h * 0.46), trunk, 1)
        for j in range(5):
            step = j / 5
            r = h * 0.192 * (1 - 0.72 * step)
            top = z + h * (0.49 + 0.14 * j)
            start = len(flora.v)
            flora.v.append((x, y, top))
            for k in range(10):
                a = 2 * pi * k / 10 + j * 0.75
                q = uniform(0.68, 1.22) * r
                flora.v.append((x + cos(a) * q, y + sin(a) * q, top - h * uniform(0.20, 0.31)))
            for k in range(10):
                a = 2 * pi * (k + 0.5) / 10 + j * 0.75
                tint = (0.11, 0.34, 0.37) if far else (0.015 + 0.033 * step, 0.19 + 0.125 * step, 0.132)
                flora.face(
                    (start, start + 1 + k, start + 1 + (k + 1) % 10),
                    tint,
                    0.72 - 0.31 * cos(a) - 0.15 * sin(a) + uniform(-0.10, 0.10),
                )

    def ledge(x, y, z, w, d, depth, plants=False, tint=None):
        # 錯開柱狀節理，每層頂端略為內縮，向水面保留不整齊的陡壁。
        count = rng.randint(6, 10)
        tilt = uniform(-0.4, 0.4)
        corners = [
            (2 * pi * (i + uniform(-0.23, 0.23)) / count + tilt, uniform(0.85, 1.15)) for i in range(count)
        ]
        base = len(rock.v)
        cap = min(0.24 * depth, w * 0.45)
        lean = uniform(-0.2, 0.2)
        for section, (k, h) in enumerate([(1.15, -depth), (1.0, -cap), (0.77, 0)]):
            for a, length in corners:
                sz = k * length * uniform(0.91, 1.09)
                rock.v.append(
                    (
                        x + w * (sz * cos(a) + lean * section * 0.5),
                        y + d * sz * sin(a),
                        z + h + uniform(-0.18, 0.18) * cap,
                    )
                )
        tint = tint or rng.choice(slate)
        for i in range(count):
            for j in range(2):
                b = base + j * count
                p, q = b + i, b + (i + 1) % count
                a = corners[i][0] + pi / count
                gain = (0.72 - 0.4 * cos(a) - 0.18 * sin(a)) * uniform(0.72, 1.19)
                if j:
                    gain += 0.46
                top_color = rng.choice(leaf) if (plants and j and rng.random() < 0.67) else tint
                rock.face((p, q, q + count), top_color, gain)
                rock.face((q + count, p + count, p), top_color, gain * uniform(0.78, 1.18))
        rock.face(
            tuple(base + 2 * count + i for i in range(count)), (0.23, 0.48, 0.12) if plants else tint, 1.48
        )
        if plants:
            for _ in range(int(3 * w) + 2):
                a = uniform(0, 2 * pi)
                b = uniform(0.46, 0.88)
                size = uniform(0.18, 0.47) * min(3, w)
                flora.blob(
                    (x + w * cos(a) * b, y + d * sin(a) * b, z + 0.12 * size),
                    (1.18 * size, 0.9 * size, 0.79 * size),
                    rng.choice(leaf),
                    1,
                )
            # 從岩緣不規則垂落的藤蔓。
            for _ in range(rng.randrange(1, 5)):
                a = uniform(3.91, 5.37)
                length = min(depth * 0.74, uniform(0.7, 1.48) * w)
                for i in range(int(length / 0.3)):
                    q = i * 0.3 / length
                    size = (1.0 - 0.68 * q) * uniform(0.22, 0.49)
                    flora.blob(
                        (x + cos(a) * w * 1.03 + 0.16 * sin(i * 0.5), y + sin(a) * d * 1.13, z - 0.3 * i),
                        (size, size, size * 1.36),
                        rng.choice(leaf[:3]),
                        1,
                    )

    # 崖頂溪道兩側留出水流通路，遠山和松林只負責提供落差的尺度感。
    ledge(0, 25, 53.52, 54, 15.3, 59, False, (0.036, 0.078, 0.108))
    for i in range(-6, 7):
        ledge(
            i * 3.7,
            12.1,
            uniform(52.4, 53.48),
            uniform(2.9, 4.25),
            uniform(3.4, 4.3),
            61,
            False,
            (0.036, 0.080, 0.132),
        )
    for i in range(34):
        x = -62 + i * 3.85
        high = 61 + 2.8 * sin(x * 0.13) + uniform(-2.6, 3.6)
        ledge(x, 37, high, 6.4, 5, 30, False, (0.14, 0.33, 0.39))
        pine(x, 35, high - 0.48, uniform(4.2, 9.3), True)
    for side in (-1, 1):
        for i in range(6):
            x = side * (19.7 + 5.2 * i)
            z = uniform(55, 58.5) + 0.48 * i
            ledge(x, 8.1, z, 5.6, 6.6, 62, True)
            for j in range(4):
                pine(x + uniform(-3.0, 3.0), uniform(6, 11), z - 0.2, uniform(4, 10))
        for j in range(19):
            x = side * uniform(15.3, 36)
            y = uniform(11, 25)
            ledge(x, y, uniform(54.6, 56), 3, 5, 11, True)
            pine(x, y, 55.3, uniform(3, 7))
        for i in range(9):
            x = side * (16.9 + 3.2 * i)
            y = 4.6 - i * 1.47
            z = uniform(35, 52.5) + min(2 * i, 8)
            ledge(x, y, z, uniform(2.9, 4.55), 4.01, z + 4, True)
            for j in range(3):
                top = z * (0.16 + 0.26 * j + uniform(-0.08, 0.09))
                ledge(
                    x + uniform(-1.4, 1.2),
                    y - 3.2 + uniform(-1.6, 0.7),
                    top,
                    uniform(2.18, 4.28),
                    uniform(2.75, 5.22),
                    top + 3,
                    rng.random() > 0.26,
                )
        for i in range(20):
            x = side * uniform(14.6, 32)
            y = uniform(-13, 1.78)
            w = uniform(0.8, 4.5)
            z = uniform(0.10, 1.38) * w
            ledge(x, y, z, w, w * 0.78, z + 2.6, z > 2.28)
        for i in range(16):
            x = side * uniform(22, 37)
            y = uniform(-30, -13)
            w = uniform(1.3, 5.8)
            ledge(x, y, 0.57 * w, w, w * 0.91, w + 3, w > 3)
    # 上游岩塊分開主簾和側流；再補斷層、林冠與低處碎石。
    for x in (-13.52, -10.78, 8.92, 12.76):
        for y in (11.8, 15.5, 21, 26):
            ledge(x, y, uniform(54.06, 54.84), uniform(0.48, 1.17), uniform(1.8, 3.1), 1.84, False)
    for side in (-1, 1):
        for j in range(24):
            x = side * uniform(17, 35)
            y = uniform(5.0, 17.5)
            h = uniform(55.5, 57.5)
            k = uniform(1.0, 3.5)
            flora.blob((x, y, h), (1.2 * k, k, 0.97 * k), rng.choice(leaf), 2)
        for j in range(12):
            x = side * (16.9 + 1.9 * j)
            y = 3.25 - 0.87 * j
            w = uniform(2.38, 3.0)
            for i in range(3):
                z = 12.5 + 11.8 * i + 2.75 * sin(x * 0.34) + uniform(-1.35, 1.35)
                ledge(x, y - uniform(0.1, 1.7), z, w, 3.7, uniform(4.3, 10.5), rng.random() < 0.25)
        for i in range(36):
            x = side * uniform(13.5, 28)
            y = uniform(-13, 0)
            k = uniform(0.18, 1.37)
            rock.blob((x, y, 0.05), (1.3 * k, 1.12 * k, 0.85 * k), rng.choice(slate), 1)
    rock.make(col, root, 'Waterfall_Demo_Cliff', tint_mat('Stone'))
    flora.make(col, root, 'Waterfall_Demo_Plants', tint_mat('Leaves'))


def waterfall(scene, aspect, star_image):
    global FALL_FPS, FALL_TIME
    FALL_TIME = sqrt(WATERFALL_HEIGHT / 54)
    FALL_FPS = scene.render.fps / scene.render.fps_base * FALL_TIME
    name = 'Anime_Waterfall'
    col = own(bpy.data.collections, name, lambda: bpy.data.collections.new(name))
    if col not in scene.collection.children_recursive:
        scene.collection.children.link(col)
    root = batch_object(col, 'Waterfall_Root', None)
    root.empty_display_type = 'PLAIN_AXES'
    root.empty_display_size = 3.0
    root.location = WATERFALL_ORIGIN
    root.scale = (WATERFALL_HEIGHT / 54,) * 3
    core = curtain(col, root, False)
    curtain(col, root, True)
    plunge_pool(col, root, aspect, star_image)
    splash(col, root)
    spray(col, root)
    scenery(col, root)

    # 示範相機跟隨父物件，但預設不取代場景原本的相機。
    cname = 'Waterfall_Camera'
    data = own(bpy.data.cameras, cname, lambda: bpy.data.cameras.new(cname))
    cam = batch_object(col, cname, data)
    cam.parent = root
    cam.location = (28, -95, 42)
    cam.rotation_euler = (Vector((-0.5, 3, 26.2)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
    data.sensor_fit = 'VERTICAL'
    data.sensor_height = 24
    data.lens = 34.5
    data.clip_start = 0.03
    data.clip_end = 2000
    if USE_WATERFALL_CAMERA or scene.camera is None:
        scene.camera = cam
    return core, cam


def add_bloom(scene):
    """保留原合成流程，在目前輸出前插入一次輝光，重跑時不會重複串接。"""
    scene.render.use_compositing = True
    modern = hasattr(scene, 'compositing_node_group')
    if modern:
        t = scene.compositing_node_group
        if t is None:
            t = bpy.data.node_groups.new("Anime Water Composite", 'CompositorNodeTree')
            scene.compositing_node_group = t
        out_type = 'NodeGroupOutput'
    else:
        scene.use_nodes = True
        t = scene.node_tree
        out_type = 'CompositorNodeComposite'

    out = next((n for n in t.nodes if n.bl_idname == out_type and getattr(n, 'is_active_output', True)), None)
    if out is None:
        out = node(t, out_type, '合成輸出', 480, 240)
    if modern and not any(s.type == 'RGBA' for s in out.inputs):
        t.interface.new_socket(name='Image', in_out='OUTPUT', socket_type='NodeSocketColor')
    dst = next(s for s in out.inputs if s.type == 'RGBA')
    source = dst.links[0].from_socket if dst.is_linked else None
    if source is not None and source.node.get(TAG) == 'Water_Bloom':
        g = source.node
    else:
        if source is None:
            layers = next((n for n in t.nodes if n.bl_idname == 'CompositorNodeRLayers'), None)
            if layers is None:
                layers = node(t, 'CompositorNodeRLayers', '場景影像', -320, 240, 240)
                layers.scene = scene
            source = layers.outputs['Image']
        x = max(out.location.x, source.node.location.x + source.node.width + 90)
        g = node(t, 'CompositorNodeGlare', '水面輝光｜Bloom', x, out.location.y, 235)
        g[TAG] = 'Water_Bloom'
        out.location.x = x + 340
        connect(source, g.inputs['Image'])
        connect(g.outputs['Image'], dst)

    # 4.2 / 4.3 使用節點屬性，後續版本逐步將參數移到輸入插槽。
    if g.inputs.get('Type') is not None:
        g.inputs['Type'].default_value = 'Bloom'
    else:
        g.glare_type = 'BLOOM'
    if g.inputs.get('Threshold') is not None:
        g.inputs['Threshold'].default_value = 1.0
        g.inputs['Strength'].default_value = 0.135
        g.inputs['Size'].default_value = 0.29
    else:
        g.threshold = 1.0
        g.mix = -0.865
        g.size = 7


def show_water(objects, cam):
    # 讓所有工作區的 3D 視圖都能預覽合成。背景模式不操作視窗。
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type == 'VIEW_3D':
                try:
                    area.spaces.active.shading.use_compositor = 'ALWAYS'
                except (AttributeError, TypeError, RuntimeError):
                    pass
    ctx = bpy.context
    if bpy.app.background or not AUTO_FRAME or ctx.mode != 'OBJECT' or not ctx.screen:
        return
    ctx.view_layer.update()
    visible = [ob for ob in objects if ob.name in ctx.view_layer.objects and ob.visible_get()]
    if not visible:
        return
    for ob in ctx.selected_objects:
        ob.select_set(False)
    for ob in visible:
        ob.select_set(True)
    ctx.view_layer.objects.active = visible[-1]
    for area in ctx.screen.areas:
        if area.type != 'VIEW_3D' or area.spaces.active.region_3d.view_perspective == 'CAMERA':
            continue
        region = next((r for r in area.regions if r.type == 'WINDOW'), None)
        if region is not None:
            with ctx.temp_override(area=area, region=region):
                if bpy.ops.view3d.view_selected.poll():
                    area.spaces.active.region_3d.view_rotation = cam.matrix_world.to_quaternion()
                    bpy.ops.view3d.view_selected(use_all_regions=False)
            break


def original_three():
    if WATERFALL_HEIGHT <= 0 or not isinstance(SPRAY_COUNT, int) or SPRAY_COUNT < 1:
        raise ValueError("瀑布高差需大於零，水滴數需為正整數。")
    if bpy.app.version < (4, 2, 0):
        raise RuntimeError("此腳本需要 Blender 4.2 或更新版本。")
    scene = bpy.context.scene
    try:
        scene.render.engine = 'BLENDER_EEVEE_NEXT'
    except TypeError:
        scene.render.engine = 'BLENDER_EEVEE'  # 5.x 的引擎識別碼
    try:
        scene.view_settings.view_transform = 'STANDARD'
    except TypeError:
        # Blender 的預設 OCIO 設定採用有大小寫區別的 Standard。
        scene.view_settings.view_transform = 'Standard'
    add_bloom(scene)
    col = own(bpy.data.collections, "Anime_Water", lambda: bpy.data.collections.new("Anime_Water"))
    if col not in scene.collection.children_recursive:
        scene.collection.children.link(col)
    r = scene.render
    aspect = (r.resolution_x * r.pixel_aspect_x) / (r.resolution_y * r.pixel_aspect_y)
    star_image = None
    for fast in (False, True):
        group = vector_animation(fast)
        x = CENTER_XY[0] + (1 if fast else -1) * (WATER_SIZE + GAP) / 2
        for top in (False, True):
            mat = material(group, fast, top, aspect)
            water_plane(col, mat, x, CENTER_XY[1], 0.0 if top else BOTTOM_Z)
            if fast and top:
                star_image = mat.node_tree.nodes['STAR_IMAGE_PATH'].image
    core, cam = waterfall(scene, aspect, star_image)
    scene.frame_set(scene.frame_current, subframe=scene.frame_subframe)
    return core, cam


# ── 共用的水滴、同心圓、水柱與池水 ──────────────────────────────────
from mathutils import Matrix

TAU = 2 * pi
ZERO = (0, 0, 0)
WATER_WHITE = (0.75, 0.982, 1, 1)
SKY_BLUE = (0.038, 0.57, 0.87, 1)
NAVY = (0.012, 0.038, 0.084)
ROCK = (0.09, 0.165, 0.224)
SAND = (0.71, 0.56, 0.36)
WOOD = (0.36, 0.146, 0.047)


def site(group, xyz=ZERO):
    col = own(bpy.data.collections, group, lambda: bpy.data.collections.new(group))
    sc = bpy.context.scene
    if col not in sc.collection.children_recursive:
        sc.collection.children.link(col)
    root = batch_object(col, group + '_Root', None)
    root.location = xyz
    root.empty_display_size = 0.55
    return col, root


def uniform_color(name, rgb, power=1.0, opacity=1.0):
    mat, t = waterfall_material(name, opacity < 1)
    mat.diffuse_color = (*rgb[:3], 1)
    alpha = None
    if opacity < 1:
        alpha = node(t, 'ShaderNodeValue', '可見度', -285, 270).outputs[0]
        alpha.default_value = opacity
    output_water(t, (*rgb[:3], 1), power, 0, 50, alpha)
    return mat


def axis_driver(obj, prop, index, expression):
    # Stay on the surveyed original at every frame. Only new water-effect geometry can pulse.
    if prop == 'delta_scale' and obj.get(TAG) is None:
        return
    fc = obj.driver_add(prop, index)
    fc.driver.type = 'SCRIPTED'
    fc.driver.expression = expression


def input_control(socket, key, expression='level'):
    f = socket.driver_add('default_value')
    d = f.driver
    for v in list(d.variables):
        d.variables.remove(v)
    v = d.variables.new()
    v.name = 'level'
    v.type = 'SINGLE_PROP'
    tgt = v.targets[0]
    tgt.id_type = 'SCENE'
    tgt.id = bpy.context.scene
    tgt.data_path = '["' + key + '"]'
    d.expression = expression


def scalar(t, x, y, text, val=None, rate=None, key=None):
    a = node(t, 'ShaderNodeValue', text, x, y).outputs[0]
    if rate is not None:
        drive(a, f'frame*({rate / FPS:.12f})')
    elif key:
        input_control(a, key)
    else:
        a.default_value = val
    return a


def track(t, x, y, src, scales, velocity, label):
    a = mapping(t, src, label, x, y, scales)
    drive(a.inputs['Location'], f'frame*({velocity / FPS:.12f})', 1)
    return a.outputs[0]


def scale_rgb(c, k):
    return tuple(k * v for v in c[:3]) + (1,)


class Drops:
    def __init__(self, seed):
        self.rng = random.Random(seed)
        self.points = []
        self.data = {k: [] for k in ('motion', 'gravity', 'rate', 'phase', 'radius', 'span')}

    def add(self, pos, linear, quadratic, seconds, phase, radius, stretch=1.35, span=1):
        self.points.append(tuple(pos))
        sz = (radius, radius, radius * stretch)
        for k, v in zip(self.data, (tuple(linear), tuple(quadratic), 1 / seconds, phase, sz, span)):
            self.data[k].append(v)

    def burst(self, pos, count, radius, height, size, bias=(0, 0), cycle=None, phase=None):
        for i in range(count):
            r = self.rng
            angle = r.random() * TAU
            h = r.uniform(0.15, 1) * height
            d = radius * r.uniform(0.36, 1.0)
            vel = (d * cos(angle) + bias[0], d * sin(angle) + bias[1], 4 * h)
            life = 2 * sqrt(2 * h / 9.81)
            self.add(
                pos,
                vel,
                (0, 0, -4 * h),
                cycle or life,
                r.random() if phase is None else phase,
                size * r.uniform(0.48, 1.18),
                r.uniform(1.14, 2.2),
                min(1, life / cycle) if cycle else 1,
            )

    def build(self, st, name, mat=None, rain=False, track_camera=False):
        if not self.points:
            return
        mat = mat or uniform_color(name + '_Light', WATER_WHITE, 1.6)
        ob = wf_mesh(*st, name, mat, self.points, [], attrs=self.data)
        flight_nodes(ob, mat, 'GN_' + name, True, rain, track_camera)
        return ob


def pulse_rings(st, name, events, intensity=0.82, rain=False):
    """每個落點由平面局部 UV 量距，時間與水珠共用週期，抵達水面才起波。"""
    verts, faces, uv = [], [], []
    data = {k: [] for k in ('impact_rate', 'impact_phase', 'ring_span')}
    for (x, y, z), rad, period, phase, span in events:
        b = len(verts)
        for u, v in [(-1, -1), (1, -1), (1, 1), (-1, 1)]:
            verts.append((x + rad * u, y + rad * v, z + 0.002 * (b % 13) / 13))
            uv.append((u, v))
            for k, a in zip(data, (1 / period, phase, span)):
                data[k].append(a)
        faces.append((b, b + 1, b + 2, b + 3))
    mat, t = waterfall_material(name + '_Rings', True)
    tex = node(t, 'ShaderNodeTexCoord', '落點座標', -1620, 650)
    length = node(t, 'ShaderNodeVectorMath', '離中心距離', -1360, 650)
    length.operation = 'LENGTH'
    connect(tex.outputs['UV'], length.inputs[0])
    sec = scalar(t, -1660, 220, '秒數', rate=1)
    a = math_node(t, 'MULTIPLY', '頻率', -1390, 220, sec, aw_attribute(t, 'impact_rate', -1660, -10))
    a = math_node(t, 'ADD', '落水相位', -1120, 220, a, aw_attribute(t, 'impact_phase', -1390, -140))
    a = math_node(t, 'FRACT', '每次落水', -865, 220, a)
    u = math_node(t, 'DIVIDE', '漣漪壽命', -610, 220, a, aw_attribute(t, 'ring_span', -895, -155))
    pos = math_node(t, 'SUBTRACT', '波前與次波', -350, 640, u, length.outputs[1])
    pos = math_node(t, 'ADD', '中心校正', -105, 640, pos, 0.10)
    mask = ramp(
        t,
        pos,
        '兩圈水波',
        145,
        630,
        [
            (0.067, BLACK),
            (0.1, WHITE),
            (0.121, BLACK),
            (0.245, BLACK),
            (0.268, (0.47,) * 3 + (1,)),
            (0.29, BLACK),
        ],
    )
    fade = ramp(t, u, '漣漪消退', -240, 135, [(0, BLACK), (0.045, WHITE), (0.39, WHITE), (1, BLACK)])
    opacity = math_node(t, 'MULTIPLY', '圓環淡出', 480, 460, mask, fade)
    opacity = math_node(t, 'MULTIPLY', '亮度', 740, 460, opacity, intensity)
    if rain:
        opacity = math_node(
            t, 'MULTIPLY', '降雨強度', 990, 460, opacity, scalar(t, 740, 150, '雨量', key='AW_Rain')
        )
    output_water(t, (0.62, 0.93, 1, 1), 1.26, 1300, 0, opacity)
    return wf_mesh(*st, name, mat, verts, faces, uv, data)


def sheet_mat(name, base, pale, thin=False, flow=0.38, opacity=1.0):
    mat, t = waterfall_material(name, opacity < 1)
    coord = node(t, 'ShaderNodeTexCoord', '沿水流展開', -1320, 300)
    v = track(t, -1050, 510, coord.outputs['UV'], (4.4, 0.92, 1) if thin else (1.28, 2.45, 1), -flow, '長波')
    w = track(
        t, -1050, -65, coord.outputs['UV'], (16, 1.9, 1) if thin else (3.6, 8.2, 1), -flow * 2.15, '短波'
    )
    n = noise(t, v, '水帶', -785, 510, 1.0)
    detail = noise(t, w, '水絲與碎光', -785, -65, 1.0)
    q = math_node(t, 'MULTIPLY', '細節', -510, -65, detail, 0.47)
    d = math_node(t, 'ADD', '波紋', -270, 380, n, q)
    a = math_node(t, 'ADD', '校正明暗', -25, 380, d, 0.46)
    col = ramp(
        t,
        a,
        '陰影到亮紋',
        230,
        510,
        [
            (0, scale_rgb(base, 0.56)),
            (0.45, scale_rgb(base, 1)),
            (0.75, scale_rgb(pale, 0.82)),
            (0.87 if thin else 0.958, scale_rgb(WATER_WHITE, 1.15)),
        ],
    )
    if opacity < 1:
        alpha = ramp(
            t, a, '水膜通透度', 230, 85, [(0.13, (opacity * 0.39,) * 3 + (1,)), (0.95, (opacity,) * 3 + (1,))]
        )
    else:
        alpha = None
    output_water(t, col, 1, 590, 10, alpha)
    return mat


def disc(st, name, mat, center, radius, squash=1, repeat=1.0):
    x, y, z = center
    n = 96
    verts = [center] + [
        (x + radius * cos(a * TAU / n), y + radius * squash * sin(a * TAU / n), z) for a in range(n)
    ]
    return wf_mesh(
        *st,
        name,
        mat,
        verts,
        [(0, 1 + i, 1 + (i + 1) % n) for i in range(n)],
        [((u - x) * repeat, (v - y) * repeat) for u, v, _ in verts],
    )


def stream_tubes(st, name, paths, flow=3.5):
    """每道水柱有沿拋物線連續轉向的圓截面。"""
    v, f, uv = [], [], []
    for index, path in enumerate(paths):
        last = None
        for j, (p, r) in enumerate(path):
            t = (Vector(path[min(j + 1, len(path) - 1)][0]) - Vector(path[max(j - 1, 0)][0])).normalized()
            x = t.orthogonal().normalized() if last is None else (last - t * last.dot(t)).normalized()
            y = t.cross(x)
            last = x
            for i in range(10):
                a = TAU * i / 10
                v.append(tuple(Vector(p) + r * (cos(a) * x + sin(a) * y)))
                uv.append((index * 1.4 + 0.095 * cos(a), j * 3.2 / (len(path) - 1) + 0.43 * index))
                if j:
                    k = len(v) - 1
                    l = k + 1 if i != 9 else k - 9
                    f.append((k - 10, l - 10, l, k))
    return wf_mesh(
        *st,
        name,
        sheet_mat(name + '_Silk', (0.15, 0.67, 0.935), WATER_WHITE, True, flow, 0.9),
        v,
        f,
        uv,
        smooth=True,
    )


# ── 示範底座和水輪。只為空白場景建立，B2 一律使用原址。───────────────────
class Forms(Facets):
    def box(self, p, size, color, angle=0):
        b = len(self.v)
        rot = Matrix.Rotation(angle, 3, 'Y')
        for z in (-1, 1):
            for x, y in [(-1, -1), (1, -1), (1, 1), (-1, 1)]:
                self.v.append(
                    tuple(Vector(p) + rot @ Vector((x * size[0] / 2, y * size[1] / 2, z * size[2] / 2)))
                )
        for corners in [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]:
            ids = tuple(b + i for i in corners)
            a, c, d = (Vector(self.v[i]) for i in ids[:3])
            normal = (c - a).cross(d - a).normalized()
            self.face(ids, color, 0.73 + 0.49 * normal.dot(Vector((-0.5, -0.45, 0.74))))

    def rim(self, p, rad, width, h, rgb, axis='Z', n=64):
        b = len(self.v)
        for j in range(n):
            a = TAU * j / n
            for r, d in [(rad - width, -h / 2), (rad, -h / 2), (rad, h / 2), (rad - width, h / 2)]:
                q = (r * cos(a), r * sin(a), d) if axis == 'Z' else (r * cos(a), -d, r * sin(a))
                self.v.append(tuple(Vector(p) + Vector(q)))
        for i in range(n):
            u = b + i * 4
            v = b + (i + 1) % n * 4
            for j in range(4):
                k = (j + 1) % 4
                self.face(
                    (u + j, v + j, v + k, u + k), rgb, (0.39, 0.76 - 0.22 * cos(TAU * i / n), 1.13, 0.61)[j]
                )

    def finish(self, st, name):
        return self.make(*st, name, tint_mat(name + '_Tint'))


def leaves(form, x, y, z, r, rng):
    for j in range(10):
        a = rng.random() * TAU
        d = r * rng.uniform(0.08, 0.67)
        s = r * rng.uniform(0.31, 0.63)
        form.blob(
            (x + d * cos(a), y + d * sin(a), z + 0.38 * s),
            (s, 0.93 * s, 0.97 * s),
            rng.choice(((0.024, 0.35, 0.19), (0.096, 0.48, 0.14), (0.31, 0.63, 0.11))),
            1,
        )


# ── 04｜噴泉：中央湧柱、環形拋物線、散珠與落水波 ─────────────────────
def fountain(st, live=False):
    r = random.Random(411)
    drops, rings, jets = Drops(401), [], []
    # B2 主柱已有網格與座標原點；只讓出水口以上起伏。
    if live:
        for name, amp in [('CentralJet', 0.046), ('FountainRipple0', 0.11)]:
            obj = bpy.data.objects[name]
            for i in range(3):
                gain = amp if i == 2 else -0.46 * amp
                axis_driver(obj, 'delta_scale', i, f'1+({gain})*sin(frame*{TAU / (2.4 * FPS):.10f})')
        width, height, sz = 7.3, 5.4, 2.0
    else:
        width, height, sz = 3.3, 1.52, 1.0
        disc(
            st,
            'Fountain_Pool',
            sheet_mat('FountainPool', (0.013, 0.31, 0.58), (0.10, 0.72, 0.88)),
            ZERO,
            4.18,
        )
        blocks = Forms()
        for radius, w, z, h, color in [
            (4.66, 0.58, -0.46, 0.18, NAVY),
            (4.46, 0.37, -0.215, 0.50, ROCK),
            (4.50, 0.39, -0.128, 0.075, SAND),
            (4.61, 0.51, 0.077, 0.14, (0.52, 0.68, 0.73)),
            (4.61, 0.075, 0.16, 0.062, SAND),
            (0.88, 0.85, 0.05, 0.20, NAVY),
            (0.69, 0.66, 0.21, 0.13, SAND),
            (0.47, 0.43, 0.33, 0.18, ROCK),
        ]:
            blocks.rim((0, 0, z), radius, w, h, color)
        for i in range(12):
            a = i * TAU / 12
            blocks.rim((3.33 * cos(a), 3.33 * sin(a), 0.045), 0.13, 0.1, 0.13, SAND)
        blocks.finish(st, 'Fountain_Stone')
        crown = []
        for i in range(19):
            angle = i * 2.4
            high = 4.8 - 2.7 * (i / 18) ** 1.35
            reach = 0.42 + 1.05 * i / 18
            path = []
            for j in range(44):
                u = j / 43
                radius = 0.09 + u * reach
                path.append(
                    (
                        (radius * cos(angle), radius * sin(angle), 0.13 * (1 - u) + 4 * high * u * (1 - u)),
                        (0.091 - 0.044 * u) * (1 + 0.20 * sin(14 * u + i)),
                    )
                )
            crown.append(path)
        col = stream_tubes(st, 'Fountain_CentralJets', crown, 2.4)
        axis_driver(col, 'delta_scale', 2, f'1+0.052*sin(frame*{TAU / (2.4 * FPS):.9f})')
    for i in range(12):
        a = TAU * i / 12
        target = 0.26 * width
        peak = height * (0.84 + 0.16 * cos(a * 3))
        period = 2 * sqrt(2 * peak / 9.81)
        path = []
        for j in range(40):
            u = j / 39
            dist = width * (1 - u) + target * u
            path.append(
                (
                    (dist * cos(a), dist * sin(a), 0.10 * sz * (1 - u) + 4 * peak * u * (1 - u)),
                    sz * (0.045 - 0.019 * u + 0.004 * sin(23 * u + i)),
                )
            )
        jets.append(path)
        pos = (target * cos(a), target * sin(a), 0.035 * sz)
        rings.append((pos, 0.88 * sz, 1.15, i * 0.271, 0.96))
        drops.burst(pos, 14, 0.52 * sz, 0.33 * sz, 0.032 * sz)
        for _ in range(12):
            power = r.uniform(0.92, 1.11)
            drops.add(
                (width * cos(a), width * sin(a), 0.065 * sz),
                ((target - width) * cos(a) * power, (target - width) * sin(a) * power, 4 * peak * power),
                (0, 0, -4 * peak * power),
                period,
                r.random(),
                r.uniform(0.012, 0.033) * sz,
            )
    stream_tubes(st, 'Fountain_RadialJets', jets, 2.4)
    for i in range(220):
        a = r.random() * TAU
        dist = r.uniform(0.25, width * 0.54)
        h = r.uniform(3, 19) if live else r.uniform(1.9, 5.1)
        drops.add(
            (0, 0, 0.035),
            (dist * cos(a), dist * sin(a), 4 * h),
            (0, 0, -4 * h),
            2 * sqrt(2 * h / 9.81),
            r.random(),
            r.uniform(0.014, 0.041) * sz,
            1.84,
        )
    drops.build(st, 'Fountain_Spray')
    rings.extend([((0, 0, 0.025 * sz), width * 0.91, 2.4, u, 1.0) for u in (0, 0.5)])
    pulse_rings(st, 'Fountain_Ripples', rings, 0.64)


# ── 05｜葉片離水帶出的水膜、週期飛沫與尾波 ─────────────────────────
def wheel_splash(st, label, blade_rate, size=1.0, downstream=1):
    d, events = Drops(521), []
    r = d.rng
    for i in range(9):
        x = (i - 4) * 0.134 * size
        y = r.uniform(-0.19, 0.19) * size
        period = 1 / blade_rate
        phase = i * 0.016
        # 不同葉片寬度的水珠略錯開，同一葉片的主要水珠維持同拍。
        for j in range(18):
            power = r.uniform(0.14, 1)
            h = (0.08 + 0.65 * power) * size
            vec = (r.uniform(-0.33, 0.33) * size, downstream * r.uniform(0.36, 1.54) * size, 4 * h)
            d.add(
                (x, y, 0.025),
                vec,
                (0, 0, -4 * h),
                period,
                phase + r.uniform(0, 0.28),
                r.uniform(0.012, 0.039) * size,
                1.67,
                min(0.93, 2 * sqrt(2 * h / 9.81) / period),
            )
        d.burst((x, y, 0.016), 9, 0.52 * size, 0.19 * size, 0.027 * size, (0, 0.25 * size * downstream))
        events.append(
            (
                (x, y + downstream * (0.6 + i % 3 * 0.47) * size, 0.027 * size),
                size * (0.54 + 0.12 * (i % 3)),
                period * 2,
                0.5 * phase + i * 0.31,
                0.98,
            )
        )
    d.build(st, label + '_Spray')
    pulse_rings(st, label + '_Wake', events, 0.71)
    v, f, uv = [], [], []
    for k in range(5):
        for j in range(14):
            u = j / 13
            for i in range(6):
                x = ((k - 2) * 0.24 + (i / 5 - 0.5) * 0.23 * (1 - 0.52 * u)) * size
                v.append(
                    (
                        x,
                        downstream * size * (0.74 * u + 0.04 * sin(k + i)),
                        size * (0.46 + 0.05 * sin(i + k)) * (1 - u * u) + 0.02,
                    )
                )
                uv.append((x, k + u))
                if i and j:
                    quad(f, len(v) - 1, 6)
    lift = wf_mesh(
        *st,
        label + '_Lift',
        sheet_mat(label + '_Lift', (0.10, 0.56, 0.82), WATER_WHITE, True, 2.4, 0.93),
        v,
        f,
        uv,
    )
    axis_driver(lift, 'delta_scale', 2, f'0.61+0.52*sin(frame*{blade_rate * TAU / FPS:.10f})')


def demo_wheel(st):
    s = Forms()
    for y in (-0.57, 0.57):
        for rad, w, h, rgb in [
            (2.09, 0.19, 0.16, WOOD),
            (1.78, 0.12, 0.14, (0.17, 0.071, 0.036)),
            (2.01, 0.055, 0.20, SAND),
            (0.44, 0.42, 0.33, WOOD),
            (0.24, 0.21, 0.39, SAND),
        ]:
            s.rim((0, y, 0), rad, w, h, rgb, 'Y')
        for k in range(12):
            a = TAU * k / 12
            s.box((cos(a), y, sin(a)), (1.90, 0.14, 0.122), WOOD, -a)
            s.blob((1.98 * cos(a), y * 1.18, 1.98 * sin(a)), (0.061, 0.041, 0.061), SAND, 1)
    for i in range(24):
        a = i * TAU / 24
        s.box(
            (2.09 * cos(a), 0, 2.09 * sin(a)),
            (0.39, 1.27, 0.087),
            (0.47, 0.206, 0.067) if i % 2 else WOOD,
            -a - 0.20,
        )
    wheel = s.finish(st, 'Demo_OakWheel')
    wheel.location.z = 1.96
    axis_driver(wheel, 'rotation_euler', 1, f'-frame*{0.49 / FPS:.9f}')
    s = Forms()
    for y in (-0.95, 0.95):
        s.box((0, y, 0.88), (0.32, 0.33, 2.46), WOOD)
        s.box((0, y, 0.11), (0.83, 0.68, 0.55), ROCK)
        s.box((0, y, 2.14), (0.61, 0.46, 0.16), SAND)
    s.rim((0, 0, 1.96), 0.165, 0.16, 2.6, NAVY, 'Y', 24)
    for y in (-0.50, 0.50):
        s.box((2.66, y, 4.40), (4.6, 0.13, 0.38), WOOD)
        s.box((4.1, y, 2.03), (0.31, 0.26, 4.6), WOOD)
    s.box((2.66, 0, 4.23), (4.6, 1.04, 0.14), WOOD)
    for k in range(32):
        r = random.Random(835 + k)
        a = TAU * k / 32
        x, y = 5.1 * cos(a), 3.4 * sin(a)
        s.blob((x, y, -0.09), (r.uniform(0.4, 1), 0.66, r.uniform(0.36, 0.91)), ROCK, 1)
        if y > 0:
            leaves(s, x, y, 0.32, r.uniform(0.46, 1.05), r)
    s.finish(st, 'Demo_Wheel_Frame')
    disc(
        st,
        'Wheel_Pond',
        sheet_mat('Channel', (0.016, 0.27, 0.43), (0.137, 0.61, 0.73)),
        ZERO,
        5.35,
        0.65,
        0.58,
    )
    paths = []
    for j in range(10):
        paths.append(
            [((4.92 - 4.61 * i / 35, -0.38 + j * 0.082, 4.36 + 0.01 * sin(i + j)), 0.069) for i in range(36)]
            + [
                ((0.31 - 1.06 * i / 15, -0.38 + j * 0.082, 4.36 - 0.59 * (i / 15) ** 2), 0.053)
                for i in range(1, 16)
            ]
        )
    stream_tubes(st, 'Demo_Wheel_Inlet', paths, 1.4)
    drops = Drops(1002)
    for i in range(15):
        drops.burst((-0.5, drops.rng.uniform(-0.44, 0.44), 4.04), 8, 0.41, 0.31, 0.027, (-0.2, 0))
    drops.build(st, 'Wheel_InletSpray')
    local = site('05b_Wheel_Water')
    local[1].parent = st[1]
    local[1].location = (0.97, 0, 0)
    local[1].rotation_euler.z = -pi / 2
    wheel_splash(local, 'Wheel', 0.49 * 24 / TAU, 1.07)


# ── 06｜鈣華池。水深、石壩和薄膜分層著色，水道按實際弧面投影。──────────
def terraces(st):
    r = random.Random(606)
    d, events = Drops(660), []
    rock = Forms()
    lace = sheet_mat('TravertineVeil', (0.14, 0.71, 0.79), WATER_WHITE, True, 2.6, 0.75)
    for j in range(4):
        x = 0.32 * sin(j * 1.91)
        y = 3.42 - 2.28 * j
        z = 3.12 - 1.04 * j
        rad = 2.69 + j * 0.37
        h = 1.85
        bed = uniform_color('CalciteBed_' + str(j), (0.09 + 0.04 * j, 0.44 + 0.07 * j, 0.48 + 0.044 * j))
        disc(st, 'Mineral_Bed_' + str(j), bed, (x, y, z - 0.12), rad, h / rad)
        water = sheet_mat(
            'Shallows_' + str(j),
            (0.012, 0.26 + 0.076 * j, 0.43 + 0.04 * j),
            (0.19, 0.86, 0.82),
            False,
            0.21,
            0.83,
        )
        disc(st, 'Shallow_Pool_' + str(j), water, (x, y, z), rad, h / rad, 0.56)
        for i in range(100):
            a = i * TAU / 100
            if j and sin(a) > 0.52 and abs(cos(a)) < 0.73:
                continue
            rx = x + (rad + 0.08) * cos(a)
            ry = y + (h + 0.073) * sin(a)
            q = 0.06 * sin(7 * a + j)
            rock.blob(
                (rx, ry, z - 0.60),
                (0.32, 0.235, 0.77 + q),
                r.choice(((0.61, 0.55, 0.40), (0.78, 0.78, 0.59), (0.52, 0.63, 0.50))),
                2,
            )
            if i % 9 == 0 and abs(cos(a)) > 0.77:
                leaves(rock, rx, ry, z + 0.062, 0.43, r)
        if j == 3:
            continue
        v, f, uv = [], [], []
        spans = [(-0.71, -0.35), (-0.26, 0.24), (0.35, 0.60)] if j != 1 else [(-0.60, -0.04), (0.15, 0.71)]
        for left, right in spans:
            for b in range(24):
                u = b / 23
                for i in range(41):
                    a = left + (right - left) * i / 40
                    amp = 0.88 + 0.08 * sin(17 * a) + 0.043 * sin(a * 33 + j)
                    p = (
                        x + (rad + 0.57 * u) * sin(a),
                        y - (h - 0.24 + u * amp) * cos(a),
                        z + 0.31 * sin(min(1, u * 2) * pi / 2) - 1.38 * u * u + 0.035 * sin(a * 28 + u),
                    )
                    v.append(p)
                    uv.append((a * rad, 1.12 * u))
                    if i and b:
                        quad(f, len(v) - 1, 41)
                    if b == 23 and i % 3 == 0:
                        contact = (*p[:2], z - 1.021)
                        d.burst(contact, 4, 0.23, 0.17, 0.021)
                        if i % 12 == 0:
                            events.append((contact, 0.33, 1.22, r.random(), 1))
        veil = wf_mesh(*st, 'Thin_Cascade_' + str(j), lace, v, [q[::-1] for q in f], uv, smooth=True)

        def shift(x, y, z, w):
            return (0.018 * sin(6 * x + w), 0.016 * cos(8 * x + 2 * z + w), 0.023 * sin(9 * x + w))

        wave_keys(veil, shift, 2.8 + j * 0.3)
    rock.finish(st, 'Calcite_Rims')
    d.build(st, 'Weir_Spray')
    pulse_rings(st, 'Weir_Rings', events, 0.39)


# ── 07｜滴泉。自由落體、反彈與漣漪共用一次落水時刻。───────────────
def drip_points(st, label, sources):
    d, evt = Drops(77), []
    for i, (x, y, z, height, radius, period) in enumerate(sources):
        fall_time = sqrt(2 * height / 9.81)
        period = max(period, fall_time * 1.06)
        t = i * 0.371
        d.add((x, y, z + height), ZERO, (0, 0, -height), period, t, radius * 0.048, 1.77, fall_time / period)
        impact = t - fall_time / period
        for j in range(3):
            evt.append(
                (
                    (x, y, z + 0.012 + j * 0.001),
                    radius * (1 - 0.16 * j),
                    period,
                    impact - j * 0.093,
                    0.78 - j * 0.08,
                )
            )
        d.burst(
            (x, y, z + 0.016), 12, radius * 0.45, radius * 0.29, radius * 0.025, cycle=period, phase=impact
        )
    d.build(st, label + '_Drops')
    pulse_rings(st, label + '_Rings', evt, 0.78)


def drip_demo(st):
    r = random.Random(739)
    forms = Forms()
    disc(
        st,
        'Cenote_Basin',
        sheet_mat('DeepLens', (0.008, 0.18, 0.28), (0.01, 0.47, 0.49), False, 0.053),
        ZERO,
        4.52,
        0.76,
        0.43,
    )
    for i in range(44):
        a = i * TAU / 44
        size = r.uniform(0.4, 1.05)
        x, y = 4.48 * cos(a), 3.42 * sin(a)
        forms.blob((x, y, -0.08), (size, 0.71, size * 0.88), ROCK, 2)
        if y > 0:
            forms.blob(
                (x, y + 0.6, 1.93), (size * 1.63, 0.92, r.uniform(2.52, 3.86)), (0.045, 0.132, 0.175), 1
            )
            leaves(forms, x, y - 0.21, size * 0.53, size * 0.89, r)
    points = [
        (-1.93, 0.47, 0, 2.91, 1.41, 1.69),
        (0, -0.72, 0, 2.21, 1.49, 1.28),
        (1.9, 0.33, 0, 2.58, 1.23, 1.43),
    ]
    for x, y, z, h, rad, period in points:
        for i in range(6):
            q = i / 5
            forms.blob(
                (x, y, h + 0.053 + 1.48 * q),
                (0.055 + q * 0.48, 0.05 + q * 0.40, 0.12 + 0.52 * q),
                (0.10 + q * 0.09, 0.24, 0.28),
                1,
            )
    for i in range(15):
        x = r.uniform(-4.5, 4.5)
        forms.blob((x, 0.43, 4.76), (1.74, 2.2, 1.19), ROCK, 1)
        leaves(forms, x, 0.0, 3.95, 0.49, r)
    forms.finish(st, 'Cenote_Rock')
    drip_points(st, 'Cenote', points)


# ── 08｜降雨、雨打水面、積水與濕地反光 ─────────────────────────────
def vcalc(t, op, label, x, y, a, b):
    n = node(t, 'ShaderNodeVectorMath', label, x, y)
    n.operation = op
    connect(a, n.inputs[0])
    if isinstance(b, tuple):
        n.inputs[1].default_value = b
    elif b is not None:
        connect(b, n.inputs[1])
    return n.outputs[0]


def rain_nodes(t, pos, inst, track_camera):
    # 相機移動時將離開範圍的雨線平移整格，中央雨滴保持世界位置。
    inst.inputs['Rotation'].default_value = (0, -0.092, 0)
    rain = scalar(t, 555, -570, '雨量', key='AW_Rain')
    att = node(t, 'GeometryNodeInputNamedAttribute', '雨滴密度閾值', 250, -750)
    att.data_type = 'FLOAT'
    att.inputs['Name'].default_value = 'density'
    sel = math_node(t, 'LESS_THAN', '隨雨量調整密度', 850, -450, att.outputs[0], rain)
    connect(sel, inst.inputs['Selection'])
    if not track_camera:
        return
    motion = pos.inputs['Offset'].links[0].from_socket
    t.links.remove(pos.inputs['Offset'].links[0])
    camera = node(t, 'GeometryNodeInputActiveCamera', '使用場景攝影機', -1570, 1420)
    info = node(t, 'GeometryNodeObjectInfo', '攝影機世界位置', -1310, 1420)
    connect(camera.outputs[0], info.inputs['Object'])
    p = node(t, 'GeometryNodeInputPosition', '初始雨滴位置', -1020, 1060)
    raw = vcalc(t, 'ADD', '當前位置', -790, 1030, p.outputs[0], motion)
    delta = vcalc(t, 'SUBTRACT', '與相機的距離', -510, 1320, info.outputs['Location'], raw)
    cells = vcalc(t, 'DIVIDE', '每格 36 公尺', -235, 1320, delta, (36, 36, 36))
    c = vcalc(t, 'ADD', '對齊格心', 40, 1320, cells, (0.5, 0.5, 0.5))
    count = vcalc(t, 'FLOOR', '整格位移', 295, 1320, c, None)
    wrap = vcalc(t, 'MULTIPLY', '回到相機附近', 560, 1320, count, (36, 36, 36))
    final = vcalc(t, 'ADD', '加回下落距離', 850, 1320, wrap, motion)
    pos.location = (1130, 1120)
    inst.location = (1430, 710)
    connect(final, pos.inputs['Offset'])


def rain_volume(st, live):
    mat, t = waterfall_material('RainStreak', True)
    amount = scalar(t, -420, 210, '雨量', key='AW_Rain')
    alpha = math_node(t, 'MULTIPLY', '雨絲淡入', -160, 260, amount, 0.44 if live else 0.51)
    output_water(t, (0.43, 0.73, 1, 1), 1.18, 90, -170, alpha)
    d = Drops(830)
    u = d.rng.uniform
    height = 36 if live else 8.6
    total = RAIN_STREAKS if live else max(1, int(RAIN_STREAKS * 0.31))
    for i in range(total):
        p = (u(-18, 18), u(-18, 18), 18) if live else (u(-8, 6.5), u(-4.9, 5.5), height)
        d.add(
            p,
            (height * 0.092, 0, -height),
            ZERO,
            height / u(11.2, 15.6),
            d.rng.random(),
            u(0.006, 0.014) if live else u(0.006, 0.011),
            u(10.0, 22.0),
        )
    d.data['density'] = [d.rng.random() for _ in d.points]
    return d.build(st, 'Rain_Field', mat, True, live)


def rain_pattern():
    """在材質內產生打在水面與路面的細小水圈，無須在全村鋪設大量圓環。"""
    name = 'AW_RainSurface'
    t = own(bpy.data.node_groups, name, lambda: bpy.data.node_groups.new(name, 'ShaderNodeTree'))
    t.animation_data_clear()
    t.nodes.clear()
    if not len(t.interface.items_tree):
        for key in ('Wet', 'Puddles', 'Ripples'):
            t.interface.new_socket(name=key, in_out='OUTPUT', socket_type='NodeSocketFloat')
    out = node(t, 'NodeGroupOutput', '濕潤、積水與水圈', 1240, 450)
    geo = node(t, 'ShaderNodeNewGeometry', '世界座標', -1740, 460)
    n = noise(t, geo.outputs['Position'], '路面凹處', -1450, 560, 0.72, 3.5)
    wet = scalar(t, -1130, 780, '全場雨量', key='AW_Rain')
    flo = math_node(t, 'ADD', '斑駁積水', -1140, 500, n, 0.38)
    p = ramp(t, flo, '乾濕邊界', -880, 490, [(0.39, BLACK), (0.51, WHITE)])
    norm = node(t, 'ShaderNodeSeparateXYZ', '只落在朝上表面', -1420, 100)
    connect(geo.outputs['Normal'], norm.inputs[0])
    flat = ramp(t, norm.outputs[2], '低坡度才積水', -1140, 125, [(0.87, BLACK), (0.992, WHITE)])
    amount = math_node(t, 'MULTIPLY', '朝上遮罩', -570, 490, p, flat)
    puddles = math_node(t, 'MULTIPLY', '積水面積', -315, 560, amount, wet)
    vor = node(t, 'ShaderNodeTexVoronoi', '每處雨點各自計時', -1390, -280, 210)
    vor.voronoi_dimensions = '2D'
    vor.feature = 'F1'
    vor.inputs['Scale'].default_value = 1.34
    vor.inputs['Detail'].default_value = 0
    connect(geo.outputs['Position'], vor.inputs['Vector'])
    sec = scalar(t, -1090, -775, '波圈生成速度', rate=1.27)
    phase = math_node(t, 'ADD', '隨機時差', -840, -650, vor.outputs['Color'], sec)
    phase = math_node(t, 'FRACT', '降雨節拍', -585, -650, phase)
    radius = math_node(t, 'MULTIPLY', '擴散半徑', -320, -425, phase, 0.44)
    diff = math_node(t, 'SUBTRACT', '雨滴波前', -65, -280, vor.outputs['Distance'], radius)
    diff = math_node(t, 'ABSOLUTE', '水圈寬度', 190, -280, diff)
    edge = ramp(t, diff, '細雨紋', 440, -235, [(0.002, WHITE), (0.024, BLACK)])
    fade = ramp(t, phase, '落下後消散', 0, -720, [(0.01, BLACK), (0.12, WHITE), (0.87, BLACK)])
    glint = math_node(t, 'MULTIPLY', '波圈消退', 770, -210, edge, fade)
    rings = math_node(t, 'MULTIPLY', '雨量控制', 990, 65, glint, wet)
    for src, dst in zip((wet, puddles, rings), out.inputs):
        connect(src, dst)
    return t


def group_at(t, group, x, y):
    n = node(t, 'ShaderNodeGroup', group.name, x, y, 220)
    n.node_tree = group
    return n


def wet_ground(t, color, x, y):
    weather = group_at(t, RAIN_NODES, x, y - 470)
    wet, pools, rings = weather.outputs[:3]
    dark = color_lerp(
        t,
        '雨中石面',
        x + 300,
        y,
        color,
        (0.016, 0.041, 0.076, 1),
        math_node(t, 'MULTIPLY', '濕潤暗化', x + 35, y - 125, wet, 0.54),
    )
    reflect = color_lerp(t, '水窪反光', x + 595, y, dark, (0.071, 0.175, 0.265, 1), pools)
    ripple = math_node(t, 'MULTIPLY', '水滴只在積水處擴散', x + 605, y - 410, rings, pools)
    result = color_lerp(t, '落雨水圈', x + 890, y, reflect, (0.60, 0.85, 1, 1), ripple)
    return result, wet, pools


def rain_demo(st):
    # 同一地面材質的乾濕變化可直接調場景 AW_Rain。石板上方是薄薄一層反光水窪。
    rng = random.Random(82)
    stone = Forms()
    for j in range(13):
        for i in range(7):
            stone.box(
                ((i - 3) * 0.81 + 0.08 * sin(2 * j), j * 0.79 - 4.8, 0),
                (0.798, 0.773, 0.22),
                rng.choice(((0.16, 0.24, 0.30), (0.27, 0.33, 0.42), (0.24, 0.31, 0.38))),
            )
    ground = stone.finish(st, 'Rain_Paving')
    t = ground.active_material.node_tree
    t.nodes.clear()
    albedo = aw_attribute(t, 'AW_tint', -1490, 440, True)
    new, _, _ = wet_ground(t, albedo, -1170, 420)
    output_water(t, new, 1, 50, 290)
    decor = Forms()
    for side in (-1, 1):
        x = side * 2.91
        for i in range(6):
            y = -4.68 + i * 1.86
            decor.box((x, y, 0.59), (0.235, 0.235, 1.46), WOOD)
            decor.box((x, y, 1.23), (0.28, 0.28, 0.11), SAND)
            decor.box((x, y, 1.39), (0.25, 0.25, 0.23), NAVY)
        for z in (0.42, 1.12):
            decor.box((x, 0, z), (0.16, 9.9, 0.17), WOOD)
    for i in range(45):
        a = i * TAU / 45
        decor.blob((8 * cos(a), 7 * sin(a), -0.65), (1.4, 1.66, 1.42), ROCK, 1)
        if sin(a) > 0.2:
            leaves(decor, 7.6 * cos(a), 6.8 * sin(a), 0.15, 1.52, rng)
    decor.finish(st, 'Rain_Bridge')
    mat = sheet_mat('RainPond', (0.006, 0.15, 0.245), (0.036, 0.34, 0.41))
    t = mat.node_tree
    emission_node = next(n for n in t.nodes if n.type == 'EMISSION')
    dest = emission_node.inputs['Color']
    gr = group_at(t, RAIN_NODES, 175, -220)
    c = color_lerp(t, '雨打橋下水面', 575, 230, dest.links[0].from_socket, WATER_WHITE, gr.outputs['Ripples'])
    emission_node.location.x = 870
    next(n for n in t.nodes if n.type == 'OUTPUT_MATERIAL').location.x = 1170
    connect(c, dest)
    disc(st, 'Rain_Pond', mat, (0, 0, -0.43), 8.5)
    # 靠近地面的可見雨點和小飛沫精確共用落點，遠處細雨由材質產生。
    rings = []
    hits = Drops(542)
    for i in range(92):
        x, y = rng.uniform(-2.59, 2.59), rng.uniform(-4.67, 4.72)
        period = rng.uniform(0.57, 1.11)
        ph = rng.random()
        p = (x, y, 0.118)
        span = 0.30 / period
        hits.add((x - 0.3312, y, 3.718), (0.3312, 0, -3.6), ZERO, period, ph + span, 0.009, 13, span)
        hits.burst(p, 4, 0.13, 0.095, 0.013, cycle=period, phase=ph)
        rings.append((p, rng.uniform(0.14, 0.33), period, ph, 0.71))
    pulse_rings(st, 'Rain_Contacts', rings, 0.59, True)
    m, t = waterfall_material('RainSplash', True)
    alpha = scalar(t, -325, 165, '實體飛沫雨量', key='AW_Rain')
    output_water(t, WATER_WHITE, 1.15, 0, -215, alpha)
    hits.build(st, 'Rain_Crown', m)
    rain_volume(st, False)


# ── 隱村 v78-B2｜保留原始水面、岸線透明度、反射、流向與水霧 ─────────
# 共用樣式只建立一次。重跑時保留群組介面的識別碼，外部連線才不會中斷。
def regraph(name, fields):
    t = own(bpy.data.node_groups, name, lambda: bpy.data.node_groups.new(name, 'ShaderNodeTree'))
    t.animation_data_clear()
    t.nodes.clear()
    if not len(t.interface.items_tree):
        for side, key, typ in fields:
            t.interface.new_socket(name=key, in_out=side, socket_type='NodeSocket' + typ)
    return t


def b2_sparkle(sc):
    old = next((g for g in bpy.data.node_groups if g.get(TAG) == 'AW_B2_Star'), None)
    tex = old.nodes.get('STAR_IMAGE_PATH') if old else None
    image = image_for(True, getattr(tex, 'image', None))
    t = regraph('AW_B2_Star', [('OUTPUT', 'Mask', 'Float')])
    r = sc.render
    aspect = r.resolution_x * r.pixel_aspect_x / (r.resolution_y * r.pixel_aspect_y)
    mask = star_mask(t, image, aspect)
    end = node(t, 'NodeGroupOutput', '星光亮度', 660, 1170)
    connect(mask, end.inputs[0])
    return t


def b2_rivulets(t, coordinate, kind):
    # U 橫跨水流，V 朝下游累加。讓 V 偏移隨時間減少即可順流。
    sx, sy, speed = {'瀑布': (2.15, 0.175, 10.6), '薄簾': (4.7, 0.82, 1.8), '白沫': (2.0, 1.4, 0.9)}[kind]
    v = track(t, -1750, 700, coordinate, (sx, sy, 1), -sy * speed, '長道水絲')
    w = track(t, -1750, 105, coordinate, (sx * 3.2, sy * 2.45, 1), -sy * speed * 2.2, '細碎水帶')
    a = noise(t, v, '寬水道', -1420, 700, 1, 2.5)
    b = noise(t, w, '高頻水紋', -1420, 105, 1)
    detail = math_node(t, 'MULTIPLY', '局部破碎', -1120, 80, b, 0.45)
    n = math_node(t, 'ADD', '水帶相疊', -855, 635, a, detail)
    base = math_node(t, 'ADD', '校正雜訊範圍', -565, 635, n, 0.45)
    return ramp(t, base, '濃淡分界', -255, 630, [(0.33, BLACK), (0.59, (0.23, 0.23, 0.23, 1)), (0.81, WHITE)])


def b2_cells(t, coordinate, kind):
    # 依既有幾何的公尺座標設定水紋間距，大河的波長較長，水田與小池較短。
    sx, sy, speed = {
        '緩水': (0.65, 0.94, 0.032),
        '淺水': (1.6, 1.95, 0.052),
        '明渠': (1.58, 0.98, 0.56),
        '急流': (0.72, 0.39, 3.4),
        '溪流': (1.24, 0.68, 1.32),
    }[kind]
    fast = kind in ('明渠', '急流', '溪流')
    m = mapping(t, coordinate, '公尺流速', -1760, 705, (sx, sy, 0))
    drive(m.inputs['Location'], f'frame*({-sy * speed / FPS:.11f})', 1)
    drive(m.inputs['Location'], f'frame*({(0.73 if fast else 0.16) / FPS:.11f})', 2)
    n = noise(t, m.outputs[0], '扭曲波緣', -1460, 50, 3.9 if fast else 1.33)
    dy = math_node(t, 'MULTIPLY', '微擾強度', -1190, 35, n, 0.17 if fast else 0.31)
    v = node(t, 'ShaderNodeCombineXYZ', '僅擾動 Y', -954, 90)
    connect(dy, v.inputs['Y'])
    uv = vcalc(t, 'ADD', '加回原座標', -710, 665, m.outputs[0], v.outputs[0])
    dist = []
    for f, y in [('F1', 700), ('SMOOTH_F1', 95)]:
        q = node(t, 'ShaderNodeTexVoronoi', '距離｜' + f, -450, y, 202)
        q.voronoi_dimensions = '3D' if fast else '2D'
        q.feature = f
        q.inputs['Scale'].default_value = 1
        q.inputs['Detail'].default_value = 0
        if f == 'SMOOTH_F1':
            q.inputs['Smoothness'].default_value = 0.37
        connect(uv, q.inputs['Vector'])
        dist.append(q.outputs['Distance'])
    delta = math_node(t, 'SUBTRACT', '提取水紋', -175, 605, *dist)
    return ramp(t, delta, '線條粗細', 80, 610, [(0.015, BLACK), (0.082, WHITE)])


def b2_water(kind, stars):
    fields = [
        ('INPUT', 'Base', 'Color'),
        ('INPUT', 'Light', 'Color'),
        ('INPUT', 'Power', 'Float'),
        ('OUTPUT', 'Surface', 'Color'),
        ('OUTPUT', 'Glow', 'Color'),
    ]
    t = regraph('AW_B2_' + kind, fields)
    start = node(t, 'NodeGroupInput', 'B2 原水色與發光值', 460, 1170)
    end = node(t, 'NodeGroupOutput', '維持原有反射與折射', 2840, 760)
    if kind in ('明渠', '急流', '溪流', '薄簾', '瀑布'):
        uv = node(t, 'ShaderNodeUVMap', '流向 UV｜公尺', -2035, 650)
        uv.uv_map = 'Village flow metres'
        src = uv.outputs[0]
    else:
        src = node(t, 'ShaderNodeNewGeometry', '世界位置', -2040, 650).outputs['Position']
    wettable = kind not in ('薄簾', '瀑布', '白沫')
    if kind=='溪流':
        # Per-point correction to integrated travel time on the millrace only.
        # Missing attributes evaluate to zero in the remaining streams.
        shift = node(t,'ShaderNodeAttribute','輪渠行程差',-2570,260)
        shift.attribute_name='B22 travel correction'
        vec = node(t,'ShaderNodeCombineXYZ','僅修正時間相位',-2320,260)
        connect(shift.outputs['Fac'],vec.inputs['Y'])
        src=vcalc(t,'ADD','經閘門漸加速',-2010,250,src,vec.outputs[0])
    wave = b2_cells(t, src, kind) if wettable else b2_rivulets(t, src, kind)
    camera = node(t, 'ShaderNodeCameraData', '減少遠景閃爍', -240, -605)
    # ColorRamp 的輸入是 0～1，先將公尺換算為衰減比例。
    fade = math_node(
        t,
        'MULTIPLY',
        '取景距離',
        45,
        -605,
        camera.outputs['View Distance'],
        1 / (400 if kind in ('急流', '瀑布', '緩水') else 155),
    )
    reach = ramp(t, fade, '遠景保留原色', 365, -575, [(0, WHITE), (0.99, BLACK)])
    style = scalar(t, 510, -220, '動漫強度', key='AW_Style')
    weight = math_node(t, 'MULTIPLY', '近景細節', 760, -330, style, reach)
    mask = math_node(t, 'MULTIPLY', '白紋範圍', 991, 565, wave, weight)
    c = color_lerp(t, '動漫勾邊', 1250, 1100, start.outputs['Base'], WATER_WHITE, mask)
    if wettable:
        rain = group_at(t, RAIN_NODES, 965, 100)
        drops = math_node(t, 'MULTIPLY', '雨點距離', 1250, 100, rain.outputs['Ripples'], reach)
        c = color_lerp(t, '水面落雨', 1555, 1100, c, (0.61, 0.87, 1, 1), drops)
    connect(c, end.inputs['Surface'])
    # 把原本的色彩乘上發光強度，再加入水紋與星光，以免遮蓋原來的水深與岸線遮罩。
    lum = node(t, 'ShaderNodeVectorMath', '原場景發光量', 1580, 565)
    lum.operation = 'SCALE'
    connect(start.outputs['Light'], lum.inputs[0])
    connect(start.outputs['Power'], lum.inputs['Scale'])
    white = math_node(t, 'MULTIPLY', '亮線強度', 1580, 175, mask, 0.475 if wettable else 0.68)
    if kind in ('急流', '溪流'):
        stars_out = group_at(t, stars, 1250, -560).outputs['Mask']
        a = math_node(t, 'MULTIPLY', '局部星光', 1540, -545, stars_out, weight)
        b = math_node(t, 'MULTIPLY', '星芒亮度', 1805, -545, a, 3.0)
        white = math_node(t, 'ADD', '高光合計', 2050, 100, b, white)
    full = vcalc(t, 'ADD', '水紋光澤', 2420, 535, lum.outputs[0], white)
    connect(full, end.inputs['Glow'])
    return t


def b2_roadbed():
    t = regraph(
        'AW_B2_地表雨水',
        [
            ('INPUT', 'Base', 'Color'),
            ('INPUT', 'Rough', 'Float'),
            ('OUTPUT', 'Surface', 'Color'),
            ('OUTPUT', 'Roughness', 'Float'),
        ],
    )
    n = node(t, 'NodeGroupInput', '原地表材質', -1520, 620)
    out = node(t, 'NodeGroupOutput', '雨水與反射', 325, 620)
    result, wet, pools = wet_ground(t, n.outputs[0], -1210, 620)
    a = math_node(t, 'MULTIPLY', '潮濕後降低粗糙度', -1190, -260, wet, 0.36)
    b = math_node(t, 'MULTIPLY', '積水增加反射', -945, -550, pools, 0.55)
    q = math_node(t, 'ADD', '合併積水', -659, -275, a, b)
    inv = math_node(t, 'SUBTRACT', '保留原有細節', -365, -290, scalar(t, -640, -575, '原始比例', 1), q)
    rough = math_node(t, 'MULTIPLY', '調整反光', -70, -280, n.outputs[1], inv)
    connect(result, out.inputs['Surface'])
    connect(rough, out.inputs['Roughness'])
    return t


def insert_b2(mat, graph, ground=False):
    t = mat.node_tree
    if any(n.get('aw3_socket') for n in t.nodes):
        return
    bs = t.nodes.get('Principled BSDF')
    if not bs:
        raise RuntimeError('找不到原材質節點 ' + mat.name)
    # 僅在主材質之前騰出一欄，外部連線與所有網格屬性都保留。
    x, y = bs.location
    for n in t.nodes:
        if n.parent is None and n.location.x < x:
            n.location.x -= 350
    q = group_at(t, graph, x - 325, y)
    q['aw3_socket'] = True

    def move(src, key):
        if src.is_linked:
            link = src.links[0]
            prev = link.from_socket
            t.links.remove(link)
            connect(prev, q.inputs[key])
        else:
            q.inputs[key].default_value = src.default_value

    move(bs.inputs['Base Color'], 'Base')
    connect(q.outputs['Surface'], bs.inputs['Base Color'])
    if ground:
        move(bs.inputs['Roughness'], 'Rough')
        connect(q.outputs['Roughness'], bs.inputs['Roughness'])
    else:
        move(bs.inputs['Emission Color'], 'Light')
        move(bs.inputs['Emission Strength'], 'Power')
        connect(q.outputs['Glow'], bs.inputs['Emission Color'])
        bs.inputs['Emission Strength'].default_value = 1.0
        if mat.surface_render_method == 'BLENDED':
            mat.use_transparent_shadow = False


def b2_spray(sc):
    # 依 B2 八片水簾和潭面高度計算交點。以靠近該高程的橫列為取樣帶。
    st = site('AW_B2_03_Falls')
    d, ev = Drops(352), []
    pool = sc.objects['Spring pool']
    level = (pool.matrix_world @ pool.data.vertices[0].co).z
    for i in range(1, 9):
        obj = sc.objects['Translucent waterfall ' + str(i)]
        vs = [obj.matrix_world @ v.co for v in obj.data.vertices]
        row = sorted(vs, key=lambda v: abs(v.z - level))[:38]
        center = sum(row, Vector()) / len(row)
        for v in row[::3]:
            d.burst((v.x, v.y, level + 0.045), 13, 1.46, 1.07, 0.052, (0.53, 0))
        ev.append(((center.x, center.y, level + 0.043), 3.45, 1.53, 0.283 * i, 1))
    d.build(st, 'B2_Waterfall_Spray')
    pulse_rings(st, 'B2_Waterfall_Impact', ev, 0.49)

    # 鈣華疊池為一整塊合併網格。用面上的 v77_node 還原各水簾，再找最低橫列。
    st = site('AW_B2_06_Weirs')
    ob = sc.objects['Calcite watershed v69 • Water_Systems']
    mesh = ob.data
    slot = mesh.materials.find('B2 · weir')
    src = mesh.attributes['v77_node'].data
    uv = mesh.uv_layers['Village flow metres'].data
    parts = {}
    for poly in mesh.polygons:
        if poly.material_index == slot:
            patch = parts.setdefault(src[poly.index].value, {})
            for j in poly.loop_indices:
                patch[mesh.loops[j].vertex_index] = tuple(uv[j].uv)
    d = Drops(62)
    for key, patch in sorted(parts.items()):
        # 彎壩外側的 V 會在抵達池面前封頂，故先取實際最低水位，再以 V 破除同高的歧義。
        vs = sorted(patch, key=lambda i: (mesh.vertices[i].co.z, -patch[i][1]))
        # 橫列取樣，避免水平方向稀疏。尾段幾乎沒有高差，僅留細小白沫。
        edge = sorted(vs[:17], key=lambda i: patch[i][0])
        points = [ob.matrix_world @ mesh.vertices[i].co for i in edge]
        gain = min(1, max(0.18, abs(mesh.vertices[vs[0]].co.z - mesh.vertices[vs[-1]].co.z)))
        for p in points[1:-1]:
            d.burst((p.x, p.y, p.z + 0.043), 6, 0.35, 0.24 * gain, 0.024)
    d.build(st, 'B2_Weir_Spray')
    print('[AW3] 鈣華溢流段數', len(parts))


def b2_wheels(sc):
    # 僅沿各自的局部輪軸驅動。原本的父子關係、原點及模型變換均保留。
    for name, axis, speed in [
        ('Double oak waterwheel with scoops and iron straps', 1, 0.31),
        ('LowerReachWaterwheel', 0, TAU / 24),
    ]:
        wheel = sc.objects[name]
        if SPIN_WATERWHEELS:
            axis_driver(wheel, 'delta_rotation_euler', axis, f'-(frame-1)*{speed / FPS:.11f}')
            wheel['aw3_rotation'] = True
        elif wheel.get('aw3_rotation'):
            wheel.driver_remove('delta_rotation_euler', axis)
            wheel.delta_rotation_euler[axis] = 0
            del wheel['aw3_rotation']
    st = site('AW_B2_05_Clock', (145.555, 457, 3.716))
    st[1].rotation_euler.z = pi / 2
    wheel_splash(st, 'Clock', 24 * 0.31 / TAU, 0.72)
    mat = sc.objects['Wheel spray droplets'].matrix_world
    st = site('AW_B2_05_Mill', mat @ Vector((0, -2.38, 0)))
    st[1].rotation_euler.z = pi + mat.to_euler().z
    wheel_splash(st, 'Mill', 28 / 24, 1.35)
    for i in range(1, 5):
        ob = sc.objects.get('Paddle spill ' + str(i))
        if ob:
            axis_driver(
                ob, 'delta_scale', 2, f'1+0.29*sin(frame*{TAU * 28 / (24 * FPS):.11f}+{i * 0.23:.3f})'
            )


def village(sc):
    # 只處理本版母檔的指定材質與水系。小數點後的材質副本數字由 Blender 生成。
    families = {
        '緩水': 'lake pond tarn pool plunge indigo',
        '淺水': 'paddy mineral',
        '明渠': 'forebay cave leat',
        '溪流': 'stream estuary',
        '急流': 'river',
        '薄簾': 'weir spill',
        '瀑布': 'waterfall lace',
        '白沫': 'foam glint',
    }
    styles = {k: typ for typ, words in families.items() for k in words.split()}
    stars = b2_sparkle(sc)
    groups = {typ: b2_water(typ, stars) for typ in families}
    count = 0
    for m in bpy.data.materials:
        if m.library or not m.name.startswith('B2 · ') or not m.node_tree:
            continue
        k = m.name[5:].split('.')[0]
        if k in styles:
            insert_b2(m, groups[styles[k]])
            count += 1
    insert_b2(sc.objects['CampusGround'].data.materials[0], b2_roadbed(), True)
    b2_spray(sc)
    fountain(site('AW_B2_04_Fountain', (348, 0, 3.334)), True)
    b2_wheels(sc)
    # 天坑三個原有滴泉、接雨木桶和泉槽。水位依 Final 原始幾何。
    drip_points(
        site('AW_B2_07_Drips'),
        'B2_Drip',
        [
            (818.60, -90.60, -11.24, 5.1, 1.08, 1.65),
            (828.10, -88.20, -11.24, 6.0, 1.24, 2.01),
            (821.40, -99.55, -11.24, 4.6, 0.95, 1.53),
            (821.739, -28.82, 3.604, 0.9, 0.37, 1.50),
            (-397.6, 95.40, 3.841, 0.86, 0.33, 0.79),
        ],
    )
    rain_volume(site('AW_B2_08_Rain'), True)
    print('[AW3] 已套用的水材質數', count)


# ── 入口。兩種工作模式完全分開，避免將樣板水池放進隱村。──────────────
def viewpoint(index, st, eye, aim, lens):
    name = 'AW_View_%02d' % index
    camdata = own(bpy.data.cameras, name, lambda: bpy.data.cameras.new(name))
    cam = batch_object(st[0], name, camdata)
    cam.parent = st[1]
    cam.location = eye
    cam.rotation_euler = (Vector(aim) - Vector(eye)).to_track_quat('-Z', 'Y').to_euler()
    camdata.lens = lens
    camdata.sensor_fit = 'HORIZONTAL'
    camdata.clip_end = 1800
    return cam


def camera_tour(sc):
    """純示範可自動切換八部相機。已有其他時間標記時，完全沿用現有剪輯。"""
    if not DEMO_TOUR or USE_WATERFALL_CAMERA:
        return False
    if any(not m.name.startswith('AW • ') for m in sc.timeline_markers):
        return False
    captions = ['慢速水面', '急流星光', '瀑布', '噴泉', '水輪', '鈣華疊池', '滴泉', '降雨']
    for i, title in enumerate(captions):
        label = 'AW • %02d %s' % (i + 1, title)
        fr = 1 + i * 48
        marker = sc.timeline_markers.get(label)
        if marker is None:
            marker = sc.timeline_markers.new(label, frame=fr)
        marker.frame = fr
        marker.camera = next(o for o in sc.objects if o.get(TAG) == 'AW_View_%02d' % (i + 1))
    sc.frame_start = 1
    sc.frame_end = 384
    sc.camera = sc.timeline_markers.get('AW • 01 慢速水面').camera
    sc.frame_set(1)
    return True


def showcase():
    core, cam = original_three()
    views = site('AW_Views')
    for i, x in enumerate((-1, 1), 1):
        cx = CENTER_XY[0] + x * (GAP + WATER_SIZE) * 0.5
        viewpoint(i, views, (cx, CENTER_XY[1] - 3.5, 6.8), (cx, CENTER_XY[1], 0), 54)
    viewpoint(3, (views[0], core.parent), (27, -86, 41), (0, 3, 26.6), 31.5)
    st = site('04_Fountain', (-23, 2, 0))
    fountain(st)
    viewpoint(4, st, (6, -13, 7.7), (0, 0, 1.46), 44)
    st = site('05_Wheel', (-43, 2, 0))
    demo_wheel(st)
    viewpoint(5, st, (6.65, -10.1, 5.95), (0.62, 0, 1.76), 45)
    st = site('06_Travertine', (-63, 2, 0))
    terraces(st)
    viewpoint(6, st, (6.9, -12.5, 9.55), (0, 0, 1.42), 39)
    st = site('07_Drips', (-83, 2, 0))
    drip_demo(st)
    viewpoint(7, st, (2.8, -9.36, 4.62), (0, 0, 1.04), 46)
    st = site('08_Rain', (-103, 2, 0))
    rain_demo(st)
    viewpoint(8, st, (4.3, -9.8, 4.8), (0, 0, 0.5), 43)
    tour = camera_tour(bpy.context.scene)
    show_water([core], cam)
    if tour and AUTO_FRAME and not bpy.app.background and bpy.context.screen:
        for a in bpy.context.screen.areas:
            if a.type == 'VIEW_3D':
                a.spaces.active.region_3d.view_perspective = 'CAMERA'
                break


def main():
    global FPS, RAIN_NODES
    if bpy.app.version < (4, 2, 0):
        raise RuntimeError('請使用 Blender 4.2 或以上版本。')
    sc = bpy.context.scene
    FPS = sc.render.fps / sc.render.fps_base
    b2 = all(
        sc.objects.get(k) is not None
        for k in ('CampusGround', 'CentralJet', 'West canyon river', 'TranquilityLakeWater')
    )
    if MODE not in ('DEMO', 'B2', 'AUTO') or (MODE == 'B2' and not b2):
        raise RuntimeError('請檢查 MODE 或開啟完整的 v78-B2 Final 母檔。')
    live = b2 and MODE != 'DEMO'
    for key, value, default in [
        ('AW_Rain', RAIN_LEVEL, 0.0 if live else 1.0),
        ('AW_Style', STYLE_LEVEL, 0.70),
    ]:
        sc[key] = max(0.0, min(1.0, float(sc.get(key, default) if value is None else value)))
        sc.id_properties_ui(key).update(
            min=0.0, max=1.0, description='雨量' if key == 'AW_Rain' else 'B2 動漫效果強度'
        )
    RAIN_NODES = rain_pattern()
    if live:
        village(sc)
    else:
        showcase()
    sc.update_tag()
    sc.frame_set(sc.frame_current, subframe=sc.frame_subframe)
    print('[AW3] 完成隱村 B2 水效' if live else '[AW3] 完成水效示範場景')


if __name__ == '__main__':
    main()
