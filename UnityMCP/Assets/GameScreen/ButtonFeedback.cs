using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class ButtonFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
    IPointerDownHandler, IPointerUpHandler
{
    static AudioSource source;
    Transform visual;
    bool hover, pressed;

    public static void Attach(Button button, bool animate = true)
    {
        button.onClick.AddListener(PlayClick);
        if (!animate) return;
        var feedback = button.gameObject.AddComponent<ButtonFeedback>();
        // Scale icons independently of their hit areas and the open map/bag indicator.
        feedback.visual = button.targetGraphic is Image ? button.transform : button.targetGraphic.transform;
    }

    public static void PlayClick() => Play("MenuClick");
    public static void PlayPet(bool summoned) => Play(summoned ? "PetSummon" : "PetRecall");

    static void Play(string sound)
    {
        if (!source)
        {
            source = new GameObject("Menu Audio").AddComponent<AudioSource>();
            source.playOnAwake = false;
            // Let the title click finish while the game scene loads.
            DontDestroyOnLoad(source.gameObject);
        }
        source.PlayOneShot(Resources.Load<AudioClip>("Journey/" + sound));
    }

    public void OnPointerEnter(PointerEventData e) => hover = true;
    public void OnPointerExit(PointerEventData e) => hover = false;
    public void OnPointerDown(PointerEventData e) => pressed = e.button == PointerEventData.InputButton.Left;
    public void OnPointerUp(PointerEventData e) => pressed = false;

    void Update()
    {
        float target = !hover ? 1f : pressed ? .97f : 1.07f;
        float size = visual.localScale.x;
        if (size != target)
            visual.localScale = Vector3.one * Mathf.MoveTowards(size, target, Time.unscaledDeltaTime);
    }

    void OnDisable()
    {
        hover = pressed = false;
        if (visual) visual.localScale = Vector3.one;
    }
}
