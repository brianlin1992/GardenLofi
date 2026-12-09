using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public class RemoveEmptyFolders : EditorWindow
{
    [MenuItem("Tools/Select Empty Folders")]
    public static void ShowWindow()
    {
        GetWindow<RemoveEmptyFolders>("Select Empty Folders");
    }

    private string folderPath = "Assets";
    private List<Object> emptyFolders = new List<Object>();

    private void OnGUI()
    {
        GUILayout.Label("Select Empty Folders", EditorStyles.boldLabel);

        // Folder path input
        folderPath = EditorGUILayout.TextField("Folder Path", folderPath);

        // Select Empty Folders button
        if (GUILayout.Button("Select Empty Folders"))
        {
            emptyFolders.Clear();
            if (Directory.Exists(folderPath))
            {
                SelectEmptyDirectories(folderPath);
                AssetDatabase.Refresh();

                if (emptyFolders.Count > 0)
                {
                    Selection.activeObject = emptyFolders.ToArray()[0];
                    Debug.Log($"Selected {emptyFolders.Count} empty folders.");
                }
                else
                {
                    Debug.Log("No empty folders found.");
                }
            }
            else
            {
                Debug.LogError("The specified folder does not exist.");
            }
        }
    }

    private void SelectEmptyDirectories(string path)
    {
        // Get all subdirectories
        string[] directories = Directory.GetDirectories(path);

        // Recursively find empty folders in subdirectories first
        foreach (var directory in directories)
        {
            SelectEmptyDirectories(directory);
        }

        // If the directory is empty, add it to the selection list
        if (Directory.GetFiles(path).Length == 0 && Directory.GetDirectories(path).Length == 0)
        {
            Object folder = AssetDatabase.LoadAssetAtPath<Object>(path);
            emptyFolders.Add(folder);
            Debug.Log($"Found empty folder: {path}");
        }
    }
}
