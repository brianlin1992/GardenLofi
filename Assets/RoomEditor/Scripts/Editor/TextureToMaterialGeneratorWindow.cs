// Put this file under an "Editor" folder.
// Requires: Odin Inspector (Sirenix)
#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;

public class TextureToMaterialGeneratorWindow : OdinEditorWindow
{
    [MenuItem("RoomEditor/Art/Texture To Material Generator (Odin)")]
    private static void Open()
    {
        GetWindow<TextureToMaterialGeneratorWindow>("Tex→Mat Generator");
    }

    [TitleGroup("Inputs")]
    [Required]
    [LabelText("SampleMaterial")]
    public Material SampleMaterial;

    [TitleGroup("Folders")]
    [InfoBox("Use project-relative paths like: Assets/Materials, Assets/Textures")]
    [FolderPath(RequireExistingPath = true, AbsolutePath = false)]
    [HorizontalGroup("Folders/MatRow", Width = 0.85f)]
    [LabelText("MaterialFolder")]
    public string MaterialFolder = "Assets";

    [HorizontalGroup("Folders/MatRow", Width = 0.15f)]
    [Button("Browse", ButtonSizes.Medium)]
    private void BrowseMaterialFolder()
    {
        MaterialFolder = BrowseProjectFolder(MaterialFolder);
    }

    [FolderPath(RequireExistingPath = true, AbsolutePath = false)]
    [HorizontalGroup("Folders/TexRow", Width = 0.85f)]
    [LabelText("TextureFolder")]
    public string TextureFolder = "Assets";

    [HorizontalGroup("Folders/TexRow", Width = 0.15f)]
    [Button("Browse", ButtonSizes.Medium)]
    private void BrowseTextureFolder()
    {
        TextureFolder = BrowseProjectFolder(TextureFolder);
    }

    [TitleGroup("Options")]
    [LabelText("Skip if name exists anywhere in project (not only MaterialFolder)")]
    public bool SkipIfMaterialNameExistsGlobally = false;

    [LabelText("Only consider Texture2D")]
    public bool OnlyTexture2D = true;

    [Button(ButtonSizes.Large)]
    public void GenerateMissingMaterialsFromTextures()
    {
        if (SampleMaterial == null)
        {
            Debug.LogError("SampleMaterial is null.");
            return;
        }

        if (!IsValidProjectFolder(MaterialFolder) || !AssetDatabase.IsValidFolder(MaterialFolder))
        {
            Debug.LogError($"MaterialFolder invalid or does not exist: {MaterialFolder}");
            return;
        }

        if (!IsValidProjectFolder(TextureFolder) || !AssetDatabase.IsValidFolder(TextureFolder))
        {
            Debug.LogError($"TextureFolder invalid or does not exist: {TextureFolder}");
            return;
        }

        // Cache existing materials in MaterialFolder by name (case-insensitive)
        var existingMatGuids = AssetDatabase.FindAssets("t:Material", new[] { MaterialFolder });
        var existingMatNameSet = new System.Collections.Generic.HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        foreach (var mg in existingMatGuids)
        {
            var mp = AssetDatabase.GUIDToAssetPath(mg);
            var name = Path.GetFileNameWithoutExtension(mp);
            if (!string.IsNullOrEmpty(name))
                existingMatNameSet.Add(name);
        }

        // Textures in TextureFolder
        // Note: "t:Texture2D" is safer if you only want actual 2D textures.
        var texFilter = OnlyTexture2D ? "t:Texture2D" : "t:Texture";
        var texGuids = AssetDatabase.FindAssets(texFilter, new[] { TextureFolder });

        int texturesScanned = 0;
        int materialsCreated = 0;
        int skipped = 0;

        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (var tg in texGuids)
            {
                var texPath = AssetDatabase.GUIDToAssetPath(tg);
                if (string.IsNullOrEmpty(texPath)) continue;

                // Skip things like RenderTextures, Sprites are still Texture2D so they pass.
                var texObj = AssetDatabase.LoadAssetAtPath<Texture>(texPath);
                if (texObj == null) continue;

                texturesScanned++;

                var texName = Path.GetFileNameWithoutExtension(texPath);
                if (string.IsNullOrEmpty(texName))
                {
                    skipped++;
                    continue;
                }

                // Check if corresponding material exists
                bool exists =
                    existingMatNameSet.Contains(texName) ||
                    (SkipIfMaterialNameExistsGlobally && MaterialNameExistsAnywhere(texName));

                if (exists)
                {
                    skipped++;
                    continue;
                }

                // Create a clone material asset
                var newMat = new Material(SampleMaterial)
                {
                    name = texName
                };

                // Assign texture to mainTexture
                newMat.mainTexture = texObj;

                var newMatPath = $"{MaterialFolder.TrimEnd('/')}/{texName}.mat";
                newMatPath = AssetDatabase.GenerateUniqueAssetPath(newMatPath);

                AssetDatabase.CreateAsset(newMat, newMatPath);
                EditorUtility.SetDirty(newMat);

                // Update set so subsequent textures don't recreate same name
                existingMatNameSet.Add(texName);

                materialsCreated++;
                Debug.Log($"Created material: {newMatPath}\n  Texture: {texPath}\n  Sample:  {AssetDatabase.GetAssetPath(SampleMaterial)}");
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        Debug.Log(
            $"Done.\n" +
            $"Textures scanned: {texturesScanned}\n" +
            $"Materials created: {materialsCreated}\n" +
            $"Skipped: {skipped}\n" +
            $"MaterialFolder: {MaterialFolder}\n" +
            $"TextureFolder: {TextureFolder}"
        );
    }

    // ---------- Helpers ----------

    private static bool MaterialNameExistsAnywhere(string materialName)
    {
        // FindAssets by name can return partial matches; we verify exact name.
        var guids = AssetDatabase.FindAssets($"{materialName} t:Material");
        foreach (var g in guids)
        {
            var p = AssetDatabase.GUIDToAssetPath(g);
            var n = Path.GetFileNameWithoutExtension(p);
            if (string.Equals(n, materialName, System.StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private static bool IsValidProjectFolder(string folder)
    {
        return !string.IsNullOrEmpty(folder) && folder.Replace('\\', '/').StartsWith("Assets");
    }

    private static string BrowseProjectFolder(string currentProjectRelative)
    {
        var projectRoot = GetProjectRootAbsolute();
        var absStart = string.IsNullOrEmpty(currentProjectRelative)
            ? Path.Combine(projectRoot, "Assets")
            : Path.Combine(projectRoot, currentProjectRelative);

        var pickedAbs = EditorUtility.OpenFolderPanel("Select Folder (must be under Assets)", absStart, "");
        if (string.IsNullOrEmpty(pickedAbs))
            return currentProjectRelative;

        pickedAbs = pickedAbs.Replace('\\', '/');
        projectRoot = projectRoot.Replace('\\', '/');

        if (!pickedAbs.StartsWith(projectRoot))
        {
            Debug.LogError("Selected folder is not inside this Unity project.");
            return currentProjectRelative;
        }

        var rel = pickedAbs.Substring(projectRoot.Length).TrimStart('/');
        if (!rel.StartsWith("Assets"))
        {
            Debug.LogError("Selected folder must be under the 'Assets' folder.");
            return currentProjectRelative;
        }

        return rel;
    }

    private static string GetProjectRootAbsolute()
    {
        var assetsPath = Application.dataPath.Replace('\\', '/'); // .../<Project>/Assets
        return assetsPath.Substring(0, assetsPath.Length - "/Assets".Length);
    }
}
#endif