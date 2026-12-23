using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public sealed class AdventurePlayer : MonoBehaviour
{
    [SerializeField] private AdventureHud hud;
    [SerializeField] private SpriteRenderer visual;
    [SerializeField] private Sprite idleSprite;
    [SerializeField] private Sprite[] runFrames;
    [SerializeField] private Sprite jumpSprite;
    [SerializeField] private Camera sceneCamera;
    [SerializeField] private Transform contactShadow;

    private const float RunSpeed = 3.2f;
    private const float SprintSpeed = 5.8f;
    private const float Gravity = 20f;
    private const float JumpSpeed = 6.8f;

    private CharacterController controller;
    private float verticalSpeed;
    private float animationFrame;
    private float cameraOffsetZ;
    private float cameraVelocityZ;
    private float shadowGroundY;
    private Vector3 shadowScale;
    private SpriteRenderer shadowRenderer;
    private Color shadowColor;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        cameraOffsetZ = sceneCamera.transform.position.z - transform.position.z;
        shadowGroundY = contactShadow.position.y;
        shadowScale = contactShadow.localScale;
        shadowRenderer = contactShadow.GetComponent<SpriteRenderer>();
        if (shadowRenderer != null)
            shadowColor = shadowRenderer.color;
        visual.sprite = idleSprite;
    }

    private void Update()
    {
        var keyboard = Keyboard.current;
        var mouse = Mouse.current;
        bool hudJump = hud.ConsumeJumpPress();
        bool free = !hud.IsPanelOpen;
        bool running = free && (hud.RunHeld || hud.SprintHeld || keyboard?.wKey.isPressed == true);
        bool sprinting = running && (hud.SprintHeld || mouse?.rightButton.isPressed == true);
        bool jump = free && (hudJump || keyboard?.spaceKey.wasPressedThisFrame == true);
        float delta = Time.deltaTime;

        if (controller.isGrounded && verticalSpeed <= 0f)
            verticalSpeed = jump ? JumpSpeed : -2f;
        verticalSpeed -= Gravity * delta;
        float speed = running ? (sprinting ? SprintSpeed : RunSpeed) : 0f;
        CollisionFlags collisions = controller.Move(new Vector3(0f, verticalSpeed, speed) * delta);
        if ((collisions & CollisionFlags.Above) != 0 && verticalSpeed > 0f)
            verticalSpeed = 0f;

        if (!controller.isGrounded)
        {
            visual.sprite = jumpSprite;
        }
        else if (running && runFrames.Length > 0)
        {
            visual.sprite = runFrames[(int)animationFrame % runFrames.Length];
            animationFrame = (animationFrame + delta * (sprinting ? 12f : 8f)) % runFrames.Length;
        }
        else
        {
            visual.sprite = idleSprite;
            animationFrame = 0f;
        }
    }

    private void LateUpdate()
    {
        Vector3 position = transform.position;
        Vector3 cameraPosition = sceneCamera.transform.position;
        cameraPosition.z = Mathf.SmoothDamp(cameraPosition.z, position.z + cameraOffsetZ,
            ref cameraVelocityZ, 0.32f);
        sceneCamera.transform.position = cameraPosition;

        contactShadow.position = new Vector3(position.x, shadowGroundY, position.z);
        float height = Mathf.Clamp01((position.y - shadowGroundY) / 1.2f);
        contactShadow.localScale = shadowScale * Mathf.Lerp(1f, 0.77f, height);
        if (shadowRenderer != null)
            shadowRenderer.color = new Color(shadowColor.r, shadowColor.g, shadowColor.b,
                shadowColor.a * Mathf.Lerp(1f, 0.58f, height));
    }
}
