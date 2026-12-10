using System;

/// <summary>
/// Track and ambient layer unlocks, saved per slot in SaveData.Music (unlocks are game progress).
/// An empty unlock id means available from the start. The unlocking system calls Unlock(id).
/// </summary>
public static class MusicUnlocks
{
    public static event Action<string> OnUnlocked;

    public static bool IsUnlocked(string unlockId)
    {
        if (string.IsNullOrEmpty(unlockId)) return true;
        var progress = SaveData.Current?.Music;
        return progress != null && progress.UnlockedIds.Contains(unlockId);
    }

    public static void Unlock(string unlockId)
    {
        if (string.IsNullOrEmpty(unlockId) || SaveData.Current == null) return;
        var progress = SaveData.Current.Music ?? (SaveData.Current.Music = new MusicProgress());
        if (progress.UnlockedIds.Contains(unlockId)) return;
        progress.UnlockedIds.Add(unlockId);
        SaveLoad.MarkDirty();
        OnUnlocked?.Invoke(unlockId);
    }
}
