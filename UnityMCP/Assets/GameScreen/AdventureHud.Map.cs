using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed partial class AdventureHud
{
    // The atlas encodes one metre per texel, with +Z at the top.
    const float AtlasWidth = 2176, AtlasHeight = 1920, NearSpan = 160;
    const float PanelWidth = 612, PanelHeight = 540;
    RawImage nearbyMap;
    RectTransform panorama;

    // Use the deck or walkable shore height when several surfaces share the same X/Z.
    static readonly (string name, Vector3 feet, float yaw)[] waypoints =
    {
        ("高嶺牧場", new Vector3(250f, -0.06f, 860f), 146f),
        ("釀酒坊", new Vector3(-122f, -0.11f, 846f), 192f),
        ("寧靜湖", new Vector3(-452.9f, -5.1f, 731f), 189f),
        ("空心巨木", new Vector3(365f, 0f, 691f), 43f),
        ("湖心禮拜堂", new Vector3(-502.19f, 1.1f, 662.21f), 214f),
        ("迎賓木橋", new Vector3(-418.2f, 0f, 620f), 195f),
        ("湖畔碼頭", new Vector3(-263f, -4.63f, 530f), 277f),
        ("山腰聚落", new Vector3(569f, 0.64f, 526f), 210f),
        ("北原草甸", new Vector3(-64f, 0f, 526f), 185f),
        ("樹根古橋", new Vector3(-609.7f, 8.88f, 402.1f), 268f),
        ("橋頭小祠", new Vector3(-456f, 0.04f, 364f), 307f),
        ("山坡農莊", new Vector3(560f, 0.38f, 286f), 112f),
        ("竹林小徑", new Vector3(-180f, 2.78f, 197f), 230f),
        ("梯田水畔", new Vector3(-675f, 2.8f, 165f), 78f),
        ("西堰水門", new Vector3(-805f, 2.21f, 98f), 176f),
        ("瞭望塔", new Vector3(473f, 2.24f, 80f), 23f),
        ("書院", new Vector3(-119f, 2.79f, 38f), 188f),
        ("溫室花房", new Vector3(-804f, 2.83f, 17f), 279f),
        ("村落廣場", new Vector3(-356f, 3.36f, 17f), 203f),
        ("村道水渠", new Vector3(-570.85f, 2.8f, -7.58f), 95f),
        ("村口牌樓", new Vector3(-222f, 2.8f, -8f), 183f),
        ("櫻花大道", new Vector3(399f, 2.79f, -10f), 272f),
        ("飛瀑鳥居", new Vector3(706f, 2.84f, -29f), 91f),
        ("洞窟石壇", new Vector3(815f, 4.02f, -32f), 89f),
        ("市集長廊", new Vector3(-444f, 2.8f, -44f), 10f),
        ("母樹巨木", new Vector3(-818f, 3.15f, -111f), 204f),
        ("鈣華瑤池", new Vector3(-48f, 3.29f, -126f), 172f),
        ("水車米坊", new Vector3(-588f, 2.53f, -193f), 187f),
        ("林間古道", new Vector3(-502f, 2.99f, -208f), 272f),
        ("百草藥圃", new Vector3(573f, 3.19f, -218f), 220f),
        ("碑林庭園", new Vector3(0f, 3.22f, -331f), 180f),
        ("南郊農舍", new Vector3(239f, 3.48f, -344f), 154f),
        ("茶園小徑", new Vector3(-640.2f, 5.42f, -366.9f), 222f),
        ("鏡水橋", new Vector3(-101.9f, 4.46f, -427.5f), 234f),
        ("水運儀象台", new Vector3(-165f, 3.55f, -475f), 48f),
        ("殘垣藏書閣", new Vector3(-645f, 3.89f, -481f), 194f),
        ("峽谷長河", new Vector3(692f, -288.74f, -580f), 243f),
        ("跨谷水橋", new Vector3(-180f, 7.69f, -577f), 177f),
        ("山脊涼亭", new Vector3(-363f, 30.54f, -630f), 177f),
        ("風琴鐘樓", new Vector3(-585f, 31.4f, -693f), 181f),
    };

    static readonly Color Turquoise = new Color32(112, 244, 221, 255);
    readonly RectTransform[] nearbyStops = new RectTransform[waypoints.Length];
    Text waypointLabel;
    RectTransform arrival;

    static Graphic WaypointIcon(RectTransform parent, float x, float y, float size)
    {
        var ring = Icon(parent, AdventureHudSymbol.Shape.Disc, x, y, size, Ink);
        var color = Icon(ring, AdventureHudSymbol.Shape.Disc, 0, 0, size * .81f, Turquoise);
        Icon(ring, AdventureHudSymbol.Shape.Disc, 0, 0, size * .63f, Jade);
        Icon(ring, AdventureHudSymbol.Shape.Shard, 0, 0, size * .56f, Turquoise);
        return color.GetComponent<AdventureHudSymbol>();
    }

    readonly RectTransform[] fullStops = new RectTransform[waypoints.Length];
    RectTransform tooltip;
    int highlighted = -1;

    void BuildWaypoints()
    {
        for (int i = 0; i < waypoints.Length; i++)
        {
            int id = i;
            string name = waypoints[id].name;
            bool main = id is 2 or 5 or 18 or 22 or 24 or 25 or 26 or 36;
            var hit = fullStops[i] = Box(name, panorama, Center, 0, 0, 18, 18);
            hit.gameObject.AddComponent<Image>().color = Color.clear;
            var halo = Icon(hit, AdventureHudSymbol.Shape.Disc, 0, 0, 21, Gold);
            halo.gameObject.SetActive(false);
            var core = WaypointIcon(hit, 0, 0, main ? 14 : 10);
            var icon = core.transform.parent;
            ButtonFor(hit, core, () => StartCoroutine(Travel(id)), false);
            var hover = hit.gameObject.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ =>
            {
                highlighted = id;
                halo.gameObject.SetActive(true);
                icon.localScale = Vector3.one * (main ? 1.28f : 1.65f);
                waypointLabel.text = name;
                var pt = hit.anchoredPosition;
                tooltip.anchoredPosition = new Vector2(Mathf.Clamp(pt.x, -242, 242), pt.y + (pt.y > 228 ? -31 : 31));
                tooltip.gameObject.SetActive(true);
            });
            hover.triggers.Add(enter);
            var leave = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            leave.callback.AddListener(_ =>
            {
                halo.gameObject.SetActive(false);
                icon.localScale = Vector3.one;
                if (highlighted == id) tooltip.gameObject.SetActive(false);
            });
            hover.triggers.Add(leave);
            var stop = nearbyStops[i] = Box(name, nearbyMap.rectTransform, Center, 0, 0, 10, 10);
            WaypointIcon(stop, 0, 0, 10);
        }
        marker.SetAsLastSibling();
        tooltip = Box("Waypoint name", map, Center, 0, 0, 128, 32);
        Frame(tooltip, Ink);
        tooltip.GetComponent<Image>().raycastTarget = false;
        waypointLabel = Label(tooltip, "", 0, 0, 122, 28, 17, Gold);
        tooltip.gameObject.SetActive(false);
    }

    // Move only the pins. Their destinations and the underlying world coordinates never change.
    void ArrangeStops()
    {
        if (!tooltip) return;
        if (highlighted >= 0)
        {
            var hit = fullStops[highlighted];
            hit.GetChild(0).gameObject.SetActive(false);
            hit.GetChild(1).localScale = Vector3.one;
            highlighted = -1;
        }
        tooltip.gameObject.SetActive(false);
        var here = Vector2.Scale(AtlasPosition(motor.ControlledPosition) - Center, panorama.sizeDelta);
        marker.anchoredPosition = here;
        bool target = mapPin && mapPin.gameObject.activeSelf;
        if (target)
        {
            var point = Vector2.Scale(AtlasPosition(objective) - Center, panorama.sizeDelta);
            if ((point - here).sqrMagnitude < 24 * 24)
                point = here + (point == here ? Vector2.up : (point - here).normalized) * 24;
            mapPin.anchoredPosition = point;
        }
        for (int i = 0; i < fullStops.Length; i++)
        {
            var start = Vector2.Scale(AtlasPosition(waypoints[i].feet) - Center, panorama.sizeDelta);
            var pin = start;
            for (int n = 0; n < 193; n++)
            {
                float angle = n * 2.399963f;
                pin = start + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (4 * Mathf.Sqrt(n));
                if (Mathf.Abs(pin.x) > PanelWidth/2 - 12 || Mathf.Abs(pin.y) > PanelHeight/2 - 12 ||
                    (pin-here).sqrMagnitude < 24*24 || target && (pin-mapPin.anchoredPosition).sqrMagnitude < 22*22) continue;
                bool clear = true;
                for (int j = 0; j < i; j++)
                    if ((pin-fullStops[j].anchoredPosition).sqrMagnitude < 20*20) { clear = false; break; }
                if (clear) break;
            }
            fullStops[i].anchoredPosition = pin;
        }
    }

    IEnumerator Travel(int index)
    {
        if (!exploring || InStory || !map.gameObject.activeInHierarchy) yield break;
        var (name, feet, yaw) = waypoints[index];
        CloseWindow();
        playingFilm = true;
        gameplay.gameObject.SetActive(false);
        var curtain = Box("Fast Travel", gameplay.parent, Center, 0, 0, 0, 0);
        Stretch(curtain, 0);
        curtain.gameObject.AddComponent<Image>().color = Ink;
        WaypointIcon(curtain, 0, 58, 36);
        Label(curtain, "正在前往", 0, 8, 400, 32, 18, Turquoise);
        Label(curtain, name, 0, -36, 660, 58, 32, Cream);
        bool arrived = false;
        yield return motor.TravelTo(feet, yaw, ok => arrived = ok);
        Destroy(curtain.gameObject);
        playingFilm = false;
        gameplay.gameObject.SetActive(true);
        var message = arrived ? "抵達「" + name + "」" : "附近沒有安全落腳處，已取消傳送。";
        arrival = Box("Destination", gameplay, new Vector2(.5f, 1), 0, -41, arrived ? 228 : 354, 37);
        Frame(arrival, new Color32(9, 25, 26, 230));
        WaypointIcon(arrival, -arrival.sizeDelta.x / 2 + 21, 0, 17);
        Label(arrival, message, 12, 0, arrival.sizeDelta.x - 34, 32, 17, Cream);
        Destroy(arrival.gameObject, 2.5f);
    }

    static Vector2 AtlasPosition(Vector3 world) => new Vector2(
        (world.x + 1152) / AtlasWidth, (world.z + 896) / AtlasHeight);

    void BuildNearbyMap(RectTransform tile)
    {
        var disk = Icon(tile, AdventureHudSymbol.Shape.Disc, 0, 15, 119, Color.white);
        disk.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        nearbyMap = Box("Nearby terrain", disk, Center, 0, 0, 119, 119).gameObject.AddComponent<RawImage>();
        nearbyMap.texture = panorama.GetComponent<RawImage>().texture;
        nearbyMap.raycastTarget = false;
        Icon(tile, AdventureHudSymbol.Shape.Disc, 0, 15, 20, new Color32(6, 29, 28, 214));
    }

    void BuildVillageMap()
    {
        map = Box("Village Map", overlay, Center, 0, 13, 646, 664);
        Frame(map, Ink);
        map.gameObject.AddComponent<EventTrigger>();
        var title = Label(map, "隱村全圖", -211, 293, 188, 32, 22, Cream);
        title.alignment = TextAnchor.MiddleLeft;
        WaypointIcon(map, 12, 293, 11);
        Label(map, "傳送點", 51, 293, 64, 30, 15, Turquoise);
        WaypointIcon(map, 111, 293, 16);
        Label(map, "主要地標", 159, 293, 78, 30, 15, Turquoise);
        var close = Box("Close Map", map, Center, 291, 293, 30, 30);
        var fill = Frame(close, Jade);
        Icon(close, AdventureHudSymbol.Shape.Close, 0, 0, 21, Cream);
        ButtonFor(close, fill, CloseWindow);
        Rule(map, "Atlas border", 0, 0, PanelWidth + 2, PanelHeight + 2, Edge);
        panorama = Box("Panorama", map, Center, 0, 0, PanelWidth, PanelHeight);
        var image = panorama.gameObject.AddComponent<RawImage>();
        image.texture = Resources.Load<Texture2D>("Journey/VillageAtlas");
        image.raycastTarget = false;
        marker = Icon(panorama, AdventureHudSymbol.Shape.Disc, 0, 0, 20, Ink);
        Art(marker, "North", 0, 0, 24);
        coordinates = Label(map, "", -8, 0, 216, 28, 14, Quiet);
        coordinates.alignment = TextAnchor.MiddleRight;
        Art(map, "North", -295, -293, 20);
        Label(map, "你", -271, -293, 26, 26, 15, Cream);
        Pin(map).anchoredPosition = new Vector2(-228, -293);
        Label(map, "當前目標", -179, -293, 80, 28, 15, Gold);
        Label(map, "點擊傳送點快速移動 · Esc 關閉", 0, -316, 360, 26, 15, Cream);
        coordinates.rectTransform.anchoredPosition = new Vector2(196, -289);
    }

    void LateUpdate()
    {
        bool hidden = IsPanelOpen;
        if (qualityScope) qualityScope.HideNotice = hidden;
        if (hud.gameObject.activeSelf == hidden) hud.gameObject.SetActive(!hidden);
        if (settingsPage.gameObject.activeInHierarchy) qualityName.text = HiddenVillage.HVPreviewScope.QualityName;
        if (!motor || !gameplay.gameObject.activeInHierarchy) return;
        if (arrival && IsPanelOpen) Destroy(arrival.gameObject);
        // Coordinate readout follows the controlled character.
        float x = Mathf.Round(motor.ControlledPosition.x*10)*.1f;
        float z = Mathf.Round(motor.ControlledPosition.z*10)*.1f;
        float height = motor.Flying ? Mathf.Round(motor.ControlledPosition.y * 10) / 10 : -1;
        if (x!=displayX || z!=displayZ || height!=displayHeight)
        {
            displayX=x;
            displayZ=z;
            displayHeight=height;
            travel.text = motor.Flying ? $"高度 {height:0.0} 公尺" : "";
            coordinates.text = $"X {x:0.0}   Z {z:0.0}";
        }
        var uv = AtlasPosition(motor.ControlledPosition);
        nearbyMap.uvRect = new Rect(uv.x - NearSpan * .5f / AtlasWidth, uv.y - NearSpan * .5f / AtlasHeight,
            NearSpan / AtlasWidth, NearSpan / AtlasHeight);
        compass.localRotation = Quaternion.Euler(0, 0, -motor.ViewYaw);
        UpdateObjective();
        if (motor.HasVillage)
        {
            for (int i = 0; i < waypoints.Length; i++)
            {
                var delta = waypoints[i].feet - motor.ControlledPosition;
                var pt = new Vector2(delta.x, delta.z) * (119 / NearSpan);
                bool visible = pt.sqrMagnitude < 54 * 54 && pt.sqrMagnitude > 12 * 12;
                var stop = nearbyStops[i];
                if (visible != stop.gameObject.activeSelf) stop.gameObject.SetActive(visible);
                if (visible) stop.anchoredPosition = pt;
            }
        }
        if (!map.gameObject.activeInHierarchy) return;
        marker.anchoredPosition = Vector2.Scale(uv - Center, panorama.sizeDelta);
        marker.localRotation = compass.localRotation;

    }
}
