using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public class FindObjectsWithMissingScript : Editor
{
    [MenuItem("ltTools/Find All Missing Script")]
   public static void FindGameObjects()
   {
        string[] prefabPaths = AssetDatabase.GetAllAssetPaths().Where(path => path.EndsWith(".prefab", System.StringComparison.OrdinalIgnoreCase)).ToArray();

        foreach (var path in prefabPaths)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            LogMissingScriptInGameObject(prefab);
        }
   }
    [MenuItem("ltTools/List All Missing Script Inside Selection GO")]
    public static void FindGameObjects4()
    {
        var selection = Selection.activeGameObject;
        LogMissingScriptInGameObject(selection);
    }

    private static void LogMissingScriptInGameObject(GameObject selection)
    {
        var transforms = selection.GetComponentsInChildren<Transform>();
        foreach (var item in transforms)
        {
            Component[] components = item.GetComponents<Component>();
            foreach (var comp in components)
            {
                if (comp == null)
                {
                    Debug.Log($"[{selection.name.AddColor("blue")}]/[{item.gameObject.name.AddColor("orange")}] contains missing script");
                    break;
                }
            }
        }
    }

    [MenuItem("ltTools/Find Next Missing Script Inside Selection GO")]
    public static void FindGameObjects5()
    {
        var selection = Selection.activeGameObject;
        var transforms = selection.GetComponentsInChildren<Transform>();
        foreach (var item in transforms)
        {
            Component[] components = item.GetComponents<Component>();
            foreach (var comp in components)
            {
                if (comp == null)
                {
                    Debug.Log("[" + item.gameObject.name + "] contains missing script");
                    Selection.activeGameObject = item.gameObject;
                    break;
                }
            }
        }
    }
    [MenuItem("ltTools/Find Missing Script Inside Selection Folder")]
    public static void FindGameObjects2()
    {
        var folder = GetSelectedPathOrFallback();
        Debug.Log(folder);

        string[] prefabPaths = AssetDatabase.GetAllAssetPaths().Where(path => path.StartsWith(folder) && path.EndsWith(".prefab", System.StringComparison.OrdinalIgnoreCase)).ToArray();

        GameObject parent = null;
        foreach (var path in prefabPaths)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            LogMissingScriptInGameObject(prefab);
        }
    }
    [MenuItem("ltTools/Remove Missing Script Inside Selection")]
    public static void FindGameObjects3()
    {
        var folder = GetSelectedPathOrFallback();
        Debug.Log(folder);

        string[] prefabPaths = AssetDatabase.GetAllAssetPaths().Where(path => path.StartsWith(folder) && path.EndsWith(".prefab", System.StringComparison.OrdinalIgnoreCase)).ToArray();
        List<GameObject> goList = new List<GameObject>();
        int compCount = 0;
        int goCount = 0;
        foreach (var path in prefabPaths)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            int count = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
            if (count > 0)
            {
                // Edit: use undo record object, since undo destroy wont work with missing
                Undo.RegisterCompleteObjectUndo(go, "Remove missing scripts");
                GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);
                compCount += count;
                goCount++;
            }
        }
        Debug.Log($"Found and removed {compCount} missing scripts from {goCount} GameObjects");
    }
    public static string GetSelectedPathOrFallback()
    {
        string path = "Assets";

        foreach (UnityEngine.Object obj in Selection.GetFiltered(typeof(UnityEngine.Object), SelectionMode.Assets))
        {
            path = AssetDatabase.GetAssetPath(obj);
            if (!string.IsNullOrEmpty(path) && File.Exists(path))
            {
                path = Path.GetDirectoryName(path);
                break;
            }
        }
        return path;
    }
}
