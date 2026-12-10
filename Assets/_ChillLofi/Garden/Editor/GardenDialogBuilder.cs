using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Builds the garden's UIMan prefabs: <see cref="UIGardenTimersDialog"/> in UIMan's dialog folder
/// (A1UIMan/Resources/Dialogs, menu ChillLofi/Garden/Build Timers Dialog) and <see cref="UIMainGameplayScreen"/>
/// in its screen folder (A1UIMan/Resources/Screens, menu ChillLofi/Garden/Build Main Gameplay Screen).
/// See UIManConfig for the folders.
/// </summary>
public static class GardenDialogBuilder
{
    const string DialogFolder = "Assets/A1UIMan/Resources/Dialogs";
    static readonly Color Panel = new Color(0.3f, 0.21f, 0.14f, 0.97f);
    static readonly Color Cream = new Color(1f, 0.95f, 0.84f, 1f);
    static readonly Color Accent = new Color(1f, 0.74f, 0.28f, 1f);
    static readonly Color ButtonColor = new Color(1f, 0.95f, 0.86f, 0.15f);

    [MenuItem("ChillLofi/Garden/Build Timers Dialog")]
    public static void Build()
    {
        Directory.CreateDirectory(DialogFolder);
        string path = $"{DialogFolder}/{nameof(UIGardenTimersDialog)}.prefab";
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var root = new GameObject(nameof(UIGardenTimersDialog), typeof(RectTransform), typeof(CanvasGroup));
        try
        {
            var rootRt = (RectTransform)root.transform;
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = rootRt.offsetMax = Vector2.zero;
            var dialog = root.AddComponent<UIGardenTimersDialog>();
            dialog.Font = font;

            var panel = Rect(rootRt, "Panel", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(680, 640));
            panel.gameObject.AddComponent<Image>().color = Panel;

            Label(panel, "Title", "Growing timers", 34, Accent, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(28, -16), new Vector2(460, 50), font);
            Label(panel, "Subtitle", "Shortest first", 18, new Color(Cream.r, Cream.g, Cream.b, 0.7f), TextAnchor.MiddleLeft,
                new Vector2(0, 1), new Vector2(30, -62), new Vector2(460, 26), font);

            dialog.CloseButton = Button(panel, "Close", "X", new Vector2(1, 1), new Vector2(-16, -16), new Vector2(56, 56), font);
            dialog.SkipButton = Button(panel, "Skip", "Skip to 5s before the next one", new Vector2(0.5f, 0), new Vector2(0, 20), new Vector2(620, 56), font);

            // Scroll list
            var scrollRt = Rect(panel, "Scroll", new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            scrollRt.anchorMin = Vector2.zero;
            scrollRt.anchorMax = Vector2.one;
            scrollRt.offsetMin = new Vector2(20, 92);
            scrollRt.offsetMax = new Vector2(-20, -100);
            var scroll = scrollRt.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;

            var viewport = Rect(scrollRt, "Viewport", new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = viewport.offsetMax = Vector2.zero;
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.01f);

            var content = Rect(viewport, "Content", new Vector2(0.5f, 1), Vector2.zero, Vector2.zero);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.offsetMin = content.offsetMax = Vector2.zero;
            var vlg = content.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 6;
            vlg.childControlHeight = true;
            vlg.childControlWidth = true;
            vlg.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport;
            scroll.content = content;
            dialog.Content = content;

            dialog.EmptyText = Label(panel, "Empty", "Nothing is counting down.\nPlant some seeds!", 22, Cream, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(600, 80), font);

            PrefabUtility.SaveAsPrefabAsset(root, path);
            Debug.Log($"[Garden] Built {path}");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    const string ScreenFolder = "Assets/A1UIMan/Resources/Screens";

    /// <summary>
    /// Builds the UIMan prefab for <see cref="UIMainGameplayScreen"/> in UIMan's screen folder: a full-screen
    /// rect with the screen and <see cref="GardenHUD"/>, which builds the HUD panels under it at runtime.
    /// </summary>
    [MenuItem("ChillLofi/Garden/Build Main Gameplay Screen")]
    public static void BuildMainGameplayScreen()
    {
        Directory.CreateDirectory(ScreenFolder);
        string path = $"{ScreenFolder}/{nameof(UIMainGameplayScreen)}.prefab";
        var root = new GameObject(nameof(UIMainGameplayScreen), typeof(RectTransform), typeof(CanvasGroup));
        try
        {
            var rt = (RectTransform)root.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            root.AddComponent<GardenHUD>();
            root.AddComponent<UIMainGameplayScreen>();
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Debug.Log($"[Garden] Built {path}");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    static RectTransform Rect(RectTransform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    static Text Label(RectTransform parent, string name, string text, int size, Color color, TextAnchor align,
        Vector2 anchor, Vector2 pos, Vector2 box, Font font)
    {
        var rt = Rect(parent, name, anchor, pos, box);
        var t = rt.gameObject.AddComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.text = text;
        t.raycastTarget = false;
        return t;
    }

    static Button Button(RectTransform parent, string name, string label, Vector2 anchor, Vector2 pos, Vector2 size, Font font)
    {
        var rt = Rect(parent, name, anchor, pos, size);
        rt.gameObject.AddComponent<Image>().color = ButtonColor;
        var b = rt.gameObject.AddComponent<Button>();
        var t = Label(rt, "Label", label, 24, Cream, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, size, font);
        return b;
    }
}
