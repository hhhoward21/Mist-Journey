using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

public sealed class TitleMenu : MonoBehaviour
{
    [SerializeField] private Button startButton;
    [SerializeField] private string gameScene = "SampleScene";
    AdventureHud.SaveMenu saves;
    Text caption;

    // Both scenes and the runtime quality overlay use the same embedded TC face.
    internal static Font VillageFont => Resources.Load<Font>("Journey/VillageSerif");

    void Awake()
    {
        caption = startButton.GetComponentInChildren<Text>();
        var title = transform.Find("Game Title").GetComponent<Text>();
        title.font = caption.font = VillageFont;
        title.text = "隱村";
        caption.text = "點擊進入";
    }

    private void Start()
    {
        ButtonFeedback.Attach(startButton);
        startButton.onClick.AddListener(StartGame);
        startButton.Select();
        PlayBackground();
        JourneyMusic.PlayTitle();
    }

    private void PlayBackground()
    {
        var background = transform.Find("Hidden Village")?.GetComponent<RawImage>();
        var clip = Resources.Load<VideoClip>("HiddenVillageMotion");
        if (!background || !clip) return;

        var still = background.texture;
        var video = background.gameObject.AddComponent<VideoPlayer>();
        video.playOnAwake = false;
        video.renderMode = VideoRenderMode.APIOnly;
        video.audioOutputMode = VideoAudioOutputMode.None;
        video.clip = clip;
        video.isLooping = true;
        // Keep the original art visible until the decoder has an actual frame.
        video.sendFrameReadyEvents = true;
        video.frameReady += (source, frame) =>
        {
            if (!source.texture) return;
            background.texture = source.texture;
            source.sendFrameReadyEvents = false;
        };
        video.errorReceived += (source, message) =>
        {
            background.texture = still;
            Debug.LogWarning("Title video unavailable: " + message);
        };
        video.Play();
    }

    private void StartGame()
    {
        startButton.interactable = false;
        if (!JourneySave.HasSaves())
        {
            SceneManager.LoadSceneAsync(gameScene);
            return;
        }
        saves ??= new AdventureHud.SaveMenu((RectTransform)startButton.transform.parent, caption.font, gameScene);
        saves.Open();
    }

    private void Update()
    {
        // Two seconds to brighten, two seconds to dim. Leave the hit area unchanged.
        float alpha = .78f - .22f * Mathf.Cos(Time.unscaledTime * Mathf.PI / 2f);
        caption.canvasRenderer.SetAlpha(startButton.interactable ? alpha : 0);
        if (saves == null || startButton.interactable) return;
        if (saves.IsOpen && Keyboard.current?.escapeKey.wasPressedThisFrame == true) saves.Back();
        if (saves.IsOpen) return;
        startButton.interactable = true;
        startButton.Select();
    }
}
