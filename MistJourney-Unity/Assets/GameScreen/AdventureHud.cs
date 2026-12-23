using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

[DefaultExecutionOrder(-50)]
public sealed partial class AdventureHud : MonoBehaviour
{
    [SerializeField] private Font menuFont;
    [SerializeField] private Transform player;

    private static readonly Color Jade = new Color32(20, 43, 39, 255);
    private static readonly Color Edge = new Color32(169, 141, 91, 255);
    private static readonly Color Gold = new Color32(205, 181, 127, 255);
    private static readonly Color Cream = new Color32(239, 231, 206, 255);
    private static readonly Color Quiet = new Color32(164, 177, 160, 255);
    private static readonly Color Ink = new Color32(10, 21, 21, 255);
    private static readonly Vector2 Center = new Vector2(.5f, .5f);

    private RectTransform overlay, map, bag, marker, compass, hud;
    private Text coordinates, lookHint;
    float hintUntil;
    private AdventurePlayer motor;
    private Text sprintStatus;
    public bool IsPanelOpen => InStory || OptionsOpen || WheelOpen || (overlay != null && overlay.gameObject.activeSelf);

    private void Awake()
    {
        menuFont = TitleMenu.VillageFont;
        motor = player.GetComponent<AdventurePlayer>();
        var canvas = new GameObject("Adventure Canvas", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvas.transform.SetParent(transform, false);
        canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.matchWidthOrHeight = .55f;
        canvas.GetComponent<Canvas>().pixelPerfect = true;
        if (FindAnyObjectByType<EventSystem>() == null)
        {
            var events = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.GetComponent<EventSystem>().sendNavigationEvents = false;
            events.transform.SetParent(transform, false);
        }
        var root = Box("Gameplay", canvas.transform, Center, 0, 0, 0, 0);
        Stretch(root, 0);
        gameplay = root;
        hud = Box("Exploration", root, Center, 0, 0, 0, 0);
        Stretch(hud, 0);
        lookHint = Outlined(Label(hud,"",0,0,810,32,16,Cream));
        var hint = lookHint.rectTransform;
        hint.anchorMin = hint.anchorMax = new Vector2(.5f,0);
        hint.anchoredPosition = new Vector2(0,40);
        BuildInteractions(hud);
        BuildWheel(root);
        BuildWindows(root);
        BuildShortcut(hud, true);
        BuildShortcut(hud, false);
        wheelLayer.SetAsLastSibling();
        BuildOptions(root);
        overlay.gameObject.SetActive(false);
    }

    private readonly RectTransform[] shortcuts = new RectTransform[2];

    private void BuildShortcut(RectTransform root, bool isMap)
    {
        var anchor = new Vector2(isMap ? 0 : 1, 1);
        var tile = Box(isMap ? "Map Button" : "Bag Button", root, anchor,
            isMap ? 113 : -78, isMap ? -120 : -85, isMap ? 166 : 102, isMap ? 190 : 122);
        shortcuts[isMap ? 0 : 1] = tile;
        var hit = tile.gameObject.AddComponent<Image>();
        hit.color = Color.clear;
        var face = Art(tile, isMap ? "Dial" : "Satchel", 0, 15, isMap ? 162 : 88);
        if (isMap)
        {
            BuildNearbyMap(tile);
            compass = Art(tile, "North", 0, 15, 25).rectTransform;
            Outlined(Label(tile,"北",0,81,24,18,12,Cream));
            travel = Outlined(Label(tile,"",0,-105,212,24,15,Cream));
            sprintStatus = Outlined(Label(tile,"衝刺",0,-106,120,24,16,Gold));
            sprintStatus.gameObject.SetActive(false);
        }
        float y = isMap ? -76 : -42;
        Outlined(Label(tile, isMap ? "地圖" : "行囊", -16, y, 50, 30, 19, Cream));
        KeyCap(tile, isMap ? "M" : "B", 27, y, 25);
        ButtonFor(tile, face, () => ToggleWindow(isMap));
    }

    static Text Outlined(Text label)
    {
        var outline = label.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color32(4, 16, 18, 246);
        outline.effectDistance = new Vector2(1.35f, -1.35f);
        return label;
    }

    private static RawImage Art(Transform parent, string asset, float x, float y, float size)
    {
        var rect = Box(asset, parent, Center, x, y, size, size);
        var image = rect.gameObject.AddComponent<RawImage>();
        image.texture = Resources.Load<Texture2D>("Journey/" + asset);
        image.raycastTarget = false;
        return image;
    }

    private void BuildWindows(RectTransform root)
    {
        overlay = Box("Window Layer", root, Center, 0, 0, 0, 0);
        Stretch(overlay, 0);
        var scrim = overlay.gameObject.AddComponent<Image>();
        ButtonFor(overlay, scrim, CloseWindow, false);
        overlay.GetComponent<Button>().transition = Selectable.Transition.None;
        scrim.color = new Color32(0, 0, 0, 158);
        var frame = Box("Window", overlay, Center, 0, 0, 394, 354);
        Frame(frame, Ink);
        for (int x=-1; x<=1; x+=2)
        for (int y=-1; y<=1; y+=2)
        {
            Rule(frame,"Trim",x*178,y*171,26,1,Gold);
            Rule(frame,"Trim",x*191,y*158,1,26,Gold);
            var tip=Box("Corner",frame,Center,x*191,y*171,5,5);
            tip.localRotation=Quaternion.Euler(0,0,45);
            tip.gameObject.AddComponent<Image>().color=Gold;
        }
        frame.gameObject.AddComponent<EventTrigger>();
        var close = Box("Close", frame, Center, 155, 145, 34, 34);
        var closeFill = Frame(close, Jade);
        Icon(close, AdventureHudSymbol.Shape.Close, 0, 0, 24, Cream);
        ButtonFor(close, closeFill, CloseWindow);
        Rule(frame, "Divider", 0, 116, 346, 1, Edge);
        BuildVillageMap();
        bag = Box("Bag Content", frame, Center, 0, 0, 0, 0);
        Art(bag,"Satchel",-151,145,42);
        Label(bag, "行囊", -91, 145, 80, 40, 25, Cream);
        bagCount = Label(bag, "0 / 15", 92, 144, 94, 32, 16, Gold);
        for (int i=0; i<slots.Length; i++)
        {
            var slot = slots[i] = Box("Slot " + (i+1),bag,Center,(i%5-2)*65,67-(i/5)*65,56,56);
            Frame(slot, Jade);
        }
        bagSummary = Label(bag, "行囊裡還沒有物品", 0, -133, 344, 36, 18, Quiet);
    }

    static readonly string[] ActionNames = {"漫步", "前空翻", "後空翻", "伏地挺身", "托馬斯迴旋", "太空步"};
    static readonly Key[] NumberKeys = {Key.Digit1,Key.Digit2,Key.Digit3,Key.Digit4,Key.Digit5,Key.Digit6};
    RectTransform wheelLayer, wheel, wedge;
    Text wheelTitle, wheelHint, actionLabel, travel;
    readonly Text[] optionNames = new Text[6];
    readonly RectTransform[] poses = new RectTransform[6];
    int selected = -1, request = -1;
    Vector2 lastMouse;
    float displayX = float.NaN, displayZ = float.NaN, displayHeight = -1;
    bool WheelOpen => wheelLayer != null && wheelLayer.gameObject.activeSelf;
    public bool ClosedThisFrame { get; private set; }

    public int ConsumeAction()
    {
        int action = request;
        request = -1;
        return action;
    }

    public void ShowAction(int action) => actionLabel.text = action < 0 ? "動作" : ActionNames[action];

    void BuildWheel(RectTransform root)
    {
        var button = actionButton = Box("Action Wheel Button",hud,Vector2.one,-228,-85,172,122);
        button.gameObject.AddComponent<Image>().color = Color.clear;
        var emblem = Art(button,"Gesture",0,15,88);
        KeyCap(button,"Tab",52,-42,40);
        actionLabel = Outlined(Label(button,"動作",-20,-42,116,30,18,Cream));
        ButtonFor(button,emblem,ToggleWheel);

        wheelLayer = Box("Action Wheel",root,Center,0,0,0,0);
        Stretch(wheelLayer,0);
        wheelLayer.gameObject.AddComponent<Image>().color = new Color32(0,6,8,181);
        wheel = Art(wheelLayer,"Wheel",0,9,540).rectTransform;
        wedge = Art(wheel,"Wedge",0,0,540).rectTransform;
        for (int i=0; i<6; i++)
        {
            float angle = i*Mathf.PI/3;
            Vector2 dir = new Vector2(Mathf.Sin(angle),Mathf.Cos(angle));
            var pos = dir * 159;
            poses[i] = Art(wheel,"Pose"+i,pos.x,pos.y+14,65).rectTransform;
            optionNames[i] = Label(wheel,ActionNames[i],pos.x,pos.y-30,125,34,20,Cream);
            // Each hotkey sits inside its sector, along the outside arc.
            Vector2 number = dir * 228;
            var badge = Box("Option "+(i+1),wheel,Center,number.x,number.y,20,20);
            badge.localRotation=Quaternion.Euler(0,0,45);
            Frame(badge,Ink);
            Label(wheel,(i+1).ToString(),number.x,number.y,21,23,14,Gold);
        }
        wheelTitle = Label(wheel,"動作",0,19,140,40,22,Cream);
        wheelHint = Label(wheel,"選擇動作",0,-19,142,30,15,Gold);
        Label(wheel,"1–6  快速選擇      ·      Tab / Esc  關閉",0,-298,465,34,17,Gold);
        wheelLayer.gameObject.SetActive(false);
    }

    void ToggleWheel()
    {
        if (motor.Flying || OptionsOpen) return;
        if (WheelOpen) { CloseWheel(); return; }
        CloseWindow();
        wheelLayer.gameObject.SetActive(true);
        lastMouse = Mouse.current?.position.ReadValue() ?? Vector2.zero;
        SelectSector(-1);
    }

    void CloseWheel()
    {
        if (!WheelOpen) return;
        wheelLayer.gameObject.SetActive(false);
        ClosedThisFrame = true;
    }

    void SelectSector(int value)
    {
        selected=value;
        wedge.gameObject.SetActive(value>=0);
        wedge.localRotation = Quaternion.Euler(0,0,-60f*value);
        for (int i=0; i<6; i++)
        {
            optionNames[i].color=i==value ? Color.white : Cream;
            poses[i].localScale = Vector3.one * (i==value ? 1.09f : 1);
        }
        wheelTitle.text=value<0 ? "動作" : ActionNames[value];
        wheelHint.text=value<0 ? "選擇動作" : "點擊確認";
    }

    void Choose(int value)
    {
        if (value >= 0 && value < 6)
        {
            ButtonFeedback.PlayClick();
            request=value;
        }
        CloseWheel();
    }

    int SectorAt(Vector2 screen)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(wheel,screen,null,out Vector2 local);
        if (local.sqrMagnitude < 84*84 || local.sqrMagnitude > 260*260) return -1;
        return Mathf.FloorToInt((Mathf.Atan2(local.x,local.y)*Mathf.Rad2Deg+390)/60)%6;
    }

    void UpdateWheel(Keyboard keys)
    {
        var mouse = Mouse.current;
        if (mouse != null)
        {
            Vector2 pointer = mouse.position.ReadValue();
            if (mouse.rightButton.wasPressedThisFrame) { CloseWheel(); return; }
            if (pointer != lastMouse || mouse.leftButton.wasPressedThisFrame)
            {
                lastMouse = pointer;
                int index = SectorAt(pointer);
                if (index != selected) SelectSector(index);
                if (mouse.leftButton.wasPressedThisFrame) { Choose(index); return; }
            }
            float scroll = mouse.scroll.ReadValue().y;
            if (scroll != 0) SelectSector(selected<0 ? 0 : (selected+(scroll>0?5:1))%6);
        }
        if (keys == null) return;
        for (int i=0;i<6;i++)
            if (keys[NumberKeys[i]].wasPressedThisFrame) { Choose(i); return; }
        if (keys.leftArrowKey.wasPressedThisFrame || keys.upArrowKey.wasPressedThisFrame)
            SelectSector(selected<0 ? 0 : (selected+5)%6);
        if (keys.rightArrowKey.wasPressedThisFrame || keys.downArrowKey.wasPressedThisFrame)
            SelectSector(selected<0 ? 0 : (selected+1)%6);
        if (selected>=0 && keys.enterKey.wasPressedThisFrame) Choose(selected);
    }


    private void Update()
    {
        ClosedThisFrame=false;
        if (playingFilm) return;
        var keyboard = Keyboard.current;
        if (UpdateSaves(keyboard)) return;
        if (InDialogue) { ReadDialogue(keyboard); return; }
        actionButton.gameObject.SetActive(!motor.Flying);
        if (OptionsOpen)
        {
            if (intro)
            {
                if (keyboard?.enterKey.wasPressedThisFrame == true || keyboard?.spaceKey.wasPressedThisFrame == true)
                {
                    ButtonFeedback.PlayClick();
                    NextTutorial();
                }
                else if (keyboard?.escapeKey.wasPressedThisFrame == true && !introPage.gameObject.activeSelf)
                    PreviousTutorial();
            }
            else if (keyboard?.escapeKey.wasPressedThisFrame == true || keyboard?.f1Key.wasPressedThisFrame == true)
            {
                ButtonFeedback.PlayClick();
                CloseOptions();
            }
            return;
        }
        if (keyboard?.f1Key.wasPressedThisFrame == true)
        {
            ButtonFeedback.PlayClick();
            OpenOptions(false);
            return;
        }
        if (keyboard?.escapeKey.wasPressedThisFrame == true)
        {
            ClosedThisFrame=IsPanelOpen;
            if (IsPanelOpen) ButtonFeedback.PlayClick();
            CloseWheel();
            CloseWindow();
        }
        else if (keyboard?.tabKey.wasPressedThisFrame == true && !motor.Flying)
        {
            ButtonFeedback.PlayClick();
            ToggleWheel();
        }
        else if (keyboard?.mKey.wasPressedThisFrame == true || keyboard?.bKey.wasPressedThisFrame == true)
        {
            ButtonFeedback.PlayClick();
            ToggleWindow(keyboard.mKey.wasPressedThisFrame);
        }
        else if (WheelOpen) UpdateWheel(keyboard);
        if (player == null) return;
        UpdateInteraction(keyboard);
        if (InDialogue) return;
        bool showSprint = motor.SprintEnabled && !motor.Flying && !IsPanelOpen;
        if (sprintStatus.gameObject.activeSelf != showSprint) sprintStatus.gameObject.SetActive(showSprint);
        bool free = motor.FreePointer;
        string tip = motor.Flying ? "空白鍵  上升    ·    左 Ctrl  下降    ·    F  拾取    ·    P  召回"
            : motor.Swimming ? "W A S D  游泳    ·    空白鍵  上浮    ·    左 Ctrl  下潛    ·    滑鼠右鍵  快游"
            : free ? "按一下滑鼠，繼續控制鏡頭"
            : "滑鼠  環視    ·    滾輪  遠近    ·    Alt  游標    ·    P  奈娃    ·    F  互動";
        if (lookHint.text != tip) lookHint.text = tip;
        float alpha = IsPanelOpen || (!motor.Flying && !motor.Swimming && Screen.width < Screen.height * 1.57f) ? 0 :
                      free || motor.Flying || motor.Swimming ? 1 : Mathf.Clamp01(hintUntil - Time.unscaledTime);
        lookHint.canvasRenderer.SetAlpha(alpha);
    }

    private void ToggleWindow(bool showMap)
    {
        CloseWheel();
        if (IsPanelOpen && map.gameObject.activeSelf == showMap)
        {
            CloseWindow();
            return;
        }
        map.gameObject.SetActive(showMap);
        bag.parent.gameObject.SetActive(!showMap);
        shortcuts[0].localScale = Vector3.one * (showMap ? 1.045f : 1);
        shortcuts[1].localScale = Vector3.one * (showMap ? 1 : 1.045f);
        if (showMap) ArrangeStops();
        overlay.gameObject.SetActive(true);
    }

    private void CloseWindow()
    {
        shortcuts[0].localScale = shortcuts[1].localScale = Vector3.one;
        overlay.gameObject.SetActive(false);
    }
    private void KeyCap(RectTransform parent, string text, float x, float y, float width)
    {
        var key = Box("Key " + text, parent, Center, x, y, width, 24);
        Frame(key, Jade);
        Label(key, text, 0, 0, width, 22, 14, Gold);
    }

    private Text Label(RectTransform parent, string text, float x, float y, float width, float height,
                       int size, Color color) => MakeLabel(menuFont, parent, text, x, y, width, height, size, color);

    static Text MakeLabel(Font font, RectTransform parent, string text, float x, float y, float width, float height,
                          int size, Color color)
    {
        var rect = Box(string.IsNullOrEmpty(text) ? "Coordinates" : text, parent, Center, x, y, width, height);
        var label = rect.gameObject.AddComponent<Text>();
        label.font = font;
        label.text = text;
        label.fontSize = size;
        label.color = color;
        label.alignment = TextAnchor.MiddleCenter;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.raycastTarget = false;
        return label;
    }

    private static RectTransform Icon(RectTransform parent, AdventureHudSymbol.Shape shape, float x,
                                      float y, float size, Color color)
    {
        var rect = Box(shape.ToString(), parent, Center, x, y, size, size);
        var image = rect.gameObject.AddComponent<AdventureHudSymbol>();
        image.shape = shape;
        image.color = color;
        image.raycastTarget = false;
        return rect;
    }

    private static Image Frame(RectTransform rect, Color fill)
    {
        var border = rect.gameObject.AddComponent<Image>();
        border.color = Edge;
        var inner = Box("Fill", rect, Center, 0, 0, 0, 0);
        Stretch(inner, 1);
        var image = inner.gameObject.AddComponent<Image>();
        image.color = fill;
        image.raycastTarget = false;
        return image;
    }

    private static void ButtonFor(RectTransform rect, Graphic fill, UnityAction click, bool animate = true)
    {
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = fill;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        var colors = button.colors;
        colors.highlightedColor = new Color(1.16f, 1.16f, 1.1f);
        colors.pressedColor = new Color(.7f,.95f,.9f);
        colors.selectedColor = Color.white;
        colors.fadeDuration = .08f;
        button.colors = colors;
        ButtonFeedback.Attach(button, animate);
        if (click != null) button.onClick.AddListener(click);
    }

    private static RectTransform Rule(RectTransform root, string name, float x, float y, float width, float height, Color color)
    {
        var image = Box(name, root, Center, x, y, width, height).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image.rectTransform;
    }

    private static RectTransform Box(string name, Transform parent, Vector2 anchor,
                                     float x, float y, float width, float height)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.gameObject.layer = 5;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = anchor;
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(x, y);
        return rect;
    }

    private static void Stretch(RectTransform rect, float inset)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.one * inset;
        rect.offsetMax = Vector2.one * -inset;
    }
}



