using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public sealed partial class AdventureHud
{
    RectTransform options, actionButton, introPage, flightPage, pickupPage, settingsPage, keysPage;
    bool intro;
    Text qualityName;
    HiddenVillage.HVPreviewScope qualityScope;
    bool OptionsOpen => options && options.gameObject.activeSelf;
    const string Volume = "Journey.Volume";
    const string Sensitivity = "Journey.Sensitivity";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void LoadVolume()
    {
        AudioListener.volume = JourneySave.ReviewRoot == null ? PlayerPrefs.GetFloat(Volume, 1) : 0;
    }

    void BuildOptions(RectTransform root)
    {
        motor.Sensitivity = PlayerPrefs.GetFloat(Sensitivity, motor.Sensitivity);
        var shortcut = Box("Settings", hud, Vector2.up, 233, -75, 66, 92);
        shortcut.gameObject.AddComponent<Image>().color = Color.clear;
        Icon(shortcut, AdventureHudSymbol.Shape.Disc, 0, 14, 55, Edge);
        Icon(shortcut, AdventureHudSymbol.Shape.Disc, 0, 14, 52, Ink);
        Icon(shortcut, AdventureHudSymbol.Shape.Disc, 0, 14, 47, Gold);
        Icon(shortcut, AdventureHudSymbol.Shape.Disc, 0, 14, 45, Jade);
        var gear = Icon(shortcut, AdventureHudSymbol.Shape.Gear, 0, 14, 34, Gold);
        KeyCap(shortcut, "F1", 0, -33, 36);
        ButtonFor(shortcut, gear.GetComponent<AdventureHudSymbol>(), () => OpenOptions(false));
        qualityScope = FindAnyObjectByType<HiddenVillage.HVPreviewScope>();

        options = Box("Options",root,Center,0,0,0,0);
        Stretch(options,0);
        options.gameObject.AddComponent<Image>().color = new Color32(0,5,7,192);
        introPage = Page("基本操作", 596, 492, "1 / 3");
        Row(introPage,"W A S D","移動",0,132);
        Row(introPage,"滑鼠","環視四周",0,87);
        Row(introPage,"空白鍵","跳躍",0,42);
        Row(introPage,"滑鼠右鍵","切換衝刺",0,-3);
        Row(introPage,"F","交談、拾取或互動",0,-48);
        Row(introPage,"M / B","開啟地圖或行囊",0,-93);
        Label(introPage,"按 F1 開啟設定與完整操作說明。",0,-143,532,30,17,Quiet);
        OptionButton(introPage,"下一頁",0,-196,184,NextTutorial);

        flightPage = Page("與奈娃同行", 596, 492, "2 / 3");
        Label(flightPage,"操控奈娃飛行時，亞倫會留在原地。",0,133,542,30,19,Gold);
        Row(flightPage,"P","召喚或收回奈娃",0,87);
        Row(flightPage,"W A S D","控制飛行方向",0,42);
        Row(flightPage,"空白鍵","按住上升",0,-3);
        Row(flightPage,"左 Ctrl","按住下降",0,-48);
        Row(flightPage,"F","拾取附近物品",0,-93);
        Label(flightPage,"放開空白鍵與左 Ctrl 即可懸停。",0,-143,532,30,17,Quiet);
        OptionButton(flightPage,"上一頁",-109,-196,184,PreviousTutorial);
        OptionButton(flightPage,"下一頁",109,-196,184,NextTutorial);

        pickupPage = Page("拾取物品", 596, 492, "3 / 3");
        Icon(pickupPage,AdventureHudSymbol.Shape.Shard,-213,102,56,JadeShard);
        Label(pickupPage,ItemLabel("Jade Shard"),40,132,420,32,21,Gold).alignment = TextAnchor.MiddleLeft;
        Label(pickupPage,"走近綠色碎片，等名稱出現後，\n按 F 拾取。",40,88,420,60,18,Cream).alignment = TextAnchor.MiddleLeft;
        Rule(pickupPage,"Divider",0,39,486,1,Edge);
        Icon(pickupPage,AdventureHudSymbol.Shape.Shard,-213,-25,56,AmberShard);
        Label(pickupPage,ItemLabel("Amber Shard"),40,5,420,32,21,Gold).alignment = TextAnchor.MiddleLeft;
        Label(pickupPage,"按 P 召喚奈娃，按住空白鍵飛到\n琥珀碎片旁，再按 F 拾取。",40,-40,420,60,18,Cream).alignment = TextAnchor.MiddleLeft;
        Rule(pickupPage,"Divider",0,-89,486,1,Edge);
        Row(pickupPage,"B","查看行囊",0,-131);
        OptionButton(pickupPage,"上一頁",-109,-196,184,PreviousTutorial);
        OptionButton(pickupPage,"踏上旅程",109,-196,184,NextTutorial);

        settingsPage = Page("設定",604,524);
        AddSlider("Master volume","主音量",132,0,100,AudioListener.volume*100, v => {
            AudioListener.volume = v/100;
            PlayerPrefs.SetFloat(Volume,AudioListener.volume);
        });
        AddSlider("Mouse sensitivity","滑鼠靈敏度",65,20,300,motor.Sensitivity/.0014f, v => {
            motor.Sensitivity = v*.0014f;
            PlayerPrefs.SetFloat(Sensitivity,motor.Sensitivity);
        });
        AddSlider("Rainfall","降雨量",-2,0,100,0, v => {
            var sky = HiddenVillage.HVAtmosphere.Active;
            if (sky) sky.rain = v/100;
        });
        Label(settingsPage,"畫質",-165,-82,182,36,18,Cream).alignment = TextAnchor.MiddleLeft;
        var quality = Box("Quality", settingsPage, Center, 60,-82,238,42);
        ButtonFor(quality, Frame(quality,Jade), () => qualityScope?.CycleQuality());
        qualityName = Label(quality,"",0,0,238,38,18,Gold);
        KeyCap(settingsPage, "F8", 224, -82, 42);
        OptionButton(settingsPage,"操作說明",-180,-191,166,() => ShowPage(keysPage));
        OptionButton(settingsPage,"儲存與讀取",0,-191,166,OpenSaves);
        OptionButton(settingsPage,"繼續遊戲",180,-191,166,CloseOptions);

        keysPage = Page("操作說明",854,566);
        Label(keysPage,"移動與鏡頭",-204,182,380,34,21,Gold);
        Label(keysPage,"選單與動作",204,182,380,34,21,Gold);
        Rule(keysPage,"Divider",0,0,1,395,Edge);
        string[,] controls = {
            {"W A S D","行走、游泳或飛行","M / B","地圖或行囊"},
            {"空白鍵","跳躍或助跑長跳","F1","開關設定"},
            {"滑鼠右鍵","切換衝刺或快速飛行","Tab","開關動作轉盤"},
            {"滑鼠","環視四周","方向鍵 / 滾輪","選擇動作"},
            {"滾輪","拉近或拉遠鏡頭","Enter / 點擊","確認或進入遊戲"},
            {"按住 Alt","顯示游標","右鍵 / Esc","取消選擇"},
            {"Esc","關閉選單或切換游標","1 / 2 / 3","漫步、前空翻、後空翻"},
            {"滑鼠左鍵","選取或恢復鏡頭控制","4 / 5 / 6","伏地挺身、托馬斯迴旋、太空步"},
            {"P","召喚或收回奈娃","移動 / 跳躍","中止目前動作"},
            {"F","交談、拾取或互動","空白鍵 / Enter","顯示整句或繼續"}
        };
        for (int i=0; i<controls.GetLength(0); i++)
        {
            Row(keysPage,controls[i,0],controls[i,1],-204,139-34*i);
            Row(keysPage,controls[i,2],controls[i,3],204,139-34*i);
        }
        Label(keysPage,"游泳與飛行　·　按住空白鍵上升，按住左 Ctrl 下降。放開即可保持深度或高度。",0,-198,800,28,16,Gold);
        OptionButton(keysPage,"返回設定",0,-243,184,() => ShowPage(settingsPage));
        options.gameObject.SetActive(false);
    }

    RectTransform Page(string title, float width, float height, string progress = null)
    {
        var page = Box(title,options,Center,0,0,width,height);
        Frame(page,Ink);
        Label(page,title,0,height/2-43,width,50,29,Cream);
        Rule(page,"Divider",0,height/2-80,width-68,1,Edge);
        if (progress != null)
        {
            Label(page,progress,width/2-65,height/2-43,80,32,17,Gold);
            return page;
        }
        var close = Box("Close",page,Center,width/2-34,height/2-36,38,38);
        ButtonFor(close,Frame(close,Jade),CloseOptions);
        Icon(close,AdventureHudSymbol.Shape.Close,0,0,24,Cream);
        return page;
    }

    void Row(RectTransform page,string key,string description,float x,float y)
    {
        KeyCap(page,key,x-124,y,124);
        Label(page,description,x+70,y,240,30,16,Cream).alignment = TextAnchor.MiddleLeft;
    }

    void OptionButton(RectTransform parent,string caption,float x,float y,float width,UnityAction click)
    {
        var button = Box(caption,parent,Center,x,y,width,44);
        ButtonFor(button,Frame(button,Jade),click);
        Label(button,caption,0,0,width,38,19,Cream);
    }

    void AddSlider(string id,string title,float y,float min,float max,float value,UnityAction<float> change)
    {
        Label(settingsPage,title,-165,y,182,36,18,Cream).alignment = TextAnchor.MiddleLeft;
        var percent = Label(settingsPage,"",226,y,84,34,18,Gold);
        var track = Box(id,settingsPage,Center,60,y,238,42);
        track.gameObject.AddComponent<Image>().color = Color.clear;
        Rule(track,"Track",0,0,238,5,Jade);
        var bar = Box("Bar",track,Center,0,0,238,5);
        var fill = Rule(bar,"Progress",0,0,0,0,Edge);
        var handleArea = Box("Handle Area",track,Center,0,0,238,24);
        var handle = Rule(handleArea,"Handle",0,0,15,0,Gold);
        var slider = track.gameObject.AddComponent<Slider>();
        slider.minValue = min;
        slider.maxValue = max;
        slider.wholeNumbers = true;
        slider.handleRect = handle;
        slider.fillRect = fill;
        slider.targetGraphic = handle.GetComponent<Image>();
        slider.value = value;
        percent.text = slider.value + "%";
        slider.onValueChanged.AddListener(v => { percent.text = v + "%"; change(v); });
    }

    void ShowPage(RectTransform page)
    {
        introPage.gameObject.SetActive(page == introPage);
        flightPage.gameObject.SetActive(page == flightPage);
        pickupPage.gameObject.SetActive(page == pickupPage);
        settingsPage.gameObject.SetActive(page == settingsPage);
        keysPage.gameObject.SetActive(page == keysPage);
    }

    void NextTutorial()
    {
        if (introPage.gameObject.activeSelf) ShowPage(flightPage);
        else if (flightPage.gameObject.activeSelf) ShowPage(pickupPage);
        else CloseOptions();
    }

    void PreviousTutorial()
    {
        ShowPage(pickupPage.gameObject.activeSelf ? flightPage : introPage);
    }

    void OpenOptions(bool tutorial)
    {
        CloseWheel();
        CloseWindow();
        intro = tutorial;
        lookHint.canvasRenderer.SetAlpha(0);
        interactPrompt.gameObject.SetActive(false);
        options.gameObject.SetActive(true);
        ShowPage(tutorial ? introPage : settingsPage);
    }

    void CloseOptions()
    {
        if (intro) BeginExploration(true);
        else PlayerPrefs.Save();
        ClosedThisFrame = true;
        options.gameObject.SetActive(false);
    }
}
