#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

public static partial class SaveLoad
{
    [MenuItem("ChillLofi/Save/Open Save Folder")]
    static void Menu_OpenSaveFolder()
    {
        EnsureSaveDirectory();
        EditorUtility.RevealInFinder(SavePath);
    }

    [MenuItem("ChillLofi/Save/Save Now")]
    static void Menu_SaveNow() => ForceSave();

    [MenuItem("ChillLofi/Save/Save Now", true)]
    static bool Menu_SaveNowValidate() => Application.isPlaying && IsLoaded;

    [MenuItem("ChillLofi/Save/Backup Current Slot")]
    static void Menu_Backup() => CreateManualBackup(SlotIndex);

    [MenuItem("ChillLofi/Save/Clear All Saves")]
    static void Menu_DeleteAllFile()
    {
        if (EditorUtility.DisplayDialog("Clear all saves",
                $"Delete every save slot, backup and settings file in\n{SavePath}?", "Delete", "Cancel"))
            DeleteAllFile();
    }
}
#endif
