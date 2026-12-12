using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using Exoa.Common;
using Exoa.Designer;
using UnityEngine;

/// <summary>
/// Garden counterpart of the RoomEditor's InteriorDesigner: owns the island grid and turns pointer input
/// into placing, moving, rotating and removing garden modules. It reuses the RoomEditor's pieces:
/// GhostController for the drag preview, ModuleController for the module setup,
/// HDInputs/BaseTouchInput for input, and SaveLoad/SaveData for persistence.
///
/// Core loop (after the trailer reference): coins appear on free tiles; clicking one feeds it to the
/// generator pot, which pops out a random item onto the nearest free tile. Every few items the pot also
/// adds tiles to the stack, which the player places to grow the island. Light sources warm the tiles
/// around them, and comfort sums what stands on the island.
/// </summary>
public class GardenDesigner : MonoBehaviour
{
    public static GardenDesigner Instance { get; private set; }

    [Header("Scene")]
    public Transform ModulesContainer;
    public Camera Cam;

    [Header("Coins")]
    public float CoinInterval = 5f;
    public int MaxCoinsOnBoard = 3;
    [Tooltip("Fairies wandering the island; click one for a coin.")]
    public int VisitorCount = 2;

    [Header("Pot")]
    [Tooltip("Every N items made, the pot also adds a pack of tiles to the stack.")]
    public int TileRefillEvery = 2;
    public int TileRefillAmount = 3;

    [Header("Mystery box")]
    [Tooltip("Seconds between mystery boxes. 600 = every 10 minutes.")]
    public float MysteryBoxInterval = 600f;
    [Tooltip("Boxes that can wait in the HUD; more are not counted while it is full.")]
    public int MaxBoxesWaiting = 3;
    public int BoxItemsMin = 3;
    public int BoxItemsMax = 5;

    [Header("Cheat")]
    [Tooltip("Fast-forward stops this many seconds before the next timer ends.")]
    public float CheatLeadSeconds = 5f;

    [Header("Feel")]
    public float DragThresholdPixels = 8f;
    public Color LitTint = new Color(1.25f, 1.12f, 0.8f, 1f);
    public Color ValidColor = new Color(0.55f, 1f, 0.45f, 0.55f);
    public Color InvalidColor = new Color(1f, 0.4f, 0.35f, 0.55f);

    // ---------- events for the HUD ----------
    public event Action OnStateChanged;
    public event Action<GardenItem> OnSelectionChanged;
    public event Action<string> OnToast;

    /// <summary>
    /// Fired when the player does something the guide teaches: TileLifted, TilePlaced, AreaSelected,
    /// GroupMoved (designer) and Zoom, Rotate, Pan, Return (camera).
    /// </summary>
    public static event Action<string> OnPlayerAction;
    public static void FireAction(string action) => OnPlayerAction?.Invoke(action);

    public int Comfort { get; private set; }
    public int PotCharge => save != null ? save.PotCharge : 0;
    public IReadOnlyList<GardenQueueSave> Queue => save != null ? save.Queue : (IReadOnlyList<GardenQueueSave>)Array.Empty<GardenQueueSave>();
    public GardenItem Selected => selected;
    public string PlacingId => placingPrefab != null ? placingPrefab.Id : null;
    public bool IsBusy => placingPrefab != null || moving != null || draggingCoin != null || group != null || boxSelecting;
    public int BoxesWaiting => save != null ? save.BoxesWaiting : 0;

    /// <summary>First-time guide progress, kept in the save.</summary>
    public int GuideStep
    {
        get => save != null ? save.GuideStep : 0;
        set { if (save == null) return; save.GuideStep = value; MarkChanged(); }
    }
    public double NextBoxAt => save != null ? save.NextBoxAt : 0;
    /// <summary>The item being dragged, if any (labels hide it).</summary>
    public GardenItem Moving => moving;

    readonly GardenGrid grid = new GardenGrid();
    GardenSaveData save;
    GhostController ghost;
    int moduleMask;

    // placing a new module (from the tile stack or the catalog)
    GardenItem placingPrefab;
    bool placingFromQueue;
    int placingTurns;

    // moving an existing module
    GardenItem moving;
    Vector2Int movingFrom;
    readonly List<GardenItem> movingCoins = new List<GardenItem>(); // coins riding on the moved item
    Vector3 movingPrevPos;
    bool movingValid = true;

    GardenItem selected;

    // pointer
    bool pointerDown;
    Vector2 pointerDownPos;
    GardenItem pointerDownItem;
    bool pointerDragged;

    float coinTimer;

    // ground tiles: single drag, box selection (Ctrl + drag) and group move
    bool pointerDownHasCell;
    Vector2Int pointerDownCell;
    readonly HashSet<Vector2Int> selection = new HashSet<Vector2Int>();
    bool boxSelecting;
    Vector2Int boxStart, boxEnd;
    LineRenderer boxLine;
    class GroupEntry { public Vector2Int From, Offset, Target; public GardenItem Tile, Occupant; public List<GardenItem> Coins; public bool Valid; }
    List<GroupEntry> group;
    bool groupHasTarget;

    // dragging a coin (free follow, fed to the pot on release)
    GardenItem draggingCoin;
    Vector2Int draggingFrom;
    GardenItem hoveredCoin;
    bool coinOverPot;
    bool coinValid = true;
    GardenVisitor pointerDownVisitor;
    Vector3 coinPrevPos;
    LineRenderer coinRibbon;
    GameObject cursor;
    Material cursorMat;
    MaterialPropertyBlock mpb;

    // ============================================================
    // Lifecycle
    // ============================================================

    void Awake()
    {
        Instance = this;
        applicationQuitting = false;
        if (Cam == null) Cam = Camera.main;
        if (GetComponent<GardenPerformance>() == null) gameObject.AddComponent<GardenPerformance>();
        if (GetComponent<GardenBaker>() == null) gameObject.AddComponent<GardenBaker>();
        if (ModulesContainer == null)
        {
            var go = GameObject.Find("ModulesContainer");
            ModulesContainer = go != null ? go.transform : new GameObject("ModulesContainer").transform;
        }
        moduleMask = LayerMask.GetMask(Layers.Module);
        ghost = new GhostController(null, 0.6f, ModulesContainer, useAlphaPropertyBlock: false);
        CreateCursor();
    }

    void OnDestroy()
    {
        SaveLoad.OnBeforeSave -= WriteSave;
        if (Instance == this) Instance = null;
        // The HUD screen lives in UIMan, which outlives this scene: detach it and take it down.
        var screen = UIMainGameplayScreen.Current;
        if (screen != null && !applicationQuitting)
        {
            screen.Hud.Unbind();
            try { UnuGames.UIMan.Instance.HideScreen<UIMainGameplayScreen>(); }
            catch (Exception e) { Debug.LogWarning($"[Garden] Could not hide the gameplay screen: {e.Message}"); }
        }
    }

    static bool applicationQuitting;
    void OnApplicationQuit() => applicationQuitting = true;

    /// <summary>Shows the HUD (UIMainGameplayScreen). UIMan loads the prefab asynchronously on first use.</summary>
    void ShowHud()
    {
        try { UnuGames.UIMan.Instance.ShowScreen<UIMainGameplayScreen>(this); }
        catch (Exception e) { Debug.LogError($"[Garden] Could not show UIMainGameplayScreen: {e}"); }
    }

    // GardenEvents stay muted while the save loads and for the first frames (growth catch-up), so the
    // mascot doesn't react to everything that happened while the game was closed.
    int mutedFrames = 3;

    void Start()
    {
        GardenEvents.Muted = true;
        if (SaveSetting.Current == null) SaveLoad.LoadGameSetting();
        if (SaveData.Current == null) SaveLoad.Load(SaveLoad.SlotIndex);
        SaveLoad.OnBeforeSave += WriteSave;

        save = SaveData.Current.Garden;
        save.Repair();
        GardenClock.Offset = save.ClockOffset;
        if (!save.Initialized || save.Cells.Count == 0 || save.Version < GardenSaveData.CurrentVersion)
            BuildStarterIsland();
        else
            LoadIsland();
        if (save.NextBoxAt <= 0) save.NextBoxAt = GardenClock.Now + MysteryBoxInterval;

        RefreshWorld();
        coinTimer = CoinInterval;
        if (VisitorCount > 0) gameObject.AddComponent<GardenVisitors>().Count = VisitorCount;
        gameObject.AddComponent<GardenAmbience>(); // birds, bees, butterflies (visual only)
        MascotController.Spawn(this);
        ShowHud();
    }

    void Update()
    {
        if (save == null) return;
        HandleKeys();
        HandlePointer();
        UpdateCoins();
        UpdateGrowth();
        UpdateMysteryBoxTimer();
        UpdateMascotHooks();
    }

    /// <summary>Unmutes GardenEvents after startup, and tells the mascot where the player drags (she steps aside).</summary>
    void UpdateMascotHooks()
    {
        if (mutedFrames > 0 && --mutedFrames == 0) GardenEvents.Muted = false;
        bool dragging = IsBusy || (pointerDown && pointerDragged);
        if (dragging && PointerCell(PointerPos(), false, out var pos, out var fallback))
            GardenEvents.SetDrag(true, grid.Get(pos) != null ? CellTopWorld(pos) : fallback);
        else GardenEvents.SetDrag(false, default);
    }

    // ============================================================
    // Starter island / save
    // ============================================================

    void BuildStarterIsland()
    {
        ClearIsland();
        for (int x = -2; x <= 1; x++)
            for (int y = -2; y <= 1; y++)
            {
                string tile = "Tile_Grass";
                if (x == 0 && y < 0) tile = "Tile_Wood";
                if (x == 1 && y == 1) tile = "Tile_Stone";
                if (y == -2 && x < 0) tile = "Tile_Soil";
                AddTile(new Vector2Int(x, y), tile, animate: false);
            }
        AddTile(new Vector2Int(-2, 1), "Tile_Grass", animate: false); // a raised block, like the trailer's cliffs

        SpawnOccupant("GeneratorPot", new Vector2Int(-1, 0), 0, animate: false);
        SpawnOccupant("Lantern", new Vector2Int(1, -1), 0, animate: false);
        SpawnOccupant("PineTree", new Vector2Int(-2, 1), 0, animate: false);
        SpawnOccupant("Coin", new Vector2Int(0, -2), 0, animate: false);
        SpawnOccupant("Coin", new Vector2Int(1, 0), 0, animate: false);
        SpawnOccupant("SeedPot", new Vector2Int(0, 1), 0, animate: false);
        SpawnOccupant("ItemChest", new Vector2Int(1, 1), 3, animate: false);
        var first = SpawnOccupant("Plant_Daisy", new Vector2Int(-2, -2), 0, animate: false);
        if (first != null) StartPlant(first);

        save.Queue.Clear();
        AddToQueue("Tile_Grass", 4);
        AddToQueue("Tile_Wood", 3);
        AddToQueue("Tile_Stone", 3);
        AddToQueue("Tile_Soil", 2);
        AddToQueue("Tile_Water", 2);
        AddToQueue("Tile_Sand", 2);
        save.PotCharge = 0;
        save.PotSpawns = 0;
        save.BoxesWaiting = 1; // one to try right away
        save.NextBoxAt = GardenClock.Now + MysteryBoxInterval;
        save.Version = GardenSaveData.CurrentVersion;
        save.Initialized = true;
        MarkChanged();
    }

    void LoadIsland()
    {
        ClearIsland();
        foreach (var c in save.Cells)
        {
            var pos = new Vector2Int(c.X, c.Y);
            foreach (var t in c.Tiles) AddTile(pos, t, animate: false);
            if (!string.IsNullOrEmpty(c.Item))
            {
                var item = SpawnOccupant(c.Item, pos, c.Turns, animate: false);
                if (item != null)
                {
                    item.LightOn = c.LightOn;
                    item.Stage = c.Stage;
                    item.TimerEndsAt = c.TimerEndsAt;
                    item.WaterReadyAt = c.WaterReadyAt;
                    foreach (var st in c.Stored) item.Stored.Add(new GardenQueueSave { Tile = st.Tile, Count = st.Count });
                    item.Contents.AddRange(c.Contents);
                    ApplyLightState(item);
                    ShowPlantStage(item);
                    var cell = grid.Get(pos);
                    for (int i = 0; i < c.Coins; i++) PutCoin(cell, CreateModule(GardenCatalog.Get("Coin")));
                    LayoutCoins(cell, false);
                }
            }
        }
    }

    void ClearIsland()
    {
        foreach (var c in new List<GardenGrid.Cell>(grid.Cells))
        {
            foreach (var t in c.Tiles) if (t != null) Destroy(t.gameObject);
            if (c.Occupant != null) Destroy(c.Occupant.gameObject);
            foreach (var coin in c.Coins) if (coin != null) Destroy(coin.gameObject);
        }
        grid.Clear();
    }

    /// <summary>Copies the live island into SaveData; also runs before every SaveLoad write.</summary>
    void WriteSave(SaveData data)
    {
        if (save == null || data.Garden != save) return;
        save.Cells.Clear();
        foreach (var c in grid.Cells)
        {
            if (!c.HasGround && c.Occupant == null) continue;
            var cs = new GardenCellSave { X = c.Pos.x, Y = c.Pos.y };
            foreach (var t in c.Tiles) cs.Tiles.Add(t.Id);
            // Something mid-move is saved where it came from
            if (c.Occupant != null) CopyState(c.Occupant, cs);
            cs.Coins = c.Coins.Count;
            save.Cells.Add(cs);
        }
        if (moving != null)
        {
            var from = save.Cells.Find(s => s.X == movingFrom.x && s.Y == movingFrom.y);
            if (from != null) { CopyState(moving, from); from.Coins = movingCoins.Count; }
        }
        if (draggingCoin != null)
        {
            var from = save.Cells.Find(s => s.X == draggingFrom.x && s.Y == draggingFrom.y);
            if (from != null)
            {
                if (string.IsNullOrEmpty(from.Item)) from.Item = "Coin";
                else from.Coins++;
            }
        }
        if (group != null)
        {
            foreach (var e in group)
            {
                var from = save.Cells.Find(s => s.X == e.From.x && s.Y == e.From.y);
                if (from == null) save.Cells.Add(from = new GardenCellSave { X = e.From.x, Y = e.From.y });
                from.Tiles.Add(e.Tile.Id);
                if (e.Occupant != null) CopyState(e.Occupant, from);
                from.Coins = e.Coins != null ? e.Coins.Count : 0;
            }
        }
        save.ClockOffset = GardenClock.Offset;
    }

    static void CopyState(GardenItem item, GardenCellSave cs)
    {
        cs.Item = item.Id;
        cs.Turns = item.Turns;
        cs.LightOn = item.LightOn;
        cs.Stage = item.Stage;
        cs.TimerEndsAt = item.TimerEndsAt;
        cs.WaterReadyAt = item.WaterReadyAt;
        cs.Stored = new List<GardenQueueSave>();
        foreach (var st in item.Stored) cs.Stored.Add(new GardenQueueSave { Tile = st.Tile, Count = st.Count });
        cs.Contents = new List<string>(item.Contents);
    }

    void MarkChanged()
    {
        WriteSave(SaveData.Current);
        SaveLoad.MarkDirty();
        OnStateChanged?.Invoke();
    }

    /// <summary>Wipes the island and starts again from the starter layout.</summary>
    public void ResetIsland()
    {
        CancelAll();
        save.Initialized = false;
        BuildStarterIsland();
        RefreshWorld();
        Toast("New island");
    }

    // ============================================================
    // Spawning
    // ============================================================

    GardenItem CreateModule(GardenItem prefab)
    {
        var item = Instantiate(prefab, ModulesContainer);
        item.name = prefab.Id;
        return item;
    }

    GardenItem AddTile(Vector2Int pos, string id, bool animate)
    {
        var prefab = GardenCatalog.Get(id);
        if (prefab == null || !prefab.IsTile)
        {
            Debug.LogWarning($"[Garden] Unknown tile {id}");
            return null;
        }
        var cell = grid.GetOrCreate(pos);
        var tile = CreateModule(prefab);
        tile.Cell = pos;
        tile.Level = cell.Height;
        tile.transform.localPosition = GardenGrid.CellToWorld(pos, cell.Height);
        cell.Tiles.Add(tile);
        if (cell.Occupant != null) SnapToCell(cell.Occupant, pos);
        LayoutCoins(cell, false);
        if (animate) Pop(tile.transform);
        return tile;
    }

    GardenItem SpawnOccupant(string id, Vector2Int pos, int turns, bool animate)
    {
        var prefab = GardenCatalog.Get(id);
        if (prefab == null || prefab.IsTile)
        {
            Debug.LogWarning($"[Garden] Unknown item {id}");
            return null;
        }
        var cell = grid.GetOrCreate(pos);
        var item = CreateModule(prefab);
        item.Turns = turns;
        cell.Occupant = item;
        SnapToCell(item, pos);
        ShowPlantStage(item);
        if (animate) Pop(item.transform);
        return item;
    }

    void SnapToCell(GardenItem item, Vector2Int pos)
    {
        item.Cell = pos;
        item.transform.localPosition = GardenGrid.CellToWorld(pos, 0) + Vector3.up * grid.SurfaceY(pos);
        item.transform.localRotation = Quaternion.Euler(0f, item.Turns * 90f, 0f);
    }

    static void Pop(Transform t)
    {
        t.DOKill(true);
        Vector3 s = t.localScale;
        t.localScale = new Vector3(s.x * 1.25f, s.y * 0.3f, s.z * 1.25f);
        t.DOScale(s, 0.45f).SetEase(Ease.OutBack).SetLink(t.gameObject);
    }

    // ============================================================
    // Input
    // ============================================================

    void HandleKeys()
    {
        if (HDInputs.EscapePressed()) { CancelAll(); return; }

        if (BaseTouchInput.GetKeyWentDown(KeyCode.R)) RotateCurrent();
        if (BaseTouchInput.GetKeyWentDown(KeyCode.Delete) || BaseTouchInput.GetKeyWentDown(KeyCode.Backspace))
            RemoveSelected();
        if (BaseTouchInput.GetKeyWentDown(KeyCode.X) && !IsBusy)
            RemoveTopTileUnderPointer();
    }

    /// <summary>
    /// A stand-in for the mouse (tutorials, automated tests): while set, the left button and pointer
    /// position come from here instead of the device. Null = the real mouse.
    /// </summary>
    public class VirtualPointer { public Vector2 Position; public bool Held; public bool Ctrl; internal bool WasHeld; }
    public VirtualPointer Virtual;
    bool virtualDown, virtualUp;

    Vector2 PointerPos() => Virtual != null ? Virtual.Position : BaseTouchInput.GetMousePosition();
    bool PointerHeld() => Virtual != null ? Virtual.Held : BaseTouchInput.GetMouseIsHeld(0);
    bool PointerWentDown() => Virtual != null ? virtualDown : BaseTouchInput.GetMouseWentDown(0);
    bool PointerWentUp() => Virtual != null ? virtualUp : BaseTouchInput.GetMouseWentUp(0);
    bool CtrlHeld() => Virtual != null ? Virtual.Ctrl
        : BaseTouchInput.GetKeyIsHeld(KeyCode.LeftControl) || BaseTouchInput.GetKeyIsHeld(KeyCode.RightControl);

    void HandlePointer()
    {
        if (Virtual != null)
        {
            virtualDown = Virtual.Held && !Virtual.WasHeld;
            virtualUp = !Virtual.Held && Virtual.WasHeld;
            Virtual.WasHeld = Virtual.Held;
        }

        Vector2 screen = PointerPos();
        bool overUI = Virtual == null && HDInputs.IsOverUI;

        // Right click (without a camera drag) cancels, like the RoomEditor
        if (BaseTouchInput.GetMouseWentUp(1) && !GardenCamera.DraggedThisPress)
            CancelAll();

        UpdateGhostAndCursor(screen);
        UpdateCoinHover(screen, overUI);
        if (draggingCoin != null) UpdateCoinDrag(screen);
        if (group != null) UpdateGroupMove(screen);
        if (boxSelecting) UpdateBoxSelect(screen);

        if (PointerWentDown() && !overUI)
        {
            pointerDown = true;
            pointerDragged = false;
            pointerDownPos = screen;
            pointerDownItem = null;
            pointerDownHasCell = false;
            pointerDownVisitor = IsBusy ? null : PickVisitor(screen);
            if (pointerDownVisitor != null)
            {
                // a fairy: clicked on release, never dragged
            }
            else if (!IsBusy && CtrlHeld())
            {
                BeginBoxSelect(screen);
            }
            else if (!IsBusy)
            {
                pointerDownItem = PickOccupant(screen);
                pointerDownHasCell = PickGroundCell(screen, out pointerDownCell);
            }
        }

        if (pointerDown && PointerHeld() && !pointerDragged && !boxSelecting && pointerDownVisitor == null
            && (screen - pointerDownPos).magnitude > DragThresholdPixels)
        {
            pointerDragged = true;
            if (pointerDownHasCell && selection.Contains(pointerDownCell))
                BeginGroupMove(selection, pointerDownCell);
            else if (pointerDownItem != null && pointerDownItem.Kind == GardenItemKind.Coin)
                BeginCoinDrag(pointerDownItem);
            else if (pointerDownItem != null && CanMove(pointerDownItem))
                BeginMove(pointerDownItem);
            else if (pointerDownHasCell)
                BeginGroupMove(new[] { pointerDownCell }, pointerDownCell); // a ground tile, with whatever stands on it
        }

        if (pointerDown && PointerWentUp())
        {
            pointerDown = false;
            if (boxSelecting) { EndBoxSelect(); return; }
            if (group != null) { DropGroup(); return; }
            if (draggingCoin != null) { DropCoin(screen); return; }
            if (moving != null) { DropMoving(); return; }
            if (overUI) return;
            if (placingPrefab != null) { TryPlaceNew(); return; }
            if (pointerDownVisitor != null)
            {
                var v = pointerDownVisitor;
                pointerDownVisitor = null;
                if (PickVisitor(screen) == v) v.Poke();
                return;
            }
            if (!pointerDragged)
            {
                ClearSelection();
                Click(pointerDownItem);
            }
        }
    }

    void Click(GardenItem item)
    {
        if (item == null) { Select(null); GardenEvents.RaiseEmptyClick(PointerPos()); return; }
        switch (item.Kind)
        {
            case GardenItemKind.Coin:
                CollectCoin(item);
                break;
            case GardenItemKind.Generator:
                Select(item);
                if (save.PotCharge > 0) TrySpawnFromPot();
                else
                {
                    Wobble(item.transform);
                    Toast("Feed the pot a coin");
                }
                break;
            case GardenItemKind.SeedPot:
                Select(item);
                UseSeedPot(item);
                break;
            case GardenItemKind.Seed:
                Select(item);
                Wobble(item.transform);
                Toast("Drag the seeds onto a garden bed to plant them");
                break;
            case GardenItemKind.Plant:
                Select(item);
                TendPlant(item);
                break;
            case GardenItemKind.Produce:
                Select(item);
                Wobble(item.transform);
                Toast("Drag it onto the chest to store it");
                break;
            case GardenItemKind.Chest:
                Select(item);
                Wobble(item.transform);
                break;
            case GardenItemKind.MysteryBox:
                Select(null);
                OpenBox(item);
                break;
            default:
                Select(item);
                Interact(item);
                break;
        }
    }

    Ray PointerRay(Vector2 screen) => Cam.ScreenPointToRay(screen);

    GardenItem PickOccupant(Vector2 screen)
    {
        if (!Physics.Raycast(PointerRay(screen), out RaycastHit hit, 500f, moduleMask)) return null;
        var item = hit.collider.GetComponentInParent<GardenItem>();
        if (item == null) return null;
        if (!item.IsTile) return item;
        // Clicking the ground under a coin or item picks that thing
        var cell = grid.Get(item.Cell);
        return cell != null && item == cell.TopTile ? cell.Occupant : null;
    }

    /// <summary>The cell the pointer aims at for placing; tiles may target an empty cell next to the island.</summary>
    bool PointerCell(Vector2 screen, bool forTile, out Vector2Int pos, out Vector3 fallback)
    {
        Ray ray = PointerRay(screen);
        if (Physics.Raycast(ray, out RaycastHit hit, 500f, moduleMask))
        {
            var item = hit.collider.GetComponentInParent<GardenItem>();
            fallback = hit.point;
            if (item != null)
            {
                pos = item.Cell;
                // The side of a tile: a new tile goes next to it
                if (forTile && item.IsTile && Mathf.Abs(hit.normal.y) < 0.5f)
                {
                    Vector3 n = hit.normal;
                    pos += Mathf.Abs(n.x) > Mathf.Abs(n.z) ? new Vector2Int((int)Mathf.Sign(n.x), 0) : new Vector2Int(0, (int)Mathf.Sign(n.z));
                }
                return true;
            }
        }
        var plane = new UnityEngine.Plane(Vector3.up, Vector3.zero);
        if (plane.Raycast(ray, out float d))
        {
            fallback = ray.GetPoint(d);
            pos = GardenGrid.WorldToCell(fallback);
            return true;
        }
        fallback = ray.GetPoint(10f);
        pos = default;
        return false;
    }

    // ============================================================
    // Placing new modules
    // ============================================================

    /// <summary>Start placing a module from the catalog (demo: free) or a tile from the stack.</summary>
    public void BeginPlace(string id)
    {
        var prefab = GardenCatalog.Get(id);
        if (prefab == null) return;
        CancelAll();
        placingPrefab = prefab;
        placingFromQueue = prefab.IsTile;
        if (placingFromQueue && QueueCount(id) <= 0)
        {
            Toast("No more of that tile in the stack");
            placingPrefab = null;
            return;
        }
        placingTurns = 0;
        OnStateChanged?.Invoke();
    }

    bool CanPlace(GardenItem prefab, Vector2Int pos)
    {
        var cell = grid.Get(pos);
        if (prefab.IsTile)
        {
            if (cell != null && cell.Occupant != null) return false;
            int h = cell != null ? cell.Height : 0;
            if (h >= GardenGrid.MaxHeight) return false;
            if (cell != null && cell.TopTile != null && cell.TopTile.Id == "Tile_Water") return false;
            return (cell != null && cell.HasGround) || grid.IsNextToGround(pos);
        }
        if (cell == null || !cell.HasGround || cell.Occupant != null) return false;
        return TileAccepts(prefab, cell);
    }

    static bool TileAccepts(GardenItem prefab, GardenGrid.Cell cell)
    {
        string top = cell.TopTile.Id;
        if (!string.IsNullOrEmpty(prefab.RequiredTile)) return top == prefab.RequiredTile;
        return top != "Tile_Water";
    }

    string WhyNot(GardenItem prefab, Vector2Int pos)
    {
        var cell = grid.Get(pos);
        if (prefab.IsTile)
        {
            if (cell != null && cell.Occupant != null) return "Something stands there";
            if (cell != null && cell.Height >= GardenGrid.MaxHeight) return "That stack is as high as it goes";
            if (cell != null && cell.TopTile != null && cell.TopTile.Id == "Tile_Water") return "Can't stack on water";
            return "Tiles must touch the island";
        }
        if (cell == null || !cell.HasGround) return "Needs ground";
        if (cell.Occupant != null) return "That spot is taken";
        if (!string.IsNullOrEmpty(prefab.RequiredTile))
            return $"{prefab.Title} grows only on {GardenCatalog.Get(prefab.RequiredTile)?.Title ?? prefab.RequiredTile}";
        return "Not on water";
    }

    void TryPlaceNew()
    {
        Vector2 screen = PointerPos();
        if (!PointerCell(screen, placingPrefab.IsTile, out var pos, out _)) return;
        PlaceAt(pos);
    }

    // ============================================================
    // Direct API (gamepad, tutorials, tests): same rules as the pointer
    // ============================================================

    /// <summary>Places what <see cref="BeginPlace"/> picked at a cell. False if the cell does not accept it.</summary>
    public bool PlaceAt(Vector2Int pos)
    {
        if (placingPrefab == null) return false;
        if (!CanPlace(placingPrefab, pos))
        {
            Toast(WhyNot(placingPrefab, pos));
            return false;
        }
        CommitPlace(pos);
        return true;
    }

    /// <summary>Same as clicking the item: coins feed the pot, the pot spends charge, items react.</summary>
    public void ClickItem(GardenItem item) => Click(item);

    /// <summary>Moves an item or the pot to another cell. False if the cell does not accept it.</summary>
    public bool MoveTo(GardenItem item, Vector2Int pos)
    {
        if (item == null || !CanMove(item) || IsBusy) return false;
        var from = grid.Get(item.Cell);
        if (from == null || from.Occupant != item) return false;
        if (ChestAt(pos, item) != null)
        {
            from.Occupant = null;
            SettleCoins(from, true);
            StoreInChest(item, ChestAt(pos, item));
            RefreshWorld();
            MarkChanged();
            return true;
        }
        from.Occupant = null;
        if (!CanPlace(item, pos))
        {
            from.Occupant = item;
            Toast(WhyNot(item, pos));
            return false;
        }
        var to = grid.GetOrCreate(pos);
        to.Occupant = item;
        to.Coins.AddRange(from.Coins);
        from.Coins.Clear();
        SnapToCell(item, pos);
        LayoutCoins(to, true);
        Pop(item.transform);
        GardenEvents.RaisePlaced(Landed(item));
        RefreshWorld();
        MarkChanged();
        return true;
    }

    public GardenGrid.Cell GetCell(Vector2Int pos) => grid.Get(pos);

    void CommitPlace(Vector2Int pos)
    {

        if (placingPrefab.IsTile)
        {
            GardenEvents.RaisePlaced(AddTile(pos, placingPrefab.Id, animate: true));
            if (placingFromQueue) TakeFromQueue(placingPrefab.Id);
            // Keep placing while that tile is left in the stack
            if (placingFromQueue && QueueCount(placingPrefab.Id) <= 0) ExitPlacing();
        }
        else
        {
            var item = SpawnOccupant(placingPrefab.Id, pos, placingTurns, animate: true);
            ExitPlacing();
            if (item.Kind == GardenItemKind.Plant) StartPlant(item);
            item = Landed(item);
            Select(item);
            GardenEvents.RaisePlaced(item);
        }
        RefreshWorld();
        MarkChanged();
    }

    void ExitPlacing()
    {
        placingPrefab = null;
        ghost.DestroyGhost();
        OnStateChanged?.Invoke();
    }

    // ============================================================
    // Moving existing modules
    // ============================================================

    static bool CanMove(GardenItem item) =>
        item.Kind == GardenItemKind.Item || item.Kind == GardenItemKind.Generator || item.Kind == GardenItemKind.SeedPot
        || item.Kind == GardenItemKind.Seed || item.Kind == GardenItemKind.Produce || item.Kind == GardenItemKind.Chest;

    void BeginMove(GardenItem item)
    {
        Select(item);
        moving = item;
        movingFrom = item.Cell;
        var fromCell = grid.Get(item.Cell);
        fromCell.Occupant = null;
        movingCoins.Clear();
        movingCoins.AddRange(fromCell.Coins);
        fromCell.Coins.Clear();
        foreach (var c in movingCoins) { c.transform.DOKill(true); SetColliders(c, false); }
        // Carried like a coin: the item itself follows the pointer, outlined white (red where it can't land)
        item.transform.DOKill(true);
        SetColliders(item, false);
        movingPrevPos = item.transform.position;
        movingValid = true;
        SetOutline(item, true);
        RefreshWorld();
    }

    void DropMoving()
    {
        GardenItem item = moving;
        moving = null;
        Vector2 screen = PointerPos();
        bool hasCell = PointerCell(screen, false, out var pos, out _);
        cursor.SetActive(false);
        movingValid = true;
        SetColliders(item, true);
        SetOutline(item, selected == item);

        // Dropped on the chest: it goes inside
        var chest = hasCell ? ChestAt(pos, item) : null;
        if (chest != null)
        {
            // Coins on it stay behind
            DropMovingCoins(grid.GetOrCreate(movingFrom));
            StoreInChest(item, chest);
            RefreshWorld();
            MarkChanged();
            return;
        }

        bool ok = hasCell && CanPlace(item, pos);

        if (!ok)
        {
            if (PointerCell(screen, false, out var badPos, out _) && badPos != movingFrom)
                Toast(WhyNot(item, badPos));
            pos = movingFrom;
        }
        var dest = grid.GetOrCreate(pos);
        dest.Occupant = item;
        LandItem(item, pos);
        DropMovingCoins(dest);
        var landed = Landed(item);
        if (ok) GardenEvents.RaisePlaced(landed);
        RefreshWorld();
        MarkChanged();
    }

    /// <summary>Drops a carried item from where it hovers onto its cell with a small bounce, like a coin.</summary>
    void LandItem(GardenItem item, Vector2Int pos)
    {
        item.Cell = pos;
        Transform t = item.transform;
        t.DOKill();
        t.DOLocalMove(GardenGrid.CellToWorld(pos, 0) + Vector3.up * grid.SurfaceY(pos), 0.35f).SetEase(Ease.OutBounce).SetLink(item.gameObject);
        t.DOLocalRotate(new Vector3(0f, item.Turns * 90f, 0f), 0.2f).SetLink(item.gameObject);
    }

    /// <summary>Carried item: snapped over the cell under the pointer, just above whatever is there, tilting with its speed.</summary>
    void UpdateMovingDrag(Vector2 screen)
    {
        var item = moving;
        Transform t = item.transform;
        Vector3 held = PointerGround(screen, out bool hasCell, out var pos);
        var cell = hasCell ? grid.Get(pos) : null;

        float dt = Time.deltaTime;
        Vector3 vel = (t.position - movingPrevPos) / Mathf.Max(dt, 0.0001f);
        vel.y = 0f;
        vel = Vector3.ClampMagnitude(vel, 8f);
        float yaw = item.Turns * 90f;
        Vector3 target;
        Quaternion rot;
        bool valid;
        if (cell != null && cell.HasGround)
        {
            valid = ChestAt(pos, item) != null || CanPlace(item, pos);
            float y = StackTopY(cell) + CoinHover + Mathf.Sin(Time.time * 5f) * 0.025f;
            target = ModulesContainer.TransformPoint(GardenGrid.CellToWorld(pos, 0) + Vector3.up * y);
            rot = Quaternion.Euler(vel.z * 2f, yaw, -vel.x * 2f);
        }
        else
        {
            // Off the island: free follow, and it can't land
            valid = false;
            target = held;
            rot = Quaternion.Euler(vel.z * 3.5f, yaw, -vel.x * 3.5f);
        }
        if (valid != movingValid)
        {
            movingValid = valid;
            if (!valid) t.DOPunchScale(Vector3.one * 0.12f, 0.2f, 4, 0.5f).SetLink(item.gameObject);
        }
        SetOutline(item, true, valid ? Color.white : OutlineInvalid);
        movingPrevPos = t.position;
        t.position = Vector3.Lerp(t.position, target, 1f - Mathf.Exp(-20f * dt));
        t.rotation = Quaternion.Slerp(t.rotation, rot, 1f - Mathf.Exp(-12f * dt));

        // Coins riding on it stay on its top
        float top = TopHeight(item);
        for (int i = 0; i < movingCoins.Count; i++)
        {
            Transform c = movingCoins[i].transform;
            c.position = t.position + t.up * (top + i * CoinHeight);
            c.rotation = t.rotation;
        }
    }

    /// <summary>The coins that rode on a moved item settle on <paramref name="cell"/>.</summary>
    void DropMovingCoins(GardenGrid.Cell cell)
    {
        foreach (var c in movingCoins) { PutCoin(cell, c); SetColliders(c, true); }
        movingCoins.Clear();
        SettleCoins(cell, true);
    }

    // ============================================================
    // Ghost preview + cell cursor
    // ============================================================

    void CreateCursor()
    {
        mpb = new MaterialPropertyBlock();
        cursor = MakeMarker("GardenCursor", out cursorMat);
    }

    GameObject MakeMarker(string name, out Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = name;
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(transform, false);
        go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        go.transform.localScale = Vector3.one * 0.96f * GardenGrid.CellSize;
        mat = new Material(UnlitTemplate(true));
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        go.SetActive(false);
        return go;
    }

    void UpdateGhostAndCursor(Vector2 screen)
    {
        if (moving != null) { UpdateMovingDrag(screen); return; }
        GardenItem subject = placingPrefab;
        if (subject == null || HDInputs.IsOverUI)
        {
            cursor.SetActive(false);
            if (placingPrefab != null && ghost.GhostObject != null) ghost.GhostObject.SetActive(false);
            return;
        }

        bool hasCell = PointerCell(screen, subject.IsTile, out var pos, out var fallback);
        bool valid = hasCell && CanPlace(subject, pos);

        Vector3 target;
        if (hasCell) target = GardenGrid.CellToWorld(pos, 0) + Vector3.up * grid.SurfaceY(pos);
        else target = fallback;

        if (placingPrefab != null && ghost.GhostObject == null)
            ghost.CreateCloneGhost(placingPrefab.gameObject, target, Quaternion.Euler(0f, placingTurns * 90f, 0f), placingPrefab.transform.localScale);

        var g = ghost.GhostObject;
        if (g != null)
        {
            g.SetActive(true);
            // Lifted a little so it reads as "held"
            g.transform.position = Vector3.Lerp(g.transform.position, target + Vector3.up * 0.15f, 1f - Mathf.Exp(-25f * Time.deltaTime));
            g.transform.rotation = Quaternion.Euler(0f, placingTurns * 90f, 0f);
        }

        cursor.SetActive(hasCell);
        if (hasCell)
        {
            cursor.transform.position = GardenGrid.CellToWorld(pos, 0) + Vector3.up * (grid.SurfaceY(pos) + 0.02f);
            cursorMat.SetColor("_BaseColor", valid ? ValidColor : InvalidColor);
        }
    }

    // ============================================================
    // Selection, rotate, remove
    // ============================================================

    void Select(GardenItem item)
    {
        if (selected == item) return;
        // The selected item gets the white outline; the tile under it is left alone
        if (selected != null) SetOutline(selected, false);
        selected = item;
        if (selected != null) SetOutline(selected, true);
        OnSelectionChanged?.Invoke(selected);
    }

    void RotateCurrent()
    {
        if (placingPrefab != null) { placingTurns = (placingTurns + 1) % 4; return; }
        GardenItem target = moving != null ? moving : selected;
        if (target == null || target.IsTile) return;
        target.Turns = (target.Turns + 1) % 4;
        if (moving == null)
        {
            target.transform.DOKill(true);
            target.transform.DOLocalRotate(new Vector3(0f, target.Turns * 90f, 0f), 0.2f).SetEase(Ease.OutBack).SetLink(target.gameObject);
            MarkChanged();
        }
    }

    public void RemoveSelected()
    {
        if (selected == null || moving != null) return;
        if (selected.Kind == GardenItemKind.Generator)
        {
            Toast("The pot stays");
            return;
        }
        if (selected.Kind == GardenItemKind.Chest && selected.Stored.Count > 0)
        {
            Toast("Empty the chest first");
            return;
        }
        var item = selected;
        Select(null);
        GardenEvents.RaiseRemoved(item);
        var cell = grid.Get(item.Cell);
        if (cell != null && cell.Occupant == item) { cell.Occupant = null; SettleCoins(cell, true); }
        item.transform.DOKill();
        item.transform.DOScale(Vector3.zero, 0.2f).SetEase(Ease.InBack).OnComplete(() => Destroy(item.gameObject)).SetLink(item.gameObject);
        RefreshWorld();
        MarkChanged();
    }

    /// <summary>X over the island: the top tile goes back to the stack (only when nothing stands on it).</summary>
    void RemoveTopTileUnderPointer()
    {
        if (!Physics.Raycast(PointerRay(PointerPos()), out RaycastHit hit, 500f, moduleMask)) return;
        var item = hit.collider.GetComponentInParent<GardenItem>();
        if (item == null || !item.IsTile) return;
        var cell = grid.Get(item.Cell);
        if (cell.Occupant != null) { Toast("Move what stands there first"); return; }
        var top = cell.TopTile;
        cell.Tiles.RemoveAt(cell.Tiles.Count - 1);
        GardenEvents.RaiseRemoved(top);
        AddToQueue(top.Id, 1);
        top.transform.DOKill();
        top.transform.DOScale(Vector3.zero, 0.2f).SetEase(Ease.InBack).OnComplete(() => Destroy(top.gameObject)).SetLink(top.gameObject);
        grid.RemoveIfEmpty(cell.Pos);
        RefreshWorld();
        MarkChanged();
    }

    public void CancelAll()
    {
        if (boxSelecting) { boxSelecting = false; ShowBoxLine(false); }
        if (group != null) RevertGroup();
        ClearSelection();
        if (draggingCoin != null) ReturnCoin();
        if (moving != null)
        {
            var item = moving;
            moving = null;
            movingValid = true;
            SetColliders(item, true);
            SetOutline(item, false);
            var back = grid.GetOrCreate(movingFrom);
            back.Occupant = item;
            LandItem(item, movingFrom);
            DropMovingCoins(back);
        }
        if (placingPrefab != null) ExitPlacing();
        ghost.DestroyGhost();
        Select(null);
        cursor.SetActive(false);
        RefreshWorld();
    }

    // ============================================================
    // Interactions
    // ============================================================

    void Interact(GardenItem item)
    {
        GardenEvents.RaiseToggled(item);
        Transform model = item.transform.childCount > 0 ? item.transform.GetChild(0) : item.transform;
        switch (item.Interaction)
        {
            case GardenInteraction.Spin:
                model.DOKill(true);
                model.DOLocalRotate(new Vector3(0f, 360f, 0f), 0.9f, RotateMode.LocalAxisAdd).SetEase(Ease.OutCubic).SetLink(model.gameObject);
                break;
            case GardenInteraction.Wobble:
                Wobble(model);
                break;
            case GardenInteraction.Toggle:
                item.LightOn = !item.LightOn;
                ApplyLightState(item);
                Wobble(model);
                RefreshWorld();
                MarkChanged();
                break;
            default:
                Wobble(model);
                break;
        }
    }

    static void Wobble(Transform t)
    {
        t.DOKill(true);
        t.DOPunchScale(new Vector3(0.12f, -0.15f, 0.12f), 0.35f, 6, 0.6f).SetLink(t.gameObject);
    }

    static void ApplyLightState(GardenItem item)
    {
        GardenBaker.Invalidate(item);
        GardenBaker.InvalidateNear(item.transform.position, 3f);
        foreach (var l in item.GetComponentsInChildren<Light>(true)) l.enabled = item.LightOn;
        foreach (var r in item.GetComponentsInChildren<Renderer>(true))
        {
            foreach (var m in r.materials)
            {
                if (!m.HasProperty("_EmissionColor")) continue;
                if (item.LightOn) m.EnableKeyword("_EMISSION");
                else m.DisableKeyword("_EMISSION");
            }
        }
    }

    // ============================================================
    // Coins and the pot
    // ============================================================

    void UpdateCoins()
    {
        coinTimer -= Time.deltaTime;
        if (coinTimer > 0f) return;
        coinTimer = CoinInterval;

        int coins = 0;
        foreach (var c in grid.Cells) coins += CoinsIn(c);
        if (coins >= MaxCoinsOnBoard) return;

        var free = grid.FreeGroundCells(Vector2Int.zero, c => c.TopTile.Id != "Tile_Water");
        if (free.Count == 0) return;
        var cell = free[UnityEngine.Random.Range(0, free.Count)];
        var coin = SpawnOccupant("Coin", cell.Pos, 0, animate: false);
        if (coin == null) return;
        Vector3 end = coin.transform.localPosition;
        coin.transform.localPosition = end + Vector3.up * 2f;
        coin.transform.DOLocalMove(end, 0.5f).SetEase(Ease.OutBounce).SetLink(coin.gameObject);
        MarkChanged();
    }

    /// <summary>The magic pot on the island (null while it is being carried).</summary>
    public GardenItem Pot => FindPot();

    GardenItem FindPot()
    {
        foreach (var c in grid.Cells)
            if (c.Occupant != null && c.Occupant.Kind == GardenItemKind.Generator) return c.Occupant;
        return moving != null && moving.Kind == GardenItemKind.Generator ? moving : null;
    }

    void CollectCoin(GardenItem coin)
    {
        var cell = grid.Get(coin.Cell);
        coin = TopCoin(cell);
        // Already on its way to the pot
        if (coin == null) return;
        TakeCoin(cell, coin);
        foreach (var col in coin.GetComponentsInChildren<Collider>()) col.enabled = false;
        save.PotCharge++;
        var pot = FindPot();
        GardenEvents.RaiseCoinCollected(coin);
        if (pot != null) GardenEvents.RaiseCoinFedToPot(coin);

        coin.transform.DOKill();
        if (pot != null)
        {
            Vector3 mouth = pot.transform.position + Vector3.up * 0.65f;
            var seq = DOTween.Sequence().SetLink(coin.gameObject);
            seq.Append(coin.transform.DOJump(mouth, 1.2f, 1, 0.55f).SetEase(Ease.Linear));
            seq.Join(coin.transform.DOScale(coin.transform.localScale * 0.6f, 0.55f));
            seq.OnComplete(() =>
            {
                Destroy(coin.gameObject);
                Wobble(pot.transform);
                TrySpawnFromPot();
            });
        }
        else
        {
            coin.transform.DOScale(Vector3.zero, 0.25f).OnComplete(() => Destroy(coin.gameObject)).SetLink(coin.gameObject);
            Toast("Place the pot to use coins");
        }
        MarkChanged();
    }

    // ------------------------------------------------------------
    // Ground tiles (after the reference clips): drag a tile to move it anywhere, stacked or on its own;
    // Ctrl + drag selects an area; dragging a selected cell moves the whole area at once. What stands
    // on a tile goes with it. Cells that can't take their tile glow red and the move is undone.
    // ------------------------------------------------------------

    static readonly Color OutlineInvalid = new Color(1f, 0.25f, 0.15f, 1f);
    const float GroupLift = 0.3f;
    const int MoveRange = 14;

    /// <summary>The ground cell under the pointer (the cell of a hit tile or of what stands on it).</summary>
    bool PickGroundCell(Vector2 screen, out Vector2Int pos)
    {
        pos = default;
        if (!Physics.Raycast(PointerRay(screen), out RaycastHit hit, 500f, moduleMask)) return false;
        var item = hit.collider.GetComponentInParent<GardenItem>();
        if (item == null) return false;
        var cell = grid.Get(item.Cell);
        if (cell == null || !cell.HasGround) return false;
        pos = cell.Pos;
        return true;
    }

    void HighlightCell(Vector2Int pos, bool on, Color color)
    {
        var cell = grid.Get(pos);
        if (cell == null) return;
        if (cell.TopTile != null) SetOutline(cell.TopTile, on, color);
        if (cell.Occupant != null) SetOutline(cell.Occupant, on, color);
        foreach (var coin in cell.Coins) SetOutline(coin, on, color);
    }

    void ClearSelection()
    {
        foreach (var p in selection) HighlightCell(p, false, Color.white);
        selection.Clear();
        if (selected != null && selected != moving) SetOutline(selected, true); // an area outline may have covered it
    }

    /// <summary>Selects every ground cell in a rectangle of cells (inclusive), like Ctrl + drag.</summary>
    public int SelectArea(Vector2Int a, Vector2Int b)
    {
        ClearSelection();
        Vector2Int min = Vector2Int.Min(a, b), max = Vector2Int.Max(a, b);
        for (int x = min.x; x <= max.x; x++)
            for (int y = min.y; y <= max.y; y++)
            {
                var c = grid.Get(new Vector2Int(x, y));
                if (c == null || !c.HasGround) continue;
                selection.Add(c.Pos);
                HighlightCell(c.Pos, true, Color.white);
            }
        return selection.Count;
    }

    public int SelectionCount => selection.Count;

    void BeginBoxSelect(Vector2 screen)
    {
        Select(null);
        ClearSelection();
        PointerCell(screen, false, out boxStart, out _);
        boxEnd = boxStart;
        boxSelecting = true;
        UpdateBoxSelect(screen);
    }

    void UpdateBoxSelect(Vector2 screen)
    {
        if (PointerCell(screen, false, out var pos, out _)) boxEnd = pos;
        SelectArea(boxStart, boxEnd);
        DrawBoxLine(boxStart, boxEnd);
    }

    void EndBoxSelect()
    {
        boxSelecting = false;
        ShowBoxLine(false);
        if (selection.Count > 0) FireAction("AreaSelected");
    }

    void ShowBoxLine(bool on)
    {
        if (boxLine != null) boxLine.gameObject.SetActive(on);
    }

    /// <summary>Dashed white rectangle around the selected cells, just above the highest ground in it.</summary>
    void DrawBoxLine(Vector2Int a, Vector2Int b)
    {
        if (boxLine == null)
        {
            var go = new GameObject("SelectBox");
            go.transform.SetParent(transform, false);
            boxLine = go.AddComponent<LineRenderer>();
            var tex = new Texture2D(8, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
            for (int i = 0; i < 8; i++) tex.SetPixel(i, 0, i < 5 ? Color.white : Color.clear);
            tex.Apply();
            var m = new Material(UnlitTemplate(true)) { name = "SelectBox" };
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 10;
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.95f));
            boxLine.sharedMaterial = m;
            boxLine.textureMode = LineTextureMode.Tile;
            boxLine.textureScale = new Vector2(2.5f, 1f);
            boxLine.widthMultiplier = 0.05f;
            boxLine.positionCount = 5;
            boxLine.loop = false;
            boxLine.numCornerVertices = 0;
            boxLine.alignment = LineAlignment.TransformZ;
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // lie flat
            boxLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        Vector2Int min = Vector2Int.Min(a, b), max = Vector2Int.Max(a, b);
        float y = 0f;
        for (int x = min.x; x <= max.x; x++)
            for (int z = min.y; z <= max.y; z++)
                y = Mathf.Max(y, grid.SurfaceY(new Vector2Int(x, z)));
        y += 0.03f;
        float h = GardenGrid.CellSize * 0.5f;
        float x0 = min.x * GardenGrid.CellSize - h, x1 = max.x * GardenGrid.CellSize + h;
        float z0 = min.y * GardenGrid.CellSize - h, z1 = max.y * GardenGrid.CellSize + h;
        boxLine.SetPosition(0, new Vector3(x0, y, z0));
        boxLine.SetPosition(1, new Vector3(x1, y, z0));
        boxLine.SetPosition(2, new Vector3(x1, y, z1));
        boxLine.SetPosition(3, new Vector3(x0, y, z1));
        boxLine.SetPosition(4, new Vector3(x0, y, z0));
        boxLine.useWorldSpace = true;
        ShowBoxLine(true);
    }

    static void SetColliders(GardenItem item, bool on)
    {
        if (item == null) return;
        foreach (var col in item.GetComponentsInChildren<Collider>()) col.enabled = on;
    }

    /// <summary>Lifts the top tile (and what stands on it) of each cell; the pointer carries them as one shape.</summary>
    void BeginGroupMove(IEnumerable<Vector2Int> cells, Vector2Int anchor)
    {
        var entries = new List<GroupEntry>();
        foreach (var p in cells)
        {
            var c = grid.Get(p);
            if (c == null || !c.HasGround) continue;
            if (c.Occupant != null && (c.Occupant == draggingCoin)) continue;
            entries.Add(new GroupEntry { From = p, Offset = p - anchor, Target = p, Tile = c.TopTile, Occupant = c.Occupant,
                Coins = new List<GardenItem>(c.Coins), Valid = true });
        }
        if (entries.Count == 0) return;
        Select(null);
        foreach (var e in entries)
        {
            var c = grid.Get(e.From);
            c.Tiles.RemoveAt(c.Tiles.Count - 1);
            c.Occupant = null;
            c.Coins.Clear();
            foreach (var coin in e.Coins) { coin.transform.DOKill(true); SetColliders(coin, false); SetOutline(coin, true, Color.white); }
            e.Tile.transform.DOKill(true);
            if (e.Occupant != null) e.Occupant.transform.DOKill(true);
            SetColliders(e.Tile, false);
            SetColliders(e.Occupant, false);
            SetOutline(e.Tile, true, Color.white);
            if (e.Occupant != null) SetOutline(e.Occupant, true, Color.white);
        }
        // Whatever still stands under the lifted tiles drops down with them gone
        foreach (var e in entries)
        {
            var c = grid.Get(e.From);
            if (c != null) foreach (var t in c.Tiles) TintTile(t, false);
        }
        selection.Clear();
        group = entries;
        groupHasTarget = false;
        FireAction("TileLifted");
    }

    bool CanDropEntry(GroupEntry e, Vector2Int target)
    {
        if (Mathf.Abs(target.x) > MoveRange || Mathf.Abs(target.y) > MoveRange) return false;
        var c = grid.Get(target);
        if (c == null) return true;
        if (c.Occupant != null) return false;
        if (c.Height >= GardenGrid.MaxHeight) return false;
        if (c.TopTile != null && c.TopTile.Id == "Tile_Water") return false;
        return true;
    }

    void UpdateGroupMove(Vector2 screen)
    {
        groupHasTarget = PointerCell(screen, true, out var anchor, out _);
        float k = 1f - Mathf.Exp(-25f * Time.deltaTime);
        foreach (var e in group)
        {
            e.Target = anchor + e.Offset;
            e.Valid = groupHasTarget && CanDropEntry(e, e.Target);
            Vector3 tilePos = GardenGrid.CellToWorld(e.Target, grid.Get(e.Target)?.Height ?? 0) + Vector3.up * GroupLift;
            Vector3 world = ModulesContainer.TransformPoint(tilePos);
            e.Tile.transform.position = Vector3.Lerp(e.Tile.transform.position, world, k);
            Color col = e.Valid ? Color.white : OutlineInvalid;
            SetOutline(e.Tile, true, col);
            if (e.Occupant != null)
            {
                e.Occupant.transform.position = e.Tile.transform.position + Vector3.up * GardenGrid.TileHeight;
                SetOutline(e.Occupant, true, col);
                for (int i = 0; i < e.Coins.Count; i++)
                {
                    e.Coins[i].transform.position = e.Occupant.transform.position + Vector3.up * (TopHeight(e.Occupant) + i * CoinHeight);
                    SetOutline(e.Coins[i], true, col);
                }
            }
        }
    }

    void DropGroup()
    {
        var entries = group;
        bool ok = groupHasTarget;
        foreach (var e in entries) ok &= e.Valid;
        if (!ok)
        {
            Toast("It doesn't fit there");
            RevertGroup();
            return;
        }
        group = null;
        bool moved = false;
        foreach (var e in entries)
        {
            PutEntry(e, e.Target);
            moved |= e.Target != e.From;
        }
        foreach (var e in entries) grid.RemoveIfEmpty(e.From);
        RefreshWorld();
        MarkChanged();
        if (moved)
        {
            GardenEvents.RaisePlaced(entries[0].Occupant != null ? entries[0].Occupant : entries[0].Tile);
            FireAction("TilePlaced");
            if (entries.Count > 1) FireAction("GroupMoved");
        }
    }

    void RevertGroup()
    {
        var entries = group;
        group = null;
        if (entries == null) return;
        foreach (var e in entries) PutEntry(e, e.From);
        RefreshWorld();
    }

    void PutEntry(GroupEntry e, Vector2Int pos)
    {
        var cell = grid.GetOrCreate(pos);
        e.Tile.Cell = pos;
        e.Tile.Level = cell.Height;
        cell.Tiles.Add(e.Tile);
        e.Tile.transform.localPosition = GardenGrid.CellToWorld(pos, e.Tile.Level);
        SetColliders(e.Tile, true);
        SetOutline(e.Tile, false);
        Pop(e.Tile.transform);
        if (e.Occupant != null)
        {
            cell.Occupant = e.Occupant;
            SnapToCell(e.Occupant, pos);
            SetColliders(e.Occupant, true);
            SetOutline(e.Occupant, false);
            foreach (var coin in e.Coins) { cell.Coins.Add(coin); coin.Cell = pos; SetColliders(coin, true); SetOutline(coin, false); }
            LayoutCoins(cell, false);
        }
    }

    /// <summary>Moves the top tile of each cell (and what stands on it) by an offset, same rules as dragging.</summary>
    public bool MoveTiles(IEnumerable<Vector2Int> cells, Vector2Int offset)
    {
        if (IsBusy) return false;
        var list = new List<Vector2Int>(cells);
        if (list.Count == 0) return false;
        BeginGroupMove(list, list[0]);
        if (group == null) return false;
        groupHasTarget = true;
        foreach (var e in group) { e.Target = e.From + offset; e.Valid = CanDropEntry(e, e.Target); }
        bool ok = group.TrueForAll(e => e.Valid);
        DropGroup();
        return ok;
    }

    public IEnumerable<Vector2Int> Selection => selection;

    // ------------------------------------------------------------
    // Coins (after the reference clips). A cell holds one occupant plus a stack of coins resting on
    // it: coins pile on coins, and on items with a flat top (GardenItem.CoinsOnTop). While dragged,
    // a coin floats just above the top of whatever is under the pointer (never inside it), white
    // where it may land and red where it may not; over the pot it stands up and a ribbon links it
    // to the pot, and letting go there feeds the pot. A red drop sends it back where it came from.
    // ------------------------------------------------------------

    const float CoinHoldHeight = 0.45f;
    const float CoinOverPotHeight = 1.35f;
    const float CoinHover = 0.2f;
    public const int MaxCoinStack = 8;

    static readonly Dictionary<string, float> topHeights = new Dictionary<string, float>();

    /// <summary>Height of an item's top above its base, from the prefab's meshes (outline shells and hidden stages skipped).</summary>
    static float TopHeight(GardenItem item)
    {
        if (item == null) return 0f;
        if (topHeights.TryGetValue(item.Id, out float h)) return h;
        var prefab = GardenCatalog.Get(item.Id);
        Transform root = prefab != null ? prefab.transform : item.transform;
        Matrix4x4 inv = root.worldToLocalMatrix;
        h = 0f;
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>(false))
        {
            if (mf.name == "__outline" || mf.sharedMesh == null) continue;
            Matrix4x4 m = inv * mf.transform.localToWorldMatrix;
            Bounds b = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                h = Mathf.Max(h, m.MultiplyPoint3x4(corner).y);
            }
        }
        topHeights[item.Id] = h;
        return h;
    }

    static float CoinHeight => TopHeight(GardenCatalog.Get("Coin"));

    static int CoinsIn(GardenGrid.Cell c) =>
        c == null ? 0 : c.Coins.Count + (c.Occupant != null && c.Occupant.Kind == GardenItemKind.Coin ? 1 : 0);

    /// <summary>The coin a press on this cell's stack takes: the top one.</summary>
    static GardenItem TopCoin(GardenGrid.Cell c)
    {
        if (c == null) return null;
        if (c.Coins.Count > 0) return c.Coins[c.Coins.Count - 1];
        return c.Occupant != null && c.Occupant.Kind == GardenItemKind.Coin ? c.Occupant : null;
    }

    /// <summary>Local height where the next coin would rest on this cell.</summary>
    float StackTopY(GardenGrid.Cell c)
    {
        float y = grid.SurfaceY(c.Pos);
        if (c.Occupant == null) return y;
        return y + TopHeight(c.Occupant) + c.Coins.Count * CoinHeight;
    }

    bool CoinFits(GardenGrid.Cell c) => WhyNoCoin(c) == null;

    /// <summary>Null if a coin may be put on the cell, else why not.</summary>
    string WhyNoCoin(GardenGrid.Cell c)
    {
        if (c == null || !c.HasGround) return "Needs ground";
        if (c.TopTile.Id == "Tile_Water") return "Coins sink in water";
        if (c.Occupant == null) return null;
        if (!c.Occupant.CoinsOnTop) return $"A coin won't stay on the {c.Occupant.Title.ToLowerInvariant()}";
        if (CoinsIn(c) >= MaxCoinStack) return "That pile is as high as it goes";
        return null;
    }

    /// <summary>Puts a coin on the cell: on the ground if it is free, else on top of the pile.</summary>
    void PutCoin(GardenGrid.Cell c, GardenItem coin)
    {
        coin.Cell = c.Pos;
        coin.HasPileJitter = false; // a fresh, slightly off-centre spot on each landing
        if (c.Occupant == null) c.Occupant = coin;
        else c.Coins.Add(coin);
    }

    void TakeCoin(GardenGrid.Cell c, GardenItem coin)
    {
        if (c == null) return;
        if (!c.Coins.Remove(coin) && c.Occupant == coin)
        {
            c.Occupant = null;
            SettleCoins(c, true);
        }
    }

    /// <summary>With the occupant gone, the pile drops down: its bottom coin becomes the occupant.</summary>
    void SettleCoins(GardenGrid.Cell c, bool animate)
    {
        if (c == null) return;
        if (c.Occupant == null && c.Coins.Count > 0)
        {
            c.Occupant = c.Coins[0];
            c.Coins.RemoveAt(0);
            if (animate) LandCoin(c.Occupant);
            else SnapToCell(c.Occupant, c.Pos);
        }
        LayoutCoins(c, animate);
    }

    Vector3 CoinLocalPos(GardenItem coin)
    {
        var c = grid.Get(coin.Cell);
        Vector3 basePos = GardenGrid.CellToWorld(coin.Cell, 0);
        if (c == null || c.Occupant == coin) return basePos + Vector3.up * grid.SurfaceY(coin.Cell);
        int i = Mathf.Max(0, c.Coins.IndexOf(coin));
        Vector3 j = PileJitter(coin);
        return basePos + new Vector3(j.x, grid.SurfaceY(c.Pos) + TopHeight(c.Occupant) + i * CoinHeight, j.z);
    }

    const float PileJitterRadius = 0.035f;

    /// <summary>A coin's own shift and twist on a pile, picked once so it stays put when the pile is laid out again.</summary>
    static Vector3 PileJitter(GardenItem coin)
    {
        if (!coin.HasPileJitter)
        {
            Vector2 d = UnityEngine.Random.insideUnitCircle * PileJitterRadius;
            coin.PileJitter = new Vector3(d.x, UnityEngine.Random.Range(0f, 360f), d.y);
            coin.HasPileJitter = true;
        }
        return coin.PileJitter;
    }

    /// <summary>Rest rotation: a coin on a pile keeps its random twist.</summary>
    Quaternion CoinRotation(GardenItem coin)
    {
        var c = grid.Get(coin.Cell);
        float yaw = coin.Turns * 90f;
        if (c != null && c.Occupant != coin) yaw += PileJitter(coin).y;
        return Quaternion.Euler(0f, yaw, 0f);
    }

    void LayoutCoins(GardenGrid.Cell c, bool animate)
    {
        if (c == null) return;
        foreach (var coin in c.Coins)
        {
            coin.Cell = c.Pos;
            if (animate) LandCoin(coin);
            else
            {
                coin.transform.localPosition = CoinLocalPos(coin);
                coin.transform.localRotation = CoinRotation(coin);
            }
        }
    }

    void UpdateCoinHover(Vector2 screen, bool overUI)
    {
        GardenItem hover = null;
        if (draggingCoin != null) hover = draggingCoin;
        else if (!overUI && !IsBusy)
        {
            var o = PickOccupant(screen);
            if (o != null && o.Kind == GardenItemKind.Coin) hover = TopCoin(grid.Get(o.Cell));
        }
        if (hover == hoveredCoin) return;
        if (hoveredCoin != null) SetOutline(hoveredCoin, false);
        hoveredCoin = hover;
        if (hoveredCoin != null) SetOutline(hoveredCoin, true);
    }

    /// <summary>White inverted-hull outline (the RoomEditor outline needs the built-in renderer).</summary>
    static Material outlineMat;
    static MaterialPropertyBlock outlineMpb;
    static void SetOutline(GardenItem item, bool on) => SetOutline(item, on, Color.white);

    static void SetOutline(GardenItem item, bool on, Color color)
    {
        if (item == null) return;
        if (outlineMpb == null) outlineMpb = new MaterialPropertyBlock();
        foreach (var mf in item.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.name == "__outline") continue;
            var shell = mf.transform.Find("__outline");
            if (shell == null)
            {
                if (!on) continue;
                if (outlineMat == null)
                {
                    outlineMat = new Material(UnlitTemplate(false)) { name = "GardenOutline" };
                    outlineMat.SetColor("_BaseColor", Color.white);
                    outlineMat.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Front);
                }
                var go = new GameObject("__outline", typeof(MeshFilter), typeof(MeshRenderer));
                go.layer = mf.gameObject.layer;
                shell = go.transform;
                shell.SetParent(mf.transform, false);
                go.GetComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                var mr = go.GetComponent<MeshRenderer>();
                var mats = new Material[mf.sharedMesh.subMeshCount];
                for (int i = 0; i < mats.Length; i++) mats[i] = outlineMat;
                mr.sharedMaterials = mats;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            shell.gameObject.SetActive(on);
            if (on)
            {
                // Grow around the mesh centre by the same world-space width on every side, whatever the
                // mesh size or scale. Recomputed each time so the setting can be tuned while playing.
                float w = GardenDefaultSettingSO.Instance.OutlineThickness;
                Bounds b = mf.sharedMesh.bounds;
                Vector3 s = OutlineScale(item, mf.transform);
                shell.localScale = new Vector3(
                    1f + w / Mathf.Max(0.0001f, Mathf.Abs(s.x)) / Mathf.Max(0.001f, b.extents.x),
                    1f + w / Mathf.Max(0.0001f, Mathf.Abs(s.y)) / Mathf.Max(0.001f, b.extents.y),
                    1f + w / Mathf.Max(0.0001f, Mathf.Abs(s.z)) / Mathf.Max(0.001f, b.extents.z));
                shell.localPosition = b.center - Vector3.Scale(b.center, shell.localScale);
                outlineMpb.Clear();
                outlineMpb.SetColor("_BaseColor", color);
                shell.GetComponent<MeshRenderer>().SetPropertyBlock(outlineMpb);
            }
        }
    }

    /// <summary>
    /// World scale of a mesh as it is when the item rests, so a squash or pop tween running at the
    /// moment the outline turns on doesn't bake into its width.
    /// </summary>
    static Vector3 OutlineScale(GardenItem item, Transform mesh)
    {
        Vector3 itemNow = item.transform.lossyScale;
        Vector3 meshNow = mesh.lossyScale;
        var prefab = GardenCatalog.Get(item.Id);
        Vector3 rest = prefab != null ? prefab.transform.localScale : item.transform.localScale;
        if (item.transform.parent != null) rest = Vector3.Scale(rest, item.transform.parent.lossyScale);
        return new Vector3(
            meshNow.x / Mathf.Max(0.0001f, Mathf.Abs(itemNow.x)) * rest.x,
            meshNow.y / Mathf.Max(0.0001f, Mathf.Abs(itemNow.y)) * rest.y,
            meshNow.z / Mathf.Max(0.0001f, Mathf.Abs(itemNow.z)) * rest.z);
    }

    void BeginCoinDrag(GardenItem coin)
    {
        var cell = grid.Get(coin.Cell);
        coin = TopCoin(cell); // a press anywhere on a pile takes its top coin
        if (coin == null) return; // already flying to the pot
        Select(null);
        TakeCoin(cell, coin);
        if (hoveredCoin != null && hoveredCoin != coin) SetOutline(hoveredCoin, false);
        draggingCoin = coin;
        draggingFrom = cell.Pos;
        coinOverPot = false;
        coinValid = true;
        coin.transform.DOKill(true);
        SetColliders(coin, false);
        coinPrevPos = coin.transform.position;
        SetOutline(coin, true);
        hoveredCoin = coin;
    }

    /// <summary>Where the pointer meets the ground (tile tops), plus the cell under it.</summary>
    Vector3 PointerGround(Vector2 screen, out bool hasCell, out Vector2Int pos)
    {
        hasCell = PointerCell(screen, false, out pos, out var fallback);
        float y = hasCell && grid.Get(pos) != null ? grid.SurfaceY(pos) : 0f;
        var plane = new UnityEngine.Plane(Vector3.up, new Vector3(0f, y + CoinHoldHeight, 0f));
        Ray ray = PointerRay(screen);
        return plane.Raycast(ray, out float d) ? ray.GetPoint(d) : fallback + Vector3.up * CoinHoldHeight;
    }

    void UpdateCoinDrag(Vector2 screen)
    {
        var coin = draggingCoin;
        if (coin == null) return;
        Transform t = coin.transform;
        Vector3 held = PointerGround(screen, out bool hasCell, out var pos);

        var pot = FindPot();
        bool overPot = pot != null && moving == null && hasCell && pos == pot.Cell;
        if (!overPot && pot != null && Physics.Raycast(PointerRay(screen), out var hit, 500f, moduleMask))
            overPot = hit.collider.GetComponentInParent<GardenItem>() == pot;
        if (overPot != coinOverPot)
        {
            coinOverPot = overPot;
            if (overPot) Wobble(pot.transform);
        }

        float dt = Time.deltaTime;
        Vector3 vel = (t.position - coinPrevPos) / Mathf.Max(dt, 0.0001f);
        vel.y = 0f;
        vel = Vector3.ClampMagnitude(vel, 8f);
        Vector3 target;
        Quaternion rot;
        bool valid;
        var cell = hasCell ? grid.Get(pos) : null;
        if (overPot)
        {
            valid = true;
            // Stand up facing the camera, bob and sway above the pot
            target = pot.transform.position + Vector3.up * (CoinOverPotHeight + Mathf.Sin(Time.time * 4f) * 0.06f);
            Vector3 toCam = -Cam.transform.forward; toCam.y = 0f;
            if (toCam.sqrMagnitude < 0.001f) toCam = Vector3.back;
            rot = Quaternion.AngleAxis(Mathf.Sin(Time.time * 2.5f) * 25f, Vector3.up)
                * Quaternion.FromToRotation(Vector3.up, toCam.normalized);
        }
        else if (cell != null && cell.HasGround)
        {
            // Snapped over the cell, just above the top of what is there (or the pile on it)
            valid = CoinFits(cell);
            float y = StackTopY(cell) + CoinHover + Mathf.Sin(Time.time * 5f) * 0.025f;
            target = ModulesContainer.TransformPoint(GardenGrid.CellToWorld(pos, 0) + Vector3.up * y);
            rot = Quaternion.Euler(vel.z * 2f, coin.Turns * 90f, -vel.x * 2f);
        }
        else
        {
            // Off the island: free follow, and it can't land
            valid = false;
            target = held;
            rot = Quaternion.Euler(vel.z * 3.5f, 0f, -vel.x * 3.5f);
        }
        if (valid != coinValid)
        {
            coinValid = valid;
            SetOutline(coin, true, valid ? Color.white : OutlineInvalid);
            if (!valid) t.DOPunchScale(Vector3.one * 0.12f, 0.2f, 4, 0.5f).SetLink(coin.gameObject);
        }
        coinPrevPos = t.position;
        t.position = Vector3.Lerp(t.position, target, 1f - Mathf.Exp(-20f * dt));
        t.rotation = Quaternion.Slerp(t.rotation, rot, 1f - Mathf.Exp(-12f * dt));

        UpdateCoinRibbon(overPot ? pot : null, t.position);
    }

    void UpdateCoinRibbon(GardenItem pot, Vector3 coinPos)
    {
        if (pot == null)
        {
            if (coinRibbon != null) coinRibbon.gameObject.SetActive(false);
            return;
        }
        if (coinRibbon == null)
        {
            var go = new GameObject("CoinRibbon");
            go.transform.SetParent(transform, false);
            coinRibbon = go.AddComponent<LineRenderer>();
            var m = new Material(UnlitTemplate(false)) { name = "CoinRibbon" };
            m.SetColor("_BaseColor", new Color(1f, 0.72f, 0.1f));
            coinRibbon.sharedMaterial = m;
            coinRibbon.positionCount = 16;
            coinRibbon.widthCurve = new AnimationCurve(new Keyframe(0f, 0.12f), new Keyframe(0.6f, 0.07f), new Keyframe(1f, 0.02f));
            coinRibbon.numCapVertices = 3;
            coinRibbon.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        coinRibbon.gameObject.SetActive(true);
        // From just under the coin down into the pot mouth, with a gentle travelling wave
        Vector3 a = coinPos + Vector3.down * 0.22f;
        Vector3 b = pot.transform.position + Vector3.up * 0.45f;
        Vector3 side = Cam.transform.right;
        for (int i = 0; i < 16; i++)
        {
            float u = i / 15f;
            float wave = Mathf.Sin(u * 7f - Time.time * 9f) * 0.06f * Mathf.Sin(u * Mathf.PI);
            coinRibbon.SetPosition(i, Vector3.Lerp(a, b, u) + side * wave);
        }
    }

    void EndCoinDrag(GardenItem coin)
    {
        draggingCoin = null;
        coinOverPot = false;
        coinValid = true;
        UpdateCoinRibbon(null, default);
        SetOutline(coin, false);
        hoveredCoin = null;
    }

    void DropCoin(Vector2 screen)
    {
        var coin = draggingCoin;
        bool overPot = coinOverPot;
        PointerGround(screen, out bool hasCell, out var pos);
        EndCoinDrag(coin);

        var pot = FindPot();
        if (overPot && pot != null)
        {
            save.PotCharge++;
            GardenEvents.RaiseCoinFedToPot(coin);
            Transform t = coin.transform;
            var seq = DOTween.Sequence().SetLink(coin.gameObject);
            seq.Append(t.DOMove(t.position + Vector3.up * 0.15f, 0.08f).SetEase(Ease.OutQuad));
            seq.Append(t.DOMove(pot.transform.position + Vector3.up * 0.4f, 0.22f).SetEase(Ease.InQuad));
            seq.Join(t.DOScale(t.localScale * 0.35f, 0.22f).SetEase(Ease.InQuad));
            seq.OnComplete(() =>
            {
                Destroy(coin.gameObject);
                Wobble(pot.transform);
                TrySpawnFromPot();
            });
            MarkChanged();
            return;
        }

        var cell = hasCell ? grid.Get(pos) : null;
        if (cell == null || !CoinFits(cell))
        {
            if (cell != null && cell.HasGround && pos != draggingFrom) Toast(WhyNoCoin(cell));
            ReturnCoin(coin);
            return;
        }
        PutCoin(cell, coin);
        LandCoin(coin);
        if (cell.Occupant != coin && cell.Occupant.Kind != GardenItemKind.Coin) Wobble(cell.Occupant.transform);
        MarkChanged();
    }

    void ReturnCoin() { var c = draggingCoin; EndCoinDrag(c); ReturnCoin(c); }

    /// <summary>Back on the pile it was taken from.</summary>
    void ReturnCoin(GardenItem coin)
    {
        PutCoin(grid.GetOrCreate(draggingFrom), coin);
        LandCoin(coin);
    }

    /// <summary>Drops the coin flat onto its place (ground or pile) with a small bounce.</summary>
    void LandCoin(GardenItem coin)
    {
        Transform t = coin.transform;
        t.DOKill();
        t.DOLocalMove(CoinLocalPos(coin), 0.35f).SetEase(Ease.OutBounce).SetLink(coin.gameObject);
        t.DOLocalRotate(CoinRotation(coin).eulerAngles, 0.2f).SetLink(coin.gameObject);
        SetColliders(coin, true);
    }

    // ------------------------------------------------------------
    // Fairies (GardenVisitors): they wander the free cells and give a coin when clicked
    // ------------------------------------------------------------

    static readonly int VisitorMask = 1 << 2; // Ignore Raycast: fairies never block module picks

    GardenVisitor PickVisitor(Vector2 screen)
    {
        if (!Physics.Raycast(PointerRay(screen), out RaycastHit hit, 500f, VisitorMask, QueryTriggerInteraction.Collide)) return null;
        return hit.collider.GetComponentInParent<GardenVisitor>();
    }

    /// <summary>A fairy may stand here: ground, not water, nothing on it.</summary>
    public bool IsWalkable(Vector2Int pos)
    {
        var c = grid.Get(pos);
        return c != null && c.HasGround && c.Occupant == null && c.TopTile.Id != "Tile_Water";
    }

    /// <summary>Top of the ground of a cell, in world space.</summary>
    public Vector3 CellTopWorld(Vector2Int pos) =>
        ModulesContainer.TransformPoint(GardenGrid.CellToWorld(pos, 0) + Vector3.up * grid.SurfaceY(pos));

    public IEnumerable<GardenGrid.Cell> Cells => grid.Cells;

    public void ShowToast(string msg) => Toast(msg);

    /// <summary>
    /// A coin hops from <paramref name="fromWorld"/> onto a free cell next to <paramref name="near"/>
    /// (or onto a nearby pile). False when there is no room.
    /// </summary>
    public bool GiveCoin(Vector3 fromWorld, Vector2Int near)
    {
        GardenGrid.Cell target = null;
        var free = grid.FreeGroundCells(near, c => c.TopTile.Id != "Tile_Water" && (c.Pos - near).sqrMagnitude <= 8);
        foreach (var f in free) if (f.Pos != near) { target = f; break; }
        if (target == null)
        {
            float best = float.MaxValue;
            foreach (var c in grid.Cells)
            {
                if (TopCoin(c) == null || !CoinFits(c)) continue;
                float d = (c.Pos - near).sqrMagnitude;
                if (d <= 8 && d < best) { best = d; target = c; }
            }
        }
        if (target == null && free.Count > 0) target = free[0];
        if (target == null) return false;

        var coin = CreateModule(GardenCatalog.Get("Coin"));
        coin.Turns = 0;
        PutCoin(target, coin);
        Vector3 end = CoinLocalPos(coin);
        Transform t = coin.transform;
        Vector3 scale = t.localScale;
        t.position = fromWorld;
        t.localScale = scale * 0.4f;
        t.DOLocalJump(end, 0.7f, 1, 0.5f).SetEase(Ease.Linear).SetLink(coin.gameObject).OnComplete(() => Pop(t));
        t.DOScale(scale, 0.35f).SetEase(Ease.OutBack).SetLink(coin.gameObject);
        MarkChanged();
        FireAction("CoinGiven");
        return true;
    }

    void TrySpawnFromPot()
    {
        var pot = FindPot();
        if (pot == null || moving == pot) return;
        while (save.PotCharge > 0)
        {
            GardenItem prefab = null;
            GardenGrid.Cell target = null;
            // A few tries: crops need soil, which may not be free
            for (int attempt = 0; attempt < 6 && target == null; attempt++)
            {
                prefab = GardenCatalog.RandomPotItem();
                if (prefab == null) return;
                var free = grid.FreeGroundCells(pot.Cell, c => TileAccepts(prefab, c));
                if (free.Count > 0) target = free[0];
            }
            if (target == null)
            {
                Toast("No room! Place more tiles");
                OnStateChanged?.Invoke();
                return;
            }

            save.PotCharge--;
            save.PotSpawns++;
            var item = SpawnOccupant(prefab.Id, target.Pos, UnityEngine.Random.Range(0, 4), animate: false);
            Vector3 end = item.transform.localPosition;
            Vector3 endScale = item.transform.localScale;
            item.transform.position = pot.transform.position + Vector3.up * 0.6f;
            item.transform.localScale = endScale * 0.3f;
            item.transform.DOLocalJump(end, 1.4f, 1, 0.6f).SetEase(Ease.Linear).SetLink(item.gameObject)
                .OnComplete(() => Pop(item.transform));
            item.transform.DOScale(endScale, 0.6f).SetEase(Ease.OutQuad).SetLink(item.gameObject);
            Toast($"The pot made a {prefab.Title}!");
            GardenEvents.RaisePopped(item);

            if (TileRefillEvery > 0 && save.PotSpawns % TileRefillEvery == 0)
            {
                var tiles = new List<GardenItem>(GardenCatalog.OfKind(GardenItemKind.Tile));
                if (tiles.Count > 0)
                {
                    var t = tiles[UnityEngine.Random.Range(0, tiles.Count)];
                    AddToQueue(t.Id, TileRefillAmount);
                    Toast($"+{TileRefillAmount} {t.Title} in the stack");
                }
            }
        }
        RefreshWorld();
        MarkChanged();
    }

    // ============================================================
    // Tile stack
    // ============================================================

    public int QueueCount(string id)
    {
        var q = save.Queue.Find(e => e.Tile == id);
        return q != null ? q.Count : 0;
    }

    void AddToQueue(string id, int amount)
    {
        var q = save.Queue.Find(e => e.Tile == id);
        if (q == null) save.Queue.Add(q = new GardenQueueSave { Tile = id, Count = 0 });
        q.Count += amount;
        OnStateChanged?.Invoke();
    }

    void TakeFromQueue(string id)
    {
        var q = save.Queue.Find(e => e.Tile == id);
        if (q == null) return;
        q.Count--;
        if (q.Count <= 0) save.Queue.Remove(q);
    }

    // ============================================================
    // Light and comfort
    // ============================================================

    /// <summary>Recomputes lit cells, tile tints and the comfort score.</summary>
    void RefreshWorld()
    {
        var lights = new List<GardenItem>();
        foreach (var c in grid.Cells)
            if (c.Occupant != null && c.Occupant.EmitsLight) lights.Add(c.Occupant);

        foreach (var c in grid.Cells)
        {
            bool lit = false;
            foreach (var l in lights)
                if (Vector2Int.Distance(l.Cell, c.Pos) <= l.LightRadius + 0.01f) { lit = true; break; }
            c.Lit = lit;
            for (int i = 0; i < c.Tiles.Count; i++)
                TintTile(c.Tiles[i], lit && i == c.Tiles.Count - 1);
        }

        int comfort = 0;
        foreach (var c in grid.Cells)
        {
            var o = c.Occupant;
            if (o == null) continue;
            bool counts = o.Kind == GardenItemKind.Item || o.Kind == GardenItemKind.Produce
                || (o.Kind == GardenItemKind.Plant && o.Stage == GardenPlant.Harvestable);
            if (!counts) continue;
            comfort += o.Comfort;
            if (c.Lit && !o.EmitsLight) comfort += 1;
            if (o.LovesNeighbours != null && o.LovesNeighbours.Length > 0)
            {
                foreach (var d in GardenGrid.Neighbours4)
                {
                    var n = grid.Get(c.Pos + d);
                    if (n?.Occupant != null && Array.IndexOf(o.LovesNeighbours, n.Occupant.Id) >= 0) comfort += 1;
                }
            }
        }
        Comfort = comfort;
        OnStateChanged?.Invoke();
    }

    void TintTile(GardenItem tile, bool lit)
    {
        int state = lit ? 1 : 0;
        if (tile.TintState != state)
        {
            tile.TintState = state;
            GardenBaker.Invalidate(tile); // property blocks are invisible to the baker
        }
        foreach (var r in tile.GetComponentsInChildren<MeshRenderer>())
        {
            if (r.name == "__outline") continue;
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (!lit || mats[i] == null || !mats[i].HasProperty("_BaseColor"))
                {
                    r.SetPropertyBlock(null, i);
                    continue;
                }
                Color c = mats[i].GetColor("_BaseColor");
                mpb.Clear();
                mpb.SetColor("_BaseColor", new Color(c.r * LitTint.r, c.g * LitTint.g, c.b * LitTint.b, c.a));
                r.SetPropertyBlock(mpb, i);
            }
        }
    }

    // ============================================================
    // Plants: Seeded -> Sprouting -> Growing -> Harvestable
    // ============================================================

    static GardenPlant PlantOf(GardenItem item) => item != null ? item.GetComponent<GardenPlant>() : null;

    void ShowPlantStage(GardenItem item)
    {
        var plant = PlantOf(item);
        if (plant != null) plant.ShowStage(item.Stage);
    }

    /// <summary>Puts a plant at Seeded with its first timer running.</summary>
    void StartPlant(GardenItem item)
    {
        var plant = PlantOf(item);
        if (plant == null) return;
        item.Stage = GardenPlant.Seeded;
        item.TimerEndsAt = GardenClock.Now + plant.StageDuration(GardenPlant.Seeded);
        item.WaterReadyAt = 0;
        plant.ShowStage(item.Stage);
    }

    /// <summary>Advances plants whose stage timer ran out (also catches up after time away) and refreshes the seed pots.</summary>
    void UpdateGrowth()
    {
        double now = GardenClock.Now;
        bool changed = false;
        foreach (var c in grid.Cells)
        {
            var o = c.Occupant;
            if (o == null) continue;
            if (o.Kind == GardenItemKind.Plant && o.Stage < GardenPlant.Harvestable && o.TimerEndsAt <= now)
            {
                var plant = PlantOf(o);
                if (plant == null) continue;
                while (o.Stage < GardenPlant.Harvestable && o.TimerEndsAt <= now)
                {
                    o.Stage++;
                    if (o.Stage < GardenPlant.Harvestable) o.TimerEndsAt += plant.StageDuration(o.Stage);
                }
                if (o.Stage == GardenPlant.Harvestable) o.TimerEndsAt = 0;
                plant.ShowStage(o.Stage);
                Pop(o.transform);
                GardenEvents.RaisePlantStageChanged(o, o.Stage);
                Toast(o.Stage == GardenPlant.Harvestable
                    ? $"{o.Title} is ready to harvest!"
                    : $"{o.Title} is {GardenPlant.StageNames[o.Stage].ToLower()}");
                changed = true;
            }
            else if (o.Kind == GardenItemKind.SeedPot && o.TimerEndsAt > 0 && o.TimerEndsAt <= now)
            {
                o.TimerEndsAt = 0;
                Wobble(o.transform);
                Toast("Fresh seeds in the seed pot!");
                changed = true;
            }
        }
        if (changed)
        {
            RefreshWorld();
            MarkChanged();
        }
    }

    /// <summary>Click on a plant: water it while it grows, harvest it in bloom.</summary>
    void TendPlant(GardenItem item)
    {
        var plant = PlantOf(item);
        if (plant == null) return;
        if (item.Stage >= GardenPlant.Harvestable)
        {
            Harvest(item);
            return;
        }
        if (!NeedsWater(item))
        {
            Wobble(item.transform);
            Toast($"Still damp. Water again in {GardenClock.Format(item.WaterReadyAt - GardenClock.Now)}");
            return;
        }
        WaterPlant(item, byMascot: false);
    }

    /// <summary>A growing plant whose watering cooldown is over.</summary>
    public bool NeedsWater(GardenItem item)
    {
        if (item == null || item.Kind != GardenItemKind.Plant || item.Stage >= GardenPlant.Harvestable) return false;
        return PlantOf(item) != null && GardenClock.Now >= item.WaterReadyAt;
    }

    /// <summary>
    /// Waters a plant: takes part of the stage off its timer and starts the cooldown. Used by the player's click
    /// and by the mascot's watering spell (MASCOT_SYSTEM.md, section 13). False when it doesn't need water.
    /// </summary>
    public bool WaterPlant(GardenItem item, bool byMascot)
    {
        if (!NeedsWater(item)) return false;
        var plant = PlantOf(item);
        double now = GardenClock.Now;
        float cut = plant.WaterCut * plant.StageDuration(item.Stage);
        item.TimerEndsAt -= cut;
        item.WaterReadyAt = now + plant.WaterCooldown;
        Splash(item.transform.position);
        Wobble(item.transform);
        Toast(byMascot ? $"The mage girl watered {item.Title}: {GardenClock.Format(cut)} faster"
                       : $"Watered {item.Title}: {GardenClock.Format(cut)} faster");
        // Her own spell isn't an event for her to react to
        if (!byMascot) GardenEvents.RaisePlantWatered(item);
        MarkChanged(); // the next growth check moves it on if the timer passed
        return true;
    }

    void Harvest(GardenItem plantItem)
    {
        var plant = PlantOf(plantItem);
        var cell = grid.Get(plantItem.Cell);
        if (cell == null || cell.Occupant != plantItem) return;
        GardenEvents.RaisePlantHarvested(plantItem);
        cell.Occupant = null;
        if (selected == plantItem) Select(null);
        plantItem.transform.DOKill();
        plantItem.transform.DOScale(Vector3.zero, 0.2f).SetEase(Ease.InBack).OnComplete(() => Destroy(plantItem.gameObject)).SetLink(plantItem.gameObject);

        var prefab = GardenCatalog.Get(plant.ProduceId);
        if (prefab != null)
        {
            var produce = SpawnOccupant(prefab.Id, cell.Pos, UnityEngine.Random.Range(0, 4), animate: false);
            Vector3 end = produce.transform.localPosition;
            produce.transform.localPosition = end + Vector3.up * 0.4f;
            produce.transform.DOLocalJump(end, 0.6f, 1, 0.45f).SetLink(produce.gameObject).OnComplete(() => Pop(produce.transform));
            Toast($"Harvested {prefab.Title}! Drag it into the chest");
        }
        RefreshWorld();
        MarkChanged();
    }

    /// <summary>A seed that lands on a garden bed is planted. Returns what now stands there.</summary>
    GardenItem Landed(GardenItem item)
    {
        if (item == null || item.Kind != GardenItemKind.Seed) return item;
        var cell = grid.Get(item.Cell);
        if (cell?.TopTile == null || cell.TopTile.Id != "Tile_Soil" || cell.Occupant != item) return item;
        var plantPrefab = GardenCatalog.Get(item.GrowsInto);
        if (plantPrefab == null) return item;

        if (selected == item) Select(null);
        cell.Occupant = null;
        item.transform.DOKill();
        Destroy(item.gameObject);
        var plant = SpawnOccupant(plantPrefab.Id, cell.Pos, UnityEngine.Random.Range(0, 4), animate: true);
        StartPlant(plant);
        Toast($"Planted {plant.Title}. Click it to water");
        GardenEvents.RaiseSeedPlanted(plant);
        return plant;
    }

    Material dropMat;

    /// <summary>A few water drops falling on a cell.</summary>
    // Runtime materials start from these Resources assets. Shader.Find alone isn't enough in a build:
    // a shader (and its transparent variant) that no built asset uses is stripped and comes back null.
    static Material unlitOpaque, unlitTransparent;
    public static Material UnlitTemplate(bool transparent)
    {
        if (transparent) return unlitTransparent != null ? unlitTransparent : (unlitTransparent = Resources.Load<Material>("GardenUnlitTransparent"));
        return unlitOpaque != null ? unlitOpaque : (unlitOpaque = Resources.Load<Material>("GardenUnlit"));
    }

    void Splash(Vector3 at)
    {
        if (dropMat == null)
        {
            dropMat = new Material(UnlitTemplate(false));
            dropMat.SetColor("_BaseColor", new Color(0.45f, 0.75f, 1f, 1f));
        }
        for (int i = 0; i < 6; i++)
        {
            var d = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(d.GetComponent<Collider>());
            d.GetComponent<MeshRenderer>().sharedMaterial = dropMat;
            d.transform.localScale = Vector3.one * 0.06f;
            Vector2 r = UnityEngine.Random.insideUnitCircle * 0.25f;
            Vector3 start = at + new Vector3(r.x, 1.1f + UnityEngine.Random.value * 0.4f, r.y);
            d.transform.position = start;
            d.transform.DOMoveY(at.y + 0.1f, 0.35f + UnityEngine.Random.value * 0.2f).SetEase(Ease.InQuad)
                .SetDelay(i * 0.04f).OnComplete(() => Destroy(d)).SetLink(d);
        }
    }

    // ============================================================
    // Seed pot
    // ============================================================

    void UseSeedPot(GardenItem pot)
    {
        double now = GardenClock.Now;
        if (pot.TimerEndsAt > now)
        {
            Wobble(pot.transform);
            Toast($"New seeds in {GardenClock.Format(pot.TimerEndsAt - now)}");
            return;
        }
        if (pot.Drops == null || pot.Drops.Length == 0) return;
        var prefab = GardenCatalog.Get(pot.Drops[UnityEngine.Random.Range(0, pot.Drops.Length)]);
        if (prefab == null) return;
        if (PopOut(prefab, pot.transform.position + Vector3.up * 0.5f, pot.Cell) == null)
        {
            Toast("No room! Place more tiles");
            return;
        }
        pot.TimerEndsAt = now + pot.Cooldown;
        Wobble(pot.transform);
        Toast($"{prefab.Title}! Drag them onto a garden bed");
        RefreshWorld();
        MarkChanged();
    }

    /// <summary>Spawns an item that jumps out of <paramref name="fromWorld"/> to the nearest free cell that accepts it.
    /// Garden beds are kept for planting when another cell is free. Null when there is no room.</summary>
    GardenItem PopOut(GardenItem prefab, Vector3 fromWorld, Vector2Int near)
    {
        var free = grid.FreeGroundCells(near, c => TileAccepts(prefab, c) && c.TopTile.Id != "Tile_Soil");
        if (free.Count == 0) free = grid.FreeGroundCells(near, c => TileAccepts(prefab, c));
        if (free.Count == 0) return null;
        var item = SpawnOccupant(prefab.Id, free[0].Pos, UnityEngine.Random.Range(0, 4), animate: false);
        Vector3 end = item.transform.localPosition;
        Vector3 endScale = item.transform.localScale;
        item.transform.position = fromWorld;
        item.transform.localScale = endScale * 0.3f;
        item.transform.DOLocalJump(end, 1.2f, 1, 0.55f).SetEase(Ease.Linear).SetLink(item.gameObject)
            .OnComplete(() => Pop(item.transform));
        item.transform.DOScale(endScale, 0.55f).SetEase(Ease.OutQuad).SetLink(item.gameObject);
        return item;
    }

    // ============================================================
    // Item chest
    // ============================================================

    /// <summary>The chest at a cell that would take this item, or null.</summary>
    GardenItem ChestAt(Vector2Int pos, GardenItem item)
    {
        if (item == null || !item.IsStorable) return null;
        var c = grid.Get(pos);
        var o = c?.Occupant;
        return o != null && o != item && o.Kind == GardenItemKind.Chest ? o : null;
    }

    void StoreInChest(GardenItem item, GardenItem chest)
    {
        if (selected == item) Select(null);
        GardenEvents.RaiseRemoved(item);
        var entry = chest.Stored.Find(e => e.Tile == item.Id);
        if (entry == null) chest.Stored.Add(entry = new GardenQueueSave { Tile = item.Id, Count = 0 });
        entry.Count++;

        foreach (var col in item.GetComponentsInChildren<Collider>()) col.enabled = false;
        item.transform.DOKill();
        var seq = DOTween.Sequence().SetLink(item.gameObject);
        seq.Append(item.transform.DOJump(chest.transform.position + Vector3.up * 0.45f, 0.6f, 1, 0.35f));
        seq.Join(item.transform.DOScale(Vector3.zero, 0.35f).SetEase(Ease.InQuad));
        seq.OnComplete(() =>
        {
            Destroy(item.gameObject);
            if (chest != null) Wobble(chest.transform);
        });
        Toast($"{item.Title} went into the chest");
        if (selected == chest) OnSelectionChanged?.Invoke(chest);
    }

    /// <summary>Takes one item out of the chest onto the nearest free cell.</summary>
    public bool TakeFromChest(GardenItem chest, string id)
    {
        if (chest == null) return false;
        var entry = chest.Stored.Find(e => e.Tile == id);
        var prefab = GardenCatalog.Get(id);
        if (entry == null || entry.Count <= 0 || prefab == null) return false;
        if (PopOut(prefab, chest.transform.position + Vector3.up * 0.5f, chest.Cell) == null)
        {
            Toast("No room! Place more tiles");
            return false;
        }
        entry.Count--;
        if (entry.Count <= 0) chest.Stored.Remove(entry);
        Wobble(chest.transform);
        OnSelectionChanged?.Invoke(chest);
        RefreshWorld();
        MarkChanged();
        return true;
    }

    // ============================================================
    // Mystery box: waits in the HUD, drops on the island, pops items out
    // ============================================================

    void UpdateMysteryBoxTimer()
    {
        double now = GardenClock.Now;
        float interval = Mathf.Max(1f, MysteryBoxInterval);
        if (save.NextBoxAt <= 0) save.NextBoxAt = now + interval;
        int arrived = 0;
        while (save.NextBoxAt <= now)
        {
            if (save.BoxesWaiting < MaxBoxesWaiting) { save.BoxesWaiting++; arrived++; }
            save.NextBoxAt += interval;
        }
        if (save.NextBoxAt - now > interval) save.NextBoxAt = now + interval; // interval made shorter
        if (arrived > 0)
        {
            Toast("A mystery box arrived! Click it in the HUD");
            MarkChanged();
        }
    }

    /// <summary>Drops a waiting box onto a random free cell. Its contents are rolled now and saved with it.</summary>
    public bool DropMysteryBox()
    {
        if (save.BoxesWaiting <= 0) return false;
        var free = grid.FreeGroundCells(Vector2Int.zero, c => c.TopTile.Id != "Tile_Water");
        if (free.Count == 0)
        {
            Toast("No room for the box! Place more tiles");
            return false;
        }
        var cell = free[UnityEngine.Random.Range(0, free.Count)];
        var box = SpawnOccupant("MysteryBox", cell.Pos, UnityEngine.Random.Range(0, 4), animate: false);
        if (box == null) return false;
        int n = UnityEngine.Random.Range(BoxItemsMin, BoxItemsMax + 1);
        for (int i = 0; i < n; i++) box.Contents.Add(RandomBoxItem());
        save.BoxesWaiting--;

        Vector3 end = box.transform.localPosition;
        box.transform.localPosition = end + Vector3.up * 5f;
        box.transform.DOLocalMove(end, 0.7f).SetEase(Ease.OutBounce).SetLink(box.gameObject);
        Toast("Click the box to open it");
        GardenEvents.RaiseBoxArrived(box);
        RefreshWorld();
        MarkChanged();
        return true;
    }

    static string RandomBoxItem()
    {
        float r = UnityEngine.Random.value;
        if (r < 0.2f) return "Coin";
        if (r < 0.45f) return RandomOfKind(GardenItemKind.Seed) ?? "Coin";
        if (r < 0.6f) return RandomOfKind(GardenItemKind.Produce) ?? "Coin";
        return GardenCatalog.RandomPotItem()?.Id ?? "Coin";
    }

    static string RandomOfKind(GardenItemKind kind)
    {
        var list = new List<GardenItem>(GardenCatalog.OfKind(kind));
        return list.Count > 0 ? list[UnityEngine.Random.Range(0, list.Count)].Id : null;
    }

    readonly HashSet<GardenItem> openingBoxes = new HashSet<GardenItem>();

    void OpenBox(GardenItem box)
    {
        if (!openingBoxes.Add(box)) return;
        GardenEvents.RaiseBoxOpened(box);
        StartCoroutine(OpenBoxRoutine(box));
    }

    IEnumerator OpenBoxRoutine(GardenItem box)
    {
        Transform model = box.transform.childCount > 0 ? box.transform.GetChild(0) : box.transform;
        Wobble(model);
        yield return new WaitForSeconds(0.25f);
        while (box != null && box.Contents.Count > 0)
        {
            string id = box.Contents[0];
            box.Contents.RemoveAt(0);
            var prefab = GardenCatalog.Get(id);
            if (prefab == null) continue;
            if (PopOut(prefab, box.transform.position + Vector3.up * 0.5f, box.Cell) == null)
            {
                box.Contents.Insert(0, id);
                openingBoxes.Remove(box);
                Toast("No room! Place more tiles, then click the box again");
                MarkChanged();
                yield break;
            }
            Wobble(model);
            RefreshWorld();
            MarkChanged();
            yield return new WaitForSeconds(0.28f);
        }
        if (box == null) yield break;
        openingBoxes.Remove(box);
        var cell = grid.Get(box.Cell);
        if (cell != null && cell.Occupant == box) cell.Occupant = null;
        box.transform.DOKill();
        box.transform.DOScale(Vector3.zero, 0.3f).SetEase(Ease.InBack).OnComplete(() => Destroy(box.gameObject)).SetLink(box.gameObject);
        RefreshWorld();
        MarkChanged();
    }

    // ============================================================
    // Timers (labels, timers dialog, cheat)
    // ============================================================

    public struct GardenTimer
    {
        public GardenItem Item;   // null for the mystery box drop
        public string Title;
        public string Detail;
        public double EndsAt;
        public double Remaining => EndsAt - GardenClock.Now;
    }

    /// <summary>Everything counting down right now, shortest first.</summary>
    public List<GardenTimer> CollectTimers()
    {
        var list = new List<GardenTimer>();
        double now = GardenClock.Now;
        void Add(GardenItem o)
        {
            if (o == null) return;
            if (o.Kind == GardenItemKind.Plant && o.Stage < GardenPlant.Harvestable)
                list.Add(new GardenTimer
                {
                    Item = o, Title = o.Title, EndsAt = o.TimerEndsAt,
                    Detail = $"{GardenPlant.StageNames[o.Stage]} > {GardenPlant.StageNames[o.Stage + 1]}",
                });
            else if (o.Kind == GardenItemKind.SeedPot && o.TimerEndsAt > now)
                list.Add(new GardenTimer { Item = o, Title = o.Title, Detail = "Next seed packet", EndsAt = o.TimerEndsAt });
        }
        foreach (var c in grid.Cells) Add(c.Occupant);
        if (moving != null) Add(moving);
        if (save != null)
            list.Add(new GardenTimer
            {
                Title = "Mystery box", EndsAt = save.NextBoxAt,
                Detail = save.BoxesWaiting >= MaxBoxesWaiting ? "Next box (HUD is full)" : "Next box drop",
            });
        list.Sort((a, b) => a.EndsAt.CompareTo(b.EndsAt));
        return list;
    }

    /// <summary>Cheat: jumps the clock to <see cref="CheatLeadSeconds"/> before the next timer ends.</summary>
    public bool FastForwardToNext()
    {
        double best = double.MaxValue;
        foreach (var t in CollectTimers())
        {
            double rem = t.Remaining;
            if (rem > CheatLeadSeconds + 0.05 && rem < best) best = rem;
        }
        if (best == double.MaxValue)
        {
            Toast($"Every timer ends within {CheatLeadSeconds:0}s already");
            return false;
        }
        double skip = best - CheatLeadSeconds;
        GardenClock.Offset += skip;
        save.ClockOffset = GardenClock.Offset;
        Toast($"Skipped {GardenClock.Format(skip)}");
        MarkChanged();
        return true;
    }

    /// <summary>Everything standing on the island (for the HUD's labels).</summary>
    public IEnumerable<GardenItem> Occupants()
    {
        foreach (var c in grid.Cells)
            if (c.Occupant != null) yield return c.Occupant;
    }

    /// <summary>Text over an item, or null for none. <paramref name="ready"/>: something to click.</summary>
    public string LabelFor(GardenItem o, out bool ready)
    {
        ready = false;
        double now = GardenClock.Now;
        switch (o.Kind)
        {
            case GardenItemKind.Plant:
                if (o.Stage >= GardenPlant.Harvestable) { ready = true; return "Harvest!"; }
                string water = now >= o.WaterReadyAt ? "click to water" : $"water in {GardenClock.Format(o.WaterReadyAt - now)}";
                return $"{GardenPlant.StageNames[o.Stage]}  {GardenClock.Format(o.TimerEndsAt - now)}\n<size=17>{water}</size>";
            case GardenItemKind.SeedPot:
                if (o.TimerEndsAt > now) return $"Seeds in {GardenClock.Format(o.TimerEndsAt - now)}";
                ready = true;
                return "Seeds ready!";
            case GardenItemKind.MysteryBox:
                ready = true;
                return "Click to open!";
            case GardenItemKind.Chest:
                int n = o.StoredCount();
                return n > 0 ? $"{n} stored" : null;
            default:
                return null;
        }
    }

    void Toast(string msg) => OnToast?.Invoke(msg);
}
