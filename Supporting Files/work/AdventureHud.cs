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
    private static readonly Color Edge = new Color32(116, 105, 75, 255);
    private static readonly Color Gold = new Color32(205, 181, 127, 255);
    private static readonly Color Cream = new Color32(239, 231, 206, 255);
    private static readonly Color Quiet = new Color32(164, 177, 160, 255);
    private static readonly Color Ink = new Color32(10, 21, 21, 255);
    private static readonly Vector2 Center = new Vector2(.5f, .5f);

    private RectTransform overlay, map, bag, marker, compass;
    private Text coordinates;
    private bool jumpPressed;
    public bool IsPanelOpen => overlay != null && overlay.gameObject.activeSelf;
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
        var canvas = new GameObject("Adventure Canvas", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvas.transform.SetParent(transform, false);
        canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.matchWidthOrHeight = .55f;
        if (FindFirstObjectByType<EventSystem>() == null)
        {
            var events = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.transform.SetParent(transform, false);
        }
        var root = (RectTransform)canvas.transform;
        BuildControls(root);
        BuildWindows(root);
        BuildShortcut(root, true);
        BuildShortcut(root, false);
        overlay.gameObject.SetActive(false);
    }

    private void BuildShortcut(RectTransform root, bool isMap)
    {
        var anchor = new Vector2(isMap ? 0 : 1, 1);
        var tile = Box(isMap ? "Map Button" : "Bag Button", root, anchor, isMap ? 112 : -112, -63, 158, 64);
        var fill = Frame(tile, Ink);
        var icon = Icon(tile, isMap ? AdventureHudSymbol.Shape.Compass : AdventureHudSymbol.Shape.Bag,
                        -47, 0, 41, Gold);
        if (isMap) compass = icon;
        Label(tile, isMap ? "地圖" : "背包", 5, 1, 62, 36, 24, Cream);
        Key(tile, isMap ? "M" : "B", 54, 1, 24);
        ButtonFor(tile, fill, () => ToggleWindow(isMap));
    }

    private void BuildControls(RectTransform root)
    {
        var controls = Box("Movement Controls", root, Vector2.zero, 167, 56, 270, 52);
        MakeControl(controls, "跳躍", "Space", -98, 70, () => jumpPressed = true, null);
        MakeControl(controls, "跑步", "W", -21, 64, null, down => RunHeld = down);
        MakeControl(controls, "衝刺", "W + 右鍵", 79, 115, null, down => SprintHeld = down);
    }

    private void MakeControl(RectTransform parent, string label, string key, float x, float width,
                             UnityAction click, UnityAction<bool> hold)
    {
        var button = Box(label, parent, Center, x, 0, width, 55);
        var fill = Frame(button, Ink);
        Label(button, key, 0, 11, width - 4, 23, 15, Gold);
        Label(button, label, 0, -12, width - 4, 24, 18, Cream);
        ButtonFor(button, fill, click);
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
        scrim.color = new Color32(0, 0, 0, 158);
        var frame = Box("Window", overlay, Center, 0, 0, 394, 354);
        Frame(frame, Ink);
        var close = Box("Close", frame, Center, 164, 145, 34, 34);
        var closeFill = Frame(close, Jade);
        Icon(close, AdventureHudSymbol.Shape.Close, 0, 0, 19, Cream);
        ButtonFor(close, closeFill, CloseWindow);
        Rule(frame, "Divider", 0, 116, 346, 1, Edge);
        map = Box("Map Content", frame, Center, 0, 0, 0, 0);
        Label(map, "地圖", -135, 145, 80, 40, 27, Cream);
        var grid = Box("Local Grid", map, Center, 0, -7, 198, 198);
        var gridImage = grid.gameObject.AddComponent<AdventureHudSymbol>();
        gridImage.shape = AdventureHudSymbol.Shape.Grid;
        gridImage.color = new Color32(92, 127, 115, 255);
        gridImage.raycastTarget = false;
        Label(map, "N", 0, 102, 30, 16, 13, Gold);
        marker = Icon(grid, AdventureHudSymbol.Shape.Player, 0, 0, 20, Cream);
        coordinates = Label(map, "", 0, -139, 340, 32, 17, Quiet);
        bag = Box("Bag Content", frame, Center, 0, 0, 0, 0);
        Label(bag, "背包", -135, 145, 80, 40, 27, Cream);
        Icon(bag, AdventureHudSymbol.Shape.Bag, 0, 8, 60, Gold);
        Label(bag, "尚無物品", 0, -53, 220, 36, 21, Quiet);
    }

    private void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.escapeKey.wasPressedThisFrame) CloseWindow();
            else if (keyboard.mKey.wasPressedThisFrame) ToggleWindow(true);
            else if (keyboard.bKey.wasPressedThisFrame) ToggleWindow(false);
        }
        if (player == null) return;
        compass.localRotation = Quaternion.Euler(0, 0, -player.eulerAngles.y);
        if (!IsPanelOpen || !map.gameObject.activeSelf) return;
        Vector3 position = player.position;
        // Keep the origin and player on the map at every distance. North is world +Z.
        float extent = Mathf.Max(16, Mathf.NextPowerOfTwo(Mathf.CeilToInt(
            Mathf.Max(Mathf.Abs(position.x), Mathf.Abs(position.z)))) );
        marker.anchoredPosition = new Vector2(position.x, position.z) * (90 / extent);
        marker.localRotation = compass.localRotation;
        string location = $"X  {position.x:0.0}     Z  {position.z:0.0}";
        if (coordinates.text != location) coordinates.text = location;
    }

    private void ToggleWindow(bool showMap)
    {
        if (IsPanelOpen && map.gameObject.activeSelf == showMap)
        {
            CloseWindow();
            return;
        }
        ResetControls();
        map.gameObject.SetActive(showMap);
        bag.gameObject.SetActive(!showMap);
        overlay.gameObject.SetActive(true);
    }

    private void CloseWindow() => overlay.gameObject.SetActive(false);
    private void OnDisable() => ResetControls();
    private void OnApplicationFocus(bool focused) { if (!focused) ResetControls(); }
    private void OnApplicationPause(bool paused) { if (paused) ResetControls(); }
    private void ResetControls() { RunHeld = SprintHeld = jumpPressed = false; }

    private void Key(RectTransform parent, string text, float x, float y, float width)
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

    private static void ButtonFor(RectTransform rect, Image fill, UnityAction click)
    {
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = fill;
        var colors = button.colors;
        colors.highlightedColor = new Color(1.8f, 1.8f, 1.55f);
        colors.pressedColor = new Color(2.2f, 2.2f, 1.7f);
        colors.selectedColor = Color.white;
        colors.fadeDuration = .08f;
        button.colors = colors;
        if (click != null) button.onClick.AddListener(click);
    }

    private static void Rule(RectTransform root, string name, float x, float y, float width, float height, Color color)
    {
        var image = Box(name, root, Center, x, y, width, height).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
    }

    private static RectTransform Box(string name, Transform parent, Vector2 anchor,
                                     float x, float y, float width, float height)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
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
