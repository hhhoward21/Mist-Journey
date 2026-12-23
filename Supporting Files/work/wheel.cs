    static readonly string[] ActionNames = {"走路", "前空翻", "後空翻", "伏地挺身", "霹靂舞", "太空漫步"};
    static readonly Key[] NumberKeys = {Key.Digit1,Key.Digit2,Key.Digit3,Key.Digit4,Key.Digit5,Key.Digit6};
    RectTransform wheelLayer, wheel, wedge;
    Text wheelTitle, wheelHint, actionLabel, travel;
    readonly Text[] optionNames = new Text[6];
    readonly RectTransform[] poses = new RectTransform[6];
    int selected = -1, request = -1;
    Vector2 lastMouse;
    float displayZ = float.NaN;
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
        Key(button,"Tab",0,-11,51);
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

