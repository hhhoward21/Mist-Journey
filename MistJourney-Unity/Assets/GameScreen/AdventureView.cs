using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

// Orbit the player independently of their animation. Only a new step or takeoff
// needs a fresh heading. Mouse delta is already the distance moved in this frame.
internal sealed class AdventureView
{
    const float DefaultDistance = 5.72f;
    const float RegularRange = .30f;
    const float CloseLimit = .80f;
    const float ShoulderDistance = DefaultDistance * (1f - RegularRange);
    // Calibrated for the hooded head and the 41 degree vertical field of view.
    const float PortraitDistance = 1.66f;
    Vector3 headOffset, headVelocity;
    bool hasHeadOffset;
    const float ZoomStep = .05f;
    float zoom, distance = DefaultDistance, distanceVelocity;
    public float Yaw { get; private set; }
    public float Pitch { get; private set; } = 13.35f;
    // Tilt past the orbit's lower stop without pushing the camera below ground.
    public float OrbitPitch => Mathf.Max(Pitch, -9.5f);
    const float LookUpLimit = -48f;
    public bool FreePointer { get; private set; }
    bool captured;
    int ignoreUntil;

    public void Restore(float yaw, float pitch)
    {
        Yaw = Mathf.Repeat(yaw, 360);
        Pitch = Mathf.Clamp(pitch, LookUpLimit, 70f);
    }

    public void Release()
    {
        if (!captured) return;
        captured = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void Read(AdventureHud hud, float sensitivity)
    {
        var mouse = Mouse.current;
        var keys = Keyboard.current;
        bool alt = keys?.leftAltKey.isPressed == true || keys?.rightAltKey.isPressed == true;
        if (!Application.isFocused || mouse == null || hud.IsPanelOpen || alt)
        {
            Release();
            return;
        }
        if (keys?.escapeKey.wasPressedThisFrame == true && !hud.ClosedThisFrame)
            FreePointer = !FreePointer;
        if (FreePointer && mouse.leftButton.wasPressedThisFrame &&
            EventSystem.current?.IsPointerOverGameObject() != true) FreePointer = false;
        if (FreePointer)
        {
            Release();
            return;
        }
        // The wheel uses normalized ticks. Cap the target so reversing at a
        // limit responds immediately, even after scrolling many extra ticks.
        if (!hud.ClosedThisFrame)
            zoom = Mathf.Clamp(zoom + mouse.scroll.ReadValue().y * ZoomStep, -RegularRange, CloseLimit);
        if (!captured || Cursor.lockState != CursorLockMode.Locked)
        {
            Cursor.lockState = CursorLockMode.Locked;
            captured = true;
            // Discard the synthetic movement caused by warping to the window centre.
            ignoreUntil = Time.frameCount + 1;
            return;
        }
        if (Time.frameCount > ignoreUntil) ApplyDelta(mouse.delta.ReadValue(), sensitivity);
    }

    public void ApplyDelta(Vector2 pixels, float sensitivity)
    {
        Yaw = Mathf.Repeat(Yaw + pixels.x * sensitivity, 360f);
        // Positive Unity X rotation looks down. At the lowest angle the camera
        // stays above the floor, even while looking up at the character.
        Pitch = Mathf.Clamp(Pitch - pixels.y * sensitivity, LookUpLimit, 70f);
    }

    public Vector2 ToWorld(Vector2 input)
    {
        float a = Yaw * Mathf.Deg2Rad;
        float s = Mathf.Sin(a), c = Mathf.Cos(a);
        return new Vector2(input.x*c + input.y*s, input.y*c - input.x*s);
    }

    public void Place(Transform camera, Vector3 pivot, float lift, Vector3 root, Vector3 headCenter, float floorY)
    {
        // Keep the existing six wheel steps in each direction. The extra ten
        // steps toward the player change the apparent size by a similar ratio.
        float target = DefaultDistance * (1f - zoom);
        if (zoom > RegularRange)
        {
            float t = Mathf.InverseLerp(RegularRange, CloseLimit, zoom);
            target = ShoulderDistance * Mathf.Pow(PortraitDistance / ShoulderDistance, t);
        }
        distance = Mathf.SmoothDamp(distance, target, ref distanceVelocity, .105f);

        // Smooth only the animated offset. Running speed should have no effect
        // on how large the head appears or which side of the frame it lands on.
        Vector3 offset = headCenter - root;
        if (!hasHeadOffset) { headOffset = offset; hasHeadOffset = true; }
        headOffset = Vector3.SmoothDamp(headOffset, offset, ref headVelocity, .08f);
        headOffset = offset + Vector3.ClampMagnitude(headOffset - offset, .105f);
        float close = Mathf.InverseLerp(DefaultDistance, ShoulderDistance, distance);
        pivot.y += .6f * close * Mathf.Max(0, lift);
        float portrait = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ShoulderDistance, PortraitDistance, distance));
        Vector3 viewUp = Quaternion.Euler(OrbitPitch, Yaw, 0) * Vector3.up;
        pivot = Vector3.Lerp(pivot, root + headOffset - viewUp * .19f, portrait);

        // Keep a low orbit clear of the ground, even during a push-up.
        float floorAngle = Mathf.Asin(Mathf.Clamp((floorY + .2f - pivot.y) / distance, -1, 1)) * Mathf.Rad2Deg;
        Quaternion rotation = Quaternion.Euler(Mathf.Max(OrbitPitch, floorAngle), Yaw, 0);
        camera.SetPositionAndRotation(pivot - rotation * Vector3.forward * distance, rotation);
    }
}
