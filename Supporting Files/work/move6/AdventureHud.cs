using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

[DefaultExecutionOrder(-50)]
public sealed class AdventureHud : MonoBehaviour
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

    private RectTransform overlay, map, bag, marker, compass, trail;
    private Text coordinates, lookHint;
    float hintUntil;
    private bool jumpPressed;
    private AdventurePlayer motor;
    public bool LeftHeld { get; private set; }
    public bool RightHeld { get; private set; }
    public bool BackHeld { get; private set; }
    public bool IsPanelOpen => WheelOpen || (overlay != null && overlay.gameObject.activeSelf);
    public bool RunHeld { get; private set; }
    public bool SprintHeld { get; private set; }

    public bool ConsumeJumpPress()
    {
        bool pressed = jumpPressed;
        jumpPressed = false;
        return pressed;
    }

    private void Awake()
    {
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
        var root = (RectTransform)canvas.transform;
        BuildControls(root);
        lookHint = Label(root,"",0,0,390,30,15,Quiet);
        var hint = lookHint.rectTransform;
        hint.anchorMin = hint.anchorMax = new Vector2(.5f,0);
        hint.anchoredPosition = new Vector2(0,40);
        hintUntil = Time.unscaledTime + 7;
        BuildWheel(root);
        BuildWindows(root);
        BuildShortcut(root, true);
        BuildShortcut(root, false);
        wheelLayer.SetAsLastSibling();
        overlay.gameObject.SetActive(false);
    }

    private readonly RectTransform[] motion = new RectTransform[6];
    private readonly Image[] highlights = new Image[6];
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
            compass = Art(tile, "North", 0, 15, 30).rectTransform;
            Label(tile,"N",0,81,24,18,12,Cream);
            travel = Label(tile,"",0,-105,212,24,15,Quiet);
        }
        float y = isMap ? -76 : -42;
        Label(tile, isMap ? "地圖" : "背包", -15, y, 48, 30, 19, Cream);
        KeyCap(tile, isMap ? "M" : "B", 24, y, 25);
        ButtonFor(tile, face, () => ToggleWindow(isMap));
    }

    private static RawImage Art(Transform parent, string asset, float x, float y, float size)
    {
        var rect = Box(asset, parent, Center, x, y, size, size);
        var image = rect.gameObject.AddComponent<RawImage>();
        image.texture = Resources.Load<Texture2D>("Journey/" + asset);
        image.raycastTarget = false;
        return image;
    }

    private void BuildControls(RectTransform root)
    {
        var steps = Box("Walk Controls",root,Vector2.zero,310,82,318,114);
        MakeControl(steps,3,"向左","A","StepLeft",-105,null,down => LeftHeld=down);
        MakeControl(steps,4,"向後","S","StepBack",0,null,down => BackHeld=down);
        MakeControl(steps,5,"向右","D","StepRight",105,null,down => RightHeld=down);
        var controls = Box("Movement Controls", root, Vector2.right, -193, 82, 330, 114);
        MakeControl(controls, 0, "跑步", "W", "Jog", -109, null, down => RunHeld = down);
        MakeControl(controls, 1, "快跑", "W + 右鍵", "Dash", 0, null, down => SprintHeld = down);
        MakeControl(controls, 2, "跳躍", "Space", "Jump", 109, () => jumpPressed = true, null);
    }

    private void MakeControl(RectTransform parent, int index, string label, string key, string art,
                             float x, UnityAction click, UnityAction<bool> hold)
    {
        var button = Box(label, parent, Center, x, 0, 103, 116);
        button.gameObject.AddComponent<Image>().color = Color.clear;
        var emblem = Art(button, art, 0, 20, 74);
        motion[index] = emblem.rectTransform;
        float width = index == 1 ? 87 : index == 2 ? 63 : 31;
        var keycap = Box("Key " + key,button,Center,0,-11,width,24);
        highlights[index] = Frame(keycap,Jade);
        Label(keycap,key,0,0,width,25,15,Cream);
        Label(button,label,0,-39,94,28,18,Cream);
        ButtonFor(button,emblem,click);
        if (hold == null) return;
        var events = button.gameObject.AddComponent<EventTrigger>();
        Hook(events, EventTriggerType.PointerDown, data =>
        {
            if (((PointerEventData)data).button == PointerEventData.InputButton.Left && !IsPanelOpen)
                hold(true);
        });
        Hook(events, EventTriggerType.PointerUp, data => hold(false));
        Hook(events, EventTriggerType.PointerExit, data => hold(false));
        Hook(events, EventTriggerType.Cancel, data => hold(false));
    }

    public void SetMotion(bool running, bool sprinting, bool jumping, Vector2 input = default)
    {
        for (int i=0; i<motion.Length; i++)
        {
            bool on = !IsPanelOpen && (i switch {
                0 => running, 1 => sprinting, 2 => jumping,
                3 => input.x < 0, 4 => input.y < 0, _ => input.x > 0
            });
            float t = 1 - Mathf.Exp(-25 * Time.unscaledDeltaTime);
            highlights[i].color = Color.Lerp(highlights[i].color, on ? (Color)new Color32(34,128,111,255) : Jade, t);
            motion[i].localScale = Vector3.Lerp(motion[i].localScale,Vector3.one * (on ? 1.12f : 1f),t);
        }
    }

    private static void Hook(EventTrigger trigger, EventTriggerType type, UnityAction<BaseEventData> action)
    {
        var entry = new EventTrigger.Entry { eventID = type };
        entry.callback.AddListener(action);
        trigger.triggers.Add(entry);
    }

    private void BuildWindows(RectTransform root)
    {
        overlay = Box("Window Layer", root, Center, 0, 0, 0, 0);
        Stretch(overlay, 0);
        var scrim = overlay.gameObject.AddComponent<Image>();
        ButtonFor(overlay, scrim, CloseWindow);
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
        map = Box("Map Content", frame, Center, 0, 0, 0, 0);
        Art(map,"Dial",-151,145,42);
        Label(map, "地圖", -91, 145, 80, 40, 25, Cream);
        var grid = Box("Local Grid", map, Center, 0, -7, 198, 198);
        trail = Rule(grid, "Origin to player", 0, 0, 2, 0, new Color32(105,211,182,255));
        Label(grid, "起點", 37, -12, 50, 26, 14, Quiet);
        var gridImage = grid.gameObject.AddComponent<AdventureHudSymbol>();
        gridImage.shape = AdventureHudSymbol.Shape.Grid;
        gridImage.color = new Color32(62, 96, 87, 255);
        gridImage.raycastTarget = false;
        Label(map, "N", 0, 103, 30, 16, 13, Gold);
        Label(map, "S", 0, -116, 30, 16, 13, Gold);
        Label(map, "W", -114, -7, 24, 18, 13, Gold);
        Label(map, "E", 114, -7, 24, 18, 13, Gold);
        marker = Art(grid,"North",0,0,25).rectTransform;
        coordinates = Label(map, "", 0, -145, 340, 32, 17, Quiet);
        bag = Box("Bag Content", frame, Center, 0, 0, 0, 0);
        Art(bag,"Satchel",-151,145,42);
        Label(bag, "背包", -91, 145, 80, 40, 25, Cream);
        Label(bag, "0 / 15", 92, 144, 94, 32, 16, Gold);
        for (int i=0; i<15; i++)
        {
            var slot = Box("Slot " + (i+1),bag,Center,(i%5-2)*65,67-(i/5)*65,56,56);
            Frame(slot, Jade);
        }
        Label(bag, "尚無物品", 0, -133, 220, 36, 19, Quiet);
    }

    static readonly string[] ActionNames = {"走路", "前空翻", "後空翻", "伏地挺身", "霹靂舞", "太空漫步"};
    static readonly Key[] NumberKeys = {Key.Digit1,Key.Digit2,Key.Digit3,Key.Digit4,Key.Digit5,Key.Digit6};
    RectTransform wheelLayer, wheel, wedge;
    Text wheelTitle, wheelHint, actionLabel, travel;
    readonly Text[] optionNames = new Text[6];
    readonly RectTransform[] poses = new RectTransform[6];
    int selected = -1, request = -1;
    Vector2 lastMouse;
    float displayX = float.NaN, displayZ = float.NaN;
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
        var button = Box("Action Wheel Button",root,Vector2.zero,86,82,116,116);
        button.gameObject.AddComponent<Image>().color = Color.clear;
        var emblem = Art(button,"Gesture",0,20,74);
        KeyCap(button,"Tab",0,-11,51);
        actionLabel = Label(button,"動作",0,-39,119,28,18,Cream);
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
            Vector2 number = dir * 218;
            var badge = Box("Option "+(i+1),wheel,Center,number.x,number.y,20,20);
            badge.localRotation=Quaternion.Euler(0,0,45);
            Frame(badge,Ink);
            Label(wheel,(i+1).ToString(),number.x,number.y,21,23,14,Gold);
        }
        wheelTitle = Label(wheel,"動作",0,23,140,40,24,Cream);
        wheelHint = Label(wheel,"選擇動作",0,-24,142,30,15,Gold);
        Label(wheel,"1 – 6  快選      ·      Tab / Esc  關閉",0,-298,465,34,17,Gold);
        wheelLayer.gameObject.SetActive(false);
    }

    void ToggleWheel()
    {
        if (WheelOpen) { CloseWheel(); return; }
        CloseWindow();
        ResetControls();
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
        if (value >= 0 && value < 6) request=value;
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
        var keyboard = Keyboard.current;
        if (keyboard?.escapeKey.wasPressedThisFrame == true)
        {
            ClosedThisFrame=IsPanelOpen;
            CloseWheel();
            CloseWindow();
        }
        else if (keyboard?.tabKey.wasPressedThisFrame == true) ToggleWheel();
        else if (keyboard?.mKey.wasPressedThisFrame == true) ToggleWindow(true);
        else if (keyboard?.bKey.wasPressedThisFrame == true) ToggleWindow(false);
        else if (WheelOpen) UpdateWheel(keyboard);
        if (player == null) return;
        // Keep the displacement legible on the temporary black stage.
        float x = Mathf.Round(player.position.x*10)*.1f;
        float z = Mathf.Round(player.position.z*10)*.1f;
        if (x!=displayX || z!=displayZ)
        {
            displayX=x;
            displayZ=z;
            travel.text = $"X  {x:0.0}    Z  {z:0.0}";
        }
        bool free = motor.FreePointer;
        string tip = free ? "點擊畫面恢復視角控制" : "滑鼠轉動視角   ·   按住 Alt 顯示游標";
        if (lookHint.text != tip) lookHint.text = tip;
        float alpha = IsPanelOpen || Screen.width < Screen.height * 1.57f ? 0 :
                      free ? 1 : Mathf.Clamp01(hintUntil - Time.unscaledTime);
        lookHint.canvasRenderer.SetAlpha(alpha);
        compass.localRotation = Quaternion.Euler(0, 0, -motor.ViewYaw);
        if (!overlay.gameObject.activeSelf || !map.gameObject.activeSelf) return;
        Vector3 position = player.position;
        // Keep the origin and player on the map at every distance. North is world +Z.
        float extent = Mathf.Max(16, Mathf.NextPowerOfTwo(Mathf.CeilToInt(
            Mathf.Max(Mathf.Abs(position.x), Mathf.Abs(position.z)))) );
        marker.anchoredPosition = new Vector2(position.x, position.z) * (90 / extent);
        marker.localRotation = Quaternion.Euler(0,0,-motor.FacingDegrees);
        trail.sizeDelta = new Vector2(2, marker.anchoredPosition.magnitude);
        trail.localRotation = Quaternion.Euler(0,0,Vector2.SignedAngle(Vector2.up,marker.anchoredPosition));
        trail.anchoredPosition = marker.anchoredPosition * .5f;
        string location = $"X  {position.x:0.0}     Z  {position.z:0.0}";
        if (coordinates.text != location) coordinates.text = location;
    }

    private void ToggleWindow(bool showMap)
    {
        CloseWheel();
        if (IsPanelOpen && map.gameObject.activeSelf == showMap)
        {
            CloseWindow();
            return;
        }
        ResetControls();
        map.gameObject.SetActive(showMap);
        bag.gameObject.SetActive(!showMap);
        shortcuts[0].localScale = Vector3.one * (showMap ? 1.045f : 1);
        shortcuts[1].localScale = Vector3.one * (showMap ? 1 : 1.045f);
        overlay.gameObject.SetActive(true);
    }

    private void CloseWindow()
    {
        shortcuts[0].localScale = shortcuts[1].localScale = Vector3.one;
        overlay.gameObject.SetActive(false);
    }
    private void OnDisable() => ResetControls();
    private void OnApplicationFocus(bool focused) { if (!focused) ResetControls(); }
    private void OnApplicationPause(bool paused) { if (paused) ResetControls(); }
    public void ResetControls() { LeftHeld = RightHeld = BackHeld = RunHeld = SprintHeld = jumpPressed = false; }

    private void KeyCap(RectTransform parent, string text, float x, float y, float width)
    {
        var key = Box("Key " + text, parent, Center, x, y, width, 24);
        Frame(key, Jade);
        Label(key, text, 0, 0, width, 22, 14, Gold);
    }

    private Text Label(RectTransform parent, string text, float x, float y, float width, float height,
                       int size, Color color)
    {
        var rect = Box(string.IsNullOrEmpty(text) ? "Coordinates" : text, parent, Center, x, y, width, height);
        var label = rect.gameObject.AddComponent<Text>();
        label.font = menuFont;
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

    private static void ButtonFor(RectTransform rect, Graphic fill, UnityAction click)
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



