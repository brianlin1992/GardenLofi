using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;
public static class ltAddressableUtilities
{

    private const string MenuSection = "⚙ Addressable Helper";
    private const string ProjectBrowserContextStart = "Assets/";
    private const string SetAddrIdByFileNameMenuName = "Set Addressable Id by file name";
    private const string SetAddrIdByFileNameFinderName = MenuSection + "/" + SetAddrIdByFileNameMenuName;
    private const string SetAddrIdByFileNameFinder = ProjectBrowserContextStart + SetAddrIdByFileNameFinderName;

    private const string SetAddrIdByFileNameWithPathMenuName = "Set Addressable Id by file name with one folder path";
    private const string SetAddrIdByFileNameWithPathFinderName = MenuSection + "/" + SetAddrIdByFileNameWithPathMenuName;
    private const string SetAddrIdByFileNameWithPathFinder = ProjectBrowserContextStart + SetAddrIdByFileNameWithPathFinderName;

    private const string ClearAddrIdMenuName = "Clear Addressable Id";
    private const string ClearAddrIdFinderName = MenuSection + "/" + ClearAddrIdMenuName;
    private const string ClearAddrIdFinder = ProjectBrowserContextStart + ClearAddrIdFinderName;

    private const string Live2DSetAddrTextMenuName = "Set Live2D Prefab Addressable Texture by Name";
    private const string Live2DSetAddrTextFinderName = MenuSection + "/" + Live2DSetAddrTextMenuName;
    private const string Live2DSetAddrTextFinder = ProjectBrowserContextStart + Live2DSetAddrTextFinderName;

    [MenuItem(SetAddrIdByFileNameFinder, false, 39)]
    public static void SetAddressableIdByFileName()
    {
        var objs = Selection.objects;
        foreach (var obj in objs)
        {
            if (AssetDatabase.Contains(obj))
            {
                obj.SetAddressableID(obj.name);
            }
        }
    }
    [MenuItem(SetAddrIdByFileNameWithPathFinder, false, 39)]
    public static void SetAddressableIdByFileNameWithPath()
    {
        var objs = Selection.objects;
        foreach (var obj in objs)
        {
            if (AssetDatabase.Contains(obj))
            {
                var path = AssetDatabase.GetAssetPath(obj);
                var index = path.IndexOf("/Addressables/");
                if (index != -1)
                {
                    var newId = path.Substring(index + "/Addressables/".Length);
                    string[] parts = path.Split('/');
                    newId = System.IO.Path.Combine(parts[parts.Length - 2], System.IO.Path.GetFileNameWithoutExtension(newId));//System.IO.Path.Combine(System.IO.Path.GetDirectoryName(newId), System.IO.Path.GetFileNameWithoutExtension(newId));
                    Debug.Log(newId);
                    obj.SetAddressableID(newId);
                }
            }
        }
    }
    [MenuItem(ClearAddrIdFinder, false, 39)]
    public static void ClearAddressableId()
    {
        var objs = Selection.objects;
        foreach (var obj in objs)
        {
            if (AssetDatabase.Contains(obj))
            {
                obj.SetAddressableID("");
            }
        }
    }
    // N6: Live2D addressable texture menu removed
}
