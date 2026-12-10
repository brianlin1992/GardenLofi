using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

/// <summary>
/// One save slot: file metadata, progress flags and the game's own fields.
///
/// Rules for adding fields:
/// - Plain serializable data only (no UnityEngine.Object references); IDs refer to game data.
/// - New fields need a default in their initialiser; old saves simply lack them.
/// - Renaming or changing the meaning of a field: bump CurrentSchemaVersion and convert in Migrate().
/// </summary>
[Serializable]
public class SaveData
{
    public const int CurrentSchemaVersion = 1;

    static SaveData _current;
    [JsonIgnore]
    public static SaveData Current
    {
        get => _current;
        set
        {
            _current = value;
#if UNITY_EDITOR
            var display = UnityEngine.Object.FindFirstObjectByType<SaveDataDisplay>();
            if (display != null)
                display.SetSaveData(value);
#endif
        }
    }

    static long NowUnix => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    #region Meta
    public int SchemaVersion = CurrentSchemaVersion;
    public string GameVersion;
    public int Slot;
    public long CreatedUnixTime;
    /// <summary>Time of the last write. Also the reference point for offline progression.</summary>
    public long SaveUnixTime;
    public long SaveCnt;
    public double PlayTimeSeconds;
    public string PlayerName = "Player";
    #endregion

    #region Game data
    // Add ChillLofi's own fields here.
    public int Money;
    /// <summary>Room editor: items per tab the player has seen, for the "new" badges.</summary>
    public Dictionary<string, int> RoomEditorItemCount = new Dictionary<string, int>();
    /// <summary>Garden scene: the island, its pot and the tile stack.</summary>
    public GardenSaveData Garden = new GardenSaveData();
    /// <summary>Music: unlocked tracks and ambient layers (MusicUnlocks).</summary>
    public MusicProgress Music = new MusicProgress();
    #endregion

    #region Progress flags
    public List<string> TutorialDone = new List<string>();
    /// <summary>Generic one-shot flags (dialog shown, ...).</summary>
    public Dictionary<string, bool> Triggers = new Dictionary<string, bool>();
    #endregion

    #region Lifecycle
    public void SetupNewData()
    {
        long now = NowUnix;
        CreatedUnixTime = now;
        SaveUnixTime = now;
        GameVersion = Application.version;
        SchemaVersion = CurrentSchemaVersion;
    }

    public void UpdateSaveTime()
    {
        SaveUnixTime = NowUnix;
        GameVersion = Application.version;
        SaveCnt++;
    }

    public bool IsValidForSave() => TutorialDone != null && Triggers != null;

    /// <summary>Called right after reading from disk: migrates, then repairs anything an old or damaged save lacks.</summary>
    public void AfterDeserialize()
    {
        if (SchemaVersion < CurrentSchemaVersion)
            Migrate(SchemaVersion);

        TutorialDone ??= new List<string>();
        Triggers ??= new Dictionary<string, bool>();
        RoomEditorItemCount ??= new Dictionary<string, int>();
        Garden ??= new GardenSaveData();
        Garden.Repair();
    }

    void Migrate(int fromVersion)
    {
        // Add a case per schema bump, e.g.:
        // if (fromVersion < 2) { ...convert v1 -> v2... }
        Debug.Log($"[SaveData] Migrated save schema {fromVersion} -> {CurrentSchemaVersion}");
        SchemaVersion = CurrentSchemaVersion;
    }
    #endregion

    #region Helpers
    public bool CheckAndTrigger(string key)
    {
        if (Triggers.TryGetValue(key, out var v)) return v;
        Triggers[key] = true;
        SaveLoad.MarkDirty();
        return false;
    }

    public bool HasTriggered(string key) => Triggers.TryGetValue(key, out var v) && v;

    public void ClearTrigger(string key)
    {
        if (Triggers.Remove(key))
            SaveLoad.MarkDirty();
    }
    #endregion
}
