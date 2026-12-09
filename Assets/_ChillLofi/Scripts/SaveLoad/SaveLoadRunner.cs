using UnityEngine;

/// <summary>
/// Hidden helper created on the first load. Writes the current slot when it is dirty
/// (at most once per SaveLoad.AutoSaveInterval) and always on pause/quit, so an idle game
/// keeps an up-to-date save time for offline progression.
/// </summary>
[AddComponentMenu("")]
public class SaveLoadRunner : MonoBehaviour
{
    static SaveLoadRunner instance;

    public static void Ensure()
    {
        if (instance != null || !Application.isPlaying)
            return;
        var go = new GameObject("[SaveLoadRunner]") { hideFlags = HideFlags.HideInHierarchy };
        DontDestroyOnLoad(go);
        instance = go.AddComponent<SaveLoadRunner>();
    }

    void Update()
    {
        if (SaveLoad.IsDirty && Time.realtimeSinceStartup - SaveLoad.LastSaveRealtime >= SaveLoad.AutoSaveInterval)
            SaveLoad.Save();
    }

    void OnApplicationPause(bool paused)
    {
        if (paused && SaveLoad.IsLoaded)
            SaveLoad.Save();
    }

    void OnApplicationQuit()
    {
        if (SaveLoad.IsLoaded)
            SaveLoad.Save();
    }

    void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }
}
