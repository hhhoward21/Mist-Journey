from pathlib import Path
src=Path('work/move6')
root=Path('UnityMCP/Assets/GameScreen')
def rep(a,b):
    global p
    assert p.count(a)==1, a
    p=p.replace(a,b)
def block(a,b,replacement):
    global p
    start=p.index(a)
    end=p.index(b,start+len(a))
    p=p[:start]+replacement+p[end:]
p=(src/'AdventureHud.cs').read_text(encoding='utf8')
block('    private bool jumpPressed;', '    private void Awake()', '''    private AdventurePlayer motor;
    private Text sprintStatus;
    public bool IsPanelOpen => WheelOpen || (overlay != null && overlay.gameObject.activeSelf);

''')
rep('        BuildControls(root);\n','')
block('    private readonly RectTransform[] motion','    private readonly RectTransform[] shortcuts','')
rep('            travel = Label(tile,"",0,-105,212,24,15,Quiet);','''            travel = Label(tile,"",0,-105,212,24,15,Quiet);
            sprintStatus = Label(tile,"衝刺",0,-130,120,24,16,Gold);
            sprintStatus.gameObject.SetActive(false);''')
block('    private void BuildControls(', '    private void BuildWindows(', '')
p=p.replace('        ResetControls();\n','')
block('    private void OnDisable() => ResetControls();','    private void KeyCap(', '')
rep('        if (player == null) return;', '''        if (player == null) return;
        bool showSprint = motor.SprintEnabled && !IsPanelOpen;
        if (sprintStatus.gameObject.activeSelf != showSprint) sprintStatus.gameObject.SetActive(showSprint);''')
(src/'newHud.cs').write_text(p,encoding='utf8')
p=(src/'AdventureView.cs').read_text(encoding='utf8')
rep('Read(AdventureHud hud, bool performing, float sensitivity)','Read(AdventureHud hud, float sensitivity)')
rep(' && !hud.ClosedThisFrame && !performing)', ' && !hud.ClosedThisFrame)')
rep('            hud.ResetControls();\n','')
(src/'newView.cs').write_text(p,encoding='utf8')
p=(src/'AdventurePlayer.cs').read_text(encoding='utf8')
rep('    float actionTime, actionDuration, cycles, groundY, blendOut;', '''    public bool SprintEnabled { get; private set; }
    bool jumpOnLanding;
    float actionTime, actionPhase, groundY, blendOut;''')
block('        view.Read(hud, active >= 0, mouseSensitivity);','        idleTime = Mathf.Repeat', '''        view.Read(hud, mouseSensitivity);
        var keys = Keyboard.current;
        bool inMenu = hud.IsPanelOpen;
        if (inMenu && active < 0)
        {
            jumpBuffer = 0;
            velocity = Vector2.zero;
            return;
        }

        bool jump = !inMenu && keys?.spaceKey.wasPressedThisFrame == true;
        bool forward = !inMenu && keys?.wKey.isPressed == true;
        bool left = !inMenu && keys?.aKey.isPressed == true;
        bool right = !inMenu && keys?.dKey.isPressed == true;
        bool back = !inMenu && keys?.sKey.isPressed == true;
        Vector2 input = new Vector2((right?1:0) - (left?1:0), (forward?1:0) - (back?1:0));

        // One press toggles sprint. A click used to dismiss the wheel belongs to the UI.
        if (!inMenu && !hud.ClosedThisFrame && !view.FreePointer &&
            keys?.leftAltKey.isPressed != true && keys?.rightAltKey.isPressed != true &&
            Mouse.current?.rightButton.wasPressedThisFrame == true)
            SprintEnabled = !SprintEnabled;

        int chosen = hud.ConsumeAction();
        bool interrupt = forward || left || right || back || jump;
        if (interrupt)
        {
            pending = -1;
            if (active >= 0)
            {
                // Cut a flip immediately, then let gravity settle the body. Keep
                // a jump tapped in mid-flip for the very first grounded frame.
                jumpOnLanding = jump && !controller.isGrounded;
                EndAction();
            }
        }
        else if (chosen >= 0)
        {
            if (active >= 0) EndAction();
            pending = Walk + chosen;
            jumpOnLanding = false;
        }
        if (jumpOnLanding && controller.isGrounded)
        {
            jumpOnLanding = false;
            jump = true;
        }
        if (pending >= 0 && active < 0 && !jumping && controller.isGrounded)
        {
            BeginAction(pending);
            pending = -1;
        }

''')
rep('else MoveNormally(dt,input,dash,jump);','else MoveNormally(dt,input,jump);')
block('        cycles = index == Walk', '        groundY = transform.position.y;', '''        actionTime = actionPhase = jumpBuffer = vertical = 0;
        velocity = Vector2.zero;
        lastGait = Idle;
''')
rep('        active = -1;\n        vertical = 0;', '''        active = -1;
        if (!controller.isGrounded)
        {
            longJump = false;
            jumpTime = .6f * airDuration;
        }
        vertical = 0;''')
block('        float oldTime =', '        float dy = height', '''        // Blend into the first repetition only. Keep the phase bounded even
        // during long sessions, and include the distance across every wrap.
        float advance = Mathf.Max(0,dt-Mathf.Max(0,lead-actionTime));
        actionTime = Mathf.Min(actionTime+dt,enter);
        float next = actionPhase + advance/durations[index];
        TravelProfile track = profiles[index];
        float dz = track == null ? 0 : track.Travel(next)-track.Travel(actionPhase);
        actionPhase = Mathf.Repeat(next,1);
        float height = track == null ? 0 : track.Height(actionPhase);
''')
rep('        float sample = done && offset == 0 ? 1f : Mathf.Repeat(now+offset,1f);','        float sample = Mathf.Repeat(actionPhase+offset,1f);')
rep('        hud.SetMotion(false,false,false);\n        if (done) EndAction();\n','')
rep('    void MoveNormally(float dt, Vector2 input, bool dash, bool jump)','    void MoveNormally(float dt, Vector2 input, bool jump)')
rep('(dash ? sprintSpeed : runSpeed)', '(SprintEnabled ? sprintSpeed : runSpeed)')
rep('        hud.SetMotion(input.y > 0 && !dash,dash,flying && jumping,input);\n','')
(src/'newPlayer.cs').write_text(p,encoding='utf8')
for short in ['Player','Hud','View']:
    assert (root/f'Adventure{short}.cs').read_bytes()==(src/f'Adventure{short}.cs').read_bytes()
print('Prepared and checked input, motion and HUD edits')