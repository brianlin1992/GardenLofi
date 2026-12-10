using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// Small uGUI builders shared by the music UI (runtime rows) and its prefab builders (editor), in the
/// garden HUD's colours. Legacy Text with the built-in LegacyRuntime font, like the rest of the garden UI.
/// </summary>
public static class LofiUI
{
    public static readonly Color Panel = new Color(0.3f, 0.21f, 0.14f, 0.97f);
    public static readonly Color PanelSoft = new Color(0.3f, 0.21f, 0.14f, 0.9f);
    public static readonly Color Cream = new Color(1f, 0.95f, 0.84f, 1f);
    public static readonly Color CreamDim = new Color(1f, 0.95f, 0.84f, 0.65f);
    public static readonly Color Accent = new Color(1f, 0.74f, 0.28f, 1f);
    public static readonly Color ButtonColor = new Color(1f, 0.95f, 0.86f, 0.15f);
    public static readonly Color ButtonActive = new Color(1f, 0.74f, 0.28f, 0.55f);
    public static readonly Color RowColor = new Color(1f, 0.95f, 0.86f, 0.08f);
    public static readonly Color RowPlaying = new Color(1f, 0.74f, 0.28f, 0.25f);

    static Font font;
    public static Font Font
    {
        get
        {
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return font;
        }
        set => font = value;
    }

    public static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    public static RectTransform Stretch(Transform parent, string name, Vector2 offsetMin, Vector2 offsetMax)
    {
        var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rt.SetParent(parent, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;
        return rt;
    }

    public static Text Label(Transform parent, string name, string text, int size, Color color, TextAnchor align,
        Vector2 anchor, Vector2 pos, Vector2 box)
    {
        var rt = Rect(parent, name, anchor, pos, box);
        var t = rt.gameObject.AddComponent<Text>();
        t.font = Font;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.text = text;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        return t;
    }

    public static Button Button(Transform parent, string name, string label, Vector2 anchor, Vector2 pos, Vector2 size,
        UnityAction onClick = null, int fontSize = 22)
    {
        var rt = Rect(parent, name, anchor, pos, size);
        rt.gameObject.AddComponent<Image>().color = ButtonColor;
        var b = rt.gameObject.AddComponent<Button>();
        var t = Label(rt, "Label", label, fontSize, Cream, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, size);
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        if (onClick != null) b.onClick.AddListener(onClick);
        return b;
    }

    /// <summary>A button for a layout group (no fixed position).</summary>
    public static Button FlowButton(Transform parent, string label, float width, float height, UnityAction onClick, int fontSize = 20)
    {
        var b = Button(parent, label, label, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(width, height), onClick, fontSize);
        var le = b.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = width;
        le.preferredHeight = height;
        return b;
    }

    public static void SetLabel(Button b, string text)
    {
        var t = b != null ? b.GetComponentInChildren<Text>() : null;
        if (t != null && t.text != text) t.text = text;
    }

    public static void SetActive(Button b, bool on)
    {
        if (b != null) b.GetComponent<Image>().color = on ? ButtonActive : ButtonColor;
    }

    /// <summary>A horizontal 0..1 slider with a fill and a round handle.</summary>
    public static Slider Slider(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, float value, UnityAction<float> onChange)
    {
        var rt = Rect(parent, name, anchor, pos, size);
        var bg = Stretch(rt, "Background", new Vector2(0, size.y * 0.35f), new Vector2(0, -size.y * 0.35f));
        bg.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.35f);
        var fillArea = Stretch(rt, "Fill Area", new Vector2(0, size.y * 0.35f), new Vector2(-size.y * 0.5f, -size.y * 0.35f));
        var fill = Stretch(fillArea, "Fill", Vector2.zero, new Vector2(size.y * 0.5f, 0));
        fill.gameObject.AddComponent<Image>().color = Accent;
        var handleArea = Stretch(rt, "Handle Slide Area", new Vector2(size.y * 0.5f, 0), new Vector2(-size.y * 0.5f, 0));
        var handle = Rect(handleArea, "Handle", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size.y, 0));
        handle.anchorMin = new Vector2(0, 0);
        handle.anchorMax = new Vector2(0, 1);
        var handleImage = handle.gameObject.AddComponent<Image>();
        handleImage.color = Cream;
        var s = rt.gameObject.AddComponent<Slider>();
        s.fillRect = fill;
        s.handleRect = handle;
        s.targetGraphic = handleImage;
        s.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
        s.minValue = 0f;
        s.maxValue = 1f;
        s.SetValueWithoutNotify(value);
        if (onChange != null) s.onValueChanged.AddListener(onChange);
        return s;
    }

    public static InputField Input(Transform parent, string name, string placeholder, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var rt = Rect(parent, name, anchor, pos, size);
        var bg = rt.gameObject.AddComponent<Image>();
        bg.color = new Color(0, 0, 0, 0.3f);
        var text = Label(rt, "Text", "", 20, Cream, TextAnchor.MiddleLeft, new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(20, 4));
        text.supportRichText = false;
        var ph = Label(rt, "Placeholder", placeholder, 20, CreamDim, TextAnchor.MiddleLeft, new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(20, 4));
        ph.fontStyle = FontStyle.Italic;
        var f = rt.gameObject.AddComponent<InputField>();
        f.textComponent = text;
        f.placeholder = ph;
        f.targetGraphic = bg;
        f.characterLimit = 32;
        return f;
    }

    /// <summary>A vertical scroll list filling its parent (minus insets); returns the content to add rows to.</summary>
    public static RectTransform ScrollList(Transform parent, string name, Vector2 offsetMin, Vector2 offsetMax, float spacing = 6f)
    {
        var scrollRt = Stretch(parent, name, offsetMin, offsetMax);
        var scroll = scrollRt.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 40f;
        var viewport = Stretch(scrollRt, "Viewport", Vector2.zero, Vector2.zero);
        viewport.gameObject.AddComponent<RectMask2D>();
        viewport.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.01f);
        var content = Rect(viewport, "Content", new Vector2(0.5f, 1), Vector2.zero, Vector2.zero);
        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = new Vector2(1, 1);
        content.pivot = new Vector2(0.5f, 1);
        content.offsetMin = content.offsetMax = Vector2.zero;
        var vlg = content.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = spacing;
        vlg.childControlHeight = true;
        vlg.childControlWidth = true;
        vlg.childForceExpandHeight = false;
        vlg.childForceExpandWidth = true;
        vlg.padding = new RectOffset(0, 8, 0, 8);
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.viewport = viewport;
        scroll.content = content;
        return content;
    }

    /// <summary>A row for a scroll list: a background image with a fixed height.</summary>
    public static RectTransform Row(Transform content, string name, float height, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        var rt = (RectTransform)go.transform;
        rt.SetParent(content, false);
        go.GetComponent<LayoutElement>().preferredHeight = height;
        go.GetComponent<LayoutElement>().minHeight = height;
        go.GetComponent<Image>().color = color;
        return rt;
    }

    /// <summary>A row that lays its children out left to right (wraps nothing; keep it short).</summary>
    public static RectTransform FlowRow(Transform content, string name, float height, float spacing = 8f)
    {
        var rt = Row(content, name, height, new Color(0, 0, 0, 0));
        var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = spacing;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = false;
        h.childAlignment = TextAnchor.MiddleLeft;
        return rt;
    }

    /// <summary>A section heading row.</summary>
    public static Text Heading(Transform content, string text)
    {
        var rt = Row(content, "Heading", 40, new Color(0, 0, 0, 0));
        var t = Label(rt, "Text", text, 24, Accent, TextAnchor.LowerLeft, new Vector2(0, 0.5f), new Vector2(4, 0), new Vector2(900, 40));
        return t;
    }

    public static void Clear(Transform t)
    {
        for (int i = t.childCount - 1; i >= 0; i--)
        {
            var c = t.GetChild(i).gameObject;
            c.SetActive(false);
            UnityEngine.Object.Destroy(c);
        }
    }

    public static string FormatTime(float seconds)
    {
        if (seconds < 0f || float.IsNaN(seconds)) seconds = 0f;
        int s = Mathf.FloorToInt(seconds);
        return (s / 60) + ":" + (s % 60).ToString("00");
    }
}
