from pathlib import Path
root=Path("UnityMCP/Assets/GameScreen")
src=Path("work/move4")
p=(src/'AdventurePlayer.cs').read_text(encoding='utf8')
def rep(a,b):
    global p
    assert p.count(a)==1, (a,p.count(a))
    p=p.replace(a,b)
rep('    [SerializeField] float walkSpeed', '''    [SerializeField, Range(.02f,.5f)] float mouseSensitivity = .14f;
    readonly AdventureView view = new AdventureView();
    public float ViewYaw => view.Yaw;
    public bool FreePointer => view.FreePointer;
    float targetYaw;
    Vector2 actionForward;
    [SerializeField] float walkSpeed''')
rep('        var keys = Keyboard.current;', '''        view.Read(hud, active >= 0, mouseSensitivity);
        var keys = Keyboard.current;''')
rep('            TurnVisual(0,dt);','            TurnVisual(targetYaw,dt);')
rep('        active = index;', '''        active = index;
        // The direction of a travelling move is chosen once. A player can look
        // around midway through a flip, a walk or the moonwalk without steering it.
        actionForward = view.ToWorld(Vector2.up);
        targetYaw = (index == Press || index == Spin) ? bodyYaw : view.Yaw;''')
rep('        controller.Move(new Vector3(0,dy,dz));','        controller.Move(new Vector3(actionForward.x*dz,dy,actionForward.y*dz));')
rep('bodyYaw,angle,480*dt','bodyYaw,angle,720*dt')
rep('        Vector2 desired = input.normalized * rate;', '''        Vector2 desired = view.ToWorld(input.normalized) * rate;
        if (!jumping && input.sqrMagnitude > 0)
        {
            // Do not turn 180 degrees to walk backwards. The reversed walk
            // and the two sidestep clips already face the right way.
            float offset = input.y == 0 ? 0 : Mathf.Atan(input.x / input.y)*Mathf.Rad2Deg;
            targetYaw = view.Yaw + offset;
        }''')
rep('                launch = desired.sqrMagnitude > 0 ? desired : new Vector2(0,.30f/airDuration);','''                if (input.sqrMagnitude == 0) targetYaw = view.Yaw;
                launch = desired.sqrMagnitude > 0 ? desired : view.ToWorld(new Vector2(0,.30f/airDuration));''')
rep('''        // W moves north. On diagonals align the stride with travel, reversing for S.
        // Pure lateral motion has separate leading-foot clips and keeps the torso forward.
        Vector2 heading = jumping ? launch : input;
        float yaw = Mathf.Abs(heading.y) < .001f ? 0 : Mathf.Atan(heading.x / heading.y)*Mathf.Rad2Deg;
        TurnVisual(yaw,dt);''','''        TurnVisual(targetYaw,dt);''')
rep('''        sceneCamera.transform.position = focus + new Vector3(1.52f,1.32f,-5.35f);
        sceneCamera.transform.LookAt(focus);''','''        view.Place(sceneCamera.transform,focus);
        // Subtle ground detail makes an orbit legible even on the empty stage.
        if (Quaternion.Angle(lastView,sceneCamera.transform.rotation) > .015f) motionTail=.55f;
        lastView = sceneCamera.transform.rotation;''')
rep('    void LateUpdate()', '''    Quaternion lastView = Quaternion.Euler(13.35f,0,0);
    void OnDisable() => view.Release();
    void OnApplicationFocus(bool focused) { if (!focused) view.Release(); }
    void OnApplicationPause(bool paused) { if (paused) view.Release(); }

    void LateUpdate()''')
(root/"AdventurePlayer.cs").write_text(p,encoding="utf8")
p=(src/'AdventureHud.cs').read_text(encoding="utf8")
rep('        BuildControls(root);','''        BuildControls(root);
        lookHint = Label(root,"",0,0,390,30,15,Quiet);
        var hint = lookHint.rectTransform;
        hint.anchorMin = hint.anchorMax = new Vector2(.5f,0);
        hint.anchoredPosition = new Vector2(0,40);
        hintUntil = Time.unscaledTime + 7;''')
rep('    private Text coordinates;','''    private Text coordinates, lookHint;
    float hintUntil;''')
rep('        compass.localRotation = Quaternion.Euler(0, 0, -motor.FacingDegrees);','''        bool free = motor.FreePointer;
        string tip = free ? "點擊畫面恢復視角控制" : "滑鼠轉動視角   ·   按住 Alt 顯示游標";
        if (lookHint.text != tip) lookHint.text = tip;
        float alpha = IsPanelOpen || Screen.width < Screen.height * 1.57f ? 0 :
                      free ? 1 : Mathf.Clamp01(hintUntil - Time.unscaledTime);
        lookHint.canvasRenderer.SetAlpha(alpha);
        compass.localRotation = Quaternion.Euler(0, 0, -motor.ViewYaw);''')
rep('        marker.localRotation = compass.localRotation;','        marker.localRotation = Quaternion.Euler(0,0,-motor.FacingDegrees);')
rep('    private void ResetControls()', '    public void ResetControls()')
(root/"AdventureHud.cs").write_text(p,encoding="utf8")
p=(src/'SampleScene.unity').read_text(encoding="utf8")
rep('  walkSpeed: 1.45','  mouseSensitivity: 0.14\n  walkSpeed: 1.45')
(root.parent/'Scenes'/'SampleScene.unity').write_text(p,encoding="utf8")
