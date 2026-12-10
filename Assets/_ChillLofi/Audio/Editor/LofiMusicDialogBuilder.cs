using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Menu ChillLofi/Audio/Build Music Dialogs: builds the UIMan dialog prefabs <see cref="UIMusicPlayerDialog"/>
/// and <see cref="UIAudioSettingsDialog"/> in UIMan's dialog folder (A1UIMan/Resources/Dialogs), like
/// GardenDialogBuilder. The prefabs hold the frame (panel, title, close, tabs, scroll list); the dialogs
/// fill the list in code.
/// </summary>
public static class LofiMusicDialogBuilder
{
    const string DialogFolder = "Assets/A1UIMan/Resources/Dialogs";

    [MenuItem("ChillLofi/Audio/Build Music Dialogs")]
    public static void Build()
    {
        Directory.CreateDirectory(DialogFolder);
        BuildMusicPlayer();
        BuildSettings();
        AssetDatabase.SaveAssets();
    }

    static RectTransform Frame<T>(out T dialog, Vector2 size, string title, out Text titleText, out Button close) where T : Component
    {
        var root = new GameObject(typeof(T).Name, typeof(RectTransform), typeof(CanvasGroup));
        var rootRt = (RectTransform)root.transform;
        rootRt.anchorMin = Vector2.zero;
        rootRt.anchorMax = Vector2.one;
        rootRt.offsetMin = rootRt.offsetMax = Vector2.zero;
        dialog = root.AddComponent<T>();

        var panel = LofiUI.Rect(rootRt, "Panel", new Vector2(0.5f, 0.5f), Vector2.zero, size);
        panel.gameObject.AddComponent<Image>().color = LofiUI.Panel;
        titleText = LofiUI.Label(panel, "Title", title, 34, LofiUI.Accent, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(28, -16), new Vector2(520, 50));
        close = LofiUI.Button(panel, "Close", "X", new Vector2(1, 1), new Vector2(-16, -16), new Vector2(56, 56));
        return panel;
    }

    static void Save(GameObject root, string name)
    {
        string path = $"{DialogFolder}/{name}.prefab";
        try
        {
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Debug.Log("[Music] Built " + path);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    static void BuildMusicPlayer()
    {
        var panel = Frame(out UIMusicPlayerDialog dialog, new Vector2(1120, 900), "Music & sounds", out var title, out var close);
        dialog.Title = title;
        dialog.CloseButton = close;
        string[] tabs = { "Music", "Ambient", "Presets" };
        dialog.TabButtons = new Button[tabs.Length];
        for (int i = 0; i < tabs.Length; i++)
            dialog.TabButtons[i] = LofiUI.Button(panel, "Tab" + tabs[i], tabs[i], new Vector2(0, 1), new Vector2(28 + i * 176, -80), new Vector2(166, 50));
        dialog.Content = LofiUI.ScrollList(panel, "Scroll", new Vector2(24, 20), new Vector2(-24, -146));
        Save(dialog.gameObject, nameof(UIMusicPlayerDialog));
    }

    static void BuildSettings()
    {
        var panel = Frame(out UIAudioSettingsDialog dialog, new Vector2(980, 860), "Sound settings", out var title, out var close);
        dialog.Title = title;
        dialog.CloseButton = close;
        dialog.Content = LofiUI.ScrollList(panel, "Scroll", new Vector2(24, 20), new Vector2(-24, -86));
        Save(dialog.gameObject, nameof(UIAudioSettingsDialog));
    }
}
