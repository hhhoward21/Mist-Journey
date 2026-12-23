from pathlib import Path
src=Path('work/AdventureHud.cs').read_text(encoding='utf-8-sig')
def sub(first,last,content):
    global src
    a=src.index(first)
    src=src[:a]+content+'\n\n'+src[src.index(last,a):]
sub('    private void BuildShortcut','    private static void Hook','''    private RectTransform[] motion = new RectTransform[3];
    private Image[] highlights = new Image[3];
    private RectTransform[] shortcuts = new RectTransform[2];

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
        }
        float y = isMap ? -76 : -42;
        Label(tile, isMap ? "地圖" : "背包", -15, y, 48, 30, 19, Cream);
        Key(tile, isMap ? "M" : "B", 24, y, 25);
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

    public void SetMotion(bool running, bool sprinting, bool jumping)
    {
        for (int i=0; i<3; i++)
        {
            bool on = !IsPanelOpen && (i==0 ? running : i==1 ? sprinting : jumping);
            float t = 1 - Mathf.Exp(-25 * Time.unscaledDeltaTime);
            highlights[i].color = Color.Lerp(highlights[i].color, on ? (Color)new Color32(34,128,111,255) : Jade, t);
            motion[i].localScale = Vector3.Lerp(motion[i].localScale,Vector3.one * (on ? 1.12f : 1f),t);
        }
    }''')
src=src.replace('private static void ButtonFor(RectTransform rect, Image fill','private static void ButtonFor(RectTransform rect, Graphic fill').replace('button.targetGraphic = fill;', '''button.targetGraphic = fill;
        button.navigation = new Navigation { mode = Navigation.Mode.None };''').replace('new Color(1.8f, 1.8f, 1.55f)','new Color(1.16f, 1.16f, 1.1f)').replace('new Color(2.2f, 2.2f, 1.7f)','new Color(.7f,.95f,.9f)')
src=src.replace('        Icon(bag, AdventureHudSymbol.Shape.Bag, 0, 8, 60, Gold);','''        for (int i=0; i<15; i++)
        {
            var slot = Box("Slot " + (i+1),bag,Center,(i%5-2)*65,67-(i/5)*65,56,56);
            Frame(slot, Jade);
        }''').replace('0, -53, 220, 36, 21','0, -133, 220, 36, 19')
src=src.replace('var grid = Box("Local Grid", map, Center, 0, -7, 198, 198);','''var grid = Box("Local Grid", map, Center, 0, -7, 198, 198);
        Rule(grid, "Northbound trail", 0, 0, 2, 0, new Color32(105,211,182,255)); 
        trail = (RectTransform)grid.GetChild(0);''').replace('bag, marker, compass;', 'bag, marker, compass, trail;')
src=src.replace('        marker.localRotation = compass.localRotation;', '''        marker.localRotation = compass.localRotation;
        trail.sizeDelta = new Vector2(2, marker.anchoredPosition.y);
        trail.anchoredPosition = marker.anchoredPosition * .5f;''')
src=src.replace('        overlay.gameObject.SetActive(true);','''        shortcuts[0].localScale = Vector3.one * (showMap ? 1.045f : 1);
        shortcuts[1].localScale = Vector3.one * (showMap ? 1 : 1.045f);
        overlay.gameObject.SetActive(true);''')
src=src.replace('private void CloseWindow() => overlay.gameObject.SetActive(false);','''private void CloseWindow()
    {
        shortcuts[0].localScale = shortcuts[1].localScale = Vector3.one;
        overlay.gameObject.SetActive(false);
    }''')
src=src.replace('var events = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));','''var events = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.GetComponent<EventSystem>().sendNavigationEvents = false;''')
src=src.replace('        var image = inner.gameObject.AddComponent<Image>();','''        var image = inner.gameObject.AddComponent<Image>();''').replace('116, 105, 75', '169, 141, 91')
src=src.replace('        scaler.matchWidthOrHeight = .55f;','''        scaler.matchWidthOrHeight = .55f;
        canvas.GetComponent<Canvas>().pixelPerfect = true;''')
src=src.replace('        rect.SetParent(parent, false);','''        rect.gameObject.layer = 5;
        rect.SetParent(parent, false);''')
src=src.replace('        var scrim = overlay.gameObject.AddComponent<Image>();','''        var scrim = overlay.gameObject.AddComponent<Image>();
        ButtonFor(overlay, scrim, CloseWindow);
        overlay.GetComponent<Button>().transition = Selectable.Transition.None;''')
# Stop clicks inside the panel from bubbling to the backdrop.
src=src.replace('        Frame(frame, Ink);','''        Frame(frame, Ink);
        frame.gameObject.AddComponent<EventTrigger>();''')
Path('UnityMCP/Assets/GameScreen/AdventureHud.cs').write_text(src,encoding='utf-8')
src=Path('work/AdventureHudSymbol.cs').read_text(encoding='utf-8-sig')
sub('            case Shape.Compass:', '            case Shape.Grid:', '')
src=src.replace('Compass, Bag, Grid, Player, Close','Grid, Player, Close')
Path('UnityMCP/Assets/GameScreen/AdventureHudSymbol.cs').write_text(src,encoding='utf-8')
