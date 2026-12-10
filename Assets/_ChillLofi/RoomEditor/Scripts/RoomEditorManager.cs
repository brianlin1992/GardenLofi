using Exoa.Cameras;
using Exoa.Designer;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnuGames;

public class RoomEditorManager : MonoBehaviour
{
    public static RoomEditorManager Instance;

    // Room growth since the saved layout, read by units to keep wandering inside the walls
    public static float ExtraRoomSize { get; private set; }
    public static Vector3 RoomCenterOffset { get; private set; }

    ProceduralRoom room;
    Bounds baseFloorBounds;
    readonly List<Mesh9Slice> slices = new List<Mesh9Slice>();
    readonly List<Vector2> baseSliceSizes = new List<Vector2>();
    readonly List<Vector3> baseSlicePositions = new List<Vector3>();
    float appliedRoomScale = 1f;
    public float AutoSaveDelay = 2f;
    public float AutoSaveRetryDelay = 5f;
    public float AfterSaveTimeout = 5f;
    public float LeavingRetryDelay = 0.5f;
    System.Action afterSaveAction;
    float afterSaveDeadline;
    bool hasUnsavedChanges;
    float autoSaveTimer;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        ExtraRoomSize = 0f;
        RoomCenterOffset = Vector3.zero;
        InteriorDesigner.OnChangeAnything.AddListener(OnRoomChanged);
    }

    private void OnDestroy()
    {
        InteriorDesigner.OnChangeAnything.RemoveListener(OnRoomChanged);
    }

    void OnRoomChanged()
    {
        hasUnsavedChanges = true;
        autoSaveTimer = AutoSaveDelay;
    }

    /* ---------- AUTO SAVE ---------- */

    // Waits for a pause in editing, and never saves while an item is held
    void UpdateAutoSave()
    {
        if (!hasUnsavedChanges) return;

        if (afterSaveAction != null && Time.unscaledTime >= afterSaveDeadline)
        {
            Debug.LogWarning("[RoomEditorManager] Gave up waiting for the room save; leaving with the last good file.");
            OnLeaveSaveTimedOut();
            return;
        }

        if (InteriorDesigner.instance.GetGhostObject() != null)
        {
            autoSaveTimer = AutoSaveDelay;
            return;
        }

        InteriorDesigner.instance.UIRoom.ShowSaving();
        autoSaveTimer -= Time.unscaledDeltaTime;
        if (autoSaveTimer <= 0f)
            SaveRoom();
    }

    public void SaveRoom()
    {
        InteriorDesigner.instance.UIRoom.ShowSaving();
        try
        {
            InteriorDesigner.instance.ExitPlacementMode();
            A2AppController.A2Instance.Save(OnRoomSaved, OnRoomSaveFailed);
        }
        catch (System.Exception e)
        {
            // A throw here would otherwise retry every frame and block leaving the scene
            Debug.LogException(e);
            OnRoomSaveFailed();
        }
    }

    void OnRoomSaved()
    {
        hasUnsavedChanges = false;
        InteriorDesigner.instance.UIRoom.ShowSaved();
        RunAfterSaveAction();
    }

    // Usually a brief lock by antivirus or cloud sync; "Saving" stays up until a retry lands
    void OnRoomSaveFailed()
    {
        hasUnsavedChanges = true;
        // Someone is waiting to leave, so retry quickly instead of making them sit through the full delay
        autoSaveTimer = afterSaveAction != null ? LeavingRetryDelay : AutoSaveRetryDelay;
    }

    // Before anything that can leave the scene
    public void SavePendingChanges()
    {
        if (hasUnsavedChanges) SaveRoom();
    }

    // For leaving the scene: runs now if all is saved, otherwise once a save or retry lands
    public void RunAfterSave(System.Action action)
    {
        // Clicking Back again must not push the deadline out, or repeated clicks never leave
        if (afterSaveAction == null)
            afterSaveDeadline = Time.unscaledTime + AfterSaveTimeout;
        afterSaveAction = action;
        SavePendingChanges();
        if (!hasUnsavedChanges) RunAfterSaveAction();
    }

    // Tell the player the latest edits were not saved, then still let them leave
    void OnLeaveSaveTimedOut()
    {
        System.Action leave = afterSaveAction;
        afterSaveAction = null;
        hasUnsavedChanges = false; // stop retrying (and the "Saving..." text) while the popup is up
        UIMan.Instance.ShowPopup(LocalizeOrDefault("alert", "Alert"),
            LocalizeOrDefault("msg_room_save_failed", "Failed to save the Blueprint of the Interworld. Your latest changes were not saved."),
            LocalizeOrDefault("ok", "OK"),
            (args) => leave?.Invoke());
    }

    static string LocalizeOrDefault(string key, string fallback)
    {
        string text = LocalizeManager.GetLocalizedText(key);
        return string.IsNullOrEmpty(text) || text.StartsWith("N/A[") ? fallback : text;
    }

    void RunAfterSaveAction()
    {
        System.Action action = afterSaveAction;
        afterSaveAction = null;
        action?.Invoke();
    }

    private void OnApplicationQuit()
    {
        SavePendingChanges();
    }

    // Start is called before the first frame update
    IEnumerator Start()
    {
        while(!InteriorDesigner.instance.Initialized)
        {
            yield return null;
        }
        UIMan.Instance.ShowScreen<UIRoomEditorHUDScreen>();
    }

    // Update is called once per frame
    void Update()
    {
        if (!InteriorDesigner.instance.Initialized) return;

        float roomScale = RoomComfort.Config.RoomScale;
        if (roomScale != appliedRoomScale)
            ApplyRoomScale(roomScale);

        UpdateAutoSave();
    }

    void CacheRoom()
    {
        room = FindAnyObjectByType<ProceduralRoom>();
        baseFloorBounds = room.floor.GetComponent<MeshRenderer>().bounds;
        foreach (Mesh9Slice slice in FindObjectsByType<Mesh9Slice>(FindObjectsSortMode.None))
        {
            slices.Add(slice);
            baseSliceSizes.Add(slice.Size);
            baseSlicePositions.Add(slice.transform.position);
        }
    }

    // Grows from the back corner where the two walls meet, so wall items stay on their walls
    void ApplyRoomScale(float roomScale)
    {
        if (room == null) CacheRoom();

        Vector3 offsetChange = -RoomCenterOffset;
        float extra = baseFloorBounds.size.x * (roomScale - 1f);
        ExtraRoomSize = extra;
        RoomCenterOffset = new Vector3(extra * 0.5f, 0f, -extra * 0.5f);
        offsetChange += RoomCenterOffset;
        appliedRoomScale = roomScale;

        Vector3 min = baseFloorBounds.min;
        Vector3 max = baseFloorBounds.max;
        float right = max.x + extra;
        float front = min.z - extra;
        room.Generate(new List<Vector3>
        {
            new Vector3(min.x, 0f, front),
            new Vector3(min.x, 0f, max.z),
            new Vector3(right, 0f, max.z),
            new Vector3(right, 0f, front),
        });

        // Generate swaps the meshes but leaves existing colliders on the old ones
        foreach (MeshCollider meshCollider in room.GetComponentsInChildren<MeshCollider>(true))
        {
            MeshFilter filter = meshCollider.GetComponent<MeshFilter>();
            if (filter != null) meshCollider.sharedMesh = filter.sharedMesh;
        }

        for (int i = 0; i < slices.Count; i++)
        {
            slices[i].Size = baseSliceSizes[i] + Vector2.one * extra;
            slices[i].transform.position = baseSlicePositions[i] + RoomCenterOffset;
            slices[i].Rebuild();
        }

        CameraPerspective cameraPerspective = Camera.main.GetComponent<CameraPerspective>();
        cameraPerspective.FocusCamera(cameraPerspective.FinalOffset + offsetChange);
    }
}
