"""從 Blender 文字編輯器按 Alt+P 載入 v4 控制面板。保留手動調整與所有已存節點。"""
import bpy
if not bpy.context.scene.get('AW4_Live'):
    raise RuntimeError('請先開啟已完成 v4 建置的隱村母檔')
text=bpy.data.texts['Anime_Water_Suite_v4.py']
env={'__name__':'aw4_village_panel','__file__':text.name}
exec(compile(text.as_string(),text.name,'exec'),env)
env['LIVE']=True
sc=bpy.context.scene
env['FPS']=sc.render.fps/sc.render.fps_base
env['SHIELD']=sc.objects['AW4_RainShelter']
env['SUN']=next(o for o in sc.objects if o.type=='LIGHT' and o.data.type=='SUN')
env['panel']()
print('Water Suite v4 面板已開啟')

# Local appearance only. The parent v4 script and the weather controllers remain intact.
if bpy.context.scene.get('B24_Lake'):
    class B24_OT_LakeState(bpy.types.Operator):
        bl_idname='b24.lake_state'
        bl_label='切換局部湖面效果'
        bl_options={'REGISTER','UNDO'}
        enabled:bpy.props.BoolProperty(default=True)
        def execute(self,context):
            s=context.scene
            for key in ('DreamLake','DreamGlint','DreamTarn','DreamPools','DreamSoft'):
                path='AW_'+key
                s[path]=s.id_properties_ui(path).as_dict()['default'] if self.enabled else 0.0
            s.update_tag()
            return {'FINISHED'}
    class B24_PT_Lake(bpy.types.Panel):
        bl_space_type='VIEW_3D'
        bl_region_type='UI'
        bl_category='Water Suite'
        bl_label='隱村 · 湖光'
        bl_order=-2
        @classmethod
        def poll(cls,context):
            return bool(context.scene.get('B24_Lake',False))
        def draw(self,context):
            col=self.layout.column(align=True)
            for key,title in [('DreamLake','主湖白紋'),('DreamGlint','主湖微光'),('DreamTarn','天池微光'),('DreamPools','鈣華池白紋'),('DreamSoft','倒影柔化')]:
                col.prop(context.scene,'["AW_'+key+'"]',text=title,slider=True)
            row=self.layout.row(align=True)
            row.operator('b24.lake_state',text='B2.4 湖光').enabled=True
            row.operator('b24.lake_state',text='原 v4').enabled=False
    for cls in (B24_PT_Lake,B24_OT_LakeState):
        existing=getattr(bpy.types,cls.__name__,None)
        if existing:bpy.utils.unregister_class(existing)
    bpy.utils.register_class(B24_OT_LakeState)
    bpy.utils.register_class(B24_PT_Lake)
