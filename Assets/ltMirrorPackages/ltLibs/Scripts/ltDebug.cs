using UnityEngine;

public static class ltDebug
{
    public static void Log(object val)
    {
#if UNITY_EDITOR
        Debug.Log(val);
    #endif
    }
    public static void LogWarning(object val)
    {
#if UNITY_EDITOR
        Debug.LogWarning(val);
#endif
    }

    public static void LogError(object val)
    {
#if UNITY_EDITOR
        Debug.LogError(val);
#endif
    }
}
