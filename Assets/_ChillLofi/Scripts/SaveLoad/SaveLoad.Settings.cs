using System.IO;
using UnityEngine;

/// <summary>Device settings (volume, language, screen), kept apart from game slots in settings.json.</summary>
public static partial class SaveLoad
{
    public static void SaveGameSetting(bool refreshFromGame = true)
    {
        if (SaveSetting.Current == null)
            LoadGameSetting();

        if (refreshFromGame)
            SaveSetting.Current.RefreshCurrent();

        TryWriteJson(SettingFilePath, SaveSetting.Current);
    }

    public static void LoadGameSetting()
    {
        string path = SettingFilePath;
        var setting = TryReadJson<SaveSetting>(path);

        if (setting == null)
        {
            if (File.Exists(path))
            {
                Debug.LogWarning($"[SaveLoad] Setting file corrupted, resetting: {path}");
                DeleteFile(path);
                OnSettingFileCorrupted?.Invoke();
            }
            setting = new SaveSetting();
            setting.SetupNewSetting();
            SaveSetting.Current = setting;
            TryWriteJson(path, setting);
        }
        else
        {
            SaveSetting.Current = setting;
        }

        setting.UpdateToGame();
    }
}
