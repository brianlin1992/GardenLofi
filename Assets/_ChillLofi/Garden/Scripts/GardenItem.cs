using System;
using System.Collections.Generic;
using UnityEngine;

// New kinds are added at the end: prefabs store the number
public enum GardenItemKind
{
    Tile,       // ground block; stacks up to GardenGrid.MaxHeight
    Item,       // decoration that sits on a tile
    Generator,  // the pot: eats coins and spits out items
    Coin,       // click to feed the pot
    SeedPot,    // makes a seed packet, then cools down
    Seed,       // drag onto a garden bed to plant
    Plant,      // grows through GardenPlant stages, harvest when in bloom
    Produce,    // harvested flowers: draggable, fits in the chest
    Chest,      // drop items on it to store them
    MysteryBox, // click to pop its contents out
}

public enum GardenInteraction
{
    None,
    Spin,       // weathervane, sundial: turns when clicked
    Wobble,     // scarecrow, bucket, beehive: shakes when clicked
    Toggle,     // light sources: switches the light on/off
}

/// <summary>
/// Data on every garden prefab (Resources/GardenModules). Works with Exoa's ModuleController on the same
/// object, so garden items keep the RoomEditor outline and ghost behaviour.
/// </summary>
[DisallowMultipleComponent]
public class GardenItem : MonoBehaviour
{
    [Tooltip("Stable id, used by saves. Same as the prefab name.")]
    public string Id;
    public GardenItemKind Kind = GardenItemKind.Item;
    public string DisplayName;

    [Header("Score")]
    [Tooltip("Comfort this item adds to the garden.")]
    public int Comfort = 1;
    [Tooltip("Tile id this item must stand on (e.g. crops need soil). Empty: any tile except water.")]
    public string RequiredTile;
    [Tooltip("Extra comfort for each neighbouring item with one of these ids (e.g. beehive next to flowers).")]
    public string[] LovesNeighbours;

    [Header("Light")]
    [Tooltip("Cells within this distance are lit (warm tint, +1 comfort for items standing there). 0: no light.")]
    public float LightRadius;

    [Header("Generator")]
    [Tooltip("Relative chance the pot spawns this item. 0: never from the pot.")]
    public float PotWeight = 1f;

    public GardenInteraction Interaction = GardenInteraction.None;

    [Tooltip("Flat top: a dragged coin can rest on it (coins stack on coins).")]
    public bool CoinsOnTop;

    [Header("Seeds and seed pot")]
    [Tooltip("Seed: the plant id it grows into.")]
    public string GrowsInto;
    [Tooltip("Seed pot: seconds between seed packets.")]
    public float Cooldown = 45f;
    [Tooltip("Seed pot: the seed ids it can make.")]
    public string[] Drops;

    // ---------- runtime state (saved through GardenCellSave) ----------
    [HideInInspector] public Vector2Int Cell;
    [HideInInspector] public int Level;      // tiles: stack index; items: unused
    [HideInInspector] public int Turns;      // quarter turns around Y
    [HideInInspector] public bool LightOn = true;
    /// <summary>Plants: growth stage (GardenPlant.Stage*).</summary>
    [NonSerialized] public int Stage;
    /// <summary>Plants: when the current stage ends. Seed pot: when the next seeds are ready. GardenClock seconds.</summary>
    [NonSerialized] public double TimerEndsAt;
    /// <summary>Plants: when watering works again. GardenClock seconds.</summary>
    [NonSerialized] public double WaterReadyAt;
    /// <summary>Chest: stored item ids and counts.</summary>
    [NonSerialized] public List<GardenQueueSave> Stored = new List<GardenQueueSave>();
    /// <summary>Coins on a pile: small random shift (x, z) and twist (degrees), so a pile looks hand-stacked.</summary>
    [NonSerialized] public Vector3 PileJitter;
    [NonSerialized] public bool HasPileJitter;
    /// <summary>Mystery box: item ids still inside.</summary>
    [NonSerialized] public List<string> Contents = new List<string>();
    /// <summary>Last lit tint applied to this tile (-1 none yet); a change rebakes its billboard.</summary>
    [NonSerialized] public int TintState = -1;

    public bool IsTile => Kind == GardenItemKind.Tile;
    public bool EmitsLight => LightRadius > 0f && LightOn;
    public string Title => string.IsNullOrEmpty(DisplayName) ? Id : DisplayName;

    /// <summary>Things the player can carry into the chest.</summary>
    public bool IsStorable => Kind == GardenItemKind.Item || Kind == GardenItemKind.Produce || Kind == GardenItemKind.Seed;

    public int StoredCount()
    {
        int n = 0;
        foreach (var s in Stored) n += s.Count;
        return n;
    }
}
