using System;
using HiddenVillage;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Playables;

public sealed partial class AdventurePlayer
{
    const float FloatDepth = 1.28f;
    public bool Swimming { get; private set; }
    public float WaterDepth => Mathf.Max(0, waterLevel - transform.position.y - 1.55f);
    float waterLevel, swimDepth, swimPhase;
    readonly bool[] limbAboveWater = new bool[4];
    Vector3 swimVelocity, bankTarget;
    bool climbingBank;
    Transform hips, neck;
    readonly Transform[,] limbs = new Transform[2, 6];

    void BindSwimmer(GameObject model)
    {
        var bones = model.GetComponentsInChildren<Transform>(true);
        Transform Bone(string id) => Array.Find(bones, t => t.name == id);
        hips = Bone("hips");
        neck = Bone("neck");
        string[] names = { "upper_arm", "lower_arm", "hand", "upper_leg", "lower_leg", "foot" };
        for (int side = 0; side < 2; side++)
            for (int j = 0; j < names.Length; j++)
                limbs[side, j] = Bone(names[j] + (side == 0 ? ".L" : ".R"));
    }

    static bool WaterAt(Vector3 point, out float surface, out float bed)
    {
        var volume = HVAtmosphere.Active ? HVAtmosphere.Active.Water : null;
        surface = bed = 0;
        return volume != null && volume.SampleWaterInteraction(point, out surface, out bed) && point.y >= bed - .12f;
    }

    bool EnterWater(bool loading)
    {
        var p = transform.position;
        if (!WaterAt(p, out var level, out var bed) || level - bed < (loading ? 1.03f : 1.16f) || level - p.y < .66f) return false;
        if (active >= 0) EndAction();
        pending = -1;
        if (!loading && vertical < -3 && waterOrigin.y > level) WaterContact(p, 1, SplashKind.Impact);
        Array.Clear(limbAboveWater, 0, limbAboveWater.Length);
        jumping = longJump = jumpOnLanding = false;
        jumpBuffer = jumpTime = vertical = 0;
        launch = velocity = Vector2.zero;
        Swimming = true;
        climbingBank = false;
        waterLevel = level;
        swimDepth = loading ? Mathf.Max(FloatDepth, level - p.y) : FloatDepth;
        swimVelocity = loading ? Vector3.zero : Vector3.down * 3.4f;
        return true;
    }

    // Probe the landing, not the vertical face of the bank. The capsule must still clear the lip.
    bool ShoreLanding(Vector3 pos, Vector3 forward, out Vector3 target)
    {
        target = Vector3.zero;
        if (forward.sqrMagnitude < .001f || waterLevel - pos.y > 1.65f) return false;
        float r = controller.radius - controller.skinWidth;
        for (int j = 0; j < 2; j++)
        {
            var top = pos + forward * (.43f + j * .32f);
            top.y = waterLevel + .56f;
            if (!Physics.Raycast(top, Vector3.down, out var bank, 1.58f, VillageMask, QueryTriggerInteraction.Ignore)
                || bank.point.y > waterLevel + .55f || bank.normal.y < Mathf.Cos(controller.slopeLimit * Mathf.Deg2Rad)) continue;
            var landing = bank.point + Vector3.up * .055f;
            if (Physics.CheckCapsule(landing + Vector3.up * controller.radius,
                landing + Vector3.up * (controller.height - controller.radius), r, VillageMask, QueryTriggerInteraction.Ignore)) continue;
            // Do not lift the swimmer through an overhead bridge or underneath a continuous deck.
            if (Physics.Raycast(pos + Vector3.up * 3.6f, Vector3.down, 2.7f, VillageMask, QueryTriggerInteraction.Ignore)) continue;
            target = bank.point;
            return true;
        }
        return false;
    }

    void Swim(float dt, Vector2 input, Keyboard keys)
    {
        float climb = (keys?.spaceKey.isPressed == true ? 1 : 0) -
                      (keys?.leftCtrlKey.isPressed == true ? 1 : 0);
        var direction = view.ToWorld(input.normalized);
        float speed = SprintEnabled ? 9f : 5f;
        if (direction.sqrMagnitude > 0) targetYaw = Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg;
        TurnVisual(targetYaw, dt, speed * input.magnitude);
        var forward = new Vector3(direction.x, 0, direction.y);
        int count = Mathf.Max(1, Mathf.CeilToInt(dt * speed / .22f));
        float tick = dt / count;
        for (int i = 0; i < count; i++)
        {
            var pos = transform.position;
            var gap = bankTarget - pos;
            if (climbingBank && (Vector3.Dot(gap, forward) < -.10f || forward.sqrMagnitude < .01f)) climbingBank = false;
            if (!climbingBank) climbingBank = ShoreLanding(pos, forward, out bankTarget);
            bool landing = climbingBank;
            float bank = bankTarget.y;
            // Approach the edge slowly until the feet clear it, without swimming under a floating deck.
            float approach = landing ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.25f, -.04f, pos.y - bank)) : 1;
            var desired = forward * (speed * approach);
            var next = pos + desired * tick;
            bool wet = WaterAt(next, out var level, out var bed) && level - bed >= 1.03f && Mathf.Abs(level - waterLevel) <= .55f;
            if (!wet && !WaterAt(pos, out level, out bed))
            {
                if (!landing) { Swimming = false; vertical = -2; return; }
                level = waterLevel;
                bed = pos.y - .05f;
            }
            waterLevel = level;
            float maxDepth = Mathf.Max(.85f, level - bed - .06f);
            swimDepth = Mathf.Min(maxDepth, Mathf.Max(FloatDepth, swimDepth - climb * 3.8f * tick));
            float depth = landing ? Mathf.Min(swimDepth, level - bank - .08f) : swimDepth;
            desired.y = Mathf.Clamp((level - depth - pos.y) * 8f, -4.2f, 4.2f);
            swimVelocity = Vector3.Lerp(swimVelocity, desired, 1 - Mathf.Exp(-12f * tick));
            if (landing) swimVelocity -= forward * Mathf.Max(0, Vector3.Dot(swimVelocity, forward) - speed * approach);
            Vector3 step = swimVelocity * tick;
            step.y = Mathf.Max(step.y, Mathf.Min(0, bed + .04f - pos.y));
            step = village.BufferTravel(pos, step);
            if (!wet && !landing) step = SlideEdge(pos, step, false);
            var flags = controller.Move(step);
            var feet = transform.position;
            if ((!wet || landing) && feet.y >= level - 1.02f &&
                Physics.Raycast(feet + Vector3.up * .08f, Vector3.down, out var ground, .28f, VillageMask, QueryTriggerInteraction.Ignore)
                && ground.point.y >= level - 1.02f)
            {
                controller.Move(Vector3.down * .22f);
                Swimming = false;
                vertical = -2;
                velocity = Planar(swimVelocity);
                if (controller.isGrounded) safeFooting = transform.position;
                return;
            }
            if ((flags & (CollisionFlags.Above | CollisionFlags.Below)) != 0) swimVelocity.y = 0;
        }
        SwimPose(dt, direction.sqrMagnitude > 0);
    }

    // Start each stroke from the rig's idle pose. Aim both links of each limb
    // in world space so the imported local bone axes do not change the stroke.
    void SwimPose(float dt, bool moving)
    {
        for (int i = 0; i < ClipCount; i++) mixer.SetInputWeight(i, i == Idle ? 1 : 0);
        idleTime = Mathf.Repeat(idleTime + dt, durations[Idle]);
        clips[Idle].SetTime(idleTime);
        graph.Evaluate(0);
        swimPhase += dt * (moving ? 5.1f : 2.7f);
        float tilt = (moving ? 68 : 9) + Mathf.Clamp01(WaterDepth * 2) * (moving ? 8 : 12);
        // Raise the pelvis for a prone surface stroke without changing the capsule or dive depth.
        if (moving) hips.position += Vector3.up * Mathf.Min(.34f, waterLevel - .12f - hips.position.y);
        hips.rotation = Quaternion.AngleAxis(tilt, facing.right) * hips.rotation;
        neck.rotation = Quaternion.AngleAxis(-tilt * .60f, facing.right) * neck.rotation;
        void Aim(int side, int joint, Vector3 direction)
        {
            var bone = limbs[side, joint];
            var link = limbs[side, joint + 1].position - bone.position;
            bone.rotation = Quaternion.FromToRotation(link, facing.TransformDirection(direction)) * bone.rotation;
        }
        for (int side = 0; side < 2; side++)
        {
            float sign = side == 0 ? -1 : 1;
            float pull = sign * Mathf.Sin(swimPhase), reach = sign * Mathf.Cos(swimPhase);
            float kick = sign * Mathf.Sin(swimPhase * 2);
            float lift = moving ? .48f * pull - .14f : -.38f;
            Aim(side, 0, new Vector3(sign * (.52f + .20f * pull), lift, .12f + .82f * reach));
            Aim(side, 1, new Vector3(-sign * .22f, lift - .12f, .55f + .52f * reach));
            float back = tilt * Mathf.Deg2Rad;
            Aim(side, 3, new Vector3(sign * .13f, moving ? -.06f + .39f * kick : -Mathf.Cos(back), -Mathf.Sin(back)));
            Aim(side, 4, new Vector3(sign * .12f, moving ? .18f + .47f * kick : -Mathf.Cos(back), -.37f - Mathf.Sin(back)));
            for (int k = 0; k < 2; k++)
            {
                int index = side * 2 + k;
                var joint = limbs[side, k == 0 ? 2 : 5].position;
                bool above = joint.y > waterLevel + .025f;
                if (moving && !above && limbAboveWater[index] && joint.y >= waterLevel - .28f)
                    WaterContact(joint, .45f, SplashKind.Stroke);
                limbAboveWater[index] = moving && above;
            }
        }
    }
}
