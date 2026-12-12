using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

/// <summary>
/// Something she does for a while (MASCOT_SYSTEM.md, sections 5.4 and 7): enter, tick, exit. It ends by itself
/// (<see cref="Done"/>) or is interrupted by the brain (make way, reactions, points of interest).
/// </summary>
public abstract class MascotActivity
{
    public string Id;
    public GardenItem Item;
    public bool Done { get; protected set; }
    /// <summary>Idle activities give way to points of interest (section 5, priority 3).</summary>
    public virtual bool IsIdle => false;
    /// <summary>Make way and full-body reactions can't be interrupted by lower layers.</summary>
    public virtual int Priority => 4;
    public virtual bool Sleeping => false;
    protected MascotController M;

    public void Begin(MascotController m) { M = m; Enter(); }
    protected abstract void Enter();
    public abstract void Tick(float dt);
    /// <summary>Clean up. <paramref name="interrupted"/>: the brain cut it short; leave quickly.</summary>
    public virtual void Exit(bool interrupted) { }
    /// <summary>False when the item she was using was removed or moved.</summary>
    public virtual bool StillValid() => true;
    public override string ToString() => Item != null ? $"{Id}@{Item.Id}" : Id;
}

/// <summary>How an activity is played: where she stands, and which states for enter, loop and exit.</summary>
public class MascotRecipe
{
    public enum Approach { Adjacent, OnTop, Here }
    public Approach Where = Approach.Adjacent;
    public string Enter, Loop = "Idle", Exit;
    public string[] Variations;
    public Vector2 VariationEvery = new Vector2(6f, 12f);
    public bool LookAtItem, LookUp, Sleep, Hide;
    public MascotFx.Kind? Fx;
    /// <summary>OnTop: the seat is this far up the item's height (bench seat about half way).</summary>
    public float SeatFactor = 1f;
    /// <summary>
    /// OnTop: +1 faces the item's +Z, -1 its -Z. The garden bench's backrest is on +Z (checked in Play Mode),
    /// so she sits facing -Z by default.
    /// </summary>
    public float SeatFacing = -1f;
    public bool WobbleItem;

    public static readonly Dictionary<string, MascotRecipe> All = new Dictionary<string, MascotRecipe>
    {
        // Seated on an item
        { "SitRead", new MascotRecipe { Where = Approach.OnTop, Enter = "Sit_Enter", Loop = "SitRead_Loop", Exit = "Sit_Exit", Variations = new[] { "Read_PageTurn" }, VariationEvery = new Vector2(15f, 30f), SeatFactor = 0.55f } },
        { "SitTea", new MascotRecipe { Where = Approach.OnTop, Enter = "Sit_Enter", Loop = "SitTea_Loop", Exit = "Sit_Exit", SeatFactor = 0.55f } },
        { "Nap", new MascotRecipe { Where = Approach.OnTop, Enter = "Sit_Enter", Loop = "Sit_Loop", Exit = "Sit_Exit", Sleep = true, Fx = MascotFx.Kind.Zzz, SeatFactor = 0.55f } },
        { "SitOnTop", new MascotRecipe { Where = Approach.OnTop, Enter = "Sit_Enter", Loop = "Sit_Loop", Exit = "Sit_Exit", Variations = new[] { "Sit_Stretch", "Sit_Yawn" }, VariationEvery = new Vector2(10f, 20f) } },
        // Next to an item
        { "WarmHands", new MascotRecipe { Loop = "WarmHands_Loop", LookAtItem = true } },
        { "SitByFire", new MascotRecipe { Loop = "SitByFire_Loop", LookAtItem = true } },
        { "ReadByLight", new MascotRecipe { Loop = "Idle", Variations = new[] { "Idle_CheckBook" }, VariationEvery = new Vector2(4f, 8f) } },
        { "WatchBees", new MascotRecipe { Loop = "Idle", Variations = new[] { "Idle_LookAround" }, LookAtItem = true, LookUp = true } },
        { "PatScarecrow", new MascotRecipe { Loop = "Idle", Variations = new[] { "React_Nod", "React_Giggle" }, VariationEvery = new Vector2(2f, 4f), LookAtItem = true, WobbleItem = true } },
        { "LookUp", new MascotRecipe { Loop = "Idle", LookAtItem = true, LookUp = true } },
        { "CheckSundial", new MascotRecipe { Enter = "Crouch_Enter", Loop = "Crouch_Loop", Exit = "Crouch_Exit", LookAtItem = true } },
        { "LeanOnTree", new MascotRecipe { Loop = "Idle", Variations = new[] { "Idle_FootTap", "Idle_Scratch", "Idle_LookAround" }, VariationEvery = new Vector2(8f, 15f) } },
        { "NapUnderTree", new MascotRecipe { Enter = "Nap_Enter", Loop = "Nap_Loop", Exit = "Nap_Exit", Sleep = true, Fx = MascotFx.Kind.Zzz } },
        { "CrouchInspect", new MascotRecipe { Enter = "Crouch_Enter", Loop = "Crouch_Loop", Exit = "Crouch_Exit", LookAtItem = true } },
        { "AdmirePlant", new MascotRecipe { Enter = "Crouch_Enter", Loop = "Crouch_Loop", Exit = "Crouch_Exit", LookAtItem = true } },
        { "LookAtWater", new MascotRecipe { Enter = "Crouch_Enter", Loop = "Crouch_Loop", Exit = "Crouch_Exit", LookAtItem = true } },
        { "SkipStone", new MascotRecipe { Loop = "Idle", Variations = new[] { "SkipStone" }, VariationEvery = new Vector2(3f, 5f), LookAtItem = true } },
        { "NapInTent", new MascotRecipe { Loop = "Idle", Hide = true, Sleep = true, Fx = MascotFx.Kind.Zzz } },
        { "StirPot", new MascotRecipe { Loop = "Cast_Loop", LookAtItem = true, Fx = MascotFx.Kind.CastGlow } },
        // Anywhere
        // Played by WaterActivity, not RecipeActivity; listed so the brain can score it
        { "WaterPlant", new MascotRecipe { Loop = "Cast_Loop", LookAtItem = true, Fx = MascotFx.Kind.CastGlow } },
        { "PracticeSpell", new MascotRecipe { Where = Approach.Here, Loop = "Cast_Loop", Fx = MascotFx.Kind.CastGlow } },
        { "Sweep", new MascotRecipe { Where = Approach.Here, Loop = "Cast_Loop", Variations = new[] { "Idle_LookAround" }, VariationEvery = new Vector2(8f, 12f) } },
        { "Journal", new MascotRecipe { Where = Approach.Here, Loop = "SitByFire_Loop" } },
        { "Stretch", new MascotRecipe { Where = Approach.Here, Loop = "Idle", Variations = new[] { "Idle_Scratch", "Idle_Yawn" }, VariationEvery = new Vector2(2f, 4f) } },
        { "LookAtSky", new MascotRecipe { Where = Approach.Here, Loop = "Idle", LookUp = true, Variations = new[] { "Idle_LookAround" }, VariationEvery = new Vector2(8f, 12f) } },
        // Sleepy with no bench, tree or tent around: lie down where she is
        { "NapHere", new MascotRecipe { Where = Approach.Here, Enter = "Nap_Enter", Loop = "Nap_Loop", Exit = "Nap_Exit", Sleep = true, Fx = MascotFx.Kind.Zzz } },
    };
}

/// <summary>An activity played from a <see cref="MascotRecipe"/>: go there, enter, loop with variations, exit.</summary>
public class RecipeActivity : MascotActivity
{
    enum Phase { Going, Entering, Looping, Exiting }

    readonly MascotRecipe r;
    readonly Vector2Int standCell;
    readonly float duration;
    Phase phase;
    float phaseEnds, loopEnds, nextVariation;
    Vector2Int itemCell;
    bool seated, hidden, endRequested;
    Vector3 groundPosition, seatPosition;
    float? sitStart;
    bool movingToSeat;
    readonly bool bench;
    readonly int initialTurns;

    public override bool Sleeping => r.Sleep && phase == Phase.Looping;

    public RecipeActivity(string id, GardenItem item, Vector2Int standCell, float duration)
    {
        Id = id;
        Item = item;
        r = MascotRecipe.All[id];
        this.standCell = standCell;
        this.duration = duration;
        if (item != null) itemCell = item.Cell;
        bench = item != null && item.Id == "Bench" && r.Where == MascotRecipe.Approach.OnTop;
        if (bench) initialTurns = item.Turns;
    }

    protected override void Enter()
    {
        phase = Phase.Going;
        bool onTop = r.Where == MascotRecipe.Approach.OnTop;
        if (!M.Motor.GoTo(standCell, Arrived, goalMayBeOccupied: onTop)) Done = true;
    }

    void Arrived()
    {
        if (Done) return;
        if (bench && !StillValid()) { Done = true; return; }
        if (r.Where == MascotRecipe.Approach.OnTop && Item != null)
        {
            Vector3 seat = Item.transform.position;
            if (Item.Id == "Bench")
            {
                // Bench seat top is 0.28 m. The baked reading and sitting poses
                // contact the seat at different heights above the animator root.
                float contact = r.Loop == "SitRead_Loop" ? 0.135f : 0.141f;
                seat = Item.transform.TransformPoint(0f, 0.28f, -0.095f);
                seat.y -= contact * M.transform.lossyScale.y;
            }
            else
            {
                seat.y += (M.ItemTop(Item) - seat.y) * r.SeatFactor - M.Config.SitHipHeight + 0.05f;
            }
            float yaw = Item.transform.eulerAngles.y + (r.SeatFacing > 0 ? 0f : 180f);
            M.Motor.PrepareToSit(yaw);
            groundPosition = M.transform.position;
            seatPosition = seat;
            movingToSeat = true;
        }
        else if (Item != null) M.Motor.Face(Item.transform.position);

        if (r.Hide)
        {
            // Into the tent: shrink away, Zzz from the tent
            hidden = true;
            M.SetHidden(true);
            M.Fx.Loop(MascotFx.Kind.Zzz, true, Item != null ? Item.transform : null, Vector3.up * 0.8f);
        }
        if (!string.IsNullOrEmpty(r.Enter))
        {
            M.Anim.Play(r.Enter, 0.25f);
            phase = Phase.Entering;
            phaseEnds = Time.time + Mathf.Max(0.6f, M.Anim.Length(r.Enter) - 0.25f);
            if (r.Enter == "Sit_Enter") phaseEnds = Time.time + 0.6f;
        }
        else StartLoop();
        if (r.WobbleItem && Item != null) Wobble(Item);
    }

    void UpdateSeatPosition()
    {
        // Sit_Enter is a standing clip. Wait for the first seated pose to be evaluated.
        if (!sitStart.HasValue)
        {
            if (!M.Anim.IsPlayingOrBlendingTo("Sit_Loop") && !M.Anim.IsPlayingOrBlendingTo(r.Loop)) return;
            sitStart = Time.time + Mathf.Max(0f, M.Config.SitDelay);
        }

        float elapsed = Time.time - sitStart.Value;
        if (elapsed < 0f) return;
        float seconds = M.Config.SitLerpDuration;
        float progress = seconds > 0f ? Mathf.Clamp01(elapsed / seconds) : 1f;
        M.transform.position = Vector3.Lerp(groundPosition, seatPosition, progress);
        seated = true;
        movingToSeat = progress < 1f;
    }

    void StartLoop()
    {
        phase = Phase.Looping;
        M.Anim.Play(r.Loop, 0.4f);
        loopEnds = Time.time + (endRequested ? 0f : duration);
        ScheduleVariation();
        if (r.LookAtItem && Item != null) M.Look.LookAt(Item.transform.position + Vector3.up * (r.LookUp ? 1.2f : 0.3f));
        else if (r.LookUp) M.Look.LookAt(M.transform.position + M.transform.forward * 2f + Vector3.up * 3f);
        if (r.Fx.HasValue && !hidden)
        {
            if (r.Fx == MascotFx.Kind.CastGlow) M.Fx.Loop(MascotFx.Kind.CastGlow, true, M.WandTip);
            else M.Fx.Loop(r.Fx.Value, true, M.transform, Vector3.up * 1.0f);
        }
    }

    void ScheduleVariation()
    {
        nextVariation = r.Variations != null && r.Variations.Length > 0
            ? Time.time + Random.Range(r.VariationEvery.x, r.VariationEvery.y) : float.MaxValue;
    }

    public override void Tick(float dt)
    {
        if (Done) return;
        if (movingToSeat && !endRequested) UpdateSeatPosition();
        switch (phase)
        {
            case Phase.Going:
                break;
            case Phase.Entering:
                if (Time.time >= phaseEnds) StartLoop();
                break;
            case Phase.Looping:
                if (Time.time >= nextVariation)
                {
                    string v = r.Variations[Random.Range(0, r.Variations.Length)];
                    if (M.Anim.IsUpper(v)) M.Anim.PlayUpper(v);
                    else
                    {
                        // A one-shot on the base layer, then back to the loop
                        M.Anim.Play(v, 0.25f);
                        M.ReturnToAfter(r.Loop, M.Anim.Length(v) - 0.3f);
                    }
                    if (v == "SkipStone" && Item != null) M.Fx.Burst(MascotFx.Kind.Sparkles, Item.transform.position + Vector3.up * 0.1f);
                    ScheduleVariation();
                }
                if (Time.time >= loopEnds) StartExit();
                break;
            case Phase.Exiting:
                if (Time.time >= phaseEnds) Finish();
                break;
        }
    }

    /// <summary>Finish now, the gentle way (waking from a nap: a stretch, then the exit).</summary>
    public void EndSoon()
    {
        if (Done || phase == Phase.Exiting) return;
        endRequested = true;
        if (phase == Phase.Going) { M.Motor.Stop(); Done = true; return; }
        loopEnds = Time.time;
        if (r.Sleep && seated && phase == Phase.Looping)
        {
            M.Fx.Loop(MascotFx.Kind.Zzz, false);
            M.Anim.Play("Sit_Stretch", 0.3f);
            loopEnds = Time.time + Mathf.Max(0.5f, M.Anim.Length("Sit_Stretch") - 0.3f);
            nextVariation = float.MaxValue;
        }
        else if (phase == Phase.Entering) phaseEnds = Time.time;
    }

    void StartExit()
    {
        StopEffects();
        phase = Phase.Exiting;
        movingToSeat = false;
        if (hidden) { hidden = false; M.SetHidden(false); }
        if (!string.IsNullOrEmpty(r.Exit))
        {
            M.Anim.Play(r.Exit, 0.3f);
            float len = r.Exit == "Sit_Exit" ? 0.7f : Mathf.Max(0.6f, M.Anim.Length(r.Exit) - 0.3f);
            phaseEnds = Time.time + len;
        }
        else phaseEnds = Time.time;
    }

    void Finish()
    {
        if (seated) { seated = false; M.Motor.SnapToGround(); }
        M.Anim.Play("Idle", 0.3f);
        Done = true;
    }

    void StopEffects()
    {
        M.Look.Clear();
        if (r.Fx.HasValue) M.Fx.Loop(r.Fx.Value, false);
        M.CancelReturn();
    }

    public override void Exit(bool interrupted)
    {
        if (!interrupted) return;
        Done = true;
        StopEffects();
        M.Motor.Stop();
        if (hidden) { hidden = false; M.SetHidden(false); }
        if (seated) { seated = false; M.Motor.SnapToGround(0.2f); }
        M.Anim.Play("Idle", 0.3f);
    }

    public override bool StillValid()
    {
        if (bench && (Item == null || Item.Turns != initialTurns)) return false;
        if (Item == null) return true; // free-cell activity
        if (Id == "AdmirePlant" && Item.Stage >= GardenPlant.Harvestable) return true; // ready now: finish admiring
        if (Item.Cell != itemCell) return false;
        var c = M.Designer.GetCell(itemCell);
        if (c == null) return false;
        if (Item.IsTile) return c.Tiles.Contains(Item);
        return c.Occupant == Item;
    }

    static void Wobble(GardenItem item)
    {
        // Visual only, like the item's own wobble when clicked
        Transform model = item.transform.childCount > 0 ? item.transform.GetChild(0) : item.transform;
        model.DOKill(true);
        model.DOPunchScale(new Vector3(0.12f, -0.15f, 0.12f), 0.35f, 6, 0.6f).SetLink(model.gameObject);
    }
}

/// <summary>Stand, breathe, look around (section 5, priority 5). Variations every 6–15 s.</summary>
public class IdleActivity : MascotActivity
{
    readonly float duration;
    float ends, nextVariation;
    readonly bool sleepy;

    public override bool IsIdle => true;
    public override int Priority => 5;

    public IdleActivity(float duration, bool sleepy) { Id = "Idle"; this.duration = duration; this.sleepy = sleepy; }

    protected override void Enter()
    {
        ends = Time.time + duration;
        if (M.Anim.Current != "Idle") M.Anim.Play("Idle", 0.3f);
        nextVariation = Time.time + (sleepy ? 1f : Random.Range(M.Config.IdleVariationEvery.x, M.Config.IdleVariationEvery.y) * 0.5f);
    }

    public override void Tick(float dt)
    {
        if (Time.time >= ends && !M.Motor.Moving) { Done = true; return; }
        if (Time.time < nextVariation || M.Motor.Moving || M.Motor.Teleporting) return;
        nextVariation = Time.time + Random.Range(M.Config.IdleVariationEvery.x, M.Config.IdleVariationEvery.y);
        string v = M.PickIdleVariation(sleepy);
        if (v == null) return;
        M.Anim.Play(v, 0.25f);
        M.ReturnToAfter("Idle", M.Anim.Length(v) - 0.3f);
        if (v == "Idle_FootTap") M.Fx.Burst(MascotFx.Kind.Notes, M.transform.position + Vector3.up * 1.1f);
    }

    public override void Exit(bool interrupted)
    {
        M.CancelReturn();
        if (interrupted && M.Anim.Current != "Idle") M.Anim.Play("Idle", 0.25f);
    }
}

/// <summary>
/// Wander between activities: walk to a few nearby cells, pausing at each to look around (an idle activity,
/// so points of interest still interrupt it). Uses only walkable cells, never a teleport.
/// </summary>
public class StrollActivity : MascotActivity
{
    readonly List<Vector2Int> stops;
    int next;
    float pauseEnds = -1f;
    bool walking;

    public override bool IsIdle => true;
    public override int Priority => 5;

    public StrollActivity(List<Vector2Int> stops) { Id = "Stroll"; this.stops = stops; }

    protected override void Enter() => WalkNext();

    void WalkNext()
    {
        if (next >= stops.Count) { Done = true; return; }
        walking = true;
        if (!M.Motor.GoTo(stops[next++], Arrived)) { walking = false; WalkNext(); }
    }

    void Arrived()
    {
        walking = false;
        var c = M.Config;
        pauseEnds = Time.time + Random.Range(c.StrollPause.x, c.StrollPause.y);
        // Sometimes a little look around at the stop
        if (Random.value < 0.3f && M.Anim.Current == "Idle")
        {
            M.Anim.Play("Idle_LookAround", 0.25f);
            M.ReturnToAfter("Idle", Mathf.Min(M.Anim.Length("Idle_LookAround") - 0.3f, pauseEnds - Time.time));
        }
    }

    public override void Tick(float dt)
    {
        if (walking || M.Motor.Moving || M.Motor.Teleporting) return;
        if (pauseEnds >= 0f && Time.time >= pauseEnds) { pauseEnds = -1f; M.CancelReturn(); WalkNext(); }
    }

    public override void Exit(bool interrupted)
    {
        M.CancelReturn();
        if (interrupted && M.Anim.Current != "Idle" && M.Anim.Current != "Walk") M.Anim.Play("Idle", 0.25f);
    }
}

/// <summary>
/// Water a growing plant with a spell (section 13): walk (or teleport) next to it, or to the nearest free cell when
/// nothing next to it is free, cast at it, and the plant is watered for real through GardenDesigner.WaterPlant.
/// </summary>
public class WaterActivity : MascotActivity
{
    readonly Vector2Int standCell, itemCell;
    float castStarted = -1f;
    bool watered;

    // Seconds into the cast: the water lands, she stops casting, the activity ends
    const float LandsAt = 1.2f, CastEndsAt = 2.4f, EndsAt = 3.4f;

    public WaterActivity(GardenItem plant, Vector2Int standCell)
    {
        Id = "WaterPlant"; Item = plant; this.standCell = standCell; itemCell = plant.Cell;
    }

    protected override void Enter()
    {
        if (!M.Motor.GoTo(standCell, Arrived)) Done = true;
    }

    void Arrived()
    {
        if (Done || Item == null) { Done = true; return; }
        if (!M.Designer.NeedsWater(Item)) { Done = true; return; } // the player got there first
        castStarted = Time.time;
        Vector3 target = Item.transform.position + Vector3.up * 0.25f;
        M.Motor.Face(Item.transform.position);
        M.Look.LookAt(target, CastEndsAt);
        M.Look.Point(target, CastEndsAt);
        M.Anim.Play("Cast_Loop", 0.25f);
        M.Fx.Loop(MascotFx.Kind.CastGlow, true, M.WandTip);
    }

    public override void Tick(float dt)
    {
        if (castStarted < 0f || Done) return;
        float t = Time.time - castStarted;
        if (!watered && t >= LandsAt)
        {
            watered = true;
            if (Item != null && M.Designer.WaterPlant(Item, byMascot: true))
                M.Fx.Burst(MascotFx.Kind.Sparkles, Item.transform.position + Vector3.up * 0.4f);
        }
        if (t >= CastEndsAt && M.Anim.Current == "Cast_Loop")
        {
            M.Fx.Loop(MascotFx.Kind.CastGlow, false);
            M.Anim.Play("Idle", 0.3f);
            M.Anim.PlayUpper("React_Nod");
        }
        if (t >= EndsAt) Done = true;
    }

    public override bool StillValid() => Item != null && Item.Cell == itemCell;

    public override void Exit(bool interrupted)
    {
        M.Fx.Loop(MascotFx.Kind.CastGlow, false);
        M.Look.Clear();
        if (interrupted && M.Anim.Current == "Cast_Loop") M.Anim.Play("Idle", 0.25f);
    }
}

/// <summary>Step aside from the player's drag (section 5.1). Hops or walks, or teleports when stuck.</summary>
public class MakeWayActivity : MascotActivity
{
    readonly Vector3 awayFrom;
    public override int Priority => 1;

    public MakeWayActivity(Vector3 awayFrom) { Id = "MakeWay"; this.awayFrom = awayFrom; }

    protected override void Enter()
    {
        M.Anim.StopUpper();
        if (!M.Motor.NearestFreeCell(awayFrom, M.Config.MakeWayDistance, out var cell)) { Done = true; return; }
        M.Look.LookAt(awayFrom, 1.5f);
        // Walk (no hurry: it's a lofi garden), teleport when the path is long
        if (!M.Motor.GoTo(cell, () => Done = true)) Done = true;
    }

    public override void Tick(float dt) { }

    public override void Exit(bool interrupted) { if (interrupted) M.Motor.Stop(); }
}

/// <summary>Gentle hint (section 5.3): walk next to it, admire or point, glance at the camera once, go back.</summary>
public class PoiActivity : MascotActivity
{
    readonly Vector2Int standCell;
    float started = -1f;
    bool glanced, crouched;
    Vector2Int itemCell;

    public PoiActivity(GardenItem item, Vector2Int standCell) { Id = "Hint"; Item = item; this.standCell = standCell; itemCell = item.Cell; }

    protected override void Enter()
    {
        if (!M.Motor.GoTo(standCell, Arrived)) Done = true;
    }

    void Arrived()
    {
        if (Done) return;
        started = Time.time;
        M.Motor.Face(Item.transform.position);
        M.Look.LookAt(Item.transform.position + Vector3.up * 0.3f);
        crouched = Item.Kind == GardenItemKind.Plant || Item.Kind == GardenItemKind.Coin;
        if (crouched) { M.Anim.Play("Crouch_Enter", 0.25f); M.ReturnToAfter("Crouch_Loop", M.Anim.Length("Crouch_Enter") - 0.3f); }
        else { M.Anim.PlayUpper("React_Point"); M.Look.Point(Item.transform.position + Vector3.up * 0.3f, M.Anim.UpperLength("React_Point")); }
    }

    public override void Tick(float dt)
    {
        if (started < 0f || Done) return;
        float t = Time.time - started;
        if (!glanced && t >= M.Config.PoiGlanceAfter)
        {
            glanced = true;
            M.Look.LookAt(M.Designer.Cam.transform.position, 1.5f);
        }
        if (t >= M.Config.PoiDuration)
        {
            if (crouched) { M.CancelReturn(); M.Anim.Play("Crouch_Exit", 0.25f); M.ReturnToAfter("Idle", M.Anim.Length("Crouch_Exit") - 0.3f); }
            M.Look.Clear();
            Done = true;
        }
    }

    public override void Exit(bool interrupted)
    {
        if (!interrupted) return;
        M.Motor.Stop();
        M.Look.Clear();
        M.CancelReturn();
        M.Anim.Play("Idle", 0.25f);
    }

    public override bool StillValid() => Item != null && Item.Cell == itemCell && M.Designer.GetCell(itemCell)?.Occupant == Item;
}

/// <summary>A full-body reaction (jump, celebrate) on the Base layer; she turns to the event first.</summary>
public class ReactionActivity : MascotActivity
{
    readonly string clip;
    readonly Vector3? at;
    float ends;
    public override int Priority => 2;

    public ReactionActivity(string clip, Vector3? at) { Id = clip; this.clip = clip; this.at = at; }

    protected override void Enter()
    {
        M.Motor.Stop();
        if (at.HasValue) { M.Motor.Face(at.Value); M.Look.LookAt(at.Value + Vector3.up * 0.3f, 2f); }
        M.Anim.Play(clip, 0.2f);
        ends = Time.time + Mathf.Max(1f, M.Anim.Length(clip) - 0.3f);
    }

    public override void Tick(float dt)
    {
        if (Time.time >= ends) { M.Anim.Play("Idle", 0.3f); Done = true; }
    }

    public override void Exit(bool interrupted) { if (interrupted) M.Anim.Play("Idle", 0.25f); }
}
