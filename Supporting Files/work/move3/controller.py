from pathlib import Path
src=Path('work/move3')
s=(src/'AdventurePlayer.cs').read_text(encoding='utf-8-sig')
s=s.replace('    [SerializeField] float runSpeed', '    [SerializeField] float walkSpeed = 1.45f;\n    [SerializeField] float runSpeed')
s=s.replace('Glide = 9, ClipCount = 10;', 'Glide = 9;\n    const int Left = 10, Right = 11, Retreat = 12, ClipCount = 13;\n    const float SideStride = .8f;')
s=s.replace('"PushUp", "Flair", "Glide"};', '"PushUp", "Flair", "Glide",\n                               "SideLeft", "SideRight", "Walk"};')
s=s.replace('    float vertical, jumpTime, airDuration, speed, distance, idleTime, jumpBuffer;', '''    float vertical, jumpTime, airDuration, idleTime, jumpBuffer;
    Vector2 velocity, launch, cameraFocus, cameraVelocity, lastPosition;
    float stepPhase, bodyYaw;
    int lastGait = Idle;
    Transform facing;
    public float FacingDegrees => bodyYaw;''').replace('float followZ, followVelocity, marks, motionTail, lastZ;','float marks, motionTail;').replace('float takeoffSpeed, actionTime','float actionTime')
s=s.replace('        followZ = transform.position.z;','''        cameraFocus = lastPosition = Planar(transform.position);
        facing = new GameObject("Movement facing").transform;
        facing.SetParent(transform,false);''').replace('Assets+"JiaHao"), transform, false','Assets+"JiaHao"), facing, false')
s=s.replace('        lightPool.localScale = new Vector3(2.75f,11f,1f);','        lightPool.localScale = new Vector3(11f,11f,1f);')
s=s.replace('            speed = 0;','            velocity = Vector2.zero;')
s=s[:s.index('        bool jog =')]+'''        bool forward = hud.RunHeld || hud.SprintHeld || keys?.wKey.isPressed == true;
        bool left = hud.LeftHeld || keys?.aKey.isPressed == true;
        bool right = hud.RightHeld || keys?.dKey.isPressed == true;
        bool back = hud.BackHeld || keys?.sKey.isPressed == true;
        Vector2 input = new Vector2((right?1:0) - (left?1:0), (forward?1:0) - (back?1:0));
        bool dash = input.y > 0 && (hud.SprintHeld || Mouse.current?.rightButton.isPressed == true);
        bool escape = keys?.escapeKey.wasPressedThisFrame == true;
        bool startMove = hud.RunHeld || hud.SprintHeld || hud.LeftHeld || hud.RightHeld || hud.BackHeld ||
                         keys?.wKey.wasPressedThisFrame == true || keys?.sKey.wasPressedThisFrame == true ||
                         keys?.aKey.wasPressedThisFrame == true || keys?.dKey.wasPressedThisFrame == true;
'''+s[s.index('        if (escape && !hud.ClosedThisFrame)'):]
s=s.replace('pending >= 0 || startRun || jump','pending >= 0 || startMove || jump')
s=s.replace('        if (active >= 0) PlayAction(dt);\n        else MoveNormally(dt,jog,dash,jump);','''        if (active >= 0)
        {
            TurnVisual(0,dt);
            PlayAction(dt);
        }
        else MoveNormally(dt,input,dash,jump);''')
s=s.replace('actionTime = jumpBuffer = speed = vertical = 0;', 'actionTime = jumpBuffer = vertical = 0;\n        velocity = Vector2.zero;\n        lastGait = Idle;').replace('vertical = speed = 0;', 'vertical = 0;\n        velocity = Vector2.zero;')
s=s.replace('        speed = Mathf.Abs(controller.velocity.z);\n','')
s=s[:s.index('    void MoveNormally(')]+'''    static Vector2 Planar(Vector3 p) => new Vector2(p.x,p.z);

    void TurnVisual(float angle,float dt)
    {
        bodyYaw = Mathf.MoveTowardsAngle(bodyYaw,angle,480*dt);
        facing.localRotation = Quaternion.Euler(0,bodyYaw,0);
    }

    void MoveNormally(float dt, Vector2 input, bool dash, bool jump)
    {
        bool running = input.y > 0;
        float rate = running ? (dash ? sprintSpeed : runSpeed) : walkSpeed;
        Vector2 desired = input.normalized * rate;
        jumpBuffer = jump ? .105f : Mathf.Max(0,jumpBuffer-dt);
        if (controller.isGrounded && vertical <= 0)
        {
            jumping = false;
            vertical = -2;
            if (jumpBuffer > 0)
            {
                vertical = Mathf.Sqrt(2f * gravity * jumpHeight);
                jumpTime = jumpBuffer = 0;
                longJump = running;
                jumping = true;
                launch = desired.sqrMagnitude > 0 ? desired : new Vector2(0,.30f/airDuration);
            }
        }

        velocity = jumping ? launch : Vector2.MoveTowards(velocity,desired,42f*dt);
        Vector2 step = velocity * (jumping ? Mathf.Min(dt,Mathf.Max(0,airDuration-jumpTime)) : dt);
        float dy = (vertical-.5f*gravity*dt)*dt;
        vertical -= dt*gravity;
        Vector2 before = Planar(transform.position);
        var flags = controller.Move(new Vector3(step.x,dy,step.y));
        if ((flags & CollisionFlags.Above) != 0) vertical = Mathf.Min(0,vertical);
        bool flying = !controller.isGrounded;
        if (jumping && !flying && vertical <= 0)
        {
            jumping = false;
            velocity = desired;
        }
        jumpTime += dt;
        float phase = Mathf.Clamp01(jumpTime/airDuration);
        clips[Leap].SetTime(phase*durations[Leap]);
        clips[Bound].SetTime(phase*durations[Bound]);

        // W moves north. On diagonals align the stride with travel, reversing for S.
        // Pure lateral motion has separate leading-foot clips and keeps the torso forward.
        Vector2 heading = jumping ? launch : input;
        float yaw = Mathf.Abs(heading.y) < .001f ? 0 : Mathf.Atan(heading.x / heading.y)*Mathf.Rad2Deg;
        TurnVisual(yaw,dt);
        int action = Idle;
        if (flying) action = longJump ? Bound : Leap;
        else if (input.sqrMagnitude > 0)
        {
            action = running ? Run : input.y < 0 ? Retreat : input.x < 0 ? Left : Right;
            float stride = action == Run ? StrideLength : action == Retreat ?
                profiles[Walk].distance[profiles[Walk].distance.Length-1] : SideStride;
            if (action != lastGait) stepPhase = 0;
            // Use distance actually travelled so blocked steps cannot treadmill.
            stepPhase = Mathf.Repeat(stepPhase + Vector2.Distance(before,Planar(transform.position))/stride,1);
            float clipPhase = action == Retreat ? 1-stepPhase : stepPhase;
            clips[action].SetTime(clipPhase*durations[action]);
        }
        lastGait=action;
        float blend = 1f-Mathf.Exp(-dt*(flying ? 32 : 22));
        if (blendOut > 0)
        {
            blend = Mathf.Clamp01(dt / blendOut);
            blendOut = Mathf.Max(0,blendOut-dt);
        }
        for (int i=0;i<clips.Length;i++)
            mixer.SetInputWeight(i,Mathf.Lerp(mixer.GetInputWeight(i),i==action ? 1 : 0,blend));
        hud.SetMotion(running && !dash,dash,flying && jumping,input);
    }

'''+s[s.index('    void LateUpdate()'):]
s=s.replace('        followZ = Mathf.SmoothDamp(followZ,p.z,ref followVelocity,.16f);','''        Vector2 ground = Planar(p);
        cameraFocus = Vector2.SmoothDamp(cameraFocus,ground,ref cameraVelocity,.16f);''')
s=s.replace('new Vector3(p.x,1.16f + extra,followZ)','new Vector3(cameraFocus.x,1.16f + extra,cameraFocus.y)')
s=s.replace('if (Mathf.Abs(p.z-lastZ) > .00001f) motionTail=.55f;\n        lastZ=p.z;', '''if ((ground-lastPosition).sqrMagnitude > 1e-10f) motionTail=.55f;
        lastPosition=ground;''')
s=s.replace('        poolMaterial.SetFloat("_Travel",Mathf.Repeat(p.z,2f)/1.375f);','''        poolMaterial.SetVector("_Travel",new Vector4(Mathf.Repeat(p.x,2f),Mathf.Repeat(p.z,2f),0,0));''')
(src/'newPlayer.cs').write_text(s,encoding='utf8')
s=(src/'Footlight.shader').read_text(encoding='utf8').replace('_Travel("Travel",Float)=0','_Travel("Travel",Vector)=(0,0,0,0)').replace('float _Lift, _Motion, _Travel;', 'float _Lift, _Motion;\n                float4 _Travel;').replace('f.uv * float2(1.0, 4.0)','f.uv * 4.0')
s=s[:s.index('                // Two lines')]+'''                // The ground reference points remain fixed in world space during X/Z travel.
                float2 world = p*1.375 + _Travel.xy;
                float2 gap = abs(frac(world + .5) - .5);
                float2 mainGap = abs(frac(world*.5 + .5) - .5)*2;
                float major = 1.0-step(.25,max(mainGap.x,mainGap.y));
                float dist = (gap.x + gap.y)/(.033+.028*major);
                float mark = (1.0-smoothstep(.45,1.2,dist)) * smoothstep(.56,.75,r)
                             * (1.0-smoothstep(1.3,3.4,r))*_Motion;
'''+s[s.index('                float3 light ='):]
(src/'newFootlight.shader').write_text(s,encoding='utf8')
s=(src/'SampleScene.unity').read_text(encoding='utf8').replace('  runSpeed: 3.8','  walkSpeed: 1.45\n  runSpeed: 3.8').replace('m_Size: {x: 100, y: 1, z: 200000}','m_Size: {x: 200000, y: 1, z: 200000}')
(src/'newScene.unity').write_text(s,encoding='utf8')

