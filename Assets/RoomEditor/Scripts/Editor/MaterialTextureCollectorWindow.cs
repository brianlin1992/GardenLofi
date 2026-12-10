// Put under an Editor folder
// Requires Odin Inspector
#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;

public class MaterialTextureCollectorWindow : OdinEditorWindow
{
    [MenuItem("RoomEditor/Art/Material Texture Collector (Odin)")]
    private static void Open()
    {
        GetWindow<MaterialTextureCollectorWindow>("Mat Tex Collector");
    }

    [TitleGroup("Folders")]
    [InfoBox("Project-relative paths only (Assets/...)")]
    [FolderPath(RequireExistingPath = true, AbsolutePath = false)]
    [HorizontalGroup("Folders/MatRow", Width = 0.85f)]
    public string MaterialFolder = "Assets";

    [HorizontalGroup("Folders/MatRow", Width = 0.15f)]
    [Button("Browse")]
    private void BrowseMaterialFolder()
    {
        MaterialFolder = BrowseProjectFolder(MaterialFolder);
    }

    [FolderPath(RequireExistingPath = true, AbsolutePath = false)]
    [HorizontalGroup("Folders/TexRow", Width = 0.85f)]
    public string TextureFolder = "Assets";

    [HorizontalGroup("Folders/TexRow", Width = 0.15f)]
    [Button("Browse")]
    private void BrowseTextureFolder()
    {
        TextureFolder = BrowseProjectFolder(TextureFolder);
    }

    [Button(ButtonSizes.Large)]
    public void CopyRenameAndAssignMainTextures()
    {
        if (!MaterialFolder.StartsWith("Assets") || !TextureFolder.StartsWith("Assets"))
        {
            Debug.LogError("Folders must be inside Assets/");
            return;
        }

        var matGuids = AssetDatabase.FindAssets("t:Material", new[] { MaterialFolder });

        int scanned = 0;
        int copied = 0;
        int renamed = 0;
        int reassigned = 0;

        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (var guid in matGuids)
            {
                var matPath = AssetDatabase.GUIDToAssetPath(guid);
                var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null) continue;

                scanned++;

                var srcTex = mat.mainTexture;
                if (srcTex == null) continue;

                var srcTexPath = AssetDatabase.GetAssetPath(srcTex);
                if (string.IsNullOrEmpty(srcTexPath)) continue;

                var matName = Path.GetFileNameWithoutExtension(matPath);
                var srcExt = Path.GetExtension(srcTexPath);
                var dstTexPath = $"{TextureFolder.TrimEnd('/')}/{matName}{srcExt}";

                Texture dstTex = AssetDatabase.LoadAssetAtPath<Texture>(dstTexPath);

                // Copy if missing
                if (dstTex == null)
                {
                    if (AssetDatabase.CopyAsset(srcTexPath, dstTexPath))
                    {
                        copied++;
                        renamed++;
                    }
                }

                dstTex = AssetDatabase.LoadAssetAtPath<Texture>(dstTexPath);
                if (dstTex == null) continue;

                // Assign renamed texture
                if (mat.mainTexture != dstTex)
                {
                    mat.mainTexture = dstTex;
                    EditorUtility.SetDirty(mat);
                    reassigned++;
                }
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        Debug.Log(
            $"Done\n" +
            $"Materials scanned: {scanned}\n" +
            $"Textures copied & renamed: {renamed}\n" +
            $"Materials reassigned: {reassigned}"
        );
    }

    // ---------- Helpers ----------

    private static string BrowseProjectFolder(string current)
    {
        var projectRoot = Application.dataPath.Replace("/Assets", "");
        var abs = EditorUtility.OpenFolderPanel("Select Folder", projectRoot, "");
        if (string.IsNullOrEmpty(abs)) return current;

        abs = abs.Replace('\\', '/');
        if (!abs.StartsWith(projectRoot))
        {
            Debug.LogError("Folder must be inside this project.");
            return current;
        }

        var rel = abs.Substring(projectRoot.Length + 1);
        if (!rel.StartsWith("Assets"))
        {
            Debug.LogError("Folder must be under Assets/");
            return current;
        }

        return rel;
    }
}
#endif