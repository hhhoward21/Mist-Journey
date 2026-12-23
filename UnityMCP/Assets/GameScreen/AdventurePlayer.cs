using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.InputSystem;
using UnityEngine.Playables;
using HiddenVillage;

[RequireComponent(typeof(CharacterController))]
public sealed partial class AdventurePlayer : MonoBehaviour
{
    [SerializeField] AdventureHud hud;
    [SerializeField] Camera sceneCamera;
    [SerializeField, Range(.02f,.5f)] float mouseSensitivity = .14f;
    readonly AdventureView view = new AdventureView();
    WingCompanion pet;
    public const string HeroName = "Aaron Walter";
    public bool Flying => pet && pet.gameObject.activeSelf;
    public void ShowWorldCharacters(bool visible)
    {
        foreach (var renderer in facing.GetComponentsInChildren<Renderer>())
            renderer.forceRenderingOff = !visible;
        lightPool.GetComponent<Renderer>().forceRenderingOff = !visible;
        if (Flying) pet.SetVisible(visible);
    }
    public Vector3 ControlledPosition => Flying ? pet.transform.position : transform.position;
    public float Sensitivity { get => mouseSensitivity; set => mouseSensitivity = value; }
    public float ViewYaw => view.Yaw;
    public bool FreePointer => view.FreePointer;
    float targetYaw;
    Vector2 actionForward;
    [SerializeField] float runSpeed = 3.8f;
    [SerializeField] float sprintSpeed = 6.25f;
    [SerializeField] float jumpHeight = 1.05f;
    [SerializeField] float gravity = 19f;

    const string Assets = "Journey/";
    const float StrideLength = 3.4443f;
    const float GlideTravelScale = 1.30f;
    const int Walk = 4, Front = 5, Back = 6, Press = 7, Spin = 8, Glide = 9;
    const int ClipCount = Glide + 1;
    const int Idle = 0, Run = 1, Leap = 2, Bound = 3;
    readonly string[] names = {"Idle", "Run", "Leap", "Bound", "Walk", "ForwardRoll", "BackFlip", "PushUp", "Flair", "Glide"};
    readonly AnimationClipPlayable[] clips = new AnimationClipPlayable[ClipCount];
    readonly float[] durations = new float[ClipCount];
    readonly Dictionary<string,Material> wardrobe = new Dictionary<string,Material>();
    PlayableGraph graph;
    AnimationMixerPlayable mixer;
    CharacterController controller;
    AudioSource movementAudio;
    readonly AudioClip[] footsteps = new AudioClip[4];
    AudioClip rustle, landing;
    int nextStep;
    Transform lightPool;
    Material poolMaterial;
    float vertical, jumpTime, airDuration, idleTime, jumpBuffer;
    Vector2 velocity, launch, cameraFocus, cameraVelocity, lastPosition;
    float stepPhase, bodyYaw, turnRate, bank;
    int lastGait = Idle;
    Transform facing, head;
    public float FacingDegrees => Flying ? pet.Heading : bodyYaw;
    float marks, motionTail;
    bool longJump, jumping;
    public bool SprintEnabled { get; private set; }
    bool jumpOnLanding;
    float actionTime, actionPhase, groundY, blendOut;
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
    }

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        movementAudio = gameObject.AddComponent<AudioSource>();
        movementAudio.playOnAwake = false;
        for (int i = 0; i < footsteps.Length; i++)
            footsteps[i] = Resources.Load<AudioClip>(Assets + "Step" + (i + 1));
        rustle = Resources.Load<AudioClip>(Assets + "Rustle");
        landing = Resources.Load<AudioClip>(Assets + "Landing");
        var tracks = JsonUtility.FromJson<Tracks>(Resources.Load<TextAsset>(Assets+"ActionTravel").text);
        profiles = new TravelProfile[ClipCount];
        profiles[Walk] = tracks.Walk;
        profiles[Front] = tracks.ForwardRoll;
        profiles[Back] = tracks.BackFlip;
        profiles[Glide] = tracks.Glide;
        airDuration = Mathf.Sqrt(8f * jumpHeight / gravity);
        cameraFocus = lastPosition = Planar(transform.position);
        facing = new GameObject("Movement facing").transform;
        facing.SetParent(transform,false);
        var model = Instantiate(Resources.Load<GameObject>(Assets+"JiaHao"), facing, false);
        model.name = HeroName;
        BindSwimmer(model);
        // The lowercase head joint moves with the skeleton. "Head" is a mesh.
        head = Array.Find(model.GetComponentsInChildren<Transform>(true), t => t.name == "head");
        model.transform.localPosition = Vector3.zero;
        // The baked takes face +Z once sampled. The FBX importer's preview pose is rotated.
        var shader = Resources.Load<Shader>(Assets+"Traveller");
        foreach (var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            var slots = renderer.sharedMaterials;
            for (int i=0; i<slots.Length; ++i)
            {
                string key = slots[i].name.Replace("Material_", "");
                if (!wardrobe.TryGetValue(key, out var material))
                {
                    material = new Material(shader) {name = key};
                    material.SetTexture("_BaseMap", Resources.Load<Texture2D>(Assets + key));
                    wardrobe.Add(key,material);
                }
                slots[i] = material;
            }
            renderer.sharedMaterials = slots;
            renderer.updateWhenOffscreen = true;
        }
        if (!model.TryGetComponent<Animator>(out var animator)) animator = model.AddComponent<Animator>();
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        graph = PlayableGraph.Create(HeroName + " locomotion");
        graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        mixer = AnimationMixerPlayable.Create(graph, names.Length);
        var library = Resources.LoadAll<AnimationClip>(Assets+"JiaHao");
        for(int i=0; i<names.Length; i++)
        {
            string suffix = names[i];
            AnimationClip clip = Array.Find(library, a => a.name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)
                                                        && !a.name.StartsWith("__preview__"));
            if (clip == null) throw new InvalidOperationException("Missing JiaHao take " + suffix);
            durations[i] = clip.length;
            clips[i] = AnimationClipPlayable.Create(graph,clip);
            graph.Connect(clips[i],0,mixer,i);
            mixer.SetInputWeight(i, i==Idle ? 1f : 0f);
        }
        AnimationPlayableOutput.Create(graph,"Body",animator).SetSourcePlayable(mixer);
        graph.Play();
        graph.Evaluate(0);
        var pool = GameObject.CreatePrimitive(PrimitiveType.Quad);
        pool.name = "Footlight";
        pool.GetComponent<Collider>().enabled = false;
        Destroy(pool.GetComponent<Collider>());
        lightPool = pool.transform;
        lightPool.localScale = new Vector3(11f,11f,1f);
        lightPool.rotation = Quaternion.Euler(90,0,0);
        poolMaterial = new Material(Resources.Load<Shader>(Assets+"Footlight"));
        pool.GetComponent<Renderer>().sharedMaterial = poolMaterial;
        village = sceneCamera.GetComponent<HiddenVillage.HVWorldStreamer>();
        if (village)
        {
            pool.SetActive(false);
            controller.slopeLimit = 51f;
            controller.radius = .225f;
            controller.enabled = false;
        }
        else controller.Move(Vector3.down * .08f);
        groundY = transform.position.y;
    }

    internal JourneySave Capture(string[] items) => new JourneySave
    {
        village = this.village != null, player = village && villageReady && !Swimming ? safeFooting : transform.position,
        swimming = Swimming,
        facing = bodyYaw, yaw = view.Yaw, pitch = view.Pitch,
        sprint = SprintEnabled, flying = Flying, items = items,
        pet = Flying ? pet.transform.position : Vector3.zero, petFacing = Flying ? pet.Heading : 0
    };

    internal void Restore(JourneySave save)
    {
        // Resolve a loaded position against streamed ground before enabling movement.
        controller.enabled = false;
        if (!village) transform.position = new Vector3(save.player.x, groundY, save.player.z);
        controller.enabled = true;
        if (!Swimming) controller.Move(Vector3.down * .08f);
        groundY = transform.position.y;
        cameraFocus = lastPosition = Planar(transform.position);
        bodyYaw = targetYaw = save.facing;
        facing.localRotation = Quaternion.Euler(0, bodyYaw, 0);
        view.Restore(save.yaw, save.pitch);
        SprintEnabled = save.sprint;
        if (!save.flying || (village && !save.village)) return;
        pet = WingCompanion.Summon();
        pet.Place(save.pet, save.petFacing);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0) return;
        if (village && !villageReady) return;
        waterOrigin = transform.position;
        if (village && !Swimming)
            for (int side = 0; side < 2; side++) previousSole[side] = Sole(side);
        view.Read(hud, mouseSensitivity);
        for (int i = 0; i < placed.Length; i++)
        {
            if (!placed[i] || (residents[i].feet - transform.position).sqrMagnitude > 25 * 25) continue;
            float sway = 1.1f * Mathf.Sin(Time.time * 1.62f + i);
            placed[i].transform.rotation = Quaternion.Euler(0, residents[i].yaw + sway, 0);
        }
        if (hud.InStory || hud.ManagingSaves) return;
        var keys = Keyboard.current;
        bool inMenu = hud.IsPanelOpen;
        if (!inMenu && keys?.pKey.wasPressedThisFrame == true)
        {
            bool wasFlying = Flying;
            if (wasFlying) pet.gameObject.SetActive(false);
            else
            {
                if (active >= 0) EndAction();
                pending = -1;
                jumpOnLanding = jumping = false;
                jumpBuffer = vertical = 0;
                launch = velocity = Vector2.zero;
                targetYaw = bodyYaw;
                turnRate = 0;
                if (!Swimming) controller.Move(Vector3.down * Mathf.Max(0, transform.position.y - groundY + .04f));
                if (!pet) pet = WingCompanion.Summon();
                pet.Launch(transform.position, view.Yaw);
            }
            if (Flying != wasFlying) ButtonFeedback.PlayPet(Flying);
        }
        if (inMenu && active < 0)
        {
            jumpBuffer = 0;
            velocity = Vector2.zero;
            return;
        }

        bool jump = !inMenu && !hud.ClosedThisFrame && keys?.spaceKey.wasPressedThisFrame == true;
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
        if (Flying)
        {
            float climb = (keys?.spaceKey.isPressed == true ? 1 : 0) -
                          (keys?.leftCtrlKey.isPressed == true ? 1 : 0);
            pet.Fly(view.ToWorld(input.normalized), climb, SprintEnabled ? sprintSpeed : runSpeed, village);
            input = Vector2.zero;
            jump = false;
            chosen = -1;
        }
        // When the pet crosses a cell, the parked player may be outside loaded physics.
        if (Flying && village) { if (Swimming) SwimPose(dt, false); else graph.Evaluate(0); return; }
        if (village && (Swimming || EnterWater(false)))
        {
            Swim(dt, input, keys);
            return;
        }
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

        idleTime = Mathf.Repeat(idleTime+dt,durations[Idle]);
        clips[Idle].SetTime(idleTime);
        bool wasGrounded = controller.isGrounded;
        float previousPhase = active >= 0 ? actionPhase : lastGait == Run ? stepPhase : 0;
        if (active >= 0)
        {
            TurnVisual(targetYaw,dt);
            PlayAction(dt);
        }
        else MoveNormally(dt,input,jump);
        graph.Evaluate(0);
        if (village)
        {
            if (!wasGrounded && vertical < -2 && waterOrigin.y > transform.position.y &&
                Time.time - lastImpact >= .47f)
                CheckEntry();
            if (EnterWater(false)) { SwimPose(dt, false); return; }
            RecoverFall();
            if (controller.isGrounded) groundY = transform.position.y;
        }
        if (!Flying && !inMenu) PlayMovement(wasGrounded, previousPhase);
    }

    float lastImpact = -10;
    Vector3 waterOrigin;
    readonly Vector3[] previousSole = new Vector3[2];
    Vector3 Sole(int side) => limbs[side,5].position - Vector3.up * .065f;

    // Find the first shoe to cross the actual water plane in the sampled pose.
    void CheckEntry()
    {
        Vector3 contact = default;
        float earliest = 2;
        for (int side = 0; side < 2; side++)
        {
            Vector3 from = previousSole[side], to = Sole(side);
            if (from.y <= to.y || !WaterAt(to, out float level, out float bed) ||
                from.y < level || to.y > level || level - bed < .015f) continue;
            float t = Mathf.InverseLerp(from.y, to.y, level);
            if (t >= earliest) continue;
            earliest = t;
            contact = Vector3.Lerp(from, to, t);
        }
        if (earliest <= 1) WaterContact(contact, 1, SplashKind.Impact);
    }
    public HVWaterInteraction WaterFX { get; private set; }
    Vector3 WaterVelocity => (transform.position - waterOrigin) / Mathf.Max(.0001f, Time.deltaTime);

    bool WaterContact(Vector3 point, float energy, SplashKind kind)
    {
        if (!village || !WaterAt(point, out float surface, out float bed) ||
            point.y > surface + .08f || surface - bed < .015f) return false;
        if (kind == SplashKind.Impact)
        {
            if (Time.time - lastImpact < .47f) return true;
            lastImpact = Time.time;
            // A fast landing can reach the bed between samples. Use the intersected
            // shin or thigh if the movement fallback supplied the capsule origin.
            if (point == transform.position)
            {
                float best = float.PositiveInfinity;
                for (int side = 0; side < 2; side++)
                {
                    Vector3 foot = Sole(side);
                    if (foot.y > surface || foot.y >= best) continue;
                    best = foot.y;
                    Vector3 knee = limbs[side,4].position;
                    point = knee.y > surface ? Vector3.Lerp(foot, knee, Mathf.InverseLerp(foot.y, knee.y, surface))
                        : Vector3.Lerp(knee, hips.position, Mathf.InverseLerp(knee.y, hips.position.y, surface));
                }
            }
            if (heavySplash) movementAudio.PlayOneShot(heavySplash, .82f);
        }
        else if (kind == SplashKind.Step && wading[0]) PlayWade(energy);
        point.y = surface;
        var move = WaterVelocity;
        if (kind == SplashKind.Impact) move.y = Mathf.Min(move.y, vertical);
        WaterFX.Hit(point, move, energy, kind);
        return true;
    }

    void UpdateWake(Vector3 p)
    {
        var move = WaterVelocity;
        move.y = 0;
        float speed = move.magnitude;
        if (!Flying && speed < 60 && WaterAt(p, out var surface, out var bed) &&
            p.y <= surface + .08f && surface - p.y < 1.53f && surface - bed >= .015f)
        {
            p.y = surface;
            if (speed <= .35f && surface - bed < 1.16f)
                WaterFX.Obstruct(p, facing.right, HVAtmosphere.Active.Water, HVAtmosphere.Active.flow);
            if (Swimming && speed > .35f && neck.position.y > surface - .22f)
                WaterFX.Bow(neck.position, move, surface);
        }
        else move = Vector3.zero;
        WaterFX?.Advance(p, move);
    }

    void PlayMovement(bool wasGrounded, float previous)
    {
        if (!controller.isGrounded)
        {
            if (wasGrounded) movementAudio.PlayOneShot(rustle, .85f);
            return;
        }
        if (!wasGrounded)
        {
            float impact = active == Front || active == Back ? 1f : Mathf.Clamp01(-vertical / 6f);
            if (vertical >= -2 || waterOrigin.y < transform.position.y ||
                !WaterContact(transform.position, 1, SplashKind.Impact))
                movementAudio.PlayOneShot(landing, .35f + .65f * impact);
            return;
        }

        int motion = active >= 0 ? active : lastGait;
        if (motion == Idle) return;
        float phase = active >= 0 ? actionPhase : stepPhase;
        if (phase < previous) phase += 1;
        bool Crossed(float contact) => previous < contact ? phase >= contact : phase >= 1 + contact;

        if (motion == Press || motion == Spin)
        {
            if (Crossed(.12f) || Crossed(.62f)) movementAudio.PlayOneShot(rustle, .38f);
            return;
        }
        float speed = active >= 0 ? Planar(controller.velocity).magnitude : gaitSpeed;
        if (speed < .05f) return;
        if (motion == Glide)
        {
            if (Crossed(.1f) || Crossed(.66f)) movementAudio.PlayOneShot(rustle, .6f);
            return;
        }
        // Heel strikes in the baked Run (20 frames) and Walk (32 frames) cycles.
        if (motion == Run && previous == 0) movementAudio.PlayOneShot(rustle, .44f);
        if ((motion == Run && (Crossed(5f/19) || Crossed(15f/19))) ||
            (motion == Walk && (Crossed(9f/31) || Crossed(25f/31))) ||
            (motion == Front && Crossed(12f/50)))
        {
            float gain = Mathf.Lerp(.4f, 1f, speed / sprintSpeed);
            // The lower ankle belongs to the planted shoe at this sampled gait phase.
            var foot = limbs[0, 5].position.y < limbs[1, 5].position.y ? limbs[0, 5].position : limbs[1, 5].position;
            foot.y = Mathf.Max(transform.position.y, foot.y - .105f);
            if (!WaterContact(foot, SprintEnabled || speed > runSpeed + .5f ? .68f : .35f, SplashKind.Step))
                movementAudio.PlayOneShot(footsteps[nextStep], gain);
            nextStep = (nextStep + 1) % footsteps.Length;
        }
    }

    void BeginAction(int index)
    {
        active = index;
        // The direction of a travelling move is chosen once. A player can look
        // around midway through a flip, a walk or the moonwalk without steering it.
        actionForward = view.ToWorld(Vector2.up);
        targetYaw = (index == Press || index == Spin) ? bodyYaw : view.Yaw;
        actionTime = actionPhase = jumpBuffer = vertical = 0;
        velocity = Vector2.zero;
        lastGait = Idle;
        groundY = transform.position.y;
        blendOut = 0;
        for (int i=0;i<ClipCount;i++) initialWeights[i] = mixer.GetInputWeight(i);
        hud.ShowAction(active-Walk);
    }

    void EndAction()
    {
        blendOut = active == Press || active == Spin ? .32f : .15f;
        active = -1;
        if (!controller.isGrounded)
        {
            longJump = false;
            jumpTime = .6f * airDuration;
        }
        vertical = 0;
        velocity = Vector2.zero;
        hud.ShowAction(-1);
    }

    void PlayAction(float dt)
    {
        int index = active;
        bool low = index == Press || index == Spin;
        float enter = low ? .34f : index == Back ? .17f : .1f;
        // For ground exercises, get into position before running the complete cycles.
        float lead = low ? enter : 0;
        // Blend into the first repetition only. Keep the phase bounded even
        // during long sessions, and include the distance across every wrap.
        float advance = Mathf.Max(0,dt-Mathf.Max(0,lead-actionTime));
        actionTime = Mathf.Min(actionTime+dt,enter);
        float next = actionPhase + advance/durations[index];
        TravelProfile track = profiles[index];
        float dz = track == null ? 0 : track.Travel(next)-track.Travel(actionPhase);
        // Extend each backward glide without changing the footwork tempo.
        if (index == Glide) dz *= GlideTravelScale;
        actionPhase = Mathf.Repeat(next,1);
        float height = track == null ? 0 : track.Height(actionPhase);
        float dy = height > 0 ? groundY + height - transform.position.y : Mathf.Min(-.04f, groundY-transform.position.y-.04f);
        MoveBody(new Vector3(actionForward.x*dz,dy,actionForward.y*dz), height > 0);
        // Begin the press-up at the top of the arms, not with the face at the floor.
        float offset = index == Press ? .5f : 0;
        float sample = Mathf.Repeat(actionPhase+offset,1f);
        clips[index].SetTime(durations[index]*sample);
        float w = Mathf.SmoothStep(0,1,Mathf.Clamp01(actionTime/enter));
        for (int i=0;i<ClipCount;i++)
            mixer.SetInputWeight(i, Mathf.Lerp(initialWeights[i],i==index ? 1 : 0,w));
    }

    static Vector2 Planar(Vector3 p) => new Vector2(p.x,p.z);

    void TurnVisual(float angle, float dt, float speed = 0)
    {
        bodyYaw = Mathf.SmoothDampAngle(bodyYaw, angle, ref turnRate, .095f, 780f, dt);
        float lean = Mathf.Clamp(-turnRate * .015f, -8f, 8f) * Mathf.Clamp01(speed / runSpeed);
        bank = Mathf.Lerp(bank, lean, 1 - Mathf.Exp(-14 * dt));
        facing.localRotation = Quaternion.Euler(0, bodyYaw, bank);
    }

    float gaitSpeed;

    void MoveNormally(float dt, Vector2 input, bool jump)
    {
        bool running = input.sqrMagnitude > 0;
        Vector2 desired = view.ToWorld(input.normalized) * (SprintEnabled ? sprintSpeed : runSpeed);
        // The camera defines the controls. Face the direction of travel in all
        // four quadrants, retaining the takeoff heading during a jump.
        if (!jumping && running)
            targetYaw = Mathf.Atan2(desired.x,desired.y) * Mathf.Rad2Deg;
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
                if (input.sqrMagnitude == 0) targetYaw = view.Yaw;
                launch = desired.sqrMagnitude > 0 ? desired : view.ToWorld(new Vector2(0,.30f/airDuration));
            }
        }

        // Ease out of the old stride before accelerating into a sharp reversal.
        if (running && !jumping)
        {
            float turn = Mathf.Abs(Mathf.DeltaAngle(bodyYaw, targetYaw));
            desired *= Mathf.Lerp(1f, .18f, Mathf.InverseLerp(50f, 150f, turn));
        }
        velocity = jumping ? launch : Vector2.MoveTowards(velocity,desired,36f*dt);
        Vector2 step = velocity * (jumping ? Mathf.Min(dt,Mathf.Max(0,airDuration-jumpTime)) : dt);
        int speed = village ? HiddenVillage.HVPreviewScope.TravelSpeed : 1;
        step *= speed;
        float dy = (vertical-.5f*gravity*dt)*dt;
        vertical -= dt*gravity;
        Vector2 before = Planar(transform.position);
        var flags = MoveBody(new Vector3(step.x,dy,step.y), jumping);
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

        float travel = Vector2.Distance(before, Planar(transform.position));
        gaitSpeed = travel / dt;
        TurnVisual(targetYaw, dt, flying ? 0 : gaitSpeed);
        int action = Idle;
        if (flying) action = longJump ? Bound : Leap;
        else if (travel > .05f * dt)
        {
            action = Run;
            if (lastGait != Run) stepPhase = 0;
            // Keep the same stride through turns, advancing only by actual travel.
            stepPhase = Mathf.Repeat(stepPhase + travel/(StrideLength*speed),1);
            clips[Run].SetTime(stepPhase*durations[Run]);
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
    }

    Quaternion lastView = Quaternion.Euler(13.35f,0,0);
    void OnDisable() => view.Release();
    void OnApplicationFocus(bool focused) { if (!focused) view.Release(); }
    void OnApplicationPause(bool paused) { if (paused) view.Release(); }

    void LateUpdate()
    {
        if (hud.InStory || (village && !villageReady)) return;
        var p = transform.position;
        if (village) UpdateWake(p);
        Vector2 ground = Planar(p);
        cameraFocus = Vector2.SmoothDamp(cameraFocus,ground,ref cameraVelocity,.16f);
        // Follow the resolved height in midair too. groundY is the takeoff reference for actions.
        if (village) cameraHeight = Mathf.Lerp(cameraHeight, p.y, 1 - Mathf.Exp(-18f * Time.deltaTime));
        float extra = !village && active == Front ? .27f * Mathf.Clamp01((p.y - groundY)/1.1f) : 0;
        Vector3 focus = new Vector3(cameraFocus.x,1.16f + extra + cameraHeight,cameraFocus.y);
        Vector3 headCenter = head ? head.position + head.up * .05f : p + Vector3.up * 1.56f;
        view.Place(sceneCamera.transform, focus, p.y - cameraHeight, p, headCenter, cameraHeight);
        if (Swimming && !Flying && WaterDepth > .1f)
        {
            var cam = sceneCamera.transform;
            var target = p + Vector3.up;
            Vector3 eye = cam.position;
            eye.y = Mathf.Min(eye.y, waterLevel - .18f);
            cam.position = Vector3.Lerp(eye, target, .23f);
            cam.rotation = Quaternion.LookRotation(target - cam.position);
        }
        if (pet) pet.Follow(sceneCamera.transform, p);
        if (village)
        {
            KeepCameraClear();
            if (!Swimming && view.Pitch < view.OrbitPitch)
                sceneCamera.transform.Rotate(view.Pitch - view.OrbitPitch, 0, 0);
            return;
        }
        // Subtle ground detail makes an orbit legible even on the empty stage.
        if (Quaternion.Angle(lastView,sceneCamera.transform.rotation) > .015f) motionTail=.55f;
        lastView = sceneCamera.transform.rotation;
        lightPool.position = new Vector3(p.x,0,p.z);
        poolMaterial.SetFloat("_Lift",Mathf.Clamp01(p.y/jumpHeight));
        if ((ground-lastPosition).sqrMagnitude > 1e-10f) motionTail=.55f;
        lastPosition=ground;
        motionTail=Mathf.Max(0,motionTail-Time.deltaTime);
        marks=Mathf.MoveTowards(marks,motionTail>0 ? 1f : 0f,Time.deltaTime*(motionTail>0 ? 4f : 1.6f));
        poolMaterial.SetFloat("_Motion",marks);
        poolMaterial.SetVector("_Travel",new Vector4(Mathf.Repeat(p.x,2f),Mathf.Repeat(p.z,2f),0,0));
    }

    void OnDestroy()
    {
        WaterFX?.Dispose();
        if(graph.IsValid()) graph.Destroy();
        if (pet) Destroy(pet.gameObject);
        if(lightPool) Destroy(lightPool.gameObject);
        if(poolMaterial) Destroy(poolMaterial);
        foreach (var material in wardrobe.Values) Destroy(material);
    }
}

