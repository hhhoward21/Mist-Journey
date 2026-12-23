from pathlib import Path
p=Path("UnityMCP/Assets/GameScreen/AdventurePlayer.cs")
s=Path("work/v1/AdventurePlayer.cs").read_text(encoding='utf8')
s=s.replace('const float StrideLength = 3.44f;', '''const float StrideLength = 3.4443f;
    const int Walk = 4, Front = 5, Back = 6, Press = 7, Spin = 8, Glide = 9, ClipCount = 10;''')
s=s.replace('"Leap", "Bound"','"Leap", "Bound", "Walk", "ForwardRoll", "BackFlip", "PushUp", "Flair", "Glide"')
s=s.replace('AnimationClipPlayable[4]', 'AnimationClipPlayable[ClipCount]').replace('float[4]', 'float[ClipCount]')
s=s.replace('    bool longJump;', '''    bool longJump, jumping;
    float takeoffSpeed, actionTime, actionDuration, cycles, groundY, blendOut;
    int active = -1, pending = -1;
    TravelProfile[] profiles;
    readonly float[] initialWeights = new float[ClipCount];

    // Tracks are cumulative, in world metres. Each step advances by the difference
    // between two samples, including when a slow frame crosses a loop boundary.
    [Serializable] sealed class TravelProfile
    {
        public float[] distance, lift;
        public float Travel(float t)
        {
            int loops = Mathf.FloorToInt(t);
            return loops*distance[distance.Length-1] + Sample(distance, t-loops);
        }
        public float Height(float t) => lift == null || lift.Length == 0 ? 0f : Sample(lift,t);
        static float Sample(float[] curve, float t)
        {
            float frame = Mathf.Clamp01(t)*(curve.Length-1);
            int i = Mathf.Min((int)frame,curve.Length-2);
            return Mathf.Lerp(curve[i],curve[i+1],frame-i);
        }
    }

    [Serializable] sealed class Tracks
    {
        public TravelProfile Walk, ForwardRoll, BackFlip, Glide;
    }''')
s=s.replace('        controller = GetComponent<CharacterController>();','''        controller = GetComponent<CharacterController>();
        var tracks = JsonUtility.FromJson<Tracks>(Resources.Load<TextAsset>(Assets+"ActionTravel").text);
        profiles = new TravelProfile[ClipCount];
        profiles[Walk] = tracks.Walk;
        profiles[Front] = tracks.ForwardRoll;
        profiles[Back] = tracks.BackFlip;
        profiles[Glide] = tracks.Glide;''')
s=s.replace('        controller.Move(Vector3.down * .08f);','''        controller.Move(Vector3.down * .08f);
        groundY = transform.position.y;''')
s=s[:s.index('    void Update()')]+'''    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0) return;
        var keys = Keyboard.current;
        bool jump = hud.ConsumeJumpPress() || keys?.spaceKey.wasPressedThisFrame == true;
        if (hud.IsPanelOpen)
        {
            jumpBuffer = 0;
            speed = 0;
            hud.SetMotion(false,false,false);
            return;
        }

        int chosen = hud.ConsumeAction();
        if (chosen >= 0) pending = Walk + chosen;
        bool jog = hud.RunHeld || hud.SprintHeld || keys?.wKey.isPressed == true;
        bool dash = jog && (hud.SprintHeld || Mouse.current?.rightButton.isPressed == true);
        bool escape = keys?.escapeKey.wasPressedThisFrame == true;
        if (escape && !hud.ClosedThisFrame) pending = -1;

        // A flip must finish its landing. Other gestures can yield to the movement controls.
        if (active >= 0 && active != Front && active != Back &&
            (pending >= 0 || jog || jump || (escape && !hud.ClosedThisFrame)))
            EndAction();

        if (pending >= 0 && active < 0 && !jumping && controller.isGrounded)
        {
            BeginAction(pending);
            pending = -1;
        }

        idleTime = Mathf.Repeat(idleTime+dt,durations[Idle]);
        clips[Idle].SetTime(idleTime);
        if (active >= 0) PlayAction(dt);
        else MoveNormally(dt,jog,dash,jump);
        graph.Evaluate(0);
    }

    void BeginAction(int index)
    {
        active = index;
        cycles = index == Walk || index == Press ? 2 : index == Glide || index == Spin ? 3 : 1;
        actionTime = jumpBuffer = speed = vertical = 0;
        actionDuration = durations[index] * cycles;
        groundY = transform.position.y;
        blendOut = 0;
        for (int i=0;i<ClipCount;i++) initialWeights[i] = mixer.GetInputWeight(i);
        hud.ShowAction(active-Walk);
    }

    void EndAction()
    {
        blendOut = active == Press || active == Spin ? .32f : .15f;
        active = -1;
        vertical = speed = 0;
        hud.ShowAction(-1);
    }

    void PlayAction(float dt)
    {
        int index = active;
        bool low = index == Press || index == Spin;
        float enter = low ? .34f : index == Back ? .17f : .1f;
        // For ground exercises, get into position before running the complete cycles.
        float lead = low ? enter : 0;
        float oldTime = Mathf.Clamp(actionTime-lead,0,actionDuration);
        actionTime += dt;
        float elapsed = Mathf.Clamp(actionTime-lead,0,actionDuration);
        float now = elapsed / durations[index];
        bool done = elapsed >= actionDuration;
        if (done) now=cycles;
        TravelProfile track = profiles[index];
        float dz = track == null ? 0 : track.Travel(now)-track.Travel(oldTime/durations[index]);
        float height = track == null ? 0 : track.Height(now);
        float dy = height > 0 ? groundY + height - transform.position.y : Mathf.Min(-.04f, groundY-transform.position.y-.04f);
        controller.Move(new Vector3(0,dy,dz));
        speed = Mathf.Abs(controller.velocity.z);
        // Begin the press-up at the top of the arms, not with the face at the floor.
        float offset = index == Press ? .5f : 0;
        float sample = done && offset == 0 ? 1f : Mathf.Repeat(now+offset,1f);
        clips[index].SetTime(durations[index]*sample);
        float w = Mathf.SmoothStep(0,1,Mathf.Clamp01(actionTime/enter));
        for (int i=0;i<ClipCount;i++)
            mixer.SetInputWeight(i, Mathf.Lerp(initialWeights[i],i==index ? 1 : 0,w));
        hud.SetMotion(false,false,false);
        if (done) EndAction();
    }

    void MoveNormally(float dt, bool jog, bool dash, bool jump)
    {
        float desired = jog ? (dash ? sprintSpeed : runSpeed) : 0;
        jumpBuffer = jump ? .105f : Mathf.Max(0,jumpBuffer-dt);
        if (controller.isGrounded && vertical <= 0)
        {
            jumping = false;
            vertical = -2;
            if (jumpBuffer > 0)
            {
                vertical = Mathf.Sqrt(2f * gravity * jumpHeight);
                jumpTime = jumpBuffer = 0;
                longJump = jog;
                jumping = true;
                // Keep takeoff momentum even if W is released before landing.
                takeoffSpeed = jog ? desired : .30f/airDuration;
            }
        }
        if (!jumping) speed = Mathf.MoveTowards(speed, desired, 42*dt);
        else speed = takeoffSpeed;
        float dz = jumping ? speed*Mathf.Min(dt,Mathf.Max(0,airDuration-jumpTime)) : speed*dt;
        float dy = (vertical-.5f*gravity*dt)*dt;
        vertical -= dt*gravity;
        float before = transform.position.z;
        CollisionFlags flags = controller.Move(new Vector3(0,dy,dz));
        if ((flags & CollisionFlags.Above) != 0) vertical = Mathf.Min(0,vertical);
        bool flying = !controller.isGrounded;
        if (jumping && !flying && vertical <= 0)
        {
            jumping = false;
            speed = desired;
        }
        if (!flying) distance = Mathf.Repeat(distance+transform.position.z-before,StrideLength);
        jumpTime += dt;
        clips[Run].SetTime(distance/StrideLength*durations[Run]);
        float phase = Mathf.Clamp01(jumpTime/airDuration);
        clips[Leap].SetTime(phase*durations[Leap]);
        clips[Bound].SetTime(phase*durations[Bound]);
        int action = flying ? (longJump ? Bound : Leap) : speed > .08f ? Run : Idle;
        float blend = 1f-Mathf.Exp(-dt*(flying ? 32 : 19));
        if (blendOut > 0)
        {
            blend = Mathf.Clamp01(dt / blendOut);
            blendOut = Mathf.Max(0,blendOut-dt);
        }
        for (int i=0;i<clips.Length;i++)
            mixer.SetInputWeight(i,Mathf.Lerp(mixer.GetInputWeight(i),i==action ? 1 : 0,blend));
        hud.SetMotion(jog && !dash,dash,flying && jumping);
    }

'''+s[s.index('    void LateUpdate()'):]
s=s.replace('        Vector3 focus = new Vector3(p.x,1.16f,followZ);','''        float extra = active == Front ? .27f * Mathf.Clamp01((p.y - groundY)/1.1f) : 0;
        Vector3 focus = new Vector3(p.x,1.16f + extra,followZ);''')
s=s.replace('        // The camera follows horizontal travel only, so jump height remains visible.', '        // Give the high front flip extra headroom without following ordinary jumps.')
p.write_text(s,encoding='utf8')

