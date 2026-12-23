"""E-3A. Use the two original E-2 programs only after pinning the entire distribution."""
import sys,zipfile,hashlib,subprocess,tempfile,json,os,argparse
from pathlib import Path
HERE=Path(__file__).resolve().parent
def digest(p):
 h=hashlib.sha256()
 with open(p,'rb') as f:
  for b in iter(lambda:f.read(2**20),b''):h.update(b)
 return h.hexdigest()
def main():
 ap=argparse.ArgumentParser();ap.add_argument('--input',type=Path,default=HERE.parent);ap.add_argument('--out',type=Path,default=HERE.parent/'HV_Assembled');ap.add_argument('--assembly-only',action='store_true');ap.add_argument('--verify-only',action='store_true')
 a=ap.parse_args();src=a.input.resolve();out=a.out.resolve()
 if any(x.lower()in ('assets','resources','packages') for x in out.parts):raise ValueError('Choose a directory outside Unity Assets/Resources/Packages')
 pin=json.loads((HERE/'Inputs.json').read_text(encoding='utf-8'))
 for n,spec in pin.items():
  p=src/n;print('Checking',n,flush=True)
  if not p.is_file() or p.stat().st_size!=spec['size'] or digest(p)!=spec['sha256']:raise ValueError('Missing or mismatched frozen input: '+str(p))
 with tempfile.TemporaryDirectory(prefix='hv-e3a-') as tmp:
  work=Path(tmp)
  with zipfile.ZipFile(next(src/n for n in pin if 'E2_Prototypes' in n))as z:
   for member in ['assemble_unity_bundle.py','verify_unity_bundle.py','Dependency_Manifest.json']:(work/member).write_bytes(z.read(member))
   audit=json.loads(z.read('Validation/B4_4E2_Export_Audit.json'))
  if not out.exists():
   if a.verify_only:raise FileNotFoundError(out)
   out.parent.mkdir(parents=True,exist_ok=True)
   with tempfile.TemporaryDirectory(prefix='.hv-assemble-',dir=out.parent) as private:
    staged=Path(private)/'data'
    subprocess.run([sys.executable,'-X','utf8','-c',"import sys;sys.path.insert(0,sys.argv[1]);from assemble_unity_bundle import main;main(sys.argv[2],sys.argv[3])",str(work),str(src),str(staged)],cwd=work,check=True)
    if out.exists():raise FileExistsError(out)
    staged.rename(out)
  else:
   if not(out/'Verification.json').is_file():raise ValueError('Output exists without a completed E2 assembly. Use --out with a fresh folder.')
   if json.loads((work/'Dependency_Manifest.json').read_bytes())!=json.loads((out/'Dependency_Manifest.json').read_bytes()):raise ValueError('Wrong manifest')
   subprocess.run([sys.executable,'-X','utf8',str(work/'verify_unity_bundle.py'),str(out)],cwd=work,check=True)
  # Recheck the frozen texture and model set, excluding the four oversized sources split by E2.
  checked=json.loads((out/'Verification.json').read_bytes())
  if checked['measured']!=audit['assembly']['measured']:raise ValueError('Assembly totals differ')
  if a.assembly_only:return
  subprocess.run([sys.executable,str(HERE/'compile_streaming_chunks.py'),str(out),'--audit',str(src/next(n for n in pin if 'E2_Prototypes'in n))]+(['--verify-only']if a.verify_only else []),check=True)
 print('OK',out/'E3_Binary',flush=True)
if __name__=='__main__':main()
