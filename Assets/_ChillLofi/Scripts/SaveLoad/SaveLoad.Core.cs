using System;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

/// <summary>
/// Slot-based save system, ported from A2 (_A1/Scripts/SaveLoad) and reworked in N6:
/// - JSON (Newtonsoft) instead of BinaryFormatter: readable, diffable, survives renames/new fields,
///   and the same data can later be sent to the authoritative server.
/// - Saves to Application.persistentDataPath on every platform (WebGL maps it to IndexedDB).
/// - A2's old-save migration, Steam cloud cleanup and deprecated backup API are dropped.
/// - Data is refreshed through events instead of SaveData reaching into game systems:
///   systems write their state in OnBeforeSave and read it back in OnAfterLoad.
/// - Saves are batched: call MarkDirty() and SaveLoadRunner writes at most once per AutoSaveInterval,
///   plus on pause/quit (important for offline progression).
///
/// Files per slot: slot{n}.json (main), slot{n}_recovery.json (auto-repair), slot{n}_manual.json (player backup).
/// </summary>
public static partial class SaveLoad
{
    public const int MaxSaveSlot = 4;

    public static string SavePath => Path.Combine(Application.persistentDataPath, "SaveData");

    /// <summary>Raised before writing; systems copy their live state into the SaveData.</summary>
    public static event Action<SaveData> OnBeforeSave;
    /// <summary>Raised after a slot is loaded or created; systems rebuild their state from the SaveData.</summary>
    public static event Action<SaveData> OnAfterLoad;

    public static event Action OnFileCorruptedAndNoBackupSave;
    public static event Action OnSettingFileCorrupted;
    public static event Action<int, string> OnBackupSaveRecovered;

    public static int SlotIndex { get; private set; } = 1;
    public static bool IsLoaded => SaveData.Current != null;

    /// <summary>While true, Save() is ignored (ForceSave still writes). E.g. during cutscenes or a reset.</summary>
    public static bool PauseSave;

    /// <summary>Minimum seconds between automatic saves of a dirty slot.</summary>
    public static float AutoSaveInterval = 30f;

    public static bool IsDirty { get; private set; }
    public static float LastSaveRealtime { get; private set; }

    static readonly JsonSerializerSettings JsonSettings = new JsonSerializerSettings
    {
        // Replace, not merge, so collections initialised in field initialisers are not duplicated on load
        ObjectCreationHandling = ObjectCreationHandling.Replace,
        NullValueHandling = NullValueHandling.Ignore,
        MissingMemberHandling = MissingMemberHandling.Ignore,
#if UNITY_EDITOR
        Formatting = Formatting.Indented,
#else
        Formatting = Formatting.None,
#endif
    };

    // Reset statics when Enter Play Mode Options disable domain reload
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        SaveData.Current = null;
        SaveSetting.Current = null;
        SlotIndex = 1;
        PauseSave = false;
        IsDirty = false;
        LastSaveRealtime = 0;
        OnBeforeSave = null;
        OnAfterLoad = null;
        OnFileCorruptedAndNoBackupSave = null;
        OnSettingFileCorrupted = null;
        OnBackupSaveRecovered = null;
    }

    #region Paths & IO
    static string GetSlotFilePath(int slot) => Path.Combine(SavePath, $"slot{slot}.json");
    static string GetRecoveryFilePath(int slot) => Path.Combine(SavePath, $"slot{slot}_recovery.json");
    static string GetManualBackupFilePath(int slot) => Path.Combine(SavePath, $"slot{slot}_manual.json");
    static string SettingFilePath => Path.Combine(SavePath, "settings.json");

    public static bool IsValidSlot(int slot) => slot >= 1 && slot <= MaxSaveSlot;

    static void EnsureSaveDirectory()
    {
        if (!Directory.Exists(SavePath))
            Directory.CreateDirectory(SavePath);
    }

    static T TryReadJson<T>(string path) where T : class
    {
        if (!File.Exists(path))
            return null;
        try
        {
            return JsonConvert.DeserializeObject<T>(File.ReadAllText(path), JsonSettings);
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[SaveLoad] Failed to read {path}: {ex.Message}");
            return null;
        }
    }

    /// <summary>Writes to a temp file, then swaps it in, so a crash mid-write never leaves a half file.</summary>
    static bool TryWriteJson(string path, object data)
    {
        if (data == null)
            return false;
        EnsureSaveDirectory();
        string tempPath = path + ".tmp";
        try
        {
            File.WriteAllText(tempPath, JsonConvert.SerializeObject(data, JsonSettings));
            // Delete + Move rather than File.Replace, which WebGL's virtual file system does not support
            if (File.Exists(path))
                File.Delete(path);
            File.Move(tempPath, path);
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError($"[SaveLoad] Failed to write {path}: {ex.Message}");
            if (File.Exists(tempPath))
                File.Delete(tempPath);
            return false;
        }
    }

    static void DeleteFile(string path)
    {
        if (!File.Exists(path))
            return;
        File.Delete(path);
        Debug.Log($"[SaveLoad] Deleted {path}");
    }

    static SaveData TryLoadSaveFile(string path)
    {
        var data = TryReadJson<SaveData>(path);
        data?.AfterDeserialize();
        return data;
    }

    static bool IsNewer(SaveData a, SaveData b)
    {
        if (a == null) return false;
        if (b == null) return true;
        return a.SaveUnixTime > b.SaveUnixTime;
    }
    #endregion

    #region Save
    /// <summary>Flags the current slot as changed; SaveLoadRunner writes it within AutoSaveInterval.</summary>
    public static void MarkDirty()
    {
        if (IsLoaded)
            IsDirty = true;
    }

    /// <summary>Saves now unless saving is paused.</summary>
    public static void Save(bool refreshFromGame = true)
    {
#if DISABLE_SAVE
        return;
#endif
        if (PauseSave)
            return;
        ForceSave(refreshFromGame);
    }

    /// <summary>Saves now, ignoring PauseSave.</summary>
    public static void ForceSave(bool refreshFromGame = true)
    {
        var data = SaveData.Current;
        if (data == null || !IsValidSlot(SlotIndex))
        {
            Debug.LogWarning($"[SaveLoad] Nothing to save (slot {SlotIndex}, loaded {IsLoaded}).");
            return;
        }

        if (refreshFromGame)
        {
            OnBeforeSave?.Invoke(data);
            if (!data.IsValidForSave())
            {
                Debug.LogError("[SaveLoad] SaveData failed validation, save skipped.");
                return;
            }
        }

        data.Slot = SlotIndex;
        data.UpdateSaveTime();

        // Recovery first: if the main write fails or is interrupted, the next load restores from it
        if (TryWriteJson(GetRecoveryFilePath(SlotIndex), data))
            TryWriteJson(GetSlotFilePath(SlotIndex), data);

        IsDirty = false;
        LastSaveRealtime = Time.realtimeSinceStartup;
        ltDebug.Log($"[SaveLoad] Saved slot {SlotIndex} (#{data.SaveCnt})".AddColor("orange"));
    }
    #endregion

    #region Load
    public static void Load(int slot)
    {
        if (!IsValidSlot(slot))
            slot = 1;
        SlotIndex = slot;

        var data = ValidateAndFixSlot(slot);
        if (data == null)
        {
            NewGameAtSlot(slot);
            return;
        }

        SetCurrent(data);
    }

    /// <summary>Loads main and recovery files, repairs whichever is missing, corrupt or older.</summary>
    public static SaveData ValidateAndFixSlot(int slot)
    {
        string mainPath = GetSlotFilePath(slot);
        string recoveryPath = GetRecoveryFilePath(slot);

        SaveData mainSave = TryLoadSaveFile(mainPath);
        SaveData recoverySave = TryLoadSaveFile(recoveryPath);

        if (mainSave == null && File.Exists(mainPath))
        {
            Debug.LogWarning($"[SaveLoad] Main save corrupted, deleting: {mainPath}");
            DeleteFile(mainPath);
        }
        if (recoverySave == null && File.Exists(recoveryPath))
        {
            Debug.LogWarning($"[SaveLoad] Recovery save corrupted, deleting: {recoveryPath}");
            DeleteFile(recoveryPath);
        }

        if (IsNewer(recoverySave, mainSave))
        {
            Debug.LogWarning($"[SaveLoad] Main save at slot {slot} is missing or older, restoring recovery.");
            TryWriteJson(mainPath, recoverySave);
            OnBackupSaveRecovered?.Invoke(slot, recoveryPath);
            return recoverySave;
        }

        if (mainSave != null)
        {
            if (recoverySave == null || mainSave.SaveUnixTime > recoverySave.SaveUnixTime)
                TryWriteJson(recoveryPath, mainSave);
            return mainSave;
        }

        if (ExistSaveAtSlot(slot) || File.Exists(recoveryPath))
            OnFileCorruptedAndNoBackupSave?.Invoke();
        return null;
    }

    public static void NewGameAtSlot(int slot)
    {
        if (!IsValidSlot(slot))
            slot = 1;
        SlotIndex = slot;

        var data = new SaveData();
        data.SetupNewData();
        data.Slot = slot;

        SetCurrent(data);
        ForceSave(false);
    }

    static void SetCurrent(SaveData data)
    {
        SaveData.Current = data;
        IsDirty = false;
        LastSaveRealtime = Time.realtimeSinceStartup;
        SaveLoadRunner.Ensure();
        OnAfterLoad?.Invoke(data);
    }
    #endregion

    #region Slot utilities
    public static bool ExistSaveAtSlot(int slot) => IsValidSlot(slot) && File.Exists(GetSlotFilePath(slot));

    /// <summary>Reads a slot without making it current (e.g. for a slot-select screen).</summary>
    public static SaveData PeekSlot(int slot) => IsValidSlot(slot) ? TryLoadSaveFile(GetSlotFilePath(slot)) : null;

    public static void CopySlotToSlot(int from, int to)
    {
        if (!IsValidSlot(from) || !IsValidSlot(to))
            return;
        var data = TryLoadSaveFile(GetSlotFilePath(from));
        if (data == null)
            return;
        data.Slot = to;
        data.UpdateSaveTime();
        TryWriteJson(GetSlotFilePath(to), data);
        TryWriteJson(GetRecoveryFilePath(to), data);
    }

    public static void DeleteFileAtSlot(int slot)
    {
        if (!IsValidSlot(slot))
            return;
        DeleteFile(GetSlotFilePath(slot));
        DeleteFile(GetRecoveryFilePath(slot));
        DeleteFile(GetManualBackupFilePath(slot));
        if (slot == SlotIndex)
            SaveData.Current = null;
    }

    public static void DeleteAllFile()
    {
        for (int i = 1; i <= MaxSaveSlot; i++)
            DeleteFileAtSlot(i);
        DeleteFile(SettingFilePath);
        SaveSetting.Current = null;
    }

    public static bool CreateManualBackup(int slot)
    {
        if (!IsValidSlot(slot))
            return false;
        var data = TryLoadSaveFile(GetSlotFilePath(slot));
        if (data == null)
        {
            Debug.LogWarning($"[SaveLoad] No valid save at slot {slot} to back up.");
            return false;
        }
        return TryWriteJson(GetManualBackupFilePath(slot), data);
    }

    public static bool HasManualBackup(int slot) => IsValidSlot(slot) && File.Exists(GetManualBackupFilePath(slot));

    public static bool RestoreManualBackup(int slot)
    {
        if (!IsValidSlot(slot))
            return false;
        string manualPath = GetManualBackupFilePath(slot);
        var data = TryLoadSaveFile(manualPath);
        if (data == null)
        {
            Debug.LogWarning($"[SaveLoad] No valid manual backup at slot {slot}.");
            return false;
        }

        data.Slot = slot;
        data.UpdateSaveTime();
        bool ok = TryWriteJson(GetSlotFilePath(slot), data) & TryWriteJson(GetRecoveryFilePath(slot), data);

        if (slot == SlotIndex)
            SetCurrent(data);
        OnBackupSaveRecovered?.Invoke(slot, manualPath);
        return ok;
    }

    public static string GetSaveTimeString(long unixTime)
    {
        return DateTimeOffset.FromUnixTimeSeconds(unixTime).ToLocalTime().ToString("HH:mm dd/MM/yyyy");
    }
    #endregion
}
