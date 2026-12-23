using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

public sealed partial class AdventureHud
{
    enum Speaker { Guest, Hero }
    // The expression selects a frame on the guest's sheet, even while the hero speaks.
    static readonly (Speaker speaker, int expression, string text)[] Opening = {
        (Speaker.Hero,  0, "……發生什麼事了？這裡是哪裡？"),
        (Speaker.Guest, 1, "亞特蘭提斯！"),
        (Speaker.Hero,  1, "……啊？"),
        (Speaker.Guest, 0, "咳，這叫登場要有氣勢！我等了好久，才等到一個從別的世界來的旅人。讓我過過癮嘛！"),
        (Speaker.Hero,  0, "別的世界？少來了。我剛才明明還在學校門口淋雨，整個人都濕透了……"),
        (Speaker.Guest, 0, "對呀，然後你在馬路上那麼一折騰，就摔進時空裂縫啦。仔細瞧，橋雖然換成木頭的，房子也不同了，可這兒就是寧靜湖。你還在國立中正大學啊。"),
        (Speaker.Guest, 0, "只不過嘛……已經過了一萬年。"),
        (Speaker.Hero,  0, "……那我要怎麼回家？"),
        (Speaker.Guest, 0, "我叫奈娃，是你的嚮導。我負責迎接新來的旅人，可沒辦法替你開回家的門。看見那座木橋了嗎？過橋進村，去跟村長談筆交易吧。")
    };

    (Speaker speaker, int expression, string text)[] conversation;
    int lineIndex, closeFrame = -1, resumeFrame = -1;
    const int CharactersPerSecond = 24;
    double lineStarted, pausedAt;
    int revealed;
    RectTransform gameplay, dialogue, stage, skipPrompt;
    RawImage guest, hero;
    Text guestName, heroName, speech, advance;
    bool playingFilm;
    internal bool InStory => playingFilm || InDialogue;
    public bool InDialogue => (dialogue && dialogue.gameObject.activeSelf) || closeFrame == Time.frameCount;

    Vector3 mapOrigin;

    IEnumerator Start()
    {
        // The player builds the character and footlight in Awake.
        var save = JourneySave.Pending;
        JourneySave.Pending = null;
        // Keep the current music through loading. Only the opening film needs silence.
        if (save == null) JourneyMusic.Quiet();
        if (motor.HasVillage)
        {
            BuildWaypoints();
            playingFilm = true;
            gameplay.gameObject.SetActive(false);
            motor.ShowWorldCharacters(false);
            var screen = Box("Village Loading", gameplay.parent, Center, 0, 0, 0, 0);
            Stretch(screen, 0);
            screen.gameObject.AddComponent<Image>().color = Ink;
            Label(screen, "隱村", 0, 28, 660, 68, 38, Cream);
            var status = Label(screen, "正在載入隱村……", 0, -34, 900, 52, 20, Gold);
            var loading = StartCoroutine(motor.EnterVillage(save, message => status.text = message));
            if (save == null) yield return PlayOpeningFilm();
            if (loading != null) yield return loading;
            if (!motor.VillageReady)
            {
                status.text = "無法載入村莊，請檢查遊戲資料。按 Esc 返回。";
                while (Keyboard.current?.escapeKey.wasPressedThisFrame != true) yield return null;
                UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("TitleScreen");
                yield break;
            }
            mapOrigin = motor.VillageEntrance;
            worldPoints.position = mapOrigin;
            Destroy(screen.gameObject);
            playingFilm = false;
            gameplay.gameObject.SetActive(true);
            motor.ShowWorldCharacters(true);
        }
        if (save != null)
        {
            motor.Restore(save);
            visits = save.visits;
            JourneyMusic.Explore(motor);
            foreach (var item in save.items) Collect(worldPoints.Find(item));
            BeginExploration(false);
            yield break;
        }
        playingFilm = true;
        gameplay.gameObject.SetActive(false);
        motor.ShowWorldCharacters(false);
        if (!motor.HasVillage) yield return PlayOpeningFilm();
        playingFilm = false;
        JourneyMusic.Explore(motor);
        BeginDialogue("奈娃", Resources.Load<Texture2D>("Journey/NaiwaPortraits"), 2, Opening);
    }

    IEnumerator PlayOpeningFilm()
    {
        var clip = Resources.Load<VideoClip>("Journey/OpeningStorm");
        if (!clip) yield break;
        while (JourneyMusic.Fading) yield return null;

        var screen = Box("Opening Film", gameplay.parent, Center, 0, 0, 0, 0);
        Stretch(screen, 0);
        screen.gameObject.AddComponent<Image>().color = Color.black;
        var image = Box("Storm", screen, Center, 0, 0, 0, 0).gameObject.AddComponent<RawImage>();
        image.color = Color.clear;
        var fit = image.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fit.aspectRatio = (float)clip.width / clip.height;

        var audio = screen.gameObject.AddComponent<AudioSource>();
        audio.playOnAwake = false;
        var video = screen.gameObject.AddComponent<VideoPlayer>();
        video.playOnAwake = false;
        video.renderMode = VideoRenderMode.APIOnly;
        video.clip = clip;
        video.audioOutputMode = VideoAudioOutputMode.AudioSource;
        video.SetTargetAudioSource(0, audio);
        video.waitForFirstFrame = true;
        video.skipOnDrop = false;
        bool done = false;
        video.loopPointReached += source => done = true;
        video.errorReceived += (source, message) =>
        {
            Debug.LogWarning("Opening film unavailable: " + message);
            done = true;
        };
        var hint = Box("Skip Film", screen, Vector2.one, -91, -43, 126, 40);
        hint.gameObject.AddComponent<Image>().color = new Color32(10, 21, 21, 205);
        KeyCap(hint, "Esc", -30, 0, 44);
        Label(hint, "略過", 25, 0, 58, 28, 17, Cream);
        var hintGroup = hint.gameObject.AddComponent<CanvasGroup>();
        hintGroup.blocksRaycasts = false;
        hint.gameObject.SetActive(false);
        double fadeHintAt = 0;
        float lastProgress = Time.unscaledTime;
        void ResumeFilm()
        {
            skipPrompt.gameObject.SetActive(false);
            resumeFrame = Time.frameCount;
            lastProgress = Time.unscaledTime;
            audio.mute = false;
            video.Play();
        }
        skipPrompt = BuildSkipPrompt(screen, "要略過這段過場嗎？", "繼續觀看", ResumeFilm, () => done = true);
        video.Play();
        long lastFrame = -1;
        while (!done)
        {
            double now = Time.unscaledTimeAsDouble;
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                ButtonFeedback.PlayClick();
                if (skipPrompt.gameObject.activeSelf) ResumeFilm();
                else
                {
                    fadeHintAt = System.Math.Min(fadeHintAt, now);
                    audio.mute = true;
                    video.Pause();
                    skipPrompt.gameObject.SetActive(true);
                }
            }
            if (hint.gameObject.activeSelf && now >= fadeHintAt)
            {
                float progress = (float)(now - fadeHintAt) / .5f;
                hintGroup.alpha = Mathf.SmoothStep(1, 0, progress);
                if (progress >= 1) hint.gameObject.SetActive(false);
            }
            if (skipPrompt.gameObject.activeSelf)
            {
                yield return null;
                continue;
            }
            if (video.frame != lastFrame)
            {
                lastFrame = video.frame;
                lastProgress = Time.unscaledTime;
            }
            // A decoder failure must not leave the player on a black screen.
            if (Time.unscaledTime - lastProgress > 10) break;
            if (video.texture && video.frame >= 0)
            {
                // Start once on the first decoded frame. Decoder timestamps can jump.
                bool clicked = Time.frameCount != resumeFrame && Pointer.current?.press.wasPressedThisFrame == true;
                if (!image.texture || clicked)
                {
                    fadeHintAt = now + 2;
                    hintGroup.alpha = 1;
                    if (!hint.gameObject.activeSelf) hint.gameObject.SetActive(true);
                }
                if (!image.texture) image.texture = video.texture;
                float elapsed = (float)video.time;
                float remaining = (float)clip.length - elapsed;
                float alpha = Mathf.SmoothStep(0, 1, Mathf.Min(elapsed / .85f, remaining / .45f));
                image.color = new Color(1, 1, 1, alpha);
                if (remaining < .45f) hintGroup.alpha = Mathf.Min(hintGroup.alpha, alpha);
                audio.volume = Mathf.Clamp01(remaining / .3f);
            }
            yield return null;
        }
        skipPrompt.gameObject.SetActive(false);
        hint.gameObject.SetActive(false);
        image.enabled = false;
        video.Stop();
        yield return new WaitForSecondsRealtime(1f);
        Destroy(screen.gameObject);
    }

    void BeginDialogue(string name, Texture2D portrait, int frames, (Speaker, int, string)[] lines)
    {
        if (!dialogue) BuildDialogue();
        worldPoints.gameObject.SetActive(false);
        gameplay.gameObject.SetActive(false);
        motor.ShowWorldCharacters(false);
        dialogue.gameObject.SetActive(true);
        guestName.text = name;
        guest.texture = portrait;
        guestFrames = frames;
        conversation = lines;
        lineIndex = 0;
        ShowLine();
    }

    static RawImage Portrait(RectTransform parent, float x, string name)
    {
        var mount = Box(name, parent, new Vector2(x, 1), 0, 104, 154, 154);
        Icon(mount, AdventureHudSymbol.Shape.Disc, 0, 0, 154, Ink);
        Icon(mount, AdventureHudSymbol.Shape.Disc, 0, 0, 150, Gold);
        Icon(mount, AdventureHudSymbol.Shape.Disc, 0, 0, 146, Ink);
        Icon(mount, AdventureHudSymbol.Shape.Disc, 0, 0, 139, Edge);
        var mask = Icon(mount, AdventureHudSymbol.Shape.Disc, 0, 0, 136, Color.white);
        mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        Icon(mask, AdventureHudSymbol.Shape.Disc, 0, 0, 136, new Color32(27, 64, 62, 255));
        var image = Box("Bust", mask, Center, 0, 0, 136, 136).gameObject.AddComponent<RawImage>();
        image.raycastTarget = false;
        Icon(mask, AdventureHudSymbol.Shape.Vignette, 0, 0, 136, Color.white);
        return image;
    }

    RectTransform advanceKey;
    int guestFrames;

    void BuildDialogue()
    {
        dialogue = Box("Dialogue", gameplay.parent, Center, 0, 0, 0, 0);
        Stretch(dialogue, 0);
        dialogue.gameObject.AddComponent<Image>().color = new Color32(3, 19, 24, 100);
        var panel = stage = Box("Dialogue Box", dialogue, Vector2.zero, 0, 110, 0, 174);
        panel.anchorMin = new Vector2(.065f, 0);
        panel.anchorMax = new Vector2(.935f, 0);
        Frame(panel, new Color32(9,25,26,247));
        guest = Portrait(panel,.127f,"Guest");
        hero = Portrait(panel,.873f,"Hero");
        hero.texture = Resources.Load<Texture2D>("Journey/JiahaoPortrait");
        hero.uvRect = new Rect(.12f,.458f,.72f,.54f);
        guestName = Nameplate(panel, .127f, "");
        heroName = Nameplate(panel, .873f, "亞倫・華特");

        speech = Label(panel, "", 0, 15, 0, 94, 25, Cream);
        speech.rectTransform.anchorMin = new Vector2(.055f, .5f);
        speech.rectTransform.anchorMax = new Vector2(.945f, .5f);
        speech.horizontalOverflow = HorizontalWrapMode.Wrap;
        speech.verticalOverflow = VerticalWrapMode.Truncate;
        speech.resizeTextForBestFit = true;
        speech.resizeTextMinSize = 16;
        speech.resizeTextMaxSize = 25;
        var divider = Rule(panel, "Divider", 0, -37, 0, 1, new Color32(68, 79, 65, 255));
        divider.anchorMin = speech.rectTransform.anchorMin;
        divider.anchorMax = speech.rectTransform.anchorMax;
        var leave = Box("Leave", panel, new Vector2(.055f, 0), 0, 25, 0, 0);
        KeyCap(leave, "Esc", 22, 0, 44);
        Label(leave, "略過", 76, 0, 64, 26, 16, Quiet);
        var next = Box("Advance", panel, new Vector2(.945f, 0), 0, 25, 0, 0);
        advance = Label(next, "", -164, 0, 178, 26, 17, Cream);
        advance.alignment = TextAnchor.MiddleRight;
        KeyCap(next, "空白鍵", -31, 0, 62);
        advanceKey = (RectTransform)next.GetChild(1);
        for (int i = -1; i <= 1; i++)
        {
            float size = i == 0 ? 8 : 4;
            Rule(panel, "Diamond", i * 17, -62, size, size, Gold).localRotation = Quaternion.Euler(0, 0, 45);
        }
        skipPrompt = BuildSkipPrompt(dialogue, "要略過這段對話嗎？", "繼續閱讀", ResumeDialogue, EndDialogue);
    }

    RectTransform BuildSkipPrompt(RectTransform parent, string question, string stay, UnityAction resume, UnityAction skip)
    {
        var shade = Box("Skip Confirmation", parent, Center, 0, 0, 0, 0);
        Stretch(shade, 0);
        shade.gameObject.AddComponent<Image>().color = new Color32(0, 5, 7, 192);
        var prompt = Box("Skip Prompt", shade, Center, 0, 0, 504, 204);
        Frame(prompt, Ink);
        Label(prompt, question, 0, 49, 464, 44, 28, Cream);
        Rule(prompt, "Divider", 0, 8, 436, 1, Edge);
        OptionButton(prompt, stay, -111, -44, 204, resume);
        OptionButton(prompt, "確認略過", 111, -44, 204, skip);
        shade.gameObject.SetActive(false);
        return shade;
    }

    Text Nameplate(RectTransform panel, float x, string name)
    {
        var plate = Box("Nameplate", panel, new Vector2(x, 1), 0, 10, 168, 38);
        Frame(plate, Jade);
        for (int i = -1; i <= 1; i += 2)
            Rule(plate, "Diamond", i * 84, 0, 7, 7, Gold).localRotation = Quaternion.Euler(0, 0, 45);
        return Label(plate, name, 0, 0, 155, 32, 19, Cream);
    }

    void ShowLine()
    {
        var line = conversation[lineIndex];
        bool right = line.speaker == Speaker.Hero;
        if (guestFrames == 2) guest.uvRect = new Rect(.5f*line.expression+.0475f,.19f,.405f,.81f);
        else
        {
            // The portraits share a 800 × 960 canvas, but not a common face centre.
            float center = speaking switch { 0 => .46f, 1 => .46f, 2 => .53f, 4 => .544f, 5 => .456f, 8 => .515f, _ => .5f };
            guest.uvRect = new Rect(center-.252f, .497f, .504f, .42f);
        }
        advanceKey.gameObject.SetActive(true);
        Color shade = new Color32(136, 142, 151, 255);
        guest.color = right ? shade : Color.white;
        hero.color = right ? Color.white : shade;
        guestName.color = right ? Quiet : Gold;
        heroName.color = right ? Gold : Quiet;
        lineStarted = Time.unscaledTimeAsDouble;
        Reveal(1);
    }

    void Reveal(int count)
    {
        string text = conversation[lineIndex].text;
        revealed = Mathf.Min(count, text.Length);
        if (revealed < text.Length)
        {
            // Keep the full line centered and wrapped while hiding the unread part.
            speech.text = text.Insert(revealed, "<color=#00000000>") + "</color>";
            advance.text = "顯示整句";
            return;
        }
        speech.text = text;
        advance.text = lineIndex == conversation.Length - 1 ? (offerChoices ? "選擇回應" : "結束對話") : "繼續";
    }

    void ReadDialogue(Keyboard keys)
    {
        // A click on the confirmation window belongs only to that window.
        if (Time.frameCount == resumeFrame || Time.frameCount == closeFrame) return;
        if (keys?.escapeKey.wasPressedThisFrame == true)
        {
            ButtonFeedback.PlayClick();
            if (skipPrompt.gameObject.activeSelf) ResumeDialogue();
            else
            {
                pausedAt = Time.unscaledTimeAsDouble;
                skipPrompt.gameObject.SetActive(true);
            }
            return;
        }
        if (skipPrompt.gameObject.activeSelf) return;
        if (replies && replies.gameObject.activeSelf)
        {
            if (keys?.upArrowKey.wasPressedThisFrame == true) FocusReply((replyFocus + 2) % 3);
            else if (keys?.downArrowKey.wasPressedThisFrame == true) FocusReply((replyFocus + 1) % 3);
            else if (keys?.enterKey.wasPressedThisFrame == true || keys?.spaceKey.wasPressedThisFrame == true) ChooseReply(replyFocus);
            else if (keys?.digit1Key.wasPressedThisFrame == true) ChooseReply(0);
            else if (keys?.digit2Key.wasPressedThisFrame == true) ChooseReply(1);
            else if (keys?.digit3Key.wasPressedThisFrame == true) ChooseReply(2);
            return;
        }
        bool pressed = keys?.spaceKey.wasPressedThisFrame == true || keys?.enterKey.wasPressedThisFrame == true ||
                       Mouse.current?.leftButton.wasPressedThisFrame == true;
        int length = conversation[lineIndex].text.Length;
        if (revealed < length)
        {
            int count = pressed ? length : 1 + (int)((Time.unscaledTimeAsDouble - lineStarted) * CharactersPerSecond);
            if (count > revealed) Reveal(count);
            return;
        }
        if (!pressed) return;
        if (++lineIndex < conversation.Length) ShowLine();
        else if (offerChoices) ShowReplies();
        else EndDialogue();
    }

    void ResumeDialogue()
    {
        resumeFrame = Time.frameCount;
        lineStarted += Time.unscaledTimeAsDouble - pausedAt;
        skipPrompt.gameObject.SetActive(false);
    }

    void EndDialogue()
    {
        skipPrompt.gameObject.SetActive(false);
        // Consume the closing input so Space cannot also jump or climb.
        closeFrame = Time.frameCount;
        dialogue.gameObject.SetActive(false);
        motor.ShowWorldCharacters(true);
        gameplay.gameObject.SetActive(true);
        ClosedThisFrame = true;
        if (conversation == Opening) OpenOptions(true);
        else
        {
            worldPoints.gameObject.SetActive(true);
            FinishVisit();
        }
    }
}
