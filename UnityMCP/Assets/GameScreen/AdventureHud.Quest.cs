using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed partial class AdventureHud
{
    [Serializable] sealed class Story { public string early = ""; public Talk[] talks = null; }
    [Serializable] sealed class Talk
    {
        public string name = "", model = "";
        public Line[] lines = null;
        public Answer[] answers = null;
        [NonSerialized] public int resident;
    }
    [Serializable] sealed class Line { public bool aaron = false; public string text = ""; }
    [Serializable] sealed class Answer { public string prompt = ""; public string[] reply = null; }

    // The first eight bits record unique visits. The Chief and lakeside scene each have their own bit.
    const int Chief = 8, Lake = 9, Villagers = (1 << Chief) - 1;
    static readonly Vector3 Landing = new Vector3(-452.9f, -5.1f, 729.7f);
    Story story;
    int visits, nextVisit, speaking = -1;
    bool offerChoices;
    RectTransform replies, tracker, nearPin, mapPin, worldPin;
    Text[] prompts;
    Text questName, destination, mapDestination, distanceLabel;
    Vector3 objective;
    int lastMetres = -1;

    static RectTransform Pin(RectTransform parent)
    {
        var pin = Rule(parent, "Journey marker", 0, 0, 15, 15, Ink);
        pin.localRotation = Quaternion.Euler(0, 0, 45);
        Rule(pin, "Gold", 0, 0, 12, 12, new Color32(255, 206, 99, 255));
        Rule(pin, "Core", 0, 0, 5, 5, Ink);
        return pin;
    }

    void StartIntroductions()
    {
        if (!motor.HasVillage) return;
        story = JsonUtility.FromJson<Story>(Resources.Load<TextAsset>("Journey/Introductions").text);
        for (int i = 0; i <= Chief; i++)
        {
            var talk = story.talks[i];
            talk.resident = Array.FindIndex(AdventurePlayer.residents, r => r.model == talk.model);
        }
        tracker = Box("Meet the villagers", hud, new Vector2(0, 1), 164, -276, 270, 63);
        var backing = tracker.gameObject.AddComponent<Image>();
        backing.color = new Color32(9, 25, 26, 214);
        backing.raycastTarget = false;
        tracker.SetSiblingIndex(1);
        Rule(tracker, "Gold edge", -134, 0, 2, 63, Gold);
        questName = Label(tracker, "", 0, 13, 244, 23, 15, Gold);
        destination = Label(tracker, "", -28, -12, 188, 26, 16, Cream);
        distanceLabel = Label(tracker, "", 83, -12, 78, 26, 15, Quiet);
        questName.alignment = destination.alignment = TextAnchor.MiddleLeft;
        distanceLabel.alignment = TextAnchor.MiddleRight;
        nearPin = Pin(nearbyMap.rectTransform);
        mapPin = Pin(panorama);
        mapDestination = Label(map, "", -89, -293, 99, 28, 15, Gold);
        worldPin = Pin(hud);
        worldPin.SetSiblingIndex(1);
        SetObjective();
        if (nextVisit == Lake) SetDusk(1);
    }

    void SetObjective()
    {
        int count = 0;
        nextVisit = Lake + 1;
        for (int i = Lake; i >= 0; i--)
        {
            if ((visits & (1 << i)) == 0) nextVisit = i;
            else if (i < Lake) count++;
        }
        bool active = nextVisit <= Lake;
        tracker.gameObject.SetActive(active);
        nearPin.gameObject.SetActive(active);
        mapPin.gameObject.SetActive(active);
        worldPin.gameObject.SetActive(false);
        mapDestination.text = active ? (nextVisit == Lake ? "寧靜湖" : story.talks[nextVisit].name) : "";
        if (!active) return;
        questName.text = nextVisit == Lake ? "返回寧靜湖" : $"拜訪村民　{count} / 9";
        destination.text = mapDestination.text;
        objective = nextVisit == Lake ? Landing : AdventurePlayer.residents[story.talks[nextVisit].resident].feet;
        mapPin.anchoredPosition = Vector2.Scale(AtlasPosition(objective) - Center, panorama.sizeDelta);
        lastMetres = -1;
    }

    void UpdateObjective()
    {
        if (story == null || nextVisit > Lake) return;
        Vector3 delta = objective - motor.ControlledPosition;
        int metres = Mathf.RoundToInt(delta.magnitude);
        if (metres != lastMetres)
        {
            lastMetres = metres;
            distanceLabel.text = metres + " 公尺";
        }
        nearPin.anchoredPosition = Vector2.ClampMagnitude(new Vector2(delta.x, delta.z) * (119 / NearSpan), 48);
        var camera = motor.GameCamera;
        Vector3 at = camera.WorldToViewportPoint(objective + Vector3.up * 2.42f);
        bool visible = !IsPanelOpen && at.z > 0 && at.x > .02f && at.x < .98f && at.y > .06f && at.y < .96f;
        worldPin.gameObject.SetActive(visible);
        if (visible) worldPin.anchorMin = worldPin.anchorMax = new Vector2(at.x, at.y);
    }

    int NearbyResident()
    {
        if (story == null || motor.Flying || motor.Swimming) return -1;
        for (int i = 0; i <= Chief; i++)
        {
            int id = story.talks[i].resident;
            if (motor.ResidentHere(id) && (motor.transform.position - AdventurePlayer.residents[id].feet).sqrMagnitude <= 2.45f * 2.45f)
                return i;
        }
        return -1;
    }

    void SpeakTo(int index)
    {
        speaking = index;
        if (index < Lake) motor.ShowResident(story.talks[index].resident, false);
        var talk = story.talks[index];
        bool early = index == Chief && (visits & Villagers) != Villagers;
        offerChoices = talk.answers.Length > 0;
        var lines = early ? new[] { (Speaker.Guest, 0, story.early) } :
            Array.ConvertAll(talk.lines, l => (l.aaron ? Speaker.Hero : Speaker.Guest, 0, l.text));
        string path = index == Lake ? "Journey/NaiwaPortraits" : "Journey/Villagers/" + talk.model + "Portrait";
        BeginDialogue(talk.name, Resources.Load<Texture2D>(path), index == Lake ? 2 : 1, lines);
    }

    int replyFocus;
    readonly Image[] replyBackground = new Image[3];

    void FocusReply(int index)
    {
        replyFocus = index;
        for (int i = 0; i < prompts.Length; i++)
        {
            replyBackground[i].color = index == i ? new Color32(44, 87, 79, 255) : new Color32(9, 26, 27, 247);
            prompts[i].color = index == i ? new Color32(255, 226, 157, 255) : Cream;
        }
    }

    void ShowReplies()
    {
        if (!replies)
        {
            replies = Box("Dialogue choices", stage, new Vector2(.24f, 1), 0, 96, 0, 166);
            replies.anchorMax = new Vector2(.76f, 1);
            prompts = new Text[3];
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                var row = Box("Reply", replies, Center, 0, 56 - 56 * i, 0, 50);
                row.anchorMin = new Vector2(0, .5f);
                row.anchorMax = new Vector2(1, .5f);
                var fill = replyBackground[i] = Frame(row, Ink);
                ButtonFor(row, fill, () => ChooseReply(index), false);
                var hover = row.gameObject.AddComponent<EventTrigger>();
                var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
                enter.callback.AddListener(_ => FocusReply(index));
                hover.triggers.Add(enter);
                var key = Box("Number", row, new Vector2(0, .5f), 26, 0, 30, 30);
                Frame(key, Jade);
                Label(key, (i+1).ToString(), 0, 0, 28, 28, 17, Gold);
                var label = prompts[i] = Label(row, "", 20, 0, -66, 46, 19, Cream);
                label.rectTransform.anchorMin = new Vector2(0, .5f);
                label.rectTransform.anchorMax = new Vector2(1, .5f);
                label.alignment = TextAnchor.MiddleLeft;
                label.horizontalOverflow = HorizontalWrapMode.Wrap;
                label.verticalOverflow = VerticalWrapMode.Truncate;
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 14;
                label.resizeTextMaxSize = 19;
            }
        }
        var answers = story.talks[speaking].answers;
        for (int i = 0; i < prompts.Length; i++) prompts[i].text = answers[i].prompt;
        guestName.color = Quiet;
        heroName.color = Gold;
        guest.color = new Color32(189, 194, 189, 255);
        hero.color = Color.white;
        advanceKey.gameObject.SetActive(false);
        advance.text = "1 / 2 / 3　選擇回應";
        FocusReply(0);
        replies.gameObject.SetActive(true);
    }

    void ChooseReply(int index)
    {
        if (!replies.gameObject.activeSelf || skipPrompt.gameObject.activeSelf) return;
        replies.gameObject.SetActive(false);
        resumeFrame = Time.frameCount;
        var answer = story.talks[speaking].answers[index];
        offerChoices = index != 2;
        conversation = new (Speaker, int, string)[1 + answer.reply.Length];
        conversation[0] = (Speaker.Hero, 0, answer.prompt);
        for (int i = 0; i < answer.reply.Length; i++) conversation[i + 1] = (Speaker.Guest, 0, answer.reply[i]);
        lineIndex = 0;
        ShowLine();
    }

    void FinishVisit()
    {
        if (speaking < 0) return;
        int id = speaking;
        if (id < Lake) motor.ShowResident(story.talks[id].resident, true);
        speaking = -1;
        offerChoices = false;
        if (replies) replies.gameObject.SetActive(false);
        if ((visits & (1 << id)) != 0 || (id == Chief && (visits & Villagers) != Villagers)) return;
        visits |= 1 << id;
        SetObjective();
        Autosave();
        if (id == Chief) StartCoroutine(Twilight());
        if (id == Lake) StartCoroutine(ClosingShot());
    }

    void SetDusk(float level) => Shader.SetGlobalFloat("_HV_Dusk", level);
    void OnDestroy() { if (story != null) SetDusk(0); }

    IEnumerator Twilight()
    {
        for (float t = 0; t < 1; t += Time.deltaTime / 6)
        {
            SetDusk(Mathf.SmoothStep(0, 1, t));
            yield return null;
        }
        SetDusk(1);
    }

    IEnumerator ClosingShot()
    {
        playingFilm = true;
        gameplay.gameObject.SetActive(false);
        worldPoints.gameObject.SetActive(false);
        var cam = motor.GameCamera.transform;
        var start = motor.transform.position;
        var towards = (AdventurePlayer.LakeFountain - start);
        towards.y = 0;
        towards.Normalize();
        var across = Vector3.Cross(Vector3.up, towards);
        var pet = WingCompanion.Summon();
        float yaw = Quaternion.LookRotation(towards).eulerAngles.y;
        pet.Place(start + across * 1.06f + Vector3.up * 1.25f, yaw);
        var card = Box("Prologue End", gameplay.parent, Center, 0, 0, 0, 0);
        Stretch(card, 0);
        var dark = card.gameObject.AddComponent<Image>();
        var title = Label(card, "隱村　封山桃源　·　序章完", 0, 0, 900, 90, 32, Cream);
        bool fading = false;
        for (float t = 0; t <= 10; t += Time.unscaledDeltaTime)
        {
            if (!fading && t >= 3.3f) { JourneyMusic.Quiet(); fading = true; }
            float pull = Mathf.SmoothStep(0, 1, t / 6);
            cam.position = start - towards * (3.7f + 4.4f * pull) + Vector3.up * (1.64f + 2.98f * pull) + across * (.6f + pull);
            cam.LookAt(start + towards * (3 + 5 * pull) + Vector3.up * (1.22f + pull * .53f));
            motor.LookOverLake(yaw);
            pet.Hover();
            dark.color = new Color(.018f, .045f, .055f, Mathf.SmoothStep(0, 1, (t - 4.7f) / 1.6f));
            title.color = Color.Lerp(Color.clear, Cream, Mathf.SmoothStep(0, 1, (t - 6) / .85f) * Mathf.Clamp01(10 - t));
            yield return null;
        }
        Destroy(pet.gameObject);
        SetDusk(0);
        JourneyMusic.Explore(motor);
        playingFilm = false;
        gameplay.gameObject.SetActive(true);
        worldPoints.gameObject.SetActive(true);
        for (float t = 0; t < 1; t += Time.unscaledDeltaTime)
        {
            dark.color = Color.Lerp(Ink, Color.clear, t);
            yield return null;
        }
        Destroy(card.gameObject);
    }
}
