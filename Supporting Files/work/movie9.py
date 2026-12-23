import bpy,os
from pathlib import Path
bpy.ops.wm.read_factory_settings(use_empty=True)
s=bpy.context.scene
dir=Path('work/clip9').resolve()
files=sorted(dir.glob("*.jpg"))
print(len(files),files[0],files[-1])
total=int((dir/'report.txt').read_text().splitlines()[-1].split()[1])
assert len((dir/'report.txt').read_text().splitlines())==4 and total==len(files)
editor=s.sequence_editor_create()
seq=editor.strips.new_image('Unity Gameplay',str(files[0]),channel=1,frame_start=1)
for f in files[1:]:seq.elements.append(f.name)
seq.frame_final_duration=len(files)
s.frame_start=1
s.frame_end=len(files)
s.render.resolution_x=1600
s.render.resolution_y=900
s.render.resolution_percentage=100
s.render.fps=30
s.render.use_sequencer=True
s.render.use_file_extension=True
s.view_settings.view_transform='Standard'
s.render.filepath=str(Path('MistJourney-CloseUp.mp4').resolve())
im=s.render.image_settings
if hasattr(im,'media_type'):im.media_type='VIDEO'
im.file_format='FFMPEG'
s.render.ffmpeg.format='MPEG4'
s.render.ffmpeg.codec='H264'
s.render.ffmpeg.constant_rate_factor='HIGH'
s.render.ffmpeg.ffmpeg_preset='GOOD'
s.render.ffmpeg.audio_codec='NONE'
bpy.ops.render.render(animation=True)








