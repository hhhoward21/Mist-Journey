import bpy,os
from pathlib import Path
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
s=sc.sequence_editor_create().strips.new_movie('test',str(Path("MistJourney-Camera.mp4").resolve()),channel=1,frame_start=1)
print('check',s.frame_duration,s.fps,s.elements[0].orig_width,s.elements[0].orig_height)
assert s.frame_duration==450 and s.fps==30
sc.render.resolution_x=1600
sc.render.resolution_y=900
sc.render.resolution_percentage=50
sc.render.fps=30
sc.view_settings.view_transform='Standard'
sc.render.image_settings.file_format='PNG'
for frame in [70,113,170,240,295,393]:
    sc.frame_set(frame)
    sc.render.filepath=str(Path('work/move4/check%d.png'%frame).resolve())
    bpy.ops.render.render(write_still=True)



