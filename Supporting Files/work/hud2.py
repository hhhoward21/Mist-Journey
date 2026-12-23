from pathlib import Path
p=Path('UnityMCP/Assets/GameScreen/AdventureHud.cs')
s=Path('work/v1/AdventureHud.cs').read_text(encoding='utf8')
s=s.replace('public bool IsPanelOpen => overlay != null && overlay.gameObject.activeSelf;', 'public bool IsPanelOpen => WheelOpen || (overlay != null && overlay.gameObject.activeSelf);')
s=s.replace('        BuildControls(root);','''        BuildControls(root);
        BuildWheel(root);
        wheelLayer.SetAsFirstSibling();''')
s=s.replace('        BuildShortcut(root, false);','''        BuildShortcut(root, false);
        wheelLayer.SetAsLastSibling();''').replace('        wheelLayer.SetAsFirstSibling();\n','')
s=s.replace('            Label(tile,"N",0,81,24,18,12,Cream);','''            Label(tile,"N",0,81,24,18,12,Cream);
            travel = Label(tile,"",0,-105,160,24,15,Quiet);''')
s=s.replace('    private void Update()\n',Path('work/wheel.cs').read_text(encoding='utf8')+'\n    private void Update()\n')
s=s[:s.index('        var keyboard = Keyboard.current;')]+'''        ClosedThisFrame=false;
        var keyboard = Keyboard.current;
        if (keyboard?.escapeKey.wasPressedThisFrame == true)
        {
            ClosedThisFrame=IsPanelOpen;
            CloseWheel();
            CloseWindow();
        }
        else if (keyboard?.tabKey.wasPressedThisFrame == true) ToggleWheel();
        else if (keyboard?.mKey.wasPressedThisFrame == true) ToggleWindow(true);
        else if (keyboard?.bKey.wasPressedThisFrame == true) ToggleWindow(false);
        else if (WheelOpen) UpdateWheel(keyboard);
        if (player == null) return;
        // Keep the displacement legible on the temporary black stage.
        float z = Mathf.Round(player.position.z*10)*.1f;
        if (z!=displayZ)
        {
            displayZ=z;
            travel.text = $"Z  {z:0.0} m";
        }
'''+s[s.index('        compass.localRotation ='):]
s=s.replace('        if (IsPanelOpen && map.gameObject.activeSelf == showMap)','        CloseWheel();\n        if (IsPanelOpen && map.gameObject.activeSelf == showMap)')
s=s.replace('trail.sizeDelta = new Vector2(2, marker.anchoredPosition.y);','trail.sizeDelta = new Vector2(2, Mathf.Abs(marker.anchoredPosition.y));')
s=s.replace('        if (!IsPanelOpen || !map.gameObject.activeSelf) return;','        if (!overlay.gameObject.activeSelf || !map.gameObject.activeSelf) return;')
s=s.replace('        ResetControls();\n        map.gameObject.SetActive(showMap);','        ResetControls();\n        map.gameObject.SetActive(showMap);')
s=s.replace('        Rule(frame, "Divider", 0, 116, 346, 1, Edge);','        Rule(frame, "Divider", 0, 116, 346, 1, Edge);')
p.write_text(s,encoding='utf8')
p=Path('UnityMCP/Assets/Scenes/SampleScene.unity')
s=p.read_text(encoding='utf8').replace('x: 0, y: -0.5, z: 49950','x: 0, y: -0.5, z: 0').replace('x: 100, y: 1, z: 100100','x: 100, y: 1, z: 200000')
p.write_text(s,encoding='utf8')

