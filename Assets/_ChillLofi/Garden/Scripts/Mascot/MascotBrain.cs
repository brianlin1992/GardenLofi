using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// Picks what she does (MASCOT_SYSTEM.md, sections 5 and 6). Ticks twice a second on unscaled time, from top
/// priority down: make way, reactions (on events, with cooldowns and an overall gap), points of interest,
/// activities at items, idle. Never changes the game: it only reads the grid.
/// </summary>
public class MascotBrain
{
    struct Candidate
    {
        public string Activity;
        public GardenItem Item;
        public Vector2Int Stand;
        public float Score;
        public Vector2 Duration;
        public string Key;
    }

    readonly MascotController m;
    MascotConfig C => m.Config;
    GardenDesigner D => m.Designer;

    MascotActivity current;
    bool idleNext = true;
    string lastKey;
    bool sleepyNap;     // the current nap came from inactivity: any input wakes her

    readonly Dictionary<string, float> lastDone = new Dictionary<string, float>();
    readonly Dictionary<string, float> reactionReady = new Dictionary<string, float>();
    readonly Dictionary<int, float> poiReady = new Dictionary<int, float>();
    float reactionGapEnds, poiGapEnds;
    GardenItem forcedPoi;
    float lastInputTime;
    Vector3 lastMouse;

    readonly List<Candidate> candidates = new List<Candidate>(64);
    readonly Dictionary<Vector2Int, int> dist = new Dictionary<Vector2Int, int>();
    float rareWeight = -1f;

    public MascotActivity Current => current;

    public MascotBrain(MascotController m)
    {
        this.m = m;
        lastInputTime = Time.unscaledTime;
    }

    // ============================================================
    // Context (section 6)
    // ============================================================

    public static FocusPhase Phase => FocusEvents.Current;
    public bool InFocus => Phase == FocusPhase.Focus;
    public bool InBreak => Phase == FocusPhase.ShortBreak || Phase == FocusPhase.LongBreak;
    public bool IsNight
    {
        get
        {
            int h = DateTime.Now.Hour;
            return C.NightStartsHour > C.NightEndsHour ? h >= C.NightStartsHour || h < C.NightEndsHour
                : h >= C.NightStartsHour && h < C.NightEndsHour;
        }
    }
    public bool Sleepy => !InFocus && Time.unscaledTime - lastInputTime > C.SleepyAfter;
    static bool Calm => SaveSetting.Current != null && SaveSetting.Current.mascotCalm;
    static bool Hints => SaveSetting.Current == null || SaveSetting.Current.mascotHints;

    void TrackInput()
    {
        bool input = Input.anyKeyDown || Input.GetMouseButton(0) || Input.GetMouseButton(1) || Input.mouseScrollDelta.sqrMagnitude > 0f;
        Vector3 mouse = Input.mousePosition;
        if ((mouse - lastMouse).sqrMagnitude > 4f) input = true;
        lastMouse = mouse;
        if (!input) return;
        lastInputTime = Time.unscaledTime;
        // Any input wakes her from an inactivity nap, with a stretch on the way up
        if (sleepyNap && current is RecipeActivity r && current.Sleeping)
        {
            sleepyNap = false;
            r.EndSoon();
            Log("wake up (input)");
        }
    }

    // ============================================================
    // Tick
    // ============================================================

    /// <summary>Every frame: activities run smoothly; decisions happen in <see cref="Think"/>.</summary>
    public void Update(float dt)
    {
        TrackInput();
        if (current != null)
        {
            current.Tick(dt);
            if (current.Done) End(false);
        }
    }

    /// <summary>2 Hz decisions.</summary>
    public void Think()
    {
        if (m.Motor.Teleporting) return;

        // 1. Make way
        if (GardenEvents.Dragging && !(current is MakeWayActivity))
        {
            Vector3 p = GardenEvents.DragPoint, me = m.transform.position;
            float d = new Vector2(p.x - me.x, p.z - me.z).magnitude;
            if (d < C.MakeWayRadius) { MakeWay(p); return; }
        }
        if (!m.Motor.Moving && !(current is MakeWayActivity) && StandingInsideSomething()) { MakeWay(m.transform.position); return; }

        // Item she was using is gone or moved: a small "oops", then pick again
        if (current != null && !current.StillValid())
        {
            Log($"{current} lost its item");
            Interrupt();
            React("Oops", null, m.transform.position + m.transform.forward);
        }

        // 3. Points of interest: only over idle activities, never during focus
        if ((current == null || current.IsIdle) && TryPoi()) return;

        // 4–5. Next activity, with an idle stretch between two activities
        if (current == null) PickNext();
    }

    void Start(MascotActivity a)
    {
        current = a;
        a.Begin(m);
        if (a.Done) { current = null; return; }
    }

    void End(bool interrupted)
    {
        var a = current;
        current = null;
        if (a == null) return;
        a.Exit(interrupted);
        if (!(a is IdleActivity) && !(a is MakeWayActivity) && !(a is ReactionActivity)) lastDone[KeyOf(a)] = Time.unscaledTime;
        if (sleepyNap && !a.Sleeping) sleepyNap = false;
    }

    void Interrupt() { if (current != null) End(true); }

    static string KeyOf(MascotActivity a) => a.Item != null ? a.Id + "#" + a.Item.GetInstanceID() : a.Id;

    /// <summary>The cell under her got a tile on top or an item dropped on it (she isn't sitting there).</summary>
    bool StandingInsideSomething()
    {
        if (current is RecipeActivity && current.Item != null && current.Item.Cell == m.Motor.Cell) return false; // seated on it
        var c = D.GetCell(m.Motor.Cell);
        if (c == null || !c.HasGround) return true;
        if (c.TopTile.Id == "Tile_Water") return true;
        if (c.Occupant != null && c.Occupant.Kind != GardenItemKind.Coin) return true;
        return m.transform.position.y < m.Motor.StandPoint(m.Motor.Cell).y - 0.1f;
    }

    void MakeWay(Vector3 from)
    {
        Interrupt();
        Log("make way");
        Start(new MakeWayActivity(from));
        if (current == null) m.Motor.Teleport(FallbackCell(), null);
    }

    Vector2Int FallbackCell()
    {
        var pot = D.Pot;
        var near = pot != null ? pot.Cell : Vector2Int.zero;
        foreach (var c in D.Cells) if (m.Motor.CanStand(c.Pos)) { near = c.Pos; break; }
        return near;
    }

    // ============================================================
    // Reactions (section 5.2)
    // ============================================================

    /// <summary>Plays a reaction from the config table if its conditions and cooldowns allow.</summary>
    public bool React(string evt, GardenItem item, Vector3 at)
    {
        var rule = C.Reaction(evt);
        if (rule == null) return false;
        float now = Time.unscaledTime;
        float calm = Calm ? 2f : 1f;
        if (InFocus && !rule.DuringFocus) return false;
        if (reactionReady.TryGetValue(evt, out float ready) && now < ready) return false;
        if (!rule.IgnoresGap && now < reactionGapEnds) return false;
        if (current is MakeWayActivity || m.Hidden) return false;
        if (current != null && current.Sleeping && evt != "SessionDone" && evt != "Clicked") return false;

        bool near = rule.MaxCells <= 0f || Flat(at - m.transform.position) <= rule.MaxCells;
        bool seen = !rule.OnScreen || (m.OnScreen(m.transform.position + Vector3.up * 0.5f) && m.OnScreen(at));
        // "Pot within 6 cells, or on screen": both set means either is enough
        bool ok = rule.MaxCells > 0f && rule.OnScreen ? near || seen : near && seen;
        if (!ok) return false;

        reactionReady[evt] = now + rule.Cooldown * calm;
        if (!rule.IgnoresGap) reactionGapEnds = now + C.ReactionGap * calm;

        string[] clips = rule.AltClips != null && rule.AltClips.Length > 0 && Random.value < 0.5f ? rule.AltClips : rule.Clips;
        Log($"reaction {evt} ({string.Join("+", clips)})");

        // Head (and body, if standing idle) toward the event first
        m.Look.LookAt(at + Vector3.up * 0.3f, 2.5f);
        if (!m.Motor.Moving && (current == null || current.IsIdle)) m.Motor.Face(at);

        foreach (var raw in clips)
        {
            string clip = raw;
            if (InFocus && clip == "React_Cheer") clip = "React_Clap"; // smaller gestures during focus
            if (m.Anim.IsUpper(clip))
            {
                m.Anim.PlayUpper(clip);
                if (clip == "React_Point") m.Look.Point(at + Vector3.up * 0.3f, m.Anim.UpperLength(clip));
                if (clip == "React_WandFlick") m.Fx.Burst(MascotFx.Kind.Sparkles, at + Vector3.up * 0.6f);
                if (clip == "React_Giggle") m.Fx.Burst(MascotFx.Kind.Hearts, m.transform.position + Vector3.up * 1.1f);
            }
            else
            {
                // Full-body: interrupts whatever lower-priority thing she was doing
                if (current != null && current.Priority <= 2) continue;
                Interrupt();
                Start(new ReactionActivity(clip, at));
                if (clip == "React_Celebrate") m.Fx.Burst(MascotFx.Kind.Confetti, m.transform.position + Vector3.up * 1.2f);
                if (clip == "React_Cheer") m.Fx.Burst(MascotFx.Kind.Sparkles, m.transform.position + Vector3.up * 1.0f);
            }
        }
        return true;
    }

    static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

    public void OnItemPopped(GardenItem item)
    {
        var pot = D.Pot;
        if (pot == null || (item.Cell - pot.Cell).sqrMagnitude > 10) return; // the pot drops items next to itself
        if (IsRare(item))
        {
            if (React("RareItem", item, item.transform.position) && Flat(item.transform.position - m.transform.position) > 8f)
                TeleportNear(item); // she teleports closer after
            return;
        }
        React("PotItem", item, pot.transform.position);
    }

    bool IsRare(GardenItem item)
    {
        if (rareWeight < 0f)
        {
            float sum = 0f; int n = 0;
            foreach (var p in GardenCatalog.All) if (p.PotWeight > 0f) { sum += p.PotWeight; n++; }
            rareWeight = n > 0 ? sum / n * 0.35f : 0f;
        }
        return item.PotWeight > 0f && item.PotWeight <= rareWeight;
    }

    void TeleportNear(GardenItem item)
    {
        if (TryStandNear(item.Cell, out var cell)) m.Motor.Teleport(cell, null);
    }

    public void OnHarvested(GardenItem plant) => React("Harvest", plant, plant.transform.position);

    public void OnStageChanged(GardenItem plant, int stage)
    {
        if (stage != GardenPlant.Harvestable) return;
        if (React("Harvestable", plant, plant.transform.position)) forcedPoi = plant;
    }

    public void OnSeedPlanted(GardenItem plant) => React("SeedPlanted", plant, plant.transform.position);
    public void OnWatered(GardenItem plant) => React("Watered", plant, plant.transform.position);
    public void OnBoxArrived(GardenItem box) => React("BoxArrived", box, box.transform.position + Vector3.up * 0.8f);
    public void OnBoxOpened(GardenItem box) => React("BoxOpened", box, box.transform.position);
    public void OnVisitor(Vector3 at) => React("Visitor", null, at);

    public void OnPlaced(GardenItem item)
    {
        if (item.Cell == m.Motor.Cell && !(current != null && current.Item == item)) { MakeWay(item.transform.position); return; }
        if (item.Kind == GardenItemKind.Item) React("Placed", item, item.transform.position);
    }

    public void OnClicked()
    {
        if (React("Clicked", null, D.Cam.transform.position)) m.Look.LookAt(D.Cam.transform.position, 1.5f);
    }

    public void OnPhase(FocusPhase from, FocusPhase to)
    {
        Log($"focus phase {from} -> {to}");
        bool toBreak = to == FocusPhase.ShortBreak || to == FocusPhase.LongBreak;
        Vector3 cam = D.Cam.transform.position;
        if (from == FocusPhase.Focus && toBreak)
        {
            // Session completed: a big celebration once, then waves at the camera
            reactionGapEnds = 0f;
            React("SessionDone", null, cam);
            m.Look.LookAt(cam, 3f);
            React("BreakStart", null, cam);
        }
        else if (toBreak) React("BreakStart", null, cam);
        if (to == FocusPhase.Focus && current != null && !current.IsIdle && !IsFocusFriendly(current.Id)) End(false);
    }

    static bool IsFocusFriendly(string id) => id == "SitRead" || id == "Journal" || id == "ReadByLight" || id == "SitOnTop" || id == "SitByFire";

    // ============================================================
    // Points of interest (section 5.3)
    // ============================================================

    bool TryPoi()
    {
        if (InFocus || !Hints || m.Hidden) { forcedPoi = null; return false; }
        float now = Time.unscaledTime;
        GardenItem best = null;
        if (forcedPoi != null && forcedPoi.Stage == GardenPlant.Harvestable && D.GetCell(forcedPoi.Cell)?.Occupant == forcedPoi) best = forcedPoi;
        forcedPoi = null;
        if (best == null)
        {
            if (now < poiGapEnds) return false;
            float bestD = float.MaxValue;
            double clock = GardenClock.Now;
            foreach (var c in D.Cells)
            {
                var o = c.Occupant;
                if (o == null) continue;
                bool waiting = (o.Kind == GardenItemKind.Plant && o.Stage == GardenPlant.Harvestable)
                    || (o.Kind == GardenItemKind.SeedPot && o.TimerEndsAt <= clock)
                    || o.Kind == GardenItemKind.MysteryBox
                    || o.Kind == GardenItemKind.Coin;
                if (!waiting) continue;
                if (poiReady.TryGetValue(o.GetInstanceID(), out float r) && now < r) continue;
                float d = (o.Cell - m.Motor.Cell).sqrMagnitude;
                if (d < bestD) { bestD = d; best = o; }
            }
        }
        if (best == null || !TryStandNear(best.Cell, out var stand)) return false;
        poiReady[best.GetInstanceID()] = now + C.PoiCooldown;
        poiGapEnds = now + Mathf.Max(30f, C.PoiCooldown * 0.25f);
        Interrupt();
        Log($"hint {best.Id}");
        Start(new PoiActivity(best, stand));
        return true;
    }

    bool TryStandNear(Vector2Int target, out Vector2Int stand)
    {
        stand = default;
        int bestD = int.MaxValue;
        bool found = false;
        foreach (var d in GardenGrid.Neighbours4)
        {
            var n = target + d;
            if (!m.Motor.CanStand(n)) continue;
            int steps = (n - m.Motor.Cell).sqrMagnitude;
            if (steps < bestD) { bestD = steps; stand = n; found = true; }
        }
        return found;
    }

    // ============================================================
    // Activities (sections 5.4, 5.5)
    // ============================================================

    void PickNext()
    {
        if (idleNext)
        {
            idleNext = false;
            float calm = Calm ? 2f : 1f;
            bool sleepyNow = Sleepy;
            // Mostly she strolls between activities (fewer in calm mode, none when sleepy)
            float strollChance = sleepyNow ? 0f : C.StrollChance * (Calm || InFocus ? 0.5f : 1f);
            if (Random.value < strollChance && TryStroll()) return;
            Start(new IdleActivity(Random.Range(C.IdleBetween.x, C.IdleBetween.y) * calm, sleepyNow));
            return;
        }
        idleNext = true;
        bool sleepy = Sleepy;
        Collect(sleepy);
        if (candidates.Count == 0) { Start(new IdleActivity(Random.Range(C.IdleBetween.x, C.IdleBetween.y), sleepy)); return; }

        // Weighted random among the top few
        candidates.Sort((a, b) => b.Score.CompareTo(a.Score));
        int n = Mathf.Min(C.PickAmongTop, candidates.Count);
        float total = 0f;
        for (int i = 0; i < n; i++) total += candidates[i].Score;
        float roll = Random.value * total;
        var pick = candidates[0];
        for (int i = 0; i < n; i++) { roll -= candidates[i].Score; if (roll <= 0f) { pick = candidates[i]; break; } }

        float duration = Random.Range(pick.Duration.x, pick.Duration.y) * (InFocus ? 1f : C.ActivityDurationScale);
        Log($"pick {pick.Activity}{(pick.Item != null ? "@" + pick.Item.Id : "")} (score {pick.Score:0.00}, {duration:0}s{(sleepy ? ", sleepy" : "")})");
        lastKey = pick.Key;
        sleepyNap = sleepy;
        if (pick.Activity == "WaterPlant")
        {
            nextWaterAt = Time.unscaledTime + Random.Range(C.WaterEvery.x, C.WaterEvery.y);
            Start(new WaterActivity(pick.Item, pick.Stand));
            return;
        }
        Start(new RecipeActivity(pick.Activity, pick.Item, pick.Stand, duration));
    }

    /// <summary>Real time when she may water again (watering is occasional, so the player still gets to).</summary>
    float nextWaterAt;

    /// <summary>The free cell nearest the target (any distance; she teleports when it's far or cut off).</summary>
    bool TryNearestFree(Vector2Int target, out Vector2Int stand)
    {
        stand = default;
        int bestD = int.MaxValue;
        bool found = false;
        foreach (var c in D.Cells)
        {
            if (!m.Motor.CanStand(c.Pos)) continue;
            int d = Mathf.Abs(c.Pos.x - target.x) + Mathf.Abs(c.Pos.y - target.y);
            if (d < bestD || (d == bestD && dist.ContainsKey(c.Pos) && !dist.ContainsKey(stand))) { bestD = d; stand = c.Pos; found = true; }
        }
        return found;
    }

    void Collect(bool sleepy)
    {
        candidates.Clear();
        m.Motor.Distances(dist);
        nearCells.Clear();
        bool night = IsNight;
        double clock = GardenClock.Now;
        bool waterReady = Time.unscaledTime >= nextWaterAt;

        foreach (var c in D.Cells)
        {
            var o = c.Occupant;
            if (o != null)
            {
                foreach (var def in MascotSpot.For(o.Id))
                {
                    if (!TimeFits(def.When, night)) continue;
                    if (def.Activity == "ReadByLight" && !o.LightOn) continue;
                    if (def.Activity == "StirPot" && (o.Kind != GardenItemKind.Generator || D.PotCharge > 0)) continue;
                    if (def.OnTop) Add(def.Activity, o, o.Cell, def.Weight, def.Duration, sleepy, night);
                    else if (TryStandNear(o.Cell, out var stand)) Add(def.Activity, o, stand, def.Weight, def.Duration, sleepy, night);
                }
                // Generated: admire a growing plant
                if (o.Kind == GardenItemKind.Plant && (o.Stage == GardenPlant.Sprouting || o.Stage == GardenPlant.Growing)
                    && TryStandNear(o.Cell, out var ps))
                    Add("AdmirePlant", o, ps, 1f, Vector2.zero, sleepy, night);
                // Generated: water a thirsty plant, now and then. Next to it if a side is free, else the nearest free cell.
                if (waterReady && D.NeedsWater(o) && (TryStandNear(o.Cell, out var wsn) || TryNearestFree(o.Cell, out wsn)))
                    Add("WaterPlant", o, wsn, 1f, Vector2.zero, sleepy, night);
            }
            // Generated: the water's edge
            else if (c.HasGround && c.TopTile.Id == "Tile_Water" && TryStandNear(c.Pos, out var ws))
            {
                Add("LookAtWater", c.TopTile, ws, 1f, Vector2.zero, sleepy, night);
                Add("SkipStone", c.TopTile, ws, 1f, Vector2.zero, sleepy, night);
            }
        }

        // Free-cell activities: no item needed, so she always has something to do. Each at a cell a short walk away.
        Vector2Int here = m.Motor.CanStand(m.Motor.Cell) ? m.Motor.Cell : NearbyFree();
        foreach (var id in FreeActivities) Add(id, null, RandomNearCell(here), 1f, Vector2.zero, sleepy, night);
        if (sleepy) Add("NapHere", null, here, 0.5f, Vector2.zero, true, night);
    }

    // ============================================================
    // Strolling
    // ============================================================

    readonly List<Vector2Int> nearCells = new List<Vector2Int>();

    /// <summary>Fills <see cref="nearCells"/> with free cells StrollCells away (dist must be fresh).</summary>
    void FillNearCells()
    {
        nearCells.Clear();
        foreach (var kv in dist)
            if (kv.Value >= C.StrollCells.x && kv.Value <= C.StrollCells.y && m.Motor.CanStand(kv.Key)) nearCells.Add(kv.Key);
    }

    Vector2Int RandomNearCell(Vector2Int fallback)
    {
        if (nearCells.Count == 0) FillNearCells();
        return nearCells.Count > 0 ? nearCells[Random.Range(0, nearCells.Count)] : fallback;
    }

    /// <summary>A walk to 1–3 nearby cells. False when there is nowhere to go (a tiny island).</summary>
    bool TryStroll()
    {
        m.Motor.Distances(dist);
        FillNearCells();
        if (nearCells.Count == 0) return false;
        int count = Random.Range(C.StrollStops.x, C.StrollStops.y + 1);
        var stops = new List<Vector2Int>(count);
        for (int i = 0; i < count; i++)
        {
            var s = nearCells[Random.Range(0, nearCells.Count)];
            if (stops.Count == 0 || stops[stops.Count - 1] != s) stops.Add(s);
        }
        Log($"stroll ({stops.Count} stops)");
        Start(new StrollActivity(stops));
        return true;
    }

    static readonly string[] FreeActivities = { "PracticeSpell", "Sweep", "Journal", "Stretch", "LookAtSky" };
    static readonly HashSet<string> Naps = new HashSet<string> { "Nap", "NapUnderTree", "NapInTent", "NapHere" };

    Vector2Int NearbyFree()
    {
        foreach (var kv in dist) if (m.Motor.CanStand(kv.Key)) return kv.Key;
        return FallbackCell();
    }

    static bool TimeFits(SpotTime when, bool night) =>
        when == SpotTime.Any || (when == SpotTime.Night && night) || (when == SpotTime.Day && !night);

    void Add(string activity, GardenItem item, Vector2Int stand, float spotWeight, Vector2 spotDuration, bool sleepy, bool night)
    {
        if (!MascotRecipe.All.ContainsKey(activity)) return;
        // Sleepy: only naps (any time of day). Calm + focus: only sitting and reading.
        if (sleepy && !Naps.Contains(activity)) return;
        if (!sleepy && activity == "NapHere") return;
        if (Calm && InFocus && !IsFocusFriendly(activity)) return;

        var rule = C.Activity(activity) ?? new ActivityRule { Id = activity };
        float context = InFocus ? rule.Focus : InBreak ? rule.Break : 1f;
        context *= night ? rule.Night : rule.Day;
        if (sleepy) context = 1f;
        if (context <= 0f) return;

        string key = item != null ? activity + "#" + item.GetInstanceID() : activity;
        if (key == lastKey) return; // never the same spot twice in a row
        float novelty = 1f;
        if (lastDone.TryGetValue(key, out float t))
        {
            float ago = Time.unscaledTime - t;
            if (ago < C.NoveltyRecentSeconds) novelty = C.NoveltyRecentMultiplier;
            else if (ago < C.NoveltyOlderSeconds) novelty = C.NoveltyOlderMultiplier;
        }
        int cells = dist.TryGetValue(stand, out int dd) ? dd : Mathf.Abs(stand.x - m.Motor.Cell.x) + Mathf.Abs(stand.y - m.Motor.Cell.y) + 6;
        float distance = 1f / (1f + cells / C.DistanceFalloffCells);

        float score = spotWeight * rule.Weight * context * novelty * distance;
        if (score <= 0f) return;
        Vector2 duration = InFocus ? C.FocusActivityDuration : spotDuration.sqrMagnitude > 0f ? spotDuration : rule.Duration;
        candidates.Add(new Candidate { Activity = activity, Item = item, Stand = stand, Score = score, Duration = duration, Key = key });
    }

    void Log(string msg)
    {
        if (C.LogDecisions) Debug.Log("[Mascot] " + msg);
    }
}
