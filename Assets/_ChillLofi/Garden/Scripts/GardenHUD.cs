using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnuGames;

/// <summary>
/// The garden HUD, built in code as children of <see cref="UIMainGameplayScreen"/> (this component sits on
/// the screen prefab): stats (comfort, pot coins), the tile stack, a catalog bar with every decoration
/// (demo: free to place), the selected item card, toasts, the guide and a controls hint.
/// The screen calls <see cref="Bind"/> when shown and <see cref="Unbind"/> when hidden.
/// </summary>
public class GardenHUD : MonoBehaviour
{
    public GardenDesigner Designer;

    static readonly Color Panel = new Color(0.3f, 0.21f, 0.14f, 0.9f);
    static readonly Color Cream = new Color(1f, 0.95f, 0.84f, 1f);
    static readonly Color Accent = new Color(1f, 0.74f, 0.28f, 1f);
    static readonly Color ButtonColor = new Color(1f, 0.95f, 0.86f, 0.12f);
    static readonly Color ButtonActive = new Color(1f, 0.74f, 0.28f, 0.55f);

    Font font;
    RectTransform root;
    Text statsText;
    Button hairButton;
    Text hairLabel;
    RectTransform queueList;
    Text selectedText;
    GameObject selectedCard;
    Text toastText;
    CanvasGroup toastGroup;
    readonly Dictionary<string, Image> catalogButtons = new Dictionary<string, Image>();
    readonly List<GameObject> queueButtons = new List<GameObject>();
    string queueSignature;

    // mystery box widget
    Button boxButton;
    Image boxBg;
    Text boxText;
    RawImage boxIcon;

    // labels over timed items
    RectTransform labelLayer;
    readonly List<(RectTransform rt, Text text, Image bg)> labels = new List<(RectTransform, Text, Image)>();

    // chest contents in the selected card
    RectTransform chestRow;
    readonly List<GameObject> chestButtons = new List<GameObject>();
    GardenItem shown;

    // first-time guide (after the reference clips) and the controls hint shown once it is done
    struct GuideTask { public string Label, Action; public GuideTask(string l, string a) { Label = l; Action = a; } }
    struct GuideStepDef { public string Text; public GuideTask[] Tasks; }
    public static readonly int GuideStepCount = 4;
    static readonly GuideStepDef[] GuideSteps =
    {
        new GuideStepDef { Text = "You can move ground tiles anywhere you like.\nTry dragging one somewhere new.",
            Tasks = new[] { new GuideTask("Lift a ground tile", "TileLifted"), new GuideTask("Place the ground", "TilePlaced") } },
        new GuideStepDef { Text = "It's often useful to rearrange many things at once.\nSelect an area before moving it.",
            Tasks = new[] { new GuideTask("Select: Ctrl + drag", "AreaSelected"), new GuideTask("Move: drag the area", "GroupMoved") } },
        new GuideStepDef { Text = "As your garden gets bigger,\nyou might need a better view.",
            Tasks = new[] { new GuideTask("Zoom: mouse wheel", "Zoom"), new GuideTask("Rotate the camera: Q / E", "Rotate") } },
        new GuideStepDef { Text = "Try moving the camera around.\nIf you get lost, you can return to me.",
            Tasks = new[] { new GuideTask("Pan: right drag / WASD", "Pan"), new GuideTask("Return: F", "Return") } },
    };
    static readonly Color GuideCream = new Color(1f, 0.98f, 0.92f, 0.96f);
    static readonly Color GuideInk = new Color(0.3f, 0.2f, 0.12f, 1f);
    static readonly Color GuideTodo = new Color(0.55f, 0.5f, 0.45f, 1f);
    static readonly Color GuideDone = new Color(0.55f, 0.75f, 0.18f, 1f);
    RectTransform guideRoot;
    Text guideText;
    readonly List<(Image box, Text label)> guideTaskViews = new List<(Image, Text)>();
    bool[] guideDone;
    Button guideNext;
    RectTransform hintPanel;
    int guideShownStep = -1;
    static readonly Color LabelPanel = new Color(0.22f, 0.15f, 0.1f, 0.82f);
    static readonly Color LabelReady = new Color(0.85f, 0.55f, 0.12f, 0.92f);

    bool built;

    /// <summary>Attach to a garden: builds the panels the first time, then follows the designer's events.</summary>
    public void Bind(GardenDesigner designer)
    {
        if (designer == null) return;
        if (Designer == designer && built) return;
        Unbind();
        Designer = designer;
        if (!built)
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            EnsureEventSystem(); // UIMan normally brings one
            Build();
            built = true;
        }
        Designer.OnStateChanged += Refresh;
        Designer.OnSelectionChanged += ShowSelected;
        Designer.OnToast += Toast;
        MusicPlayer.OnToast += Toast;
        GardenDesigner.OnPlayerAction += OnPlayerAction;
        guideShownStep = -1;
        ShowGuideStep(Designer.GuideStep);
        Refresh();
        ShowSelected(null);
    }

    /// <summary>Stop following the garden (it closed, or the screen was hidden).</summary>
    public void Unbind()
    {
        GardenDesigner.OnPlayerAction -= OnPlayerAction;
        MusicPlayer.OnToast -= Toast;
        if (Designer == null) return;
        Designer.OnStateChanged -= Refresh;
        Designer.OnSelectionChanged -= ShowSelected;
        Designer.OnToast -= Toast;
        Designer = null;
        shown = null;
    }

    void OnDestroy() => Unbind();

    static void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;
        var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
        es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
        es.AddComponent<StandaloneInputModule>();
#endif
    }

    // ============================================================
    // Build
    // ============================================================

    void Build()
    {
        // Everything goes under the screen itself: UIMan's canvas (1920x1080 reference) scales it, and
        // its dialogs draw above it.
        root = (RectTransform)transform;

        // Labels go first, under every panel. They move every frame, so they get a nested canvas of
        // their own: only it rebuilds, not the panels and catalog. No raycaster: labels aren't clickable.
        labelLayer = new GameObject("WorldLabels", typeof(RectTransform), typeof(Canvas)).GetComponent<RectTransform>();
        labelLayer.SetParent(root, false);
        labelLayer.anchorMin = Vector2.zero;
        labelLayer.anchorMax = Vector2.one;
        labelLayer.offsetMin = labelLayer.offsetMax = Vector2.zero;

        // Stats, top left
        var stats = MakePanel(root, "Stats", new Vector2(0, 1), new Vector2(24, -24), new Vector2(340, 120));
        MakeText(stats, "Title", "My Garden", 30, Accent, TextAnchor.UpperLeft, new Vector2(18, -10), new Vector2(300, 40));
        statsText = MakeText(stats, "Values", "", 22, Cream, TextAnchor.UpperLeft, new Vector2(18, -50), new Vector2(310, 64));

        // Top right buttons
        var reset = MakeButton(root, "Reset", "New island", new Vector2(1, 1), new Vector2(-24, -24), new Vector2(180, 52));
        reset.onClick.AddListener(() => Designer.ResetIsland());
        var timers = MakeButton(root, "Timers", "Timers", new Vector2(1, 1), new Vector2(-216, -24), new Vector2(140, 52));
        timers.onClick.AddListener(OpenTimers);
        var cheat = MakeButton(root, "Cheat", "Cheat: skip to 5s left", new Vector2(1, 1), new Vector2(-368, -24), new Vector2(270, 52));
        cheat.GetComponent<Image>().color = new Color(0.55f, 0.2f, 0.2f, 0.92f);
        cheat.onClick.AddListener(() => Designer.FastForwardToNext());
        hairButton = MakeButton(root, "CycleHair", "Hair", Vector2.one, new Vector2(-24, -88), new Vector2(180, 52));
        hairLabel = hairButton.GetComponentInChildren<Text>();
        hairButton.onClick.AddListener(() =>
        {
            var mascot = MascotController.Instance;
            if (mascot != null) mascot.CycleHair();
            RefreshHairButton();
        });
        RefreshHairButton();

        // Mystery box, under the stats
        var boxRt = MakePanel(root, "MysteryBox", new Vector2(0, 1), new Vector2(24, -156), new Vector2(340, 92));
        boxBg = boxRt.GetComponent<Image>();
        boxButton = boxRt.gameObject.AddComponent<Button>();
        boxButton.onClick.AddListener(() => Designer.DropMysteryBox());
        var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
        var irt = (RectTransform)iconGo.transform;
        irt.SetParent(boxRt, false);
        irt.anchorMin = irt.anchorMax = irt.pivot = new Vector2(0, 0.5f);
        irt.anchoredPosition = new Vector2(10, 0);
        irt.sizeDelta = new Vector2(76, 76);
        boxIcon = iconGo.GetComponent<RawImage>();
        boxIcon.texture = GardenThumbnails.Get(GardenCatalog.Get("MysteryBox"));
        boxIcon.raycastTarget = false;
        boxText = MakeText(boxRt, "Text", "", 20, Cream, TextAnchor.MiddleLeft, new Vector2(96, 0), new Vector2(236, 84), centreY: true);

        // Music: now-playing strip under the mystery box (its own canvas; opens the music and sound dialogs)
        NowPlayingWidget.Create(root, new Vector2(24, -264));

        // Tile stack, right
        var stack = MakePanel(root, "TileStack", new Vector2(1, 0.5f), new Vector2(-24, 40), new Vector2(150, 560));
        MakeText(stack, "Title", "Tile stack", 22, Accent, TextAnchor.UpperCenter, new Vector2(0, -10), new Vector2(150, 30), centreX: true);
        queueList = new GameObject("List", typeof(RectTransform)).GetComponent<RectTransform>();
        queueList.SetParent(stack, false);
        queueList.anchorMin = new Vector2(0, 0);
        queueList.anchorMax = new Vector2(1, 1);
        queueList.offsetMin = new Vector2(10, 10);
        queueList.offsetMax = new Vector2(-10, -46);
        var vlg = queueList.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 8;
        vlg.childControlHeight = false;
        vlg.childControlWidth = true;
        vlg.childForceExpandHeight = false;
        vlg.childAlignment = TextAnchor.UpperCenter;

        BuildCatalog();

        // Selected card, bottom centre above the catalog
        selectedCard = MakePanel(root, "Selected", new Vector2(0.5f, 0), new Vector2(0, 196), new Vector2(560, 74)).gameObject;
        selectedText = MakeText((RectTransform)selectedCard.transform, "Text", "", 20, Cream, TextAnchor.UpperCenter, new Vector2(0, -8), new Vector2(540, 60), centreX: true);
        selectedText.rectTransform.anchorMin = selectedText.rectTransform.anchorMax = selectedText.rectTransform.pivot = new Vector2(0.5f, 1f);
        selectedText.rectTransform.anchoredPosition = new Vector2(0, -8);
        chestRow = new GameObject("ChestRow", typeof(RectTransform)).GetComponent<RectTransform>();
        chestRow.SetParent(selectedCard.transform, false);
        chestRow.anchorMin = new Vector2(0, 0);
        chestRow.anchorMax = new Vector2(1, 0);
        chestRow.pivot = new Vector2(0.5f, 0);
        chestRow.offsetMin = new Vector2(10, 8);
        chestRow.offsetMax = new Vector2(-10, 96);
        var chl = chestRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        chl.spacing = 6;
        chl.childControlWidth = false;
        chl.childControlHeight = false;
        chl.childForceExpandWidth = false;
        chl.childAlignment = TextAnchor.MiddleCenter;

        // Toast
        var toastRect = MakePanel(root, "Toast", new Vector2(0.5f, 1), new Vector2(0, -30), new Vector2(620, 56));
        toastText = MakeText(toastRect, "Text", "", 24, Cream, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(600, 52), centreX: true, centreY: true);
        toastGroup = toastRect.gameObject.AddComponent<CanvasGroup>();
        toastGroup.alpha = 0f;
        toastGroup.blocksRaycasts = false;

        // Controls hint, bottom left above catalog
        hintPanel = MakePanel(root, "Hint", new Vector2(0, 0), new Vector2(24, 182), new Vector2(640, 128));
        MakeText(hintPanel, "Text",
            "Drag coins into the pot  ·  Seed pot: drag seeds onto a garden bed\n" +
            "Click plants to water / harvest  ·  Drag items onto the chest\n" +
            "Drag a ground tile to move it  ·  Ctrl + drag selects an area to move\n" +
            "Pick a tile from the stack to place  ·  X returns a tile  ·  R rotate  ·  Del remove\n" +
            "Right drag / WASD pan  ·  Wheel zoom  ·  Q/E turn  ·  F back to the pot  ·  Esc",
            15, Cream, TextAnchor.MiddleLeft, new Vector2(12, 0), new Vector2(620, 122), centreY: true);

        BuildGuide();
    }

    // ============================================================
    // First-time guide
    // ============================================================

    void BuildGuide()
    {
        guideRoot = new GameObject("Guide", typeof(RectTransform)).GetComponent<RectTransform>();
        guideRoot.SetParent(root, false);
        guideRoot.anchorMin = guideRoot.anchorMax = guideRoot.pivot = Vector2.zero;
        guideRoot.anchoredPosition = new Vector2(24, 182);
        guideRoot.sizeDelta = new Vector2(820, 150);

        // The pot, talking
        var potGo = new GameObject("Pot", typeof(RectTransform), typeof(RawImage));
        var prt = (RectTransform)potGo.transform;
        prt.SetParent(guideRoot, false);
        prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(0, 0.5f);
        prt.anchoredPosition = new Vector2(0, 0);
        prt.sizeDelta = new Vector2(128, 128);
        var pot = GardenCatalog.Get("GeneratorPot");
        var raw = potGo.GetComponent<RawImage>();
        raw.texture = pot != null ? GardenThumbnails.Get(pot) : null;
        raw.raycastTarget = false;
        prt.DOScale(1.04f, 0.9f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine).SetLink(potGo);

        // Speech bubble
        var bubble = MakePanel(guideRoot, "Bubble", new Vector2(0, 1), new Vector2(140, 0), new Vector2(580, 84));
        bubble.GetComponent<Image>().color = GuideCream;
        guideText = MakeText(bubble, "Text", "", 22, GuideInk, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(560, 80), centreX: true, centreY: true);
        guideText.fontStyle = FontStyle.Bold;

        // Task row
        var tasks = MakePanel(guideRoot, "Tasks", new Vector2(0, 1), new Vector2(140, -92), new Vector2(580, 46));
        tasks.GetComponent<Image>().color = GuideCream;
        var hl = tasks.gameObject.AddComponent<HorizontalLayoutGroup>();
        hl.spacing = 26;
        hl.childAlignment = TextAnchor.MiddleCenter;
        hl.childControlWidth = hl.childControlHeight = false;
        hl.childForceExpandWidth = hl.childForceExpandHeight = false;
        for (int i = 0; i < 2; i++)
        {
            var item = new GameObject("Task" + i, typeof(RectTransform), typeof(LayoutElement)).GetComponent<RectTransform>();
            item.SetParent(tasks, false);
            item.sizeDelta = new Vector2(260, 40);
            var box = new GameObject("Box", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            box.SetParent(item, false);
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(0, 0.5f);
            box.sizeDelta = new Vector2(20, 20);
            var boxImg = box.GetComponent<Image>();
            boxImg.raycastTarget = false;
            var label = MakeText(item, "Label", "", 19, GuideInk, TextAnchor.MiddleLeft, new Vector2(28, 0), new Vector2(232, 40), centreY: true);
            label.fontStyle = FontStyle.Bold;
            guideTaskViews.Add((boxImg, label));
        }

        // Next arrow (appears when both tasks are done)
        guideNext = MakeButton(guideRoot, "Next", ">", new Vector2(0, 1), new Vector2(730, -14), new Vector2(60, 56));
        guideNext.onClick.AddListener(() => ShowGuideStep(guideShownStep + 1, save: true));
        guideNext.GetComponentInChildren<Text>().fontSize = 34;

        var skip = MakeButton(guideRoot, "Skip", "Skip guide", new Vector2(0, 1), new Vector2(730, -92), new Vector2(84, 30));
        skip.GetComponentInChildren<Text>().fontSize = 14;
        skip.onClick.AddListener(() => ShowGuideStep(GuideStepCount, save: true));
    }

    void ShowGuideStep(int step, bool save = false)
    {
        step = Mathf.Clamp(step, 0, GuideStepCount);
        if (save) Designer.GuideStep = step;
        guideShownStep = step;
        bool active = step < GuideStepCount;
        guideRoot.gameObject.SetActive(active);
        hintPanel.gameObject.SetActive(!active);
        if (!active) return;

        var def = GuideSteps[step];
        guideText.text = def.Text;
        guideDone = new bool[def.Tasks.Length];
        for (int i = 0; i < guideTaskViews.Count; i++)
        {
            bool has = i < def.Tasks.Length;
            guideTaskViews[i].label.transform.parent.gameObject.SetActive(has);
            if (has) guideTaskViews[i].label.text = def.Tasks[i].Label;
        }
        RefreshGuideTasks();
        guideRoot.DOKill();
        guideRoot.localScale = Vector3.one * 0.9f;
        guideRoot.DOScale(1f, 0.35f).SetEase(Ease.OutBack).SetLink(guideRoot.gameObject);
    }

    void OnPlayerAction(string action)
    {
        if (guideShownStep < 0 || guideShownStep >= GuideStepCount || guideDone == null) return;
        var tasks = GuideSteps[guideShownStep].Tasks;
        bool changed = false;
        for (int i = 0; i < tasks.Length; i++)
        {
            if (guideDone[i] || tasks[i].Action != action) continue;
            guideDone[i] = true;
            changed = true;
            var box = guideTaskViews[i].box.transform;
            box.DOKill(true);
            box.DOPunchScale(Vector3.one * 0.6f, 0.35f, 6, 0.5f).SetLink(box.gameObject);
        }
        if (changed) RefreshGuideTasks();
    }

    void RefreshGuideTasks()
    {
        bool all = true;
        for (int i = 0; i < guideDone.Length; i++)
        {
            guideTaskViews[i].box.color = guideDone[i] ? GuideDone : GuideTodo;
            all &= guideDone[i];
        }
        bool wasShown = guideNext.gameObject.activeSelf;
        guideNext.gameObject.SetActive(all);
        if (all && !wasShown)
        {
            var t = guideNext.transform;
            t.DOKill();
            t.localScale = Vector3.one;
            t.DOScale(1.12f, 0.5f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine).SetLink(t.gameObject);
        }
    }

    void BuildCatalog()
    {
        var bar = MakePanel(root, "Catalog", new Vector2(0.5f, 0), new Vector2(0, 16), new Vector2(1872, 150));
        bar.anchorMin = new Vector2(0, 0);
        bar.anchorMax = new Vector2(1, 0);
        bar.offsetMin = new Vector2(24, 16);
        bar.offsetMax = new Vector2(-24, 166);
        MakeText(bar, "Title", "Catalog (demo, free)", 18, Accent, TextAnchor.UpperLeft, new Vector2(16, -6), new Vector2(400, 24));

        var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D), typeof(Image)).GetComponent<RectTransform>();
        viewport.SetParent(bar, false);
        viewport.GetComponent<Image>().color = new Color(0, 0, 0, 0.01f);
        viewport.anchorMin = Vector2.zero;
        viewport.anchorMax = Vector2.one;
        viewport.offsetMin = new Vector2(10, 8);
        viewport.offsetMax = new Vector2(-10, -30);

        var content = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
        content.SetParent(viewport, false);
        content.anchorMin = new Vector2(0, 0);
        content.anchorMax = new Vector2(0, 1);
        content.pivot = new Vector2(0, 0.5f);
        var hlg = content.gameObject.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 8;
        hlg.childControlWidth = false;
        hlg.childControlHeight = true;
        hlg.childForceExpandHeight = true;
        content.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

        var scroll = bar.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = true;
        scroll.vertical = false;
        scroll.scrollSensitivity = 40f;
        scroll.movementType = ScrollRect.MovementType.Clamped;

        foreach (var item in GardenCatalog.All)
        {
            if (item.Kind != GardenItemKind.Item && item.Kind != GardenItemKind.Seed
                && item.Kind != GardenItemKind.SeedPot && item.Kind != GardenItemKind.Chest) continue;
            var b = MakeIconButton(content, item, item.Title, 100, out var bg);
            string id = item.Id;
            b.onClick.AddListener(() => Designer.BeginPlace(id));
            catalogButtons[id] = bg;
        }
    }

    // ============================================================
    // Refresh
    // ============================================================

    void Refresh()
    {
        // The save may load after this HUD starts (or a new island resets it)
        if (guideRoot != null && guideShownStep != Designer.GuideStep) ShowGuideStep(Designer.GuideStep);
        if (statsText == null) return;
        statsText.text = $"Comfort  {Designer.Comfort}\nPot coins  {Designer.PotCharge}";

        string placing = Designer.PlacingId;
        foreach (var kv in catalogButtons)
            kv.Value.color = kv.Key == placing ? ButtonActive : ButtonColor;

        // Rebuild the stack only when it changed
        string sig = placing + "|";
        foreach (var q in Designer.Queue) sig += q.Tile + q.Count + ",";
        if (sig == queueSignature) return;
        queueSignature = sig;

        foreach (var go in queueButtons) Destroy(go);
        queueButtons.Clear();
        foreach (var q in Designer.Queue)
        {
            var prefab = GardenCatalog.Get(q.Tile);
            if (prefab == null) continue;
            var b = MakeIconButton(queueList, prefab, $"x{q.Count}", 74, out var bg);
            bg.color = q.Tile == placing ? ButtonActive : ButtonColor;
            string id = q.Tile;
            b.onClick.AddListener(() => Designer.BeginPlace(id));
            queueButtons.Add(b.gameObject);
        }
        if (Designer.Queue.Count == 0)
        {
            var t = MakeText(queueList, "Empty", "Empty.\nThe pot refills it.", 16, Cream, TextAnchor.UpperCenter, Vector2.zero, new Vector2(130, 60));
            queueButtons.Add(t.gameObject);
        }
    }

    void ShowSelected(GardenItem item)
    {
        if (selectedCard == null) return;
        shown = item;
        selectedCard.SetActive(item != null);
        foreach (var go in chestButtons) Destroy(go);
        chestButtons.Clear();
        var cardRt = (RectTransform)selectedCard.transform;
        cardRt.sizeDelta = new Vector2(620, 74);
        if (item == null) return;

        string extra;
        switch (item.Kind)
        {
            case GardenItemKind.Generator: extra = "Feeds on coins  ·  drag to move"; break;
            case GardenItemKind.SeedPot: extra = $"Click for a seed packet every {item.Cooldown:0}s  ·  drag to move"; break;
            case GardenItemKind.Seed: extra = "Drag onto a garden bed to plant"; break;
            case GardenItemKind.Plant:
                var plant = item.GetComponent<GardenPlant>();
                extra = plant == null ? "" : item.Stage >= GardenPlant.Harvestable
                    ? "In bloom: click to harvest"
                    : $"Click to water (-{plant.WaterCut * 100f:0}% of the stage, every {plant.WaterCooldown:0}s)  ·  Del remove";
                break;
            case GardenItemKind.Produce: extra = "Drag onto the chest to store  ·  Del remove"; break;
            case GardenItemKind.Chest:
                extra = item.Stored.Count == 0 ? "Empty. Drag items onto it to store them" : "Click an item to take one out";
                break;
            default:
                extra = $"Comfort +{item.Comfort}" + (item.LightRadius > 0 ? "  ·  lights nearby tiles (click to toggle)" : "")
                    + (!string.IsNullOrEmpty(item.RequiredTile) ? $"  ·  needs {GardenCatalog.Get(item.RequiredTile)?.Title}" : "")
                    + "  ·  R rotate  ·  Del remove";
                break;
        }
        selectedText.text = $"<b>{item.Title}</b>\n{extra}";

        if (item.Kind == GardenItemKind.Chest && item.Stored.Count > 0)
        {
            cardRt.sizeDelta = new Vector2(620, 170);
            var chest = item;
            foreach (var entry in item.Stored)
            {
                var prefab = GardenCatalog.Get(entry.Tile);
                if (prefab == null) continue;
                var b = MakeIconButton(chestRow, prefab, $"x{entry.Count}", 84, out _);
                string id = entry.Tile;
                b.onClick.AddListener(() => Designer.TakeFromChest(chest, id));
                chestButtons.Add(b.gameObject);
            }
        }
    }

    // ============================================================
    // Per-frame: mystery box widget, labels over items
    // ============================================================

    // Texts change at most once a second (timers count in seconds), so they are rebuilt a few
    // times a second; positions and pulses still follow every frame.
    const float TextRefresh = 0.25f;
    float nextTextRefresh;

    void RefreshHairButton()
    {
        var mascot = MascotController.Instance;
        hairButton.interactable = mascot != null && mascot.isActiveAndEnabled && mascot.CanCycleHair;
        hairLabel.text = !hairButton.interactable ? "Hair" : mascot.CurrentHair switch
        {
            MascotController.HairStyle.Boy => "Boy hair  >",
            MascotController.HairStyle.Girl => "Girl hair  >",
            _ => "Bald  >"
        };
    }

    void Update()
    {
        if (Designer == null || boxText == null) return;
        bool refresh = Time.unscaledTime >= nextTextRefresh;
        if (refresh)
        {
            nextTextRefresh = Time.unscaledTime + TextRefresh;
            RefreshHairButton();
        }
        UpdateBoxWidget(refresh);
        UpdateLabels(refresh);
        // Plant cards show live stage info
        if (shown != null && shown.Kind == GardenItemKind.Plant && Time.frameCount % 15 == 0) ShowSelected(shown);
    }

    void UpdateBoxWidget(bool refresh)
    {
        int waiting = Designer.BoxesWaiting;
        double left = Designer.NextBoxAt - GardenClock.Now;
        boxButton.interactable = waiting > 0;
        if (waiting > 0)
        {
            if (refresh) SetText(boxText, $"<b>Mystery box x{waiting}</b>\nClick to drop it\n<size=16>next in {GardenClock.Format(left)}</size>");
            float pulse = 0.75f + Mathf.Sin(Time.unscaledTime * 4f) * 0.2f;
            boxBg.color = new Color(0.85f * pulse + 0.1f, 0.55f * pulse, 0.12f, 0.95f);
            boxIcon.rectTransform.localScale = Vector3.one * (1f + Mathf.Sin(Time.unscaledTime * 6f) * 0.06f);
        }
        else
        {
            if (refresh) SetText(boxText, $"Next mystery box\n<b>{GardenClock.Format(left)}</b>");
            if (boxBg.color != Panel) boxBg.color = Panel;
            boxIcon.rectTransform.localScale = Vector3.one;
        }
    }

    /// <summary>Which item each label follows, filled on text refreshes.</summary>
    readonly List<(GardenItem item, float height, bool ready)> labelTargets = new List<(GardenItem, float, bool)>();

    static void SetText(Text t, string value)
    {
        if (t.text != value) t.text = value; // an unchanged text keeps its mesh and layout
    }

    void UpdateLabels(bool refresh)
    {
        if (refresh)
        {
            labelTargets.Clear();
            foreach (var item in Designer.Occupants())
            {
                if (item == Designer.Moving) continue;
                string text = Designer.LabelFor(item, out bool ready);
                if (text == null) continue;
                int i = labelTargets.Count;
                if (i >= labels.Count) labels.Add(MakeLabel());
                var l = labels[i];
                if (l.text.text != text)
                {
                    l.text.text = text;
                    l.rt.sizeDelta = new Vector2(Mathf.Max(90f, l.text.preferredWidth + 20f), l.text.preferredHeight + 8f);
                }
                Color bg = ready ? LabelReady : LabelPanel;
                if (l.bg.color != bg) l.bg.color = bg;
                labelTargets.Add((item, LabelHeight(item), ready));
            }
            for (int i = labelTargets.Count; i < labels.Count; i++)
                if (labels[i].rt.gameObject.activeSelf) labels[i].rt.gameObject.SetActive(false);
        }

        var cam = Designer.Cam != null ? Designer.Cam : Camera.main;
        float pulse = 1f + Mathf.Sin(Time.unscaledTime * 5f) * 0.05f;
        for (int i = 0; i < labelTargets.Count; i++)
        {
            var (item, height, ready) = labelTargets[i];
            var l = labels[i];
            bool show = item != null && item != Designer.Moving;
            Vector3 sp = show ? cam.WorldToScreenPoint(item.transform.position + Vector3.up * height) : default;
            Vector2 local = default;
            show = show && sp.z >= 0f && RectTransformUtility.ScreenPointToLocalPointInRectangle(labelLayer, sp, null, out local);
            if (l.rt.gameObject.activeSelf != show) l.rt.gameObject.SetActive(show);
            if (!show) continue;
            if ((l.rt.anchoredPosition - local).sqrMagnitude > 0.01f) l.rt.anchoredPosition = local;
            Vector3 scale = ready ? Vector3.one * pulse : Vector3.one;
            if (l.rt.localScale != scale) l.rt.localScale = scale;
        }
    }

    static float LabelHeight(GardenItem item)
    {
        var col = item.GetComponent<BoxCollider>();
        float h = col != null ? col.center.y + col.size.y * 0.5f : 0.6f;
        if (item.Kind == GardenItemKind.Plant)
        {
            // follow the visible stage, not the full-grown collider
            var plant = item.GetComponent<GardenPlant>();
            if (plant != null && plant.Stages != null && item.Stage < plant.Stages.Length && plant.Stages[item.Stage] != null)
            {
                var r = plant.Stages[item.Stage].GetComponent<Renderer>();
                if (r != null) h = r.bounds.max.y - item.transform.position.y;
            }
        }
        return h + 0.2f;
    }

    (RectTransform, Text, Image) MakeLabel()
    {
        var go = new GameObject("Label", typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(labelLayer, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0f);
        var bg = go.GetComponent<Image>();
        bg.raycastTarget = false;
        var t = MakeText(rt, "Text", "", 22, Cream, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(200, 40), centreX: true, centreY: true);
        t.rectTransform.anchorMin = Vector2.zero;
        t.rectTransform.anchorMax = Vector2.one;
        t.rectTransform.offsetMin = new Vector2(6, 2);
        t.rectTransform.offsetMax = new Vector2(-6, -2);
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        return (rt, t, bg);
    }

    void OpenTimers()
    {
        try { UIMan.Instance.ShowDialog<UIGardenTimersDialog>(); }
        catch (System.Exception e) { Debug.LogError($"[Garden] Could not open the timers dialog: {e}"); }
    }

    void Toast(string msg)
    {
        if (toastText == null) return;
        toastText.text = msg;
        toastGroup.DOKill();
        toastGroup.alpha = 1f;
        DOTween.Sequence().SetLink(toastGroup.gameObject).SetTarget(toastGroup)
            .AppendInterval(1.6f)
            .Append(toastGroup.DOFade(0f, 0.5f));
    }

    // ============================================================
    // UI helpers
    // ============================================================

    RectTransform MakePanel(RectTransform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        go.GetComponent<Image>().color = Panel;
        return rt;
    }

    Text MakeText(RectTransform parent, string name, string text, int size, Color color, TextAnchor align, Vector2 pos, Vector2 box,
        bool centreX = false, bool centreY = false)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(centreX ? 0.5f : 0f, centreY ? 0.5f : 1f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = box;
        var t = go.GetComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.supportRichText = true;
        t.raycastTarget = false;
        t.text = text;
        return t;
    }

    Button MakeButton(RectTransform parent, string name, string label, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var rt = MakePanel(parent, name, anchor, pos, size);
        var b = rt.gameObject.AddComponent<Button>();
        MakeText(rt, "Label", label, 22, Cream, TextAnchor.MiddleCenter, Vector2.zero, size, centreX: true, centreY: true);
        return b;
    }

    Button MakeIconButton(RectTransform parent, GardenItem item, string label, float width, out Image bg)
    {
        var go = new GameObject(item.Id, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.sizeDelta = new Vector2(width, width);
        var le = go.GetComponent<LayoutElement>();
        le.preferredWidth = width;
        le.preferredHeight = width;
        bg = go.GetComponent<Image>();
        bg.color = ButtonColor;

        var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
        var irt = iconGo.GetComponent<RectTransform>();
        irt.SetParent(rt, false);
        irt.anchorMin = new Vector2(0.1f, 0.22f);
        irt.anchorMax = new Vector2(0.9f, 0.98f);
        irt.offsetMin = irt.offsetMax = Vector2.zero;
        var raw = iconGo.GetComponent<RawImage>();
        raw.texture = GardenThumbnails.Get(item);
        raw.raycastTarget = false;

        var t = MakeText(rt, "Label", label, 14, Cream, TextAnchor.LowerCenter, new Vector2(0, 2), new Vector2(width, 22), centreX: true);
        t.rectTransform.anchorMin = t.rectTransform.anchorMax = t.rectTransform.pivot = new Vector2(0.5f, 0f);
        t.rectTransform.anchoredPosition = new Vector2(0, 2);
        t.resizeTextForBestFit = true;
        t.resizeTextMinSize = 10;
        t.resizeTextMaxSize = 16;

        var button = go.GetComponent<Button>();
        var colors = button.colors;
        colors.highlightedColor = new Color(1.4f, 1.3f, 1.1f, 1f);
        button.colors = colors;
        return button;
    }
}
