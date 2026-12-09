using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class FastInspectorDelete
{
    [MenuItem("Assets/Fast Delete", false, 2001)]
    private static void DeleteSelected()
    {
        string[] paths = Selection.objects
            .Select(AssetDatabase.GetAssetPath)
            .Where(p => !string.IsNullOrEmpty(p))
            .Distinct()
            .ToArray();

        if (paths.Length == 0)
        {
            Debug.LogWarning("No valid assets selected.");
            return;
        }

        bool confirm = EditorUtility.DisplayDialog(
            "Delete Selected Assets (IO)",
            $"Delete {paths.Length} item(s)?\n\nThis will also delete .meta files.",
            "Delete",
            "Cancel"
        );

        if (!confirm) return;

        int success = 0;
        int failed = 0;

        foreach (var assetPath in paths)
        {
            string fullPath = Path.GetFullPath(assetPath);
            string metaPath = fullPath + ".meta";

            try
            {
                if (Directory.Exists(fullPath))
                {
                    Directory.Delete(fullPath, true); // recursive
                }
                else if (File.Exists(fullPath))
                {
                    File.Delete(fullPath);
                }

                // delete meta file
                if (File.Exists(metaPath))
                {
                    File.Delete(metaPath);
                }

                success++;
                Debug.Log($"Deleted: {assetPath}");
            }
            catch (System.Exception e)
            {
                failed++;
                Debug.LogError($"Failed to delete {assetPath}\n{e}");
            }
        }

        AssetDatabase.Refresh();

        Debug.Log($"Done. Success: {success}, Failed: {failed}");
    }

    [MenuItem("Assets/Delete Selected (IO)", true)]
    private static bool Validate()
    {
        return Selection.objects != null &&
               Selection.objects.Any(obj => !string.IsNullOrEmpty(AssetDatabase.GetAssetPath(obj)));
    }
}