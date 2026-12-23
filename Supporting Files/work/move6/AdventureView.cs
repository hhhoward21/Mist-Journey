using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

// Orbit the player independently of their animation. Only a new step or takeoff
// needs a fresh heading. Mouse delta is already the distance moved in this frame.
internal sealed class AdventureView
{
    const float Distance = 5.72f;
    public float Yaw { get; private set; }
    public float Pitch { get; private set; } = 13.35f;
    public bool FreePointer { get; private set; }
    bool captured;
    int ignoreUntil;

    public void Release()
    {
        if (!captured) return;
        captured = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void Read(AdventureHud hud, bool performing, float sensitivity)
    {
        var mouse = Mouse.current;
        var keys = Keyboard.current;
        bool alt = keys?.leftAltKey.isPressed == true || keys?.rightAltKey.isPressed == true;
        if (!Application.isFocused || mouse == null || hud.IsPanelOpen || alt)
        {
            Release();
            return;
        }
        if (keys?.escapeKey.wasPressedThisFrame == true && !hud.ClosedThisFrame && !performing)
            FreePointer = !FreePointer;
        if (FreePointer && mouse.leftButton.wasPressedThisFrame &&
            EventSystem.current?.IsPointerOverGameObject() != true) FreePointer = false;
        if (FreePointer)
        {
            Release();
            return;
        }
        if (!captured || Cursor.lockState != CursorLockMode.Locked)
        {
            hud.ResetControls();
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
        Pitch = Mathf.Clamp(Pitch - pixels.y * sensitivity, -9.5f, 70f);
    }

    public Vector2 ToWorld(Vector2 input)
    {
        float a = Yaw * Mathf.Deg2Rad;
        float s = Mathf.Sin(a), c = Mathf.Cos(a);
        return new Vector2(input.x*c + input.y*s, input.y*c - input.x*s);
    }

    public void Place(Transform camera, Vector3 pivot)
    {
        Quaternion rotation = Quaternion.Euler(Pitch,Yaw,0);
        camera.SetPositionAndRotation(pivot - rotation * Vector3.forward * Distance, rotation);
    }
}
