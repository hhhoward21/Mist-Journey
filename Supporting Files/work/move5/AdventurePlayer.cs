using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.InputSystem;
using UnityEngine.Playables;

[RequireComponent(typeof(CharacterController))]
public sealed class AdventurePlayer : MonoBehaviour
{
    [SerializeField] AdventureHud hud;
    [SerializeField] Camera sceneCamera;
    [SerializeField, Range(.02f,.5f)] float mouseSensitivity = .14f;
    readonly AdventureView view = new AdventureView();
    public float ViewYaw => view.Yaw;
    public bool FreePointer => view.FreePointer;
    float targetYaw;
    Vector2 actionForward;
    [SerializeField] float walkSpeed = 1.45f;
    [SerializeField] float runSpeed = 3.8f;
    [SerializeField] float sprintSpeed = 6.25f;
    [SerializeField] float jumpHeight = 1.05f;
    [SerializeField] float gravity = 19f;

    const string Assets = "Journey/";
    const float StrideLength = 3.4443f;
    const int Walk = 4, Front = 5, Back = 6, Press = 7, Spin = 8, Glide = 9;
    const int Left = 10, Right = 11, Retreat = 12, ClipCount = 13;
    const float SideStride = .8f;
    const int Idle = 0, Run = 1, Leap = 2, Bound = 3;
    readonly string[] names = {"Idle", "Run", "Leap", "Bound", "Walk", "ForwardRoll", "BackFlip", "PushUp", "Flair", "Glide",
                               "SideLeft", "SideRight", "Walk"};
    readonly AnimationClipPlayable[] clips = new AnimationClipPlayable[ClipCount];
    readonly float[] durations = new float[ClipCount];
    readonly Dictionary<string,Material> wardrobe = new Dictionary<string,Material>();
    PlayableGraph graph;
    AnimationMixerPlayable mixer;
    CharacterController controller;
    Transform lightPool;
    Material poolMaterial;
    float vertical, jumpTime, airDuration, idleTime, jumpBuffer;
    Vector2 velocity, launch, cameraFocus, cameraVelocity, lastPosition;
    float stepPhase, bodyYaw;
    int lastGait = Idle;
    Transform facing;
    public float FacingDegrees => bodyYaw;
    float marks, motionTail;
    bool longJump, jumping;
    float actionTime, actionDuration, cycles, groundY, blendOut;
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
        model.name = "家豪";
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
        graph = PlayableGraph.Create("JiaHao locomotion");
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
        controller.Move(Vector3.down * .08f);
        groundY = transform.position.y;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0) return;
        view.Read(hud, active >= 0, mouseSensitivity);
        var keys = Keyboard.current;
        bool jump = hud.ConsumeJumpPress() || keys?.spaceKey.wasPressedThisFrame == true;
        if (hud.IsPanelOpen)
        {
            jumpBuffer = 0;
            velocity = Vector2.zero;
            hud.SetMotion(false,false,false);
            return;
        }

        int chosen = hud.ConsumeAction();
        if (chosen >= 0) pending = Walk + chosen;
        bool forward = hud.RunHeld || hud.SprintHeld || keys?.wKey.isPressed == true;
        bool left = hud.LeftHeld || keys?.aKey.isPressed == true;
        bool right = hud.RightHeld || keys?.dKey.isPressed == true;
        bool back = hud.BackHeld || keys?.sKey.isPressed == true;
        Vector2 input = new Vector2((right?1:0) - (left?1:0), (forward?1:0) - (back?1:0));
        bool dash = input.y > 0 && (hud.SprintHeld || Mouse.current?.rightButton.isPressed == true);
        bool escape = keys?.escapeKey.wasPressedThisFrame == true;
        bool startMove = hud.RunHeld || hud.SprintHeld || hud.LeftHeld || hud.RightHeld || hud.BackHeld ||
                         keys?.wKey.wasPressedThisFrame == true || keys?.sKey.wasPressedThisFrame == true ||
                         keys?.aKey.wasPressedThisFrame == true || keys?.dKey.wasPressedThisFrame == true;
        if (escape && !hud.ClosedThisFrame) pending = -1;

        // A flip must finish its landing. Other gestures can yield to the movement controls.
        if (active >= 0 && active != Front && active != Back &&
            (pending >= 0 || startMove || jump || (escape && !hud.ClosedThisFrame)))
            EndAction();

        if (pending >= 0 && active < 0 && !jumping && controller.isGrounded)
        {
            BeginAction(pending);
            pending = -1;
        }

        idleTime = Mathf.Repeat(idleTime+dt,durations[Idle]);
        clips[Idle].SetTime(idleTime);
        if (active >= 0)
        {
            TurnVisual(targetYaw,dt);
            PlayAction(dt);
        }
        else MoveNormally(dt,input,dash,jump);
        graph.Evaluate(0);
    }

    void BeginAction(int index)
    {
        active = index;
        // The direction of a travelling move is chosen once. A player can look
        // around midway through a flip, a walk or the moonwalk without steering it.
        actionForward = view.ToWorld(Vector2.up);
        targetYaw = (index == Press || index == Spin) ? bodyYaw : view.Yaw;
        cycles = index == Walk || index == Press ? 2 : index == Glide || index == Spin ? 3 : 1;
        actionTime = jumpBuffer = vertical = 0;
        velocity = Vector2.zero;
        lastGait = Idle;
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
        controller.Move(new Vector3(actionForward.x*dz,dy,actionForward.y*dz));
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

    static Vector2 Planar(Vector3 p) => new Vector2(p.x,p.z);

    void TurnVisual(float angle,float dt)
    {
        bodyYaw = Mathf.MoveTowardsAngle(bodyYaw,angle,720*dt);
        facing.localRotation = Quaternion.Euler(0,bodyYaw,0);
    }

    void MoveNormally(float dt, Vector2 input, bool dash, bool jump)
    {
        bool running = input.y > 0;
        float rate = running ? (dash ? sprintSpeed : runSpeed) : walkSpeed;
        Vector2 desired = view.ToWorld(input.normalized) * rate;
        if (!jumping && input.sqrMagnitude > 0)
        {
            // Do not turn 180 degrees to walk backwards. The reversed walk
            // and the two sidestep clips already face the right way.
            float offset = input.y == 0 ? 0 : Mathf.Atan(input.x / input.y)*Mathf.Rad2Deg;
            targetYaw = view.Yaw + offset;
        }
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

        TurnVisual(targetYaw,dt);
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

    Quaternion lastView = Quaternion.Euler(13.35f,0,0);
    void OnDisable() => view.Release();
    void OnApplicationFocus(bool focused) { if (!focused) view.Release(); }
    void OnApplicationPause(bool paused) { if (paused) view.Release(); }

    void LateUpdate()
    {
        var p = transform.position;
        Vector2 ground = Planar(p);
        cameraFocus = Vector2.SmoothDamp(cameraFocus,ground,ref cameraVelocity,.16f);
        // Give the high front flip extra headroom without following ordinary jumps.
        float extra = active == Front ? .27f * Mathf.Clamp01((p.y - groundY)/1.1f) : 0;
        Vector3 focus = new Vector3(cameraFocus.x,1.16f + extra,cameraFocus.y);
        view.Place(sceneCamera.transform,focus);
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
        if(graph.IsValid()) graph.Destroy();
        if(lightPool) Destroy(lightPool.gameObject);
        if(poolMaterial) Destroy(poolMaterial);
        foreach (var material in wardrobe.Values) Destroy(material);
    }
}

