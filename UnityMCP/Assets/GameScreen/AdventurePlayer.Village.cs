using System;
using System.Collections;
using System.IO;
using HiddenVillage;
using UnityEngine;
using UnityEngine.Playables;

public sealed partial class AdventurePlayer
{
    const int VillageMask = (1 << 8) | (1 << 9) | (1 << 10);
    const int Trunks = 1 << 10;
    HVWorldStreamer village;
    bool villageReady;
    internal bool HasVillage => village != null;
    internal bool VillageReady => villageReady;
    // Centre of the main lake bridge, facing the village along the deck.
    internal Vector3 VillageEntrance { get; private set; } = new Vector3(-418.2f, .24f, 620f);

    bool FindFloor(Vector3 near, out Vector3 floor)
    {
        floor = near;
        // The old black stage had no heights. Only use the actual colliders loaded here.
        if (!Physics.Raycast(near + Vector3.up * 1.25f, Vector3.down, out var hit, 6.25f,
            VillageMask, QueryTriggerInteraction.Ignore) || hit.normal.y < .68f) return false;
        // Mesh overlap alone cannot detect a capsule fully inside a thick trunk.
        if (hit.collider.gameObject.layer == 10 ||
            Physics.Raycast(hit.point + Vector3.up * 24f, Vector3.down, 23.95f, Trunks, QueryTriggerInteraction.Ignore))
            return false;
        var feet = hit.point + Vector3.up * .055f;
        if (Physics.CheckCapsule(feet + Vector3.up * controller.radius,
            feet + Vector3.up * (controller.height - controller.radius), controller.radius,
            VillageMask, QueryTriggerInteraction.Ignore)) return false;
        floor = hit.point;
        return true;
    }

    bool FindArrival(Vector3 target, Quaternion viewRotation, out Vector3 floor, bool dry = false)
    {
        bool Landing(Vector3 at, out Vector3 point) => FindFloor(at, out point) &&
            (!dry || Mathf.Abs(point.y - target.y) <= 1.25f &&
            (!WaterAt(point, out float level, out _) || level <= point.y + .02f));
        if (Landing(target, out floor)) return true;
        // Keep the original location whenever possible. Old saves can be
        // inside a trunk, so test clear ground in widening rings first.
        var back = viewRotation * Vector3.back;
        for (int ring = 1; ring <= 12; ring++)
        {
            for (int i = 0; i < 16; i++)
            {
                var offset = Quaternion.Euler(0, i * 22.5f, 0) * Vector3.forward * (ring * .5f);
                if (!Landing(target + offset, out floor) || Mathf.Abs(floor.y - target.y) > 1.25f) continue;
                var pivot = floor + Vector3.up * 1.34f;
                if (Physics.CheckSphere(floor + Vector3.up, .9f, Trunks, QueryTriggerInteraction.Ignore) ||
                    Physics.SphereCast(pivot, .18f, back, out _, 5.72f, Trunks, QueryTriggerInteraction.Ignore)) continue;
                return true;
            }
        }
        return false;
    }

    internal IEnumerator EnterVillage(JourneySave save, Action<string> show)
    {
        var path = HVWorldStreamer.WorldPath();
        if (string.IsNullOrEmpty(path) || !Directory.Exists(path))
        {
            Debug.LogError("Hidden Village data missing. Check HV_Assembled or HV_BUNDLE_PATH.");
            yield break;
        }
        village.GameplayAnchor = () => ControlledPosition;
        bool resume = save != null && save.village;
        village.Launch(path, 1);
        WaterFX ??= new HVWaterInteraction(transform);
        show("正在準備村莊材質……");
        yield return HVShaderPreparation.Draw(HVAtmosphere.Active);
        // A legacy save only provides inventory and preferences, never a position on the flat plane.
        for (int attempt = 0; attempt < 2; attempt++)
        {
            Vector3 target = resume ? save.player : VillageEntrance;
            transform.position = target;
            float yaw = resume ? save.yaw : 194.84f;
            float pitch = resume ? save.pitch : 11f;
            view.Restore(yaw, pitch);
            var rot = Quaternion.Euler(view.OrbitPitch, view.Yaw, 0);
            sceneCamera.transform.SetPositionAndRotation(target + Vector3.up * 1.16f - rot * Vector3.forward * 5.72f, rot);
            if (village.World != null) village.Jumped();
            // Bound the wait in game time. A single cold shader compile can block the editor for over 90 seconds.
            float until = Time.time + 90f;
            float nextStatus = 0;
            while (village.Running && Time.time < until)
            {
                if (village.World != null && !village.World.tiles.ContainsKey(HVRules.Key(target.x, target.z))) break;
                if (village.ReadyAt(target) && village.GroundLoaded(HVRules.Key(target.x,target.z))) break;
                if (Time.realtimeSinceStartup > nextStatus)
                {
                    show(village.World == null ? "正在核對村莊資料……" : $"正在載入隱村　·　已備妥 {village.LiveCount} 個區域");
                    nextStatus = Time.realtimeSinceStartup + .25f;
                }
                yield return null;
            }
            if (!village.Running) break;
            bool afloat = resume && save.swimming && WaterAt(target, out var surface, out var bed) &&
                          surface - bed >= 1.03f && target.y < surface && !Physics.CheckCapsule(
                          target + Vector3.up * .30f, target + Vector3.up * 1.45f, .255f, VillageMask);
            Vector3 floor = target;
            if (village.ReadyAt(target) && village.GroundLoaded(HVRules.Key(target.x,target.z)) &&
                (afloat || FindArrival(target, rot, out floor)))
            {
                if (!resume)
                {
                    VillageEntrance = floor;
                    bodyYaw = targetYaw = yaw;
                    facing.localRotation = Quaternion.Euler(0, yaw, 0);
                    if (save != null) { save.yaw = save.facing = yaw; save.pitch = pitch; save.flying = false; }
                }
                transform.position = afloat ? target : floor + Vector3.up * .045f;
                cameraFocus = lastPosition = Planar(transform.position);
                controller.enabled = true;
                if (afloat) EnterWater(true);
                else controller.Move(Vector3.down * .09f);
                safeFooting = transform.position;
                cameraHeight = groundY = transform.position.y;
                sceneCamera.transform.position = transform.position + Vector3.up * 1.16f - rot * Vector3.forward * 5.72f;
                KeepCameraClear();
                // Leave the loader up until the nearby buildings have appeared.
                while (village.Running && !village.ArrivalReady(transform.position) && Time.time < until)
                {
                    if (Time.realtimeSinceStartup > nextStatus)
                    {
                        show($"正在載入隱村　·　已備妥 {village.LiveCount} 個區域");
                        nextStatus = Time.realtimeSinceStartup + .25f;
                    }
                    yield return null;
                }
#if UNITY_EDITOR
                // Keep the existing loading screen over asynchronous first-use variants.
                while (village.Running && sceneCamera.enabled && UnityEditor.ShaderUtil.anythingCompiling && Time.time < until)
                {
                    if (Time.realtimeSinceStartup > nextStatus)
                    {
                        show("正在準備村莊材質……");
                        nextStatus = Time.realtimeSinceStartup + .25f;
                    }
                    yield return null;
                }
#endif
                villageReady = village.Running && village.ArrivalReady(transform.position);
                if (villageReady)
                {
                    StartWaterAudio();
                    StartCoroutine(StreamResidents());
                }
                yield break;
            }
            if (!resume) break;
            resume = false;
        }
        Debug.LogError($"Village ground unavailable. {village.State} {village.RecentIssue}");
    }

    internal IEnumerator TravelTo(Vector3 target, float yaw, Action<bool> finish)
    {
        var anchor = village.GameplayAnchor;
        var cam = sceneCamera.transform;
        var previous = cam.position;
        var rotation = cam.rotation;
        var look = Quaternion.Euler(11, yaw, 0);
        // Stream around the destination first. Until it is safe, the character and saves stay at the origin.
        village.GameplayAnchor = () => target;
        cam.SetPositionAndRotation(target + Vector3.up * 1.16f - look * Vector3.forward * 5.72f, look);
        village.Jumped();
        yield return WaitForGround(target);
        village.GameplayAnchor = anchor;
        if (!village.ArrivalReady(target) || !FindArrival(target, look, out var floor, true))
        {
            cam.SetPositionAndRotation(previous, rotation);
            village.Jumped();
            yield return WaitForGround(ControlledPosition);
            finish(false);
            yield break;
        }

        if (Flying) pet.gameObject.SetActive(false);
        if (active >= 0) EndAction();
        pending = -1;
        Swimming = climbingBank = jumping = jumpOnLanding = longJump = false;
        vertical = jumpBuffer = jumpTime = turnRate = cameraPull = blendOut = 0;
        velocity = launch = cameraVelocity = Vector2.zero;
        swimVelocity = stepHeading = cameraSlide = Vector3.zero;
        controller.enabled = false;
        transform.position = floor + Vector3.up * .045f;
        controller.enabled = true;
        controller.Move(Vector3.down * .09f);
        waterOrigin = safeFooting = transform.position;
        groundY = cameraHeight = transform.position.y;
        cameraFocus = lastPosition = Planar(transform.position);
        view.Restore(yaw, 11);
        LookOverLake(yaw);
        KeepCameraClear();
        finish(true);
    }

    IEnumerator WaitForGround(Vector3 target)
    {
        float until = Time.realtimeSinceStartup + 45;
        while (village.Running && !village.ArrivalReady(target) && Time.realtimeSinceStartup < until)
            yield return null;
    }

    // Surveyed foot positions on the village collision mesh, facing the approach.
    internal static readonly (string model, Vector3 feet, float yaw)[] residents =
    {
        ("Young", new Vector3(-435.55f, 2.8f, -107.4f), 210f),
        ("Elder", new Vector3(-428.8f, 2.8f, -14.38f), 30f),
        ("Peddler", new Vector3(-448f, 2.8f, -47f), 64f),
        ("Chief", new Vector3(-365.2f, 3.357f, 7.4f), 244f),
        ("Mason", new Vector3(-585.4f, 2.8f, -30.45f), 28f),
        ("Adult", new Vector3(-588.65f, 2.393f, -197.05f), 35f),
        ("WaterKeeper", new Vector3(-150.1f, 3.516f, -453.2f), 29f),
        ("Brewer", new Vector3(-123.2f, -0.109f, 840.4f), 24f),
        ("Herbalist", new Vector3(570.12f, 3.207f, -221.32f), 28f),
    };

    internal static readonly Vector3 LakeFountain = new Vector3(-465.5f, -5.4f, 657);
    internal Camera GameCamera => sceneCamera;
    internal bool OnFoot => !Flying && !Swimming && controller.isGrounded;
    readonly GameObject[] placed = new GameObject[residents.Length];
    internal bool ResidentHere(int index) => placed[index];

    internal void ShowResident(int index, bool visible)
    {
        if (!placed[index]) return;
        foreach (var part in placed[index].GetComponentsInChildren<Renderer>())
            part.forceRenderingOff = !visible;
    }

    internal void LookOverLake(float yaw)
    {
        facing.localRotation = Quaternion.Euler(0, yaw, 0);
        bodyYaw = targetYaw = yaw;
        idleTime = Mathf.Repeat(idleTime + Time.deltaTime, durations[Idle]);
        clips[Idle].SetTime(idleTime);
        for (int i = 0; i < clips.Length; i++) mixer.SetInputWeight(i, i == Idle ? 1 : 0);
        graph.Evaluate(0);
    }

    IEnumerator StreamResidents()
    {
        var monument = Instantiate(Resources.Load<GameObject>(Assets + "StillFountain"), LakeFountain, Quaternion.identity);
        var interval = new WaitForSeconds(.25f);
        while (village && village.Running)
        {
            for (int i = 0; i < residents.Length; i++)
            {
                var (model, feet, yaw) = residents[i];
                float distanceSquared = (village.GameplayAnchor() - feet).sqrMagnitude;
                if (placed[i])
                {
                    if (distanceSquared > 225f * 225f) Destroy(placed[i]);
                    continue;
                }
                if (distanceSquared > 170f * 170f) continue;
                var load = Resources.LoadAsync<GameObject>(Assets + "Villagers/" + model);
                yield return load;
                if (!village || !village.Running) break;
                if ((village.GameplayAnchor() - feet).sqrMagnitude > 225f * 225f) continue;
                placed[i] = Instantiate((GameObject)load.asset, feet, Quaternion.Euler(0, yaw, 0));
                placed[i].name = model;
            }
            yield return interval;
        }
        foreach (var actor in placed) if (actor) Destroy(actor);
        Destroy(monument);
    }

    Vector3 safeFooting;

    static bool WadeIn(Vector3 feet, out float level) => WaterAt(feet, out level, out float bed) &&
        level - bed >= 1.16f && feet.y - level < .8f;

    // The perimeter mesh stops at two inlets. A jump may cross a ledge or
    // water, but it must not cross the last point with a floor below it.
    static bool AboveWorld(Vector3 point) =>
        Physics.Raycast(point + Vector3.up * .4f, Vector3.down, 800f, VillageMask, QueryTriggerInteraction.Ignore) ||
        WaterAt(point, out _, out _);

    // A normal ledge needs no intervention. Only guard open map edges and long dry drops.
    static Vector3 SlideEdge(Vector3 feet, Vector3 step, bool airborne)
    {
        Vector3 next = feet + new Vector3(step.x, 0, step.z);
        bool Safe(Vector3 p) => airborne ? AboveWorld(p) :
            Physics.Raycast(p + Vector3.up * .4f, Vector3.down, 4.4f, VillageMask, QueryTriggerInteraction.Ignore)
            || WaterAt(p, out _, out _);
        if (Safe(next)) return step;

        float Sample(Vector3 offset) => Safe(next + offset * .22f) ? 1 : 0;
        var inward = new Vector3(Sample(Vector3.right) - Sample(Vector3.left), 0,
                                 Sample(Vector3.forward) - Sample(Vector3.back));
        if (inward.sqrMagnitude > 0)
        {
            var along = Vector3.ProjectOnPlane(step, inward);
            if (Safe(feet + new Vector3(along.x, 0, along.z))) return along;
        }
        if (Mathf.Abs(step.x) > .0001f && Safe(feet + Vector3.right * step.x)) return new Vector3(step.x, step.y, 0);
        if (Mathf.Abs(step.z) > .0001f && Safe(feet + Vector3.forward * step.z)) return new Vector3(0, step.y, step.z);
        return Vector3.up * step.y;
    }

    bool StepLanding(Vector3 feet, Vector3 ahead, out float top)
    {
        top = 0;
        var probe = feet + ahead * (controller.radius + .14f) + Vector3.up * .84f;
        if (!Physics.Raycast(probe, Vector3.down, out var lip, .81f, VillageMask, QueryTriggerInteraction.Ignore)
            || lip.normal.y < Mathf.Cos(controller.slopeLimit * Mathf.Deg2Rad)) return false;
        // Higher steps need a usable tread, not the thin upper face of a railing.
        if (lip.point.y - feet.y > controller.stepOffset &&
            (!Physics.Raycast(probe + ahead * .25f, Vector3.down, out var back, .84f, VillageMask, QueryTriggerInteraction.Ignore)
             || Mathf.Abs(back.point.y - lip.point.y) > .08f)) return false;
        float r = controller.radius - controller.skinWidth;
        var landing = lip.point + Vector3.up * .045f;
        // A diagonal step can straddle two treads. Use the higher lip under the footprint.
        if (Physics.SphereCast(probe + Vector3.up * r, r, Vector3.down, out var upper, .84f, VillageMask, QueryTriggerInteraction.Ignore)
            && upper.point.y > lip.point.y && upper.point.y - lip.point.y < .33f)
            landing.y = upper.point.y + .045f;
        var head = feet + Vector3.up * (controller.height - r);
        if (Physics.SphereCast(head, r, Vector3.up, out _, landing.y - feet.y, VillageMask, QueryTriggerInteraction.Ignore)) return false;
        if (Physics.CheckCapsule(landing + Vector3.up * controller.radius, landing + Vector3.up * (controller.height - controller.radius),
            r, VillageMask, QueryTriggerInteraction.Ignore)) return false;
        top = landing.y;
        return true;
    }

    float stepTop;
    Vector3 stepHeading;
    CollisionFlags MoveBody(Vector3 motion, bool airborne)
    {
        if (!village) return controller.Move(motion);
        motion = village.BufferTravel(transform.position, motion);
        int count = Mathf.Max(1, Mathf.CeilToInt(Planar(motion).magnitude / controller.radius));
        var delta = motion / count;
        var flags = CollisionFlags.None;
        for (int i = 0; i < count; i++)
        {
            var feet = transform.position;
            var step = delta;
            float rise = controller.stepOffset;
            var heading = new Vector3(step.x, 0, step.z).normalized;
            if (airborne || feet.y >= stepTop || Vector3.Dot(heading, stepHeading) < .5f) stepHeading = Vector3.zero;
            bool lifting = stepHeading.sqrMagnitude > 0;
            bool walking = !airborne && !lifting && controller.isGrounded;
            if (step.x != 0 || step.z != 0)
            {
                step = SlideEdge(feet, step, airborne || !walking);
                if (walking)
                {
                    var horizontal = new Vector3(step.x, 0, step.z);
                    step.y = Mathf.Min(step.y, -horizontal.magnitude);
                    float r = controller.radius - controller.skinWidth;
                    var head = feet + horizontal + Vector3.up * (controller.height - r);
                    if (Physics.SphereCast(head, r, Vector3.up, out var roof, rise, VillageMask, QueryTriggerInteraction.Ignore))
                        controller.stepOffset = Mathf.Clamp(roof.distance - .01f, 0, rise);
                }
            }
            if (lifting) step.y = Mathf.Min(stepTop - feet.y, Planar(step).magnitude * 1.3f);
            var collision = controller.Move(step);
            flags |= collision;
            if (controller.stepOffset != rise) controller.stepOffset = rise;
            if (walking && (collision & CollisionFlags.Sides) != 0 &&
                Vector3.Dot(transform.position - feet, heading) < Planar(step).magnitude * .4f)
            {
                var at = transform.position;
                if (StepLanding(at, heading, out stepTop)) stepHeading = heading;
                else
                {
                    // At the corner of a post the capsule can have two contact normals.
                    // Use only the unspent part of this stride to slide along the facing surface.
                    float remaining = Planar(step).magnitude - Planar(at - feet).magnitude;
                    float r = controller.radius - controller.skinWidth;
                    if (remaining > .001f && Physics.CapsuleCast(at + Vector3.up * (.39f + r),
                        at + Vector3.up * (controller.height - r), r, heading, out var side, remaining + .09f,
                        VillageMask, QueryTriggerInteraction.Ignore) && Mathf.Abs(side.normal.y) < .6f)
                    {
                        var slide = Vector3.ProjectOnPlane(heading, new Vector3(side.normal.x, 0, side.normal.z));
                        if (slide.sqrMagnitude > .012f)
                            flags |= controller.Move(SlideEdge(at, slide.normalized * remaining, false) - Vector3.up * .03f);
                    }
                }
            }

            var resolved = transform.position;
            if (WadeIn(resolved, out float level))
            {
                if (resolved.y < level - .66f) break;
                if (!controller.isGrounded) continue;
            }
            // Follow a descending stair without snapping down a cliff.
            if (walking && !controller.isGrounded && step.y <= 0 &&
                Physics.Raycast(resolved + Vector3.up * .05f, Vector3.down, .5f, VillageMask, QueryTriggerInteraction.Ignore))
                flags |= controller.Move(Vector3.down * .45f);
            if (controller.isGrounded) safeFooting = transform.position;
        }
        return flags;
    }

    void RecoverFall()
    {
        // Jumping is allowed over gaps. A missed landing must not leave Aaron
        // trapped below the map or store that position in the next autosave.
        Vector3 pos = transform.position;
        if (village.World.tiles.ContainsKey(HVRules.Key(pos.x, pos.z)) &&
            (controller.isGrounded || pos.y >= safeFooting.y - 1.9f || AboveWorld(pos))) return;
        if (active >= 0) EndAction();
        jumping = jumpOnLanding = longJump = false;
        vertical = jumpBuffer = jumpTime = 0;
        velocity = launch = cameraVelocity = Vector2.zero;
        controller.enabled = false;
        transform.position = safeFooting + Vector3.up * .045f;
        controller.enabled = true;
        controller.Move(Vector3.down * .1f);
        cameraFocus = lastPosition = Planar(transform.position);
        cameraHeight = groundY = transform.position.y;
    }

    float cameraHeight, cameraPull;
    Vector3 cameraSlide;

    static float ClearDistance(Vector3 pivot, Vector3 offset, out RaycastHit hit)
    {
        float length = offset.magnitude;
        if (Physics.SphereCast(pivot, .22f, offset.normalized, out hit, length,
            VillageMask, QueryTriggerInteraction.Ignore))
            return Mathf.Max(0, hit.distance - .07f);
        return length;
    }

    void KeepCameraClear()
    {
        var cam = sceneCamera.transform;
        var pivot = Flying ? pet.Focus : transform.position + Vector3.up * 1.34f;
        var offset = cam.position - pivot;
        float distance = Mathf.Max(.001f, offset.magnitude);
        float clear = ClearDistance(pivot, offset, out var hit);
        float pull = 1 - Mathf.Exp(-22f * Time.deltaTime);
        float release = 1 - Mathf.Exp(-5.5f * Time.deltaTime);
        var slide = Vector3.zero;
        if (hit.collider && clear < 1.65f)
        {
            var along = Vector3.ProjectOnPlane(offset + Vector3.up, hit.normal).normalized;
            float edge = 1.65f - clear;
            slide = along * edge - offset.normalized * ((distance - clear) * Mathf.SmoothStep(0, 1, edge * 2));
        }
        cameraSlide = Vector3.Lerp(cameraSlide, slide, slide.sqrMagnitude > 0 ? pull : release);
        if (cameraSlide.sqrMagnitude > .0001f)
        {
            offset += cameraSlide;
            clear = ClearDistance(pivot, offset, out _);
            if (offset.sqrMagnitude > .001f) cam.rotation = Quaternion.LookRotation(-offset, Vector3.up);
        }
        // Start retracting as a corner approaches the camera arm. The narrow
        // cast still sets the hard limit, even during a rapid turn.
        var direction = offset.normalized;
        float target = clear;
        if (clear > 1.65f && Physics.SphereCast(pivot, .88f, direction, out var edgeHit, clear,
            VillageMask, QueryTriggerInteraction.Ignore))
        {
            var point = edgeHit.point - pivot;
            float side = Vector3.Cross(point, direction).magnitude;
            float fade = Mathf.InverseLerp(.88f, .36f, side);
            target = Mathf.Lerp(clear, Mathf.Clamp(Vector3.Dot(point, direction) - .22f, 0, clear), fade);
        }
        float stop = 1 - target / distance;
        cameraPull = Mathf.Max(Mathf.Max(0, 1 - clear / distance), Mathf.Lerp(cameraPull, stop, stop > cameraPull ? pull : release));
        cam.position = pivot + direction * (distance * (1 - cameraPull));
    }
}
