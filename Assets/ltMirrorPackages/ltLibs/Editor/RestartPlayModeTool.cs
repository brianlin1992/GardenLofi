using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class RestartPlayModeTool
{
    private const string PendingRestartKey = "RestartPlayModeTool.PendingRestart";

    static RestartPlayModeTool()
    {
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        AssemblyReloadEvents.afterAssemblyReload += OnAfterAssemblyReload;

        // In case Unity reloads scripts while a restart is pending.
        if (SessionState.GetBool(PendingRestartKey, false))
        {
            QueueTryStartPlayMode();
        }
    }

    [MenuItem("Tools/Restart Play %#r")]
    public static void RestartPlayMode()
    {
        SessionState.SetBool(PendingRestartKey, true);

        // Already in Edit Mode: just start when safe.
        if (!EditorApplication.isPlayingOrWillChangePlaymode)
        {
            QueueTryStartPlayMode();
            return;
        }

        // If currently playing, stop first.
        if (EditorApplication.isPlaying)
        {
            EditorApplication.isPlaying = false;
            return;
        }

        // If already transitioning, just wait for callbacks.
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (!SessionState.GetBool(PendingRestartKey, false))
            return;

        // After stopping play mode, Unity returns to Edit Mode.
        if (state == PlayModeStateChange.EnteredEditMode)
        {
            QueueTryStartPlayMode();
        }
    }

    private static void OnAfterAssemblyReload()
    {
        if (!SessionState.GetBool(PendingRestartKey, false))
            return;

        QueueTryStartPlayMode();
    }

    private static void QueueTryStartPlayMode()
    {
        EditorApplication.delayCall -= TryStartPlayMode;
        EditorApplication.delayCall += TryStartPlayMode;
    }

    private static void TryStartPlayMode()
    {
        if (!SessionState.GetBool(PendingRestartKey, false))
            return;

        // Wait until Unity is fully ready.
        if (EditorApplication.isCompiling ||
            EditorApplication.isUpdating ||
            EditorApplication.isPlayingOrWillChangePlaymode)
        {
            QueueTryStartPlayMode();
            return;
        }

        SessionState.SetBool(PendingRestartKey, false);
        EditorApplication.isPlaying = true;
        Debug.Log("Restarted Play Mode.");
    }
}