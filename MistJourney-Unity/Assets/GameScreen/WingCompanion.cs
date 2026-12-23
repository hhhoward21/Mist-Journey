using UnityEngine;

public sealed class WingCompanion : MonoBehaviour
{
    const float Radius = .30f;
    const float HalfHeight = .36f;
    const float CenterY = .29f;
    const float ClimbSpeed = 2.5f;
    CharacterController controller;
    Transform visual;
    SkinnedMeshRenderer wings;
    AudioSource wingAudio;
    Material coat;
    float heading, targetHeading, turnRate, bank;
    public float Heading => heading;
    public Vector3 Focus => transform.position + Vector3.up * CenterY;
    float blend;
    float phase;
    int up, down;

    public static WingCompanion Summon()
    {
        var root = new GameObject("Wing Companion");
        root.SetActive(false);
        var pet = root.AddComponent<WingCompanion>();
        pet.wingAudio = root.AddComponent<AudioSource>();
        pet.wingAudio.playOnAwake = false;
        pet.wingAudio.clip = Resources.Load<AudioClip>("Journey/WingBeat");
        pet.wingAudio.volume = .6f;
        pet.controller = root.AddComponent<CharacterController>();
        pet.controller.stepOffset = 0;
        pet.controller.radius = Radius;
        pet.controller.height = HalfHeight * 2;
        pet.controller.center = Vector3.up * CenterY;
        pet.controller.skinWidth = .012f;
        pet.controller.minMoveDistance = 0;
        var model = Instantiate(Resources.Load<GameObject>("Journey/WingPet"), root.transform, false);
        model.transform.localScale = Vector3.one * 2f;
        pet.visual = model.transform;
        pet.wings = model.GetComponentInChildren<SkinnedMeshRenderer>();
        pet.up = pet.wings.sharedMesh.GetBlendShapeIndex("Up");
        pet.down = pet.wings.sharedMesh.GetBlendShapeIndex("Down");
        pet.coat = new Material(Resources.Load<Shader>("Journey/Traveller"));
        pet.coat.SetTexture("_BaseMap", Resources.Load<Texture2D>("Journey/WingPetColor"));
        pet.wings.sharedMaterial = pet.coat;
        return pet;
    }

    public void SetVisible(bool visible)
    {
        wings.forceRenderingOff = !visible;
        wingAudio.enabled = visible;
    }

    public void Launch(Vector3 origin, float yaw)
    {
        // Try the usual shoulder first, then adjacent clear spots around the player.
        var shoulder = origin + Vector3.up * 1.23f;
        var center = shoulder + Vector3.up * CenterY;
        for (int i = 0; i < 8; i++)
        {
            var offset = Quaternion.Euler(0, yaw + i * 45, 0) * new Vector3(1.15f, 0, .35f);
            var end = center + offset;
            var cap = Vector3.up * (HalfHeight - Radius);
            if (Physics.Linecast(center, end, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                Physics.CheckCapsule(end - cap, end + cap, Radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                continue;
            Place(shoulder + offset, yaw);
            return;
        }
    }

    public void Place(Vector3 position, float yaw)
    {
        heading = targetHeading = yaw;
        turnRate = bank = 0;
        transform.position = position;
        gameObject.SetActive(true);
    }

    public void Fly(Vector2 direction, float climb, float speed, HiddenVillage.HVWorldStreamer village)
    {
        if (direction.sqrMagnitude > 0)
            targetHeading = Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg;
        heading = Mathf.SmoothDampAngle(heading, targetHeading, ref turnRate, .11f, 680f);
        float lean = Mathf.Clamp(-turnRate * .027f, -14f, 14f);
        bank = Mathf.Lerp(bank, lean, 1 - Mathf.Exp(-12 * Time.deltaTime));
        var motion = new Vector3(direction.x * speed, climb * ClimbSpeed, direction.y * speed);
        var step = motion * Time.deltaTime;
        if (village) step = village.BufferTravel(transform.position, step);
        if (step.sqrMagnitude > 0) controller.Move(step);
    }

    internal void Hover()
    {
        float next = phase + Time.deltaTime * 3.1f;
        // The sine peaks at a quarter cycle, where the downstroke begins.
        if (next >= (phase < .25f ? .25f : 1.25f))
        {
            wingAudio.pitch = 1f + .05f * Mathf.Sin(Time.time * 3.7f);
            wingAudio.Play();
        }
        phase = Mathf.Repeat(next, 1);
        float beat = Mathf.Sin(phase * 2 * Mathf.PI);
        wings.SetBlendShapeWeight(up, 100 * Mathf.Max(0, beat));
        wings.SetBlendShapeWeight(down, 100 * Mathf.Max(0, -beat));
        float bob = .05f * Mathf.Sin(Time.time * 3) - .013f * beat;
        // Keep the hover animation separate from the collision body and camera.
        visual.localPosition = Vector3.up * bob;
        visual.localRotation = Quaternion.Euler(0, heading + 14f, bank + 4f * Mathf.Sin(Time.time * 2));
    }

    public void Follow(Transform camera, Vector3 player)
    {
        bool flying = gameObject.activeSelf;
        blend = Mathf.MoveTowards(blend, flying ? 1 : 0, Time.deltaTime * 2.8f);
        if (blend == 0) return;
        if (flying) Hover();

        float distance = Mathf.Clamp(Vector3.Distance(camera.position, player) * .35f, 1.15f, 2.75f);
        Vector3 focus = Focus;
        Vector3 destination = focus - camera.forward * distance;
        destination.y = Mathf.Max(focus.y - 1.2f, destination.y);
        camera.position = Vector3.Lerp(camera.position, destination, Mathf.SmoothStep(0, 1, blend));
    }

    void OnDestroy() => Destroy(coat);
}
