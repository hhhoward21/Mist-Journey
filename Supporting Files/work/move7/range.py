from pathlib import Path
root=Path("UnityMCP/Assets/GameScreen")
v=root/'AdventureView.cs'
p=root/'AdventurePlayer.cs'
s=v.read_text(encoding="utf8")
assert 'ZoomLimit = .10f;' in s and 'ZoomStep = .02f;' in s
s=s.replace('ZoomLimit = .10f;', 'ZoomLimit = .30f;').replace('ZoomStep = .02f;', 'ZoomStep = .05f;')
s=s.replace('public void Place(Transform camera, Vector3 pivot)', 'public void Place(Transform camera, Vector3 pivot, float lift)')
s=s.replace('        Quaternion rotation = Quaternion.Euler(Pitch,Yaw,0);','''        // At long distances a low orbit could put the camera below the floor.
        // Limit the rendered angle without changing the user's preferred pitch.
        float floorAngle = Mathf.Asin((.2f - pivot.y) / distance) * Mathf.Rad2Deg;
        float close = Mathf.InverseLerp(DefaultDistance, DefaultDistance * (1f - ZoomLimit), distance);
        pivot.y += .6f * close * Mathf.Max(0, lift);
        Quaternion rotation = Quaternion.Euler(Mathf.Max(Pitch, floorAngle), Yaw, 0);''')
t=p.read_text(encoding='utf8')
assert 'view.Place(sceneCamera.transform,focus);' in t
t=t.replace('view.Place(sceneCamera.transform,focus);','view.Place(sceneCamera.transform, focus, p.y - groundY);')
t=t.replace('Give the high front flip extra headroom without following ordinary jumps.', 'Give the high front flip extra headroom even at the default distance.')
v.write_text(s,encoding='utf8')
p.write_text(t,encoding='utf8')
