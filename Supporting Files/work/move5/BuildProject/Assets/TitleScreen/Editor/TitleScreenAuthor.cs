using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class TitleScreenAuthor
{
    private const string ScenePath = "Assets/Scenes/TitleScreen.unity";
    private const string Art = "Assets/TitleScreen/Art/";
    private const string Actions = "Assets/InputSystem_Actions.inputactions";

    [MenuItem("Tools/Build RPG Title Screen")]
    public static void Build()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var openScene = SceneManager.GetSceneAt(i);
            if (openScene.isDirty)
                throw new InvalidOperationException($"Save the open scene before building the title screen: {openScene.name}");
        }

        foreach (var name in new[] { "HiddenVillage", "TitleShade", "Compass", "ButtonPlate" })
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(Art + name + ".png");
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = name != "HiddenVillage";
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
        var landscape = Require<Texture2D>(Art + "HiddenVillage.png");
        var shade = Require<Texture2D>(Art + "TitleShade.png");
        var compass = Require<Texture2D>(Art + "Compass.png");
        var plate = Require<Texture2D>(Art + "ButtonPlate.png");
        var font = Require<Font>(Art + "MenuSerif.ttf");
        var actions = Require<InputActionAsset>(Actions);
        var uiActions = AssetDatabase.LoadAllAssetRepresentationsAtPath(Actions).OfType<InputActionReference>()
            .Where(a => (a.hideFlags & HideFlags.HideInHierarchy) == 0 && a.action?.actionMap.name == "UI")
            .ToDictionary(a => a.action.name);

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener),
            typeof(UniversalAdditionalCameraData)).GetComponent<Camera>();
        camera.tag = "MainCamera";
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color32(12, 35, 37, 255);
        camera.cullingMask = 0;

        var canvas = new GameObject("Title Canvas", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvas.layer = 5;
        canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600, 900);
        scaler.matchWidthOrHeight = 0.5f;

        var backdrop = Picture(canvas.transform, "Hidden Village", landscape, 1600, 900, 0);
        backdrop.color = new Color32(224, 232, 233, 255);
        var fit = backdrop.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fit.aspectRatio = (float)landscape.width / landscape.height;
        Picture(canvas.transform, "Title Shading", shade, 980, 480, 84);
        Picture(canvas.transform, "Compass", compass, 150, 58, 168);
        var title = Label(canvas.transform, "Game Title", "霧境行旅", font, 96, 580, 132, 70);
        var shadow = title.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color32(12, 31, 34, 210);
        shadow.effectDistance = new Vector2(1.6f, -2.4f);

        var buttonArt = Picture(canvas.transform, "Start Game", plate, 300, 66, 0);
        buttonArt.rectTransform.anchorMin = buttonArt.rectTransform.anchorMax = new Vector2(0.5f, 0.35f);
        buttonArt.raycastTarget = true;
        var button = buttonArt.gameObject.AddComponent<Button>();
        button.targetGraphic = buttonArt;
        var colors = button.colors;
        colors.normalColor = new Color32(220, 225, 221, 255);
        colors.highlightedColor = Color.white;
        colors.selectedColor = new Color32(244, 243, 228, 255);
        colors.pressedColor = new Color32(177, 189, 176, 255);
        colors.fadeDuration = 0.13f;
        button.colors = colors;
        Label(button.transform, "Caption", "點擊進入", font, 30, 258, 62, 0);

        var menu = new SerializedObject(canvas.AddComponent<TitleMenu>());
        menu.FindProperty("startButton").objectReferenceValue = button;
        menu.ApplyModifiedPropertiesWithoutUndo();

        var events = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        events.GetComponent<EventSystem>().firstSelectedGameObject = button.gameObject;
        var input = events.GetComponent<InputSystemUIInputModule>();
        input.actionsAsset = actions;
        input.point = uiActions["Point"];
        input.leftClick = uiActions["Click"];
        input.rightClick = uiActions["RightClick"];
        input.middleClick = uiActions["MiddleClick"];
        input.scrollWheel = uiActions["ScrollWheel"];
        input.move = uiActions["Navigate"];
        input.submit = uiActions["Submit"];
        input.cancel = uiActions["Cancel"];
        input.trackedDevicePosition = uiActions["TrackedDevicePosition"];
        input.trackedDeviceOrientation = uiActions["TrackedDeviceOrientation"];

        if (!EditorSceneManager.SaveScene(scene, ScenePath))
            throw new InvalidOperationException($"Could not save {ScenePath}.");
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) }
            .Concat(EditorBuildSettings.scenes.Where(s => s.path != ScenePath)).ToArray();
        EditorApplication.ExecuteMenuItem("Window/General/Game");
    }

    private static T Require<T>(string path) where T : UnityEngine.Object
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        return asset != null ? asset : throw new InvalidOperationException($"Missing {typeof(T).Name}: {path}");
    }

    private static RectTransform Rect(Transform parent, string name, int width, int height, int y)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.gameObject.layer = 5;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(0, y);
        return rect;
    }

    private static RawImage Picture(Transform parent, string name, Texture texture, int width, int height, int y)
    {
        var image = Rect(parent, name, width, height, y).gameObject.AddComponent<RawImage>();
        image.texture = texture;
        image.raycastTarget = false;
        return image;
    }

    private static Text Label(Transform parent, string name, string caption, Font font, int size, int width, int height, int y)
    {
        var label = Rect(parent, name, width, height, y).gameObject.AddComponent<Text>();
        label.font = font;
        label.fontSize = size;
        label.text = caption;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = new Color32(255, 244, 214, 255);
        label.raycastTarget = false;
        label.supportRichText = false;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        return label;
    }
}
