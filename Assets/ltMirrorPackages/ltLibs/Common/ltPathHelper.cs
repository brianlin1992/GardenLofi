using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif
public static class ltPathHelper
{
    public static string GetStreamingAssetsPath(string fileName)
    {
        string dbPath = "";

        if (Application.platform == RuntimePlatform.Android)
        {
            // Android
            string oriPath = System.IO.Path.Combine(Application.streamingAssetsPath, fileName);

            // Android only use WWW to read file
            WWW reader = new WWW(oriPath);
            while (!reader.isDone) { }

            var realPath = Application.persistentDataPath + "/db";
            System.IO.File.WriteAllBytes(realPath, reader.bytes);

            dbPath = realPath;
        }
        else
        {
            // iOS
            dbPath = System.IO.Path.Combine(Application.streamingAssetsPath + "/db", fileName);
        }
        return dbPath;
    }
}
