from pathlib import Path
p=Path('work/move3')
s=(p/'AdventureHud.cs').read_text(encoding='utf-8-sig')
s=s.replace('    private bool jumpPressed;', '''    private bool jumpPressed;
    private AdventurePlayer motor;
    public bool LeftHeld { get; private set; }
    public bool RightHeld { get; private set; }
    public bool BackHeld { get; private set; }''')
s=s.replace('        var canvas = new GameObject("Adventure Canvas",','        motor = player.GetComponent<AdventurePlayer>();\n        var canvas = new GameObject("Adventure Canvas",')
s=s.replace('new RectTransform[3]', 'new RectTransform[6]').replace('new Image[3]', 'new Image[6]')
s=s.replace('            travel = Label(tile,"",0,-105,160,24,15,Quiet);','            travel = Label(tile,"",0,-105,212,24,15,Quiet);')
s=s.replace('        var controls = Box("Movement Controls"','''        var steps = Box("Walk Controls",root,Vector2.zero,310,82,318,114);
        MakeControl(steps,3,"左移","A","StepLeft",-105,null,down => LeftHeld=down);
        MakeControl(steps,4,"後退","S","StepBack",0,null,down => BackHeld=down);
        MakeControl(steps,5,"右移","D","StepRight",105,null,down => RightHeld=down);
        var controls = Box("Movement Controls"''')
s=s.replace('public void SetMotion(bool running, bool sprinting, bool jumping)','public void SetMotion(bool running, bool sprinting, bool jumping, Vector2 input = default)')
s=s.replace('        for (int i=0; i<3; i++)\n        {\n            bool on = !IsPanelOpen && (i==0 ? running : i==1 ? sprinting : jumping);','''        for (int i=0; i<motion.Length; i++)
        {
            bool on = !IsPanelOpen && (i switch {
                0 => running, 1 => sprinting, 2 => jumping,
                3 => input.x < 0, 4 => input.y < 0, _ => input.x > 0
            });''')
s=s.replace('float displayZ = float.NaN;', 'float displayX = float.NaN, displayZ = float.NaN;')
s=s.replace('        float z = Mathf.Round(player.position.z*10)*.1f;\n        if (z!=displayZ)','''        float x = Mathf.Round(player.position.x*10)*.1f;
        float z = Mathf.Round(player.position.z*10)*.1f;
        if (x!=displayX || z!=displayZ)''').replace('            displayZ=z;','            displayX=x;\n            displayZ=z;')
s=s.replace('travel.text = $"Z  {z:0.0} m";','travel.text = $"X  {x:0.0}    Z  {z:0.0}";').replace('compass.localRotation = Quaternion.Euler(0, 0, -player.eulerAngles.y);','compass.localRotation = Quaternion.Euler(0, 0, -motor.FacingDegrees);')
s=s.replace('Northbound trail','Origin to player').replace('trail.sizeDelta = new Vector2(2, Mathf.Abs(marker.anchoredPosition.y));','''trail.sizeDelta = new Vector2(2, marker.anchoredPosition.magnitude);
        trail.localRotation = Quaternion.Euler(0,0,Vector2.SignedAngle(Vector2.up,marker.anchoredPosition));''')
s=s.replace('RunHeld = SprintHeld = jumpPressed = false;', 'LeftHeld = RightHeld = BackHeld = RunHeld = SprintHeld = jumpPressed = false;')
(p/'newHud.cs').write_text(s,encoding='utf8')

