"""Checks never edit the input archives or the assembled data. Uses throwaway files."""
from pathlib import Path
import tempfile,sys,subprocess,json,shutil,hashlib
t=Path(__file__).resolve().parents[1]
sys.path.insert(0,str(t))
from compile_streaming_chunks import check_files
from hv_roundtrip import decode
from hv_common import read
def run(a):
 d=a/'E3_Binary';man=check_files(d);done=[]
 with tempfile.TemporaryDirectory()as tmp:
  work=Path(tmp);fake=work/'mini';fake.mkdir()
  first=next(iter(read(t/'Inputs.json')))
  for case in ['missingInput','incorrectArchive']:
   if case=='incorrectArchive':(work/first).write_bytes(b'wrong archive')
   p=subprocess.run([sys.executable,str(t/'assemble_and_compile.py'),'--input',str(work),'--out',str(work/'never')],capture_output=True)
   if p.returncode==0 or b'Missing or mismatched frozen input'not in p.stderr or (work/'never').exists():raise RuntimeError(case)
   done.append(case)
  shutil.copyfile(d/'Manifest.json',fake/'Manifest.json')
  try:check_files(fake)
  except ValueError:done.append('missingPayload')
  else:raise RuntimeError('accepted missing payload')
  src=d/'Cells/1_4.hvcell';blob=src.read_bytes();decode(blob,1,4)
  for label,new,c in [('empty',b'',(1,4)),('cut',blob[:-1],(1,4)),('wrongVersion',blob[:4]+b'\x02\x00'+blob[6:],(1,4)),('corrupt',blob[:-1]+bytes([blob[-1]^1]),(1,4)),('wrongKey',blob,(-1,4))]:
   try:decode(new,*c)
   except ValueError:done.append(label)
   else:raise RuntimeError('accepted '+label)
 return {'unexpectedAccepts':0,'rejected':done,'testedCell':src.name}
if __name__=='__main__':print(json.dumps(run(Path(sys.argv[1])),indent=2))
