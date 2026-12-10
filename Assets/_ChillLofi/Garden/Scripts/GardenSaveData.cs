using System;
using System.Collections.Generic;

/// <summary>The garden island inside SaveData. Plain data only, ids refer to GardenCatalog.</summary>
[Serializable]
public class GardenSaveData
{
    /// <summary>Starter layout version; older saves are rebuilt with the new starter island.</summary>
    public const int CurrentVersion = 2;

    /// <summary>False until the starter island is built once.</summary>
    public bool Initialized;
    public int Version;
    /// <summary>Coins fed to the pot that have not become an item yet (no free cell at the time).</summary>
    public int PotCharge;
    /// <summary>Items the pot has made, drives tile refills.</summary>
    public int PotSpawns;
    /// <summary>Seconds the cheat has skipped; added to real time (GardenClock).</summary>
    public double ClockOffset;
    /// <summary>When the next mystery box arrives (GardenClock seconds).</summary>
    public double NextBoxAt;
    /// <summary>Mystery boxes waiting in the HUD to be dropped on the island.</summary>
    public int BoxesWaiting;
    /// <summary>Step of the first-time guide (0 = first; GardenHUD.GuideSteps.Length = finished).</summary>
    public int GuideStep;
    public List<GardenCellSave> Cells = new List<GardenCellSave>();
    /// <summary>Tiles waiting in the stack, in order: tile id and how many.</summary>
    public List<GardenQueueSave> Queue = new List<GardenQueueSave>();

    public void Repair()
    {
        Cells ??= new List<GardenCellSave>();
        Queue ??= new List<GardenQueueSave>();
        foreach (var c in Cells)
        {
            c.Tiles ??= new List<string>();
            c.Stored ??= new List<GardenQueueSave>();
            c.Contents ??= new List<string>();
        }
    }
}

[Serializable]
public class GardenCellSave
{
    public int X;
    public int Y;
    /// <summary>Tile ids bottom to top.</summary>
    public List<string> Tiles = new List<string>();
    /// <summary>Item, pot or coin on top; null when free.</summary>
    public string Item;
    /// <summary>Coins resting on top of the item (or stacked on a coin).</summary>
    public int Coins;
    public int Turns;
    public bool LightOn = true;
    /// <summary>Plant stage.</summary>
    public int Stage;
    /// <summary>Plant stage end or seed pot ready time (GardenClock seconds).</summary>
    public double TimerEndsAt;
    /// <summary>Plant: when watering works again.</summary>
    public double WaterReadyAt;
    /// <summary>Chest contents.</summary>
    public List<GardenQueueSave> Stored = new List<GardenQueueSave>();
    /// <summary>Mystery box contents.</summary>
    public List<string> Contents = new List<string>();
}

[Serializable]
public class GardenQueueSave
{
    public string Tile;
    public int Count;
}
