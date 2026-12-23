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
    [SerializeField] float runSpeed = 3.8f;
    [SerializeField] float sprintSpeed = 6.25f;
    [SerializeField] float jumpHeight = 1.05f;
    [SerializeField] float gravity = 19f;

    const string Assets = "Journey/";
    const float StrideLength = 3.4443f;
    const int Walk = 4, Front = 5, Back = 6, Press = 7, Spin = 8, Glide = 9, ClipCount = 10;
    const int Idle = 0, Run = 1, Leap = 2, Bound = 3;
    readonly string[] names = {"Idle", "Run", "Leap", "Bound", "Walk", "ForwardRoll", "BackFlip", "PushUp", "Flair", "Glide"};
    readonly AnimationClipPlayable[] clips = new AnimationClipPlayable[ClipCount];
    readonly float[] durations = new float[ClipCount];
    readonly Dictionary<string,Material> wardrobe = new Dictionary<string,Material>();
    PlayableGraph graph;
    AnimationMixerPlayable mixer;
    CharacterController controller;
    Transform lightPool;
    Material poolMaterial;
    float vertical, jumpTime, airDuration, speed, distance, idleTime, jumpBuffer;
    float followZ, followVelocity, marks, motionTail, lastZ;
    bool longJump, jumping;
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
        followZ = transform.position.z;
        var model = Instantiate(Resources.Load<GameObject>(Assets+"JiaHao"), transform, false);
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
        lightPool.localScale = new Vector3(2.75f,11f,1f);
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
        bool startRun = keys?.wKey.wasPressedThisFrame == true || hud.RunHeld || hud.SprintHeld;
        if (escape && !hud.ClosedThisFrame) pending = -1;

        // A flip must finish its landing. Other gestures can yield to the movement controls.
        if (active >= 0 && active != Front && active != Back &&
            (pending >= 0 || startRun || jump || (escape && !hud.ClosedThisFrame)))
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
        if (!flying) distance = Mathf.Repeat(distance+(transform.position.z-before),StrideLength);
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

    void LateUpdate()
    {
        var p = transform.position;
        followZ = Mathf.SmoothDamp(followZ,p.z,ref followVelocity,.16f);
        // Give the high front flip extra headroom without following ordinary jumps.
        float extra = active == Front ? .27f * Mathf.Clamp01((p.y - groundY)/1.1f) : 0;
        Vector3 focus = new Vector3(p.x,1.16f + extra,followZ);
        sceneCamera.transform.position = focus + new Vector3(1.52f,1.32f,-5.35f);
        sceneCamera.transform.LookAt(focus);
        lightPool.position = new Vector3(p.x,0,p.z);
        poolMaterial.SetFloat("_Lift",Mathf.Clamp01(p.y/jumpHeight));
        if (Mathf.Abs(p.z-lastZ) > .00001f) motionTail=.55f;
        lastZ=p.z;
        motionTail=Mathf.Max(0,motionTail-Time.deltaTime);
        marks=Mathf.MoveTowards(marks,motionTail>0 ? 1f : 0f,Time.deltaTime*(motionTail>0 ? 4f : 1.6f));
        poolMaterial.SetFloat("_Motion",marks);
        poolMaterial.SetFloat("_Travel",Mathf.Repeat(p.z,2f)/1.375f);
    }

    void OnDestroy()
    {
        if(graph.IsValid()) graph.Destroy();
        if(lightPool) Destroy(lightPool.gameObject);
        if(poolMaterial) Destroy(poolMaterial);
        foreach (var material in wardrobe.Values) Destroy(material);
    }
}

