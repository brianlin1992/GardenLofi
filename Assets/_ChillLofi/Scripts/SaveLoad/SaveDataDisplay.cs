using Sirenix.OdinInspector;
using UnityEngine;

/// <summary>
/// Editor helper: put it on any scene object to inspect and edit the live save in the Inspector (Odin).
/// SaveData.Current pushes itself here when a slot loads.
/// </summary>
public class SaveDataDisplay : MonoBehaviour
{
    [ShowInInspector, HideReferenceObjectPicker, InlineProperty, HideLabel]
    [Title("@\"Slot \" + SaveLoad.SlotIndex + (SaveLoad.IsDirty ? \"  (unsaved changes)\" : \"\")")]
    SaveData preview;

    public void SetSaveData(SaveData data) => preview = data;

    void OnEnable() => preview = SaveData.Current;

    [Button, EnableIf("@SaveLoad.IsLoaded")]
    void SaveNow() => SaveLoad.ForceSave();

    [Button, EnableIf("@SaveLoad.IsLoaded")]
    void MarkDirty() => SaveLoad.MarkDirty();
}
