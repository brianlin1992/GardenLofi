using System.IO;
using UnityEditor;
using UnityEngine;

public static class DeleteEmptyFoldersTool
{
    [MenuItem("Tools/Delete Empty Folders In Selected Folder")]
    public static void DeleteEmptyFoldersInSelectedFolder()
    {
        Object selected = Selection.activeObject;

        if (selected == null)
        {
            EditorUtility.DisplayDialog("No Folder Selected", "Please select a folder in the Project window.", "OK");
            return;
        }

        string selectedPath = AssetDatabase.GetAssetPath(selected);

        if (string.IsNullOrEmpty(selectedPath) || !AssetDatabase.IsValidFolder(selectedPath))
        {
            EditorUtility.DisplayDialog("Invalid Selection", "Please select a valid folder in the Project window.", "OK");
            return;
        }

        string absolutePath = Path.GetFullPath(selectedPath);
        int deletedCount = DeleteEmptyFoldersRecursive(absolutePath);

        AssetDatabase.Refresh();

        EditorUtility.DisplayDialog(
            "Done",
            $"Deleted {deletedCount} empty folder(s) under:\n{selectedPath}",
            "OK"
        );
    }

    private static int DeleteEmptyFoldersRecursive(string folderPath)
    {
        int deletedCount = 0;

        // Process children first so parent folders can become empty afterward.
        string[] subDirectories = Directory.GetDirectories(folderPath);
        foreach (string subDirectory in subDirectories)
        {
            deletedCount += DeleteEmptyFoldersRecursive(subDirectory);
        }

        if (IsFolderEmptyForUnity(folderPath))
        {
            string metaFilePath = folderPath + ".meta";

            try
            {
                if (Directory.Exists(folderPath))
                {
                    Directory.Delete(folderPath, false);
                }

                if (File.Exists(metaFilePath))
                {
                    File.Delete(metaFilePath);
                }

                Debug.Log($"Deleted empty folder: {folderPath}");
                deletedCount++;
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"Failed to delete folder: {folderPath}\n{ex}");
            }
        }

        return deletedCount;
    }

    private static bool IsFolderEmptyForUnity(string folderPath)
    {
        // Ignore .meta files when checking whether a folder is "empty" from Unity's perspective.
        string[] files = Directory.GetFiles(folderPath);
        foreach (string file in files)
        {
            if (!file.EndsWith(".meta"))
            {
                return false;
            }
        }

        string[] directories = Directory.GetDirectories(folderPath);
        return directories.Length == 0;
    }
    /*
    [MenuItem("Tools/Delete Empty Folders In Selected Folder", true)]
    private static bool ValidateDeleteEmptyFoldersInSelectedFolder()
    {
        Object selected = Selection.activeObject;
        if (selected == null)
            return false;

        string path = AssetDatabase.GetAssetPath(selected);
        return !string.IsNullOrEmpty(path) && AssetDatabase.IsValidFolder(path);
    }*/
}