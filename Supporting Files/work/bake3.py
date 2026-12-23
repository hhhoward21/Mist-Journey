from pathlib import Path
text=Path('work/bake2.py').read_text(encoding='utf8')
text=text.replace('import json',"out = Path('work/move3').resolve()\nimport json")
text=text.replace("(out/'ActionTravel.json').write_text(json.dumps(curves,indent=1))","exec(Path('work/side.py').read_text(encoding='utf8'))")
exec(text)

