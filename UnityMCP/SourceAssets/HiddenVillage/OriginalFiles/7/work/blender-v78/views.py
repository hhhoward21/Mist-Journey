"""Paired native Cycles renders. Unsaved observer, no object substitutions, no changes to file."""
import sys,time,math
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
from setup44e import *
tag=sys.argv[-2];plan=read(T/'plan.json');setmode(tag)
S.render.engine='CYCLES';S.cycles.device='CPU';S.cycles.samples=int(os.getenv('HV_SAMPLES','2'));S.cycles.use_denoising=False;S.cycles.use_adaptive_sampling=False;S.cycles.max_bounces=3;S.cycles.transparent_max_bounces=12;S.cycles.use_light_tree=False;S.cycles.seed=13
S.render.resolution_percentage=100;S.render.resolution_x=960;S.render.resolution_y=540;S.render.image_settings.file_format='PNG';S.render.image_settings.color_mode='RGB';S.render.image_settings.color_depth='8';S.render.image_settings.compression=20
S.render.threads_mode='FIXED';S.render.threads=6
S.render.use_persistent_data=False
images=E/'Validation/Views'
for j in map(int,sys.argv[-1].split(',')):
 cam=cameraSetup(j,plan);S.camera=cam;dg=update()
 fn=('%s-%02d'%(tag,j));S.render.filepath=str((images/(fn+'.png')).resolve())
 meta=dict(camera=cam.name,world=np.array(cam.matrix_world).tolist(),frame=S.frame_current,lens=cam.data.lens,exposure=S.view_settings.exposure,engine=S.render.engine,samples=S.cycles.samples,tag=tag,resolution=[960,540],cull=0)
 log('RENDER',fn,cam.name)
 tm=time.monotonic();b.ops.render.render(write_still=True)
 meta.update(seconds=time.monotonic()-tm,peakKiB=resource.getrusage(resource.RUSAGE_SELF).ru_maxrss,sha256=filehash(S.render.filepath))
 write(T/(fn+'.json'),meta);log('DONE',fn,meta['seconds']);trim()
