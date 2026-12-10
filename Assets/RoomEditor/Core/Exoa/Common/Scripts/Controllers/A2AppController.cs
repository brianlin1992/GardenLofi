using Exoa.Designer;
using Exoa.Designer.Data;
using Exoa.Events;
using System;

public class A2AppController : AppController
{
    public static A2AppController A2Instance;

    // Fired by InteriorDesigner when the selection highlight changes; target is null for surfaces
    public delegate void ToggleSelectingObjectDel(bool bSelecting, ModuleController target);
    public ToggleSelectingObjectDel ToggleSelectingObject;
    // Fired by InteriorDesigner when an existing item starts / stops being moved (deselect also ends it)
    public delegate void ToggleToMovingStateObjectDel(bool bOn, ModuleController target);
    public ToggleToMovingStateObjectDel ToggleToMovingStateObject;

    // Start is called before the first frame update
    public string FileToLoad = "";
    public string DefaultFile = "";
    SaveSystem SaveSys;
    void Start()
    {
        A2Instance = this;
        // Fetches all modules from the backend
        ModuleDataModels.GetAllModules(OnGetModules);

        // Subscribes to game editor events
        if (currentState != States.PlayMode)
        {
            GameEditorEvents.OnFileLoaded += OnFileLoaded;
        }
        GameEditorEvents.OnRequestButtonAction += OnRequestButtonActionHandler;

        var dataSerializer = FindFirstObjectByType<BaseSerializable>();
        SaveSystem.defaultSubFolderName = dataSerializer.GetFolderName();
        GameEditorEvents.OnRequestClearAll?.Invoke(clearFloorsUI: true, clearFloorMapUI: true, clearScene: true);
        SaveSys = SaveSystem.Create(SaveSystem.Mode.FILE_SYSTEM);
        if (!SaveSys.CheckExistFileItem(FileToLoad, dataSerializer.GetFolderName()))
        {
            var path = ltPathHelper.GetStreamingAssetsPath(DefaultFile) + ".json";
            var path2 = SaveSys.GetBasePath(dataSerializer.GetFolderName()) + FileToLoad + ".json";
            SaveSys.CopyFileItemRaw(path, path2);
        }
        SaveSys.LoadFileItem(FileToLoad, dataSerializer.GetFolderName(), (string json) =>
        {
            //print("dataSerializer:" + dataSerializer);
            //lastSaveContent = json;
            //saveNameInputField.text = name;
            dataSerializer.DeserializeToScene(json);
            GameEditorEvents.OnFileLoaded?.Invoke(dataSerializer.GetFileType());
        });
    }
    public void Save(Action onSaved = null, Action onFailed = null)
    {
        var dataSerializer = FindFirstObjectByType<BaseSerializable>();
        SaveSys.SaveFileItem(FileToLoad, dataSerializer.GetFolderName(), dataSerializer.SerializeScene(), (string fileName) =>
        {
            onSaved?.Invoke();

        }, onFailed);
    }
}
