using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnuGames;

/// <summary>
/// UIMan dialog listing everything in the garden that is counting down (plant stages, the seed pot,
/// the next mystery box), shortest first. Prefab: A1UIMan/Resources/Dialogs/UIGardenTimersDialog,
/// made by ChillLofi/Garden/Build Timers Dialog. Open with UIMan.Instance.ShowDialog&lt;UIGardenTimersDialog&gt;().
/// </summary>
public class UIGardenTimersDialog : UIManDialog
{
    [Header("Parts (set by the prefab builder)")]
    public RectTransform Content;
    public Text EmptyText;
    public Button CloseButton;
    public Button SkipButton;
    public Font Font;

    [Tooltip("Seconds between list refreshes.")]
    public float RefreshEvery = 0.2f;

    static readonly Color RowColor = new Color(1f, 0.95f, 0.86f, 0.1f);
    static readonly Color RowSoon = new Color(1f, 0.74f, 0.28f, 0.35f);
    static readonly Color Cream = new Color(1f, 0.95f, 0.84f, 1f);
    static readonly Color Accent = new Color(1f, 0.74f, 0.28f, 1f);

    class Row
    {
        public GameObject Go;
        public Image Bg;
        public RawImage Icon;
        public Text Title, Detail, Time;
    }

    readonly List<Row> rows = new List<Row>();
    Coroutine refresher;
    bool wired;

    public override void OnShow(params object[] args)
    {
        base.OnShow(args);
        if (!wired)
        {
            wired = true;
            if (CloseButton != null) CloseButton.onClick.AddListener(() => UIMan.Instance.HideDialog<UIGardenTimersDialog>());
            if (SkipButton != null) SkipButton.onClick.AddListener(() =>
            {
                if (GardenDesigner.Instance != null) GardenDesigner.Instance.FastForwardToNext();
                RefreshList();
            });
        }
        RefreshList();
        if (refresher != null) StopCoroutine(refresher);
        refresher = StartCoroutine(RefreshLoop());
    }

    public override void OnHide()
    {
        base.OnHide();
        if (refresher != null) StopCoroutine(refresher);
        refresher = null;
    }

    IEnumerator RefreshLoop()
    {
        var wait = new WaitForSecondsRealtime(RefreshEvery);
        while (true)
        {
            yield return wait;
            RefreshList();
        }
    }

    void RefreshList()
    {
        var designer = GardenDesigner.Instance;
        var timers = designer != null ? designer.CollectTimers() : new List<GardenDesigner.GardenTimer>();
        while (rows.Count < timers.Count) rows.Add(MakeRow(rows.Count));
        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            bool on = i < timers.Count;
            row.Go.SetActive(on);
            if (!on) continue;
            var t = timers[i];
            double rem = t.Remaining;
            row.Title.text = t.Title;
            row.Detail.text = t.Detail;
            row.Time.text = rem > 0 ? GardenClock.Format(rem) : "now";
            row.Bg.color = rem <= 10 ? RowSoon : RowColor;
            var prefab = t.Item != null ? GardenCatalog.Get(t.Item.Id) : GardenCatalog.Get("MysteryBox");
            row.Icon.texture = prefab != null ? GardenThumbnails.Get(prefab) : null;
        }
        if (EmptyText != null) EmptyText.gameObject.SetActive(timers.Count == 0);
    }

    Row MakeRow(int index)
    {
        var go = new GameObject("Row" + index, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        var rt = (RectTransform)go.transform;
        rt.SetParent(Content, false);
        go.GetComponent<LayoutElement>().preferredHeight = 64;
        var row = new Row { Go = go, Bg = go.GetComponent<Image>() };

        var icon = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
        var irt = (RectTransform)icon.transform;
        irt.SetParent(rt, false);
        irt.anchorMin = irt.anchorMax = new Vector2(0, 0.5f);
        irt.pivot = new Vector2(0, 0.5f);
        irt.anchoredPosition = new Vector2(8, 0);
        irt.sizeDelta = new Vector2(56, 56);
        row.Icon = icon.GetComponent<RawImage>();
        row.Icon.raycastTarget = false;

        row.Title = MakeText(rt, "Title", 22, Cream, TextAnchor.UpperLeft, new Vector2(76, -6), new Vector2(330, 28), new Vector2(0, 1));
        row.Detail = MakeText(rt, "Detail", 16, new Color(Cream.r, Cream.g, Cream.b, 0.75f), TextAnchor.LowerLeft, new Vector2(76, 6), new Vector2(330, 24), new Vector2(0, 0));
        row.Time = MakeText(rt, "Time", 26, Accent, TextAnchor.MiddleRight, new Vector2(-14, 0), new Vector2(160, 40), new Vector2(1, 0.5f));
        return row;
    }

    Text MakeText(RectTransform parent, string name, int size, Color color, TextAnchor align, Vector2 pos, Vector2 box, Vector2 anchor)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = box;
        var t = go.GetComponent<Text>();
        t.font = Font != null ? Font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        return t;
    }
}
