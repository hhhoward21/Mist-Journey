using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed partial class AdventureHud
{
    [System.Serializable]
    public struct Npc
    {
        public Transform target;
        public string displayName;
        public Texture2D portrait;
        [TextArea] public string line;
    }

    [SerializeField] Npc[] npcs = {};
    static readonly Color JadeShard = new Color32(84, 217, 179, 255);
    static readonly Color AmberShard = new Color32(255, 183, 81, 255);
    readonly List<(Transform target, string prompt, UnityAction interact)> interactions = new();
    readonly RectTransform[] slots = new RectTransform[15];
    Transform worldPoints;
    RectTransform interactPrompt;
    Text promptText, bagCount, bagSummary;
    readonly List<string> collected = new();
    float pickedUpUntil;

    void BuildInteractions(RectTransform root)
    {
        interactPrompt = Box("Interaction", root, new Vector2(.5f, 0), 0, 98, 354, 48);
        Frame(interactPrompt, Ink);
        promptText = Label(interactPrompt, "", 0, 0, 340, 38, 18, Cream);
        interactPrompt.gameObject.SetActive(false);

        foreach (var npc in npcs)
        {
            if (!npc.target || !npc.portrait || string.IsNullOrEmpty(npc.line)) continue;
            interactions.Add((npc.target, $"與{npc.displayName}交談", () =>
                BeginDialogue(npc.displayName, npc.portrait, 1, new[] { (Speaker.Guest, 0, npc.line) })));
        }

        worldPoints = new GameObject("Interaction Points").transform;
        worldPoints.SetParent(transform, false);
        worldPoints.gameObject.SetActive(false);
        AddShard("Jade Shard", new Vector3(1.15f, .65f, .55f), JadeShard);
        AddShard("Amber Shard", new Vector3(1.15f, 3.05f, 1.08f), AmberShard);
    }

    static string ItemLabel(string id) => id switch
    {
        "Jade Shard" => "翠玉碎片",
        "Amber Shard" => "琥珀碎片",
        _ => id
    };

    void AddShard(string name, Vector3 position, Color tint)
    {
        var point = Box(name, worldPoints, Center, 0, 0, 100, 100);
        var canvas = point.gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 1;
        point.position = position;
        point.localScale = Vector3.one * .01f;
        Icon(point, AdventureHudSymbol.Shape.Shard, 0, 0, 34, tint);
        interactions.Add((point, "拾取" + ItemLabel(name), () =>
        {
            Collect(point);
            promptText.text = ItemLabel(name) + "已收入行囊";
            pickedUpUntil = Time.unscaledTime + 1.3f;
            Autosave();
        }));
    }

    void Collect(Transform point)
    {
        if (!point || !point.gameObject.activeSelf || collected.Count >= slots.Length) return;
        var tint = point.GetComponentInChildren<AdventureHudSymbol>(true).color;
        point.gameObject.SetActive(false);
        Icon(slots[collected.Count], AdventureHudSymbol.Shape.Shard, 0, 0, 38, tint);
        collected.Add(point.name);
        bagCount.text = $"{collected.Count} / {slots.Length}";
        bagSummary.text = string.Join("  ·  ", collected.ConvertAll(ItemLabel));
    }

    void UpdateInteraction(Keyboard keys)
    {
        Vector3 origin = motor.ControlledPosition + Vector3.up * (motor.Flying ? .29f : .9f);
        float nearest = 1.5f * 1.5f;
        int choice = -1;
        for (int i = 0; i < interactions.Count; i++)
        {
            var point = interactions[i].target;
            if (!point || !point.gameObject.activeInHierarchy) continue;
            if (point.parent == worldPoints) point.rotation = Quaternion.Euler(0, motor.ViewYaw, 0);
            float distance = (point.position - origin).sqrMagnitude;
            if (distance > nearest) continue;
            nearest = distance;
            choice = i;
        }
        if (!IsPanelOpen && nextVisit == Lake && motor.OnFoot &&
            (motor.transform.position - Landing).sqrMagnitude <= 6.5f * 6.5f)
        {
            SpeakTo(Lake);
            return;
        }
        int id = choice < 0 && !IsPanelOpen ? NearbyResident() : -1;
        if (id >= 0)
        {
            interactPrompt.gameObject.SetActive(true);
            promptText.text = $"[ F ]   與{story.talks[id].name}交談";
            if (keys?.fKey.wasPressedThisFrame == true)
            {
                ButtonFeedback.PlayClick();
                SpeakTo(id);
            }
            return;
        }
        bool notice = Time.unscaledTime < pickedUpUntil;
        interactPrompt.gameObject.SetActive(!IsPanelOpen && (choice >= 0 || notice));
        if (IsPanelOpen || choice < 0) return;
        var selectedPoint = interactions[choice];
        if (!notice) promptText.text = "[ F ]   " + selectedPoint.prompt;
        if (keys?.fKey.wasPressedThisFrame != true) return;
        ButtonFeedback.PlayClick();
        selectedPoint.interact();
    }
}
