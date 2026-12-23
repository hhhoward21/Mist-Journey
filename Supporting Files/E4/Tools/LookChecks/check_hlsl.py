"""Extract HLSLPROGRAM bodies. DXC and an external Unity Graphics 6000.0 shader include tree required."""
import re,subprocess,tempfile,json,sys,os
from pathlib import Path
from concurrent.futures import ThreadPoolExecutor
root=Path(__file__).resolve().parents[2]
folder=root/'HiddenVillage_Unity6_URP/Assets/HiddenVillage/Shaders'
dxc=Path(sys.argv[1]).resolve();include=Path(sys.argv[2]).resolve()
jobs=[]
with tempfile.TemporaryDirectory() as tmp:
 for shader in sorted(folder.glob('HV_*.shader')):
  for i,program in enumerate(re.findall(r'HLSLPROGRAM(.*?)ENDHLSL',shader.read_text(),re.S)):
   p=Path(tmp)/(shader.stem+str(i)+'.hlsl');p.write_text(program)
   for stage,entry in re.findall(r'#pragma (vertex|fragment) (\w+)',program):
    for mode in ['normal','instanced','forwardPlusShadows'] if 'HV_FORWARD'in program else (['normal'] if 'HV_SKY' in program else ['normal','instanced']):
     jobs.append((p,stage,entry,mode))
 def run(job):
  p,stage,entry,mode=job
  defs=['SHADER_API_D3D11','SHADER_TARGET=45','UNITY_VERSION=600000','UNITY_COMPILER_HLSL','UNITY_REVERSED_Z','UNITY_SPECCUBE_LOD_STEPS=6','SHADER_STAGE_'+stage.upper()]
  if mode!='normal':defs+=['INSTANCING_ON','UNITY_FORCE_MAX_INSTANCE_COUNT=256']
  if mode=='forwardPlusShadows':defs+=['_FORWARD_PLUS','_MAIN_LIGHT_SHADOWS_CASCADE','_SHADOWS_SOFT','FOG_EXP2']
  cmd=[str(dxc),'-HV','2018','-flegacy-macro-expansion','-O1','-I',str(include),'-I',str(folder),'-E',entry,'-T','vs_6_0'if stage=='vertex'else'ps_6_0','-Fo',os.devnull]+['-D'+s for s in defs]+[str(p)]
  result=subprocess.run(cmd,capture_output=True,text=True)
  if result.returncode or "warning:" in result.stderr:print(p.name,stage,mode,result.stderr[:1200],file=sys.stderr)
  return dict(source=p.stem,stage=stage,entry=entry,variant=mode,ok=result.returncode==0,warnings=result.stderr.count('warning:'))
 with ThreadPoolExecutor(max_workers=4)as pool:out=list(pool.map(run,jobs))
 ok=sum(r['ok'] for r in out);print(json.dumps(dict(compiler='DXC DXIL SM6.0. Unity Graphics 6000.0/staging headers. D3D macros. No Unity Editor or shader import.',compiled=ok,attempts=len(out),variants=out),indent=1))
 if ok!=len(out) or len(out)<48:sys.exit(1)
