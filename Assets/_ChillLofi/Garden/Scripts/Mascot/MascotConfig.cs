using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tuning for the garden mascot (MASCOT_SYSTEM.md): speeds, cooldowns, weights and context multipliers.
/// Lives at Resources/Mascot/MascotConfig.asset; a default instance is used when the asset is missing.
/// </summary>
[CreateAssetMenu(menuName = "ChillLofi/Garden/Mascot Config", fileName = "MascotConfig")]
public class MascotConfig : ScriptableObject
{
    [Header("Movement (section 9)")]
    [Tooltip("Cells per second while walking.")]
    public float WalkSpeed = 0.6f;
    public float RunSpeed = 1.0f;
    [Tooltip("Ground speed of the Walk clip at playback 1, in m/s at her scale. 0: measured from the clip.")]
    public float WalkClipSpeed = 0f;
    public float TurnTime = 0.2f;
    public float HopTime = 0.5f;
    public float HopHeight = 0.3f;
    [Tooltip("Paths longer than this teleport instead.")]
    public int TeleportBeyondCells = 12;
    public int MaxPathVisits = 400;
    public float TeleportTime = 0.6f;
    [Tooltip("Height of her hips above her feet while sitting, at her scale (sit clips put the hips this high).")]
    public float SitHipHeight = 0.25f;
    [Tooltip("Seconds to stay on the ground after the seated pose starts blending in.")]
    [Min(0f)] public float SitDelay = 0.1f;
    [Tooltip("Seconds to move from the ground to the seat. Zero snaps to the seat after the delay.")]
    [Min(0f)] public float SitLerpDuration = 0.35f;

    [Header("Brain (section 5)")]
    public float BrainHz = 2f;
    [Tooltip("Idle seconds between two activities.")]
    public Vector2 IdleBetween = new Vector2(3f, 7f);
    [Tooltip("Chance the gap between two activities is a stroll instead of standing (halved in calm mode or focus).")]
    [Range(0f, 1f)] public float StrollChance = 0.75f;
    [Tooltip("Stops per stroll (min, max).")]
    public Vector2Int StrollStops = new Vector2Int(1, 3);
    [Tooltip("How far each stop is, in walking steps from where the stroll starts (max ≤ half of TeleportBeyondCells).")]
    public Vector2Int StrollCells = new Vector2Int(1, 4);
    [Tooltip("Seconds she pauses at each stop.")]
    public Vector2 StrollPause = new Vector2(1f, 3.5f);
    [Tooltip("Real seconds between two of her waterings (min, max). The player's own watering doesn't count.")]
    public Vector2 WaterEvery = new Vector2(60f, 150f);
    [Tooltip("Activity durations are scaled by this outside focus sessions (shorter stays, more walking).")]
    public float ActivityDurationScale = 0.6f;
    [Tooltip("Seconds between idle variations (look around, yawn...).")]
    public Vector2 IdleVariationEvery = new Vector2(6f, 15f);
    public float MakeWayRadius = 2f;
    public float MakeWayDistance = 3f;
    public float NoveltyRecentSeconds = 300f;
    public float NoveltyRecentMultiplier = 0.2f;
    public float NoveltyOlderSeconds = 900f;
    public float NoveltyOlderMultiplier = 0.6f;
    public float DistanceFalloffCells = 8f;
    public int PickAmongTop = 5;

    [Header("Reactions (section 5.2)")]
    [Tooltip("At most one reaction every this many seconds, whatever the event.")]
    public float ReactionGap = 8f;
    public List<ReactionRule> Reactions = ReactionRule.Defaults();

    [Header("Points of interest (section 5.3)")]
    public float PoiCooldown = 180f;
    public float PoiGlanceAfter = 6f;
    public float PoiDuration = 8f;

    [Header("Context (section 6)")]
    [Tooltip("No input for this long (and no focus session): she gets sleepy and naps.")]
    public float SleepyAfter = 600f;
    public int NightStartsHour = 19;
    public int NightEndsHour = 6;
    public Vector2 FocusActivityDuration = new Vector2(60f, 180f);
    [Tooltip("Chance an idle variation is a foot tap to the music (breaks only, music playing).")]
    public float MusicTapChance = 0.25f;
    public List<ActivityRule> Activities = ActivityRule.Defaults();

    [Header("Fader (section 9)")]
    public float FadedAlpha = 0.35f;
    public float FadeChecksPerSecond = 4f;

    [Header("Debug")]
    public bool LogDecisions = true;

    public ReactionRule Reaction(string evt)
    {
        foreach (var r in Reactions) if (r.Event == evt) return r;
        return null;
    }

    public ActivityRule Activity(string id)
    {
        foreach (var a in Activities) if (a.Id == id) return a;
        return null;
    }

    static MascotConfig loaded;
    public static MascotConfig Load()
    {
        if (loaded != null) return loaded;
        loaded = Resources.Load<MascotConfig>("Mascot/MascotConfig");
        if (loaded == null) loaded = CreateInstance<MascotConfig>();
        return loaded;
    }
}

/// <summary>One row of the reaction table in section 5.2.</summary>
[Serializable]
public class ReactionRule
{
    public string Event;
    [Tooltip("Animator state(s), played in order. Upper-layer states play over whatever she is doing.")]
    public string[] Clips;
    [Tooltip("Picked at random instead of Clips, half the time (e.g. clap or cheer).")]
    public string[] AltClips;
    public float Cooldown = 30f;
    [Tooltip("Only within this many cells of her (0: any distance).")]
    public float MaxCells;
    [Tooltip("Only when she and the target are both on screen.")]
    public bool OnScreen;
    [Tooltip("Still played during a focus session (with smaller gestures).")]
    public bool DuringFocus;
    [Tooltip("Ignores the overall reaction gap (and doesn't restart it).")]
    public bool IgnoresGap;

    public ReactionRule() { }
    public ReactionRule(string evt, float cooldown, params string[] clips) { Event = evt; Cooldown = cooldown; Clips = clips; }

    public static List<ReactionRule> Defaults() => new List<ReactionRule>
    {
        new ReactionRule("PotItem", 20f, "React_Surprised", "React_Clap") { MaxCells = 6f, OnScreen = true },
        new ReactionRule("RareItem", 0f, "React_Cheer") { DuringFocus = true },
        new ReactionRule("Harvest", 30f, "React_Clap") { AltClips = new[] { "React_Cheer" }, OnScreen = true, DuringFocus = true },
        new ReactionRule("Harvestable", 60f, "React_Point") { OnScreen = true },
        new ReactionRule("SeedPlanted", 45f, "React_Nod") { MaxCells = 5f },
        new ReactionRule("Watered", 30f, "React_WandFlick") { MaxCells = 5f },
        new ReactionRule("BoxArrived", 60f) { Clips = new string[0] },
        new ReactionRule("BoxOpened", 30f, "React_Surprised", "React_Giggle") { OnScreen = true },
        new ReactionRule("Visitor", 60f, "React_Wave") { MaxCells = 4f },
        new ReactionRule("Placed", 40f, "React_Nod") { MaxCells = 3f },
        new ReactionRule("SessionDone", 0f, "React_Celebrate") { DuringFocus = true, IgnoresGap = true },
        new ReactionRule("BreakStart", 0f, "React_Wave") { IgnoresGap = true },
        new ReactionRule("Clicked", 3f, "React_Giggle") { IgnoresGap = true },
        new ReactionRule("Oops", 0f, "React_Oops") { IgnoresGap = true },
    };
}

/// <summary>Weight and context multipliers for one activity (section 6: "SitRead: Focus ×3, Break ×1, Night ×1.5").</summary>
[Serializable]
public class ActivityRule
{
    public string Id;
    public float Weight = 1f;
    public float Focus = 1f, Break = 1f, Night = 1f, Day = 1f;
    public Vector2 Duration = new Vector2(30f, 90f);

    public ActivityRule() { }
    public ActivityRule(string id, float weight, float focus, float brk, float night, float day, float minS, float maxS)
    { Id = id; Weight = weight; Focus = focus; Break = brk; Night = night; Day = day; Duration = new Vector2(minS, maxS); }

    public static List<ActivityRule> Defaults() => new List<ActivityRule>
    {
        //                 id               weight focus break night  day   min   max
        new ActivityRule("SitRead",        2.0f, 3.0f, 1.0f, 1.5f, 1.0f, 40f, 90f),
        new ActivityRule("SitTea",         1.5f, 0.3f, 2.0f, 0.5f, 1.0f, 30f, 60f),
        new ActivityRule("Nap",            1.0f, 0.0f, 0.5f, 3.0f, 0.1f, 40f, 90f),
        new ActivityRule("SitOnTop",       1.0f, 1.5f, 1.0f, 1.0f, 1.0f, 25f, 60f),
        new ActivityRule("WarmHands",      1.0f, 1.0f, 1.0f, 2.0f, 0.5f, 20f, 45f),
        new ActivityRule("SitByFire",      1.0f, 1.5f, 1.0f, 2.5f, 0.3f, 30f, 80f),
        new ActivityRule("ReadByLight",    1.5f, 2.0f, 1.0f, 2.0f, 0.0f, 30f, 70f),
        new ActivityRule("WatchBees",      1.0f, 0.5f, 1.5f, 0.2f, 1.0f, 15f, 35f),
        new ActivityRule("PatScarecrow",   0.7f, 0.2f, 1.5f, 0.5f, 1.0f, 6f, 10f),
        new ActivityRule("LookUp",         0.7f, 0.5f, 1.0f, 1.0f, 1.0f, 10f, 25f),
        new ActivityRule("CheckSundial",   0.7f, 0.5f, 1.0f, 0.1f, 1.0f, 8f, 15f),
        new ActivityRule("LeanOnTree",     1.0f, 1.0f, 1.0f, 0.7f, 1.0f, 20f, 50f),
        new ActivityRule("NapUnderTree",   0.8f, 0.0f, 0.7f, 2.5f, 0.3f, 40f, 90f),
        new ActivityRule("CrouchInspect",  0.8f, 0.7f, 1.2f, 0.5f, 1.0f, 10f, 25f),
        new ActivityRule("NapInTent",      1.2f, 0.0f, 0.3f, 3.0f, 0.0f, 60f, 120f),
        new ActivityRule("LookAtWater",    0.8f, 1.0f, 1.0f, 0.8f, 1.0f, 12f, 30f),
        new ActivityRule("SkipStone",      0.6f, 0.2f, 1.5f, 0.3f, 1.0f, 8f, 14f),
        new ActivityRule("AdmirePlant",    1.2f, 1.0f, 1.2f, 0.6f, 1.0f, 10f, 25f),
        new ActivityRule("WaterPlant",     6.0f, 1.0f, 1.2f, 0.7f, 1.0f, 3f, 4f),
        new ActivityRule("StirPot",        0.8f, 0.8f, 1.0f, 1.0f, 1.0f, 12f, 30f),
        new ActivityRule("PracticeSpell",  1.0f, 0.5f, 1.5f, 1.0f, 1.0f, 15f, 35f),
        new ActivityRule("Sweep",          0.7f, 0.8f, 1.0f, 0.5f, 1.0f, 15f, 30f),
        new ActivityRule("Journal",        0.8f, 2.0f, 0.8f, 1.0f, 1.0f, 30f, 70f),
        new ActivityRule("Stretch",        0.5f, 0.3f, 1.5f, 0.5f, 1.0f, 8f, 14f),
        new ActivityRule("LookAtSky",      0.6f, 0.5f, 1.0f, 2.0f, 1.0f, 10f, 25f),
    };
}
