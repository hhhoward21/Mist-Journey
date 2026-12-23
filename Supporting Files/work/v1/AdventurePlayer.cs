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
    const float StrideLength = 3.44f;
    const int Idle = 0, Run = 1, Leap = 2, Bound = 3;
    readonly string[] names = {"Idle", "Run", "Leap", "Bound"};
    readonly AnimationClipPlayable[] clips = new AnimationClipPlayable[4];
    readonly float[] durations = new float[4];
    readonly Dictionary<string,Material> wardrobe = new Dictionary<string,Material>();
    PlayableGraph graph;
    AnimationMixerPlayable mixer;
    CharacterController controller;
    Transform lightPool;
    Material poolMaterial;
    float vertical, jumpTime, airDuration, speed, distance, idleTime, jumpBuffer;
    float followZ, followVelocity;
    bool longJump;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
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
        lightPool.localScale = Vector3.one * 2.75f;
        lightPool.rotation = Quaternion.Euler(90,0,0);
        poolMaterial = new Material(Resources.Load<Shader>(Assets+"Footlight"));
        pool.GetComponent<Renderer>().sharedMaterial = poolMaterial;
        controller.Move(Vector3.down * .08f);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        var keys = Keyboard.current;
        bool allowed = !hud.IsPanelOpen;
        bool jog = allowed && (hud.RunHeld || hud.SprintHeld || keys?.wKey.isPressed == true);
        bool dash = jog && (hud.SprintHeld || Mouse.current?.rightButton.isPressed == true);
        bool jump = hud.ConsumeJumpPress() || keys?.spaceKey.wasPressedThisFrame == true;
        jumpBuffer = !allowed ? 0 : jump ? .105f : Mathf.Max(0,jumpBuffer-dt);
        if (controller.isGrounded && vertical <= 0)
        {
            vertical = -2;
            if (jumpBuffer > 0)
            {
                vertical = Mathf.Sqrt(2f * gravity * jumpHeight);
                jumpTime = jumpBuffer = 0;
                longJump = jog;
            }
        }
        speed = !allowed ? 0 : Mathf.MoveTowards(speed, jog ? (dash ? sprintSpeed : runSpeed) : 0f, 42*dt);
        float dz = dt * speed;
        float dy = (vertical - .5f*gravity*dt)*dt;
        vertical -= dt * gravity;
        var flags = controller.Move(new Vector3(0,dy,dz));
        if ((flags & CollisionFlags.Above) != 0) vertical = Mathf.Min(0,vertical);
        bool flying = !controller.isGrounded;
        jumpTime += dt;
        distance = Mathf.Repeat(distance+dz,StrideLength);
        idleTime = Mathf.Repeat(idleTime+dt,durations[Idle]);
        clips[Idle].SetTime(idleTime);
        clips[Run].SetTime(distance/StrideLength*durations[Run]);
        float phase = Mathf.Clamp01(jumpTime/airDuration);
        clips[Leap].SetTime(phase*durations[Leap]);
        clips[Bound].SetTime(phase*durations[Bound]);
        int action = flying ? (longJump ? Bound : Leap) : speed > .08f ? Run : Idle;
        float blend = 1f-Mathf.Exp(-dt*(flying ? 32 : 19));
        for (int i=0;i<clips.Length;i++)
            mixer.SetInputWeight(i,Mathf.Lerp(mixer.GetInputWeight(i),i==action ? 1 : 0,blend));
        graph.Evaluate(0);
        hud.SetMotion(jog && !dash,dash,flying);
    }

    void LateUpdate()
    {
        var p = transform.position;
        followZ = Mathf.SmoothDamp(followZ,p.z,ref followVelocity,.16f);
        // The camera follows horizontal travel only, so jump height remains visible.
        Vector3 focus = new Vector3(p.x,1.16f,followZ);
        sceneCamera.transform.position = focus + new Vector3(1.52f,1.32f,-5.35f);
        sceneCamera.transform.LookAt(focus);
        lightPool.position = new Vector3(p.x,0,p.z);
        poolMaterial.SetFloat("_Lift",Mathf.Clamp01(p.y/jumpHeight));
        poolMaterial.SetFloat("_Motion",speed/sprintSpeed);
        poolMaterial.SetFloat("_Travel",Mathf.Repeat(p.z,2.75f)/1.375f);
    }

    void OnDestroy()
    {
        if(graph.IsValid()) graph.Destroy();
        if(lightPool) Destroy(lightPool.gameObject);
        if(poolMaterial) Destroy(poolMaterial);
        foreach (var material in wardrobe.Values) Destroy(material);
    }
}

