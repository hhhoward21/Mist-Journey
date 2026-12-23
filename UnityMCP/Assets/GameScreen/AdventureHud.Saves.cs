using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed partial class AdventureHud
{
    SaveMenu saves;
    Text saveNotice;
    float nextAutosave, hideNotice;
    // Editor recompilation discards runtime-only inventory and animation data.
    // Only a freshly started or restored journey may replace an existing save.
    [NonSerialized] bool exploring;
    internal bool ManagingSaves => saves?.IsOpen == true;

    void BeginExploration(bool newGame)
    {
        exploring = true;
        StartIntroductions();
        worldPoints.gameObject.SetActive(true);
        hintUntil = Time.unscaledTime + 7;
        nextAutosave = Time.unscaledTime + 60;
        saveNotice = Outlined(Label(hud, "", 0, -40, 420, 34, 17, Gold));
        saveNotice.rectTransform.anchorMin = saveNotice.rectTransform.anchorMax = new Vector2(.5f, 1);
        if (newGame) Autosave();
    }

    bool Save(int slot)
    {
        if (!exploring) return false;
        var save = motor.Capture(collected.ToArray());
        save.visits = visits;
        return save.Write(slot);
    }

    void Autosave()
    {
        if (!exploring) return;
        bool ok = Save(0);
        nextAutosave = Time.unscaledTime + 60;
        saveNotice.text = ok ? "已自動存檔" : "自動存檔失敗，請檢查儲存空間。";
        hideNotice = Time.unscaledTime + (ok ? 1.8f : 6);
    }

    void OnApplicationQuit() { if (exploring) Save(0); }
    void OnApplicationPause(bool paused) { if (paused) Autosave(); }

    void OpenSaves()
    {
        saves ??= new SaveMenu(gameplay, menuFont, gameObject.scene.name, this);
        saves.Open();
    }

    bool UpdateSaves(Keyboard keys)
    {
        if (!exploring) return false;
        if (Time.unscaledTime >= hideNotice && saveNotice.text.Length > 0) saveNotice.text = "";
        if (ManagingSaves)
        {
            if (keys?.escapeKey.wasPressedThisFrame == true || keys?.f1Key.wasPressedThisFrame == true)
                saves.Back();
            return true;
        }
        if (!IsPanelOpen && Time.unscaledTime >= nextAutosave) Autosave();
        return false;
    }

    // The title and settings share the same four files and confirmation window.
    internal sealed class SaveMenu
    {
        readonly AdventureHud game;
        readonly string scene;
        readonly Font font;
        readonly RectTransform layer, confirm;
        readonly Text status, question, warning;
        readonly Text[] details = new Text[JourneySave.ManualSlots + 1];
        readonly Button[] loads = new Button[JourneySave.ManualSlots + 1];
        UnityAction confirmAction;
        public bool IsOpen => layer.gameObject.activeSelf;

        public SaveMenu(RectTransform root, Font font, string scene, AdventureHud game = null)
        {
            this.game = game;
            this.font = font;
            this.scene = scene;
            layer = Shade(root, "Save Menu");
            var panel = Box("Save Files", layer, Center, 0, 0, 682, 552);
            Frame(panel, Ink);
            Caption(panel, game ? "儲存與讀取" : "繼續旅程", 0, 231, 600, 30, Cream);
            status = Caption(panel, "", 0, 190, 618, 17, Gold);
            for (int i = 0; i < loads.Length; i++)
            {
                int slot = i;
                var row = Box(Name(slot), panel, Center, 0, 120 - 81*i, 612, 71);
                Frame(row, new Color32(15, 32, 30, 255));
                Caption(row, Name(slot), -222, 0, 152, 21, slot == 0 ? Gold : Cream);
                Rule(row, "Divider", -148, 0, 1, 38, Edge);
                details[i] = Caption(row, "", -28, 0, 232, 16, Quiet);
                if (game && slot != 0) Action(row, "儲存", 127, 0, 100, () => RequestSave(slot));
                bool wide = !game || slot == 0;
                loads[i] = Action(row, !game && slot == 0 ? "繼續旅程" : "讀取",
                    wide ? 191 : 242, 0, wide ? 190 : 100, () => RequestLoad(slot));
            }
            Action(panel, "返回", -154, -212, 212, Back);
            if (game) Action(panel, "儲存並返回標題", 121, -212, 278, ReturnToTitle);
            else Action(panel, "新遊戲", 154, -212, 212, NewGame);

            confirm = Shade(layer, "Confirm Action");
            var box = Box("Confirmation", confirm, Center, 0, 0, 550, 246);
            Frame(box, Ink);
            question = Caption(box, "", 0, 71, 510, 26, Cream);
            warning = Caption(box, "", 0, 10, 510, 17, Quiet);
            Action(box, "取消", -116, -69, 206, Back);
            Action(box, "確認", 116, -69, 206, () =>
            {
                confirm.gameObject.SetActive(false);
                confirmAction();
            });
        }

        static string Name(int slot) => slot == 0 ? "自動存檔" : "手動欄位 " + slot;

        static RectTransform Shade(RectTransform root, string name)
        {
            var shade = Box(name, root, Center, 0, 0, 0, 0);
            Stretch(shade, 0);
            shade.gameObject.AddComponent<Image>().color = new Color32(0, 5, 7, 185);
            return shade;
        }

        Text Caption(RectTransform parent, string value, float x, float y, float width, int size, Color tint) =>
            MakeLabel(font, parent, value, x, y, width, 52, size, tint);

        Button Action(RectTransform parent, string text, float x, float y, float width, UnityAction action)
        {
            var button = Box(text, parent, Center, x, y, width, 44);
            ButtonFor(button, Frame(button, Jade), action);
            Caption(button, text, 0, 0, width, 18, Cream);
            return button.GetComponent<Button>();
        }

        public void Open()
        {
            layer.gameObject.SetActive(true);
            confirm.gameObject.SetActive(false);
            status.text = game ? "自動存檔與三個手動欄位分開儲存。" : "選擇一份存檔，繼續旅程。";
            for (int i = 0; i < loads.Length; i++) Refresh(i);
            if (!game && loads[0].interactable) loads[0].Select();
        }

        void Refresh(int slot)
        {
            var data = JourneySave.Read(slot);
            loads[slot].interactable = data != null;
            loads[slot].gameObject.SetActive(data != null);
            if (data == null)
            {
                details[slot].text = JourneySave.Exists(slot) ? "無法讀取存檔" : "尚無存檔";
                return;
            }
            var time = new DateTime(data.utcTicks, DateTimeKind.Utc).ToLocalTime();
            string character = data.flying ? "奈娃" : "亞倫";
            string count = $"物品 {data.items.Length} 件";
            details[slot].text = $"{time:yyyy-MM-dd   HH:mm:ss}\n{character}   ·   {count}";
        }

        public void Back()
        {
            if (confirm.gameObject.activeSelf) confirm.gameObject.SetActive(false);
            else layer.gameObject.SetActive(false);
        }

        void Ask(string title, string message, UnityAction action)
        {
            question.text = title;
            warning.text = message;
            confirmAction = action;
            confirm.gameObject.SetActive(true);
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
        }

        void RequestSave(int slot)
        {
            void Write()
            {
                status.text = game.Save(slot) ? "已儲存至" + Name(slot) + "。" : "儲存失敗，請檢查儲存空間。";
                Refresh(slot);
            }
            if (JourneySave.Exists(slot)) Ask("要覆寫" + Name(slot) + "嗎？", "原有的手動存檔將被取代。", Write);
            else Write();
        }

        void RequestLoad(int slot)
        {
            void Read()
            {
                var data = JourneySave.Read(slot);
                if (data != null) Enter(data);
                else
                {
                    Refresh(slot);
                    status.text = "無法讀取這份存檔，請選擇其他欄位。";
                }
            }
            if (game) Ask("要讀取" + Name(slot) + "嗎？", "上次存檔後的進度將會遺失。", Read);
            else Read();
        }

        void NewGame()
        {
            if (JourneySave.Exists(0))
                Ask("要開始新的旅程嗎？", "完成教學後，系統將覆寫自動存檔。\n手動存檔會完整保留。", () => Enter(null));
            else Enter(null);
        }

        void Enter(JourneySave data)
        {
            JourneySave.Pending = data;
            if (game) game.exploring = false;
            layer.gameObject.AddComponent<CanvasGroup>().interactable = false;
            SceneManager.LoadSceneAsync(scene);
        }

        void ReturnToTitle()
        {
            if (!game.Save(0))
            {
                status.text = "自動存檔失敗，離開前請先檢查儲存空間。";
                return;
            }
            game.exploring = false;
            layer.gameObject.AddComponent<CanvasGroup>().interactable = false;
            SceneManager.LoadSceneAsync("TitleScreen");
        }
    }
}
