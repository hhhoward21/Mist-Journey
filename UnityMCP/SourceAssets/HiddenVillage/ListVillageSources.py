"""Inventory the original archives, with no extraction, before mapping runtime users."""
from pathlib import Path
from hashlib import file_digest
from zipfile import ZipFile
import csv, json, collections
source=Path(__file__).resolve().parent
root=source.parents[1]
out=root.parent/'HiddenVillageAudit'
manifest=json.loads((source/'Manifest.json').read_text('utf-8-sig'))
assert set(manifest)=={p.name for p in source.glob("*.zip")} and len(manifest)==7
def digest(stream):
    with stream as f:return file_digest(f,"sha256").hexdigest()
def inventory():
    rows=[]
    for pkg, (filename,pkginfo) in enumerate(manifest.items(),1):
        path=source/filename
        ziphash=digest(path.open("rb"))
        assert ziphash==pkginfo["sha256"] and path.stat().st_size==pkginfo["bytes"],filename
        with ZipFile(path) as archive:
            info=archive.infolist()
            assert len(info)==pkginfo["files"] and len(set(i.filename for i in info))==len(info)
            for item,entry in enumerate(info,1):
                isdir=entry.is_dir()
                h="" if isdir else digest(archive.open(entry))
                rows.append([f"HV{pkg}-{item:04d}",filename,entry.filename,"資料夾" if isdir else Path(entry.filename).suffix[1:],entry.file_size,entry.compress_size,f"{entry.CRC:08X}",h,ziphash])
            print(filename,len(info),'entries',sum(not ent.is_dir() for ent in info),'files',flush=True)
    return rows
if __name__=='__main__':
    rows=inventory()
    out.mkdir(exist_ok=True)
    target=out/'HiddenVillage-7-Sources.csv'
    with target.open('w',encoding='utf-8-sig',newline='')as f:
        writer=csv.writer(f);writer.writerow(['來源編號','原始資料包','包內完整路徑','類型','原始位元組','壓縮位元組','CRC32','內容 SHA-256','整包 SHA-256']);writer.writerows(rows)
    with target.open(encoding='utf-8-sig',newline='') as f:
        lines=list(csv.reader(f))
        assert lines[1:]==[list(map(str,row)) for row in rows]
    print('verified',target,len(rows),sum(bool(row[7]) for row in rows),'files',sum(row[4] for row in rows),'bytes')
