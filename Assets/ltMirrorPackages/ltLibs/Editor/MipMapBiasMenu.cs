using UnityEngine;
using UnityEditor;


class MipMapBiasMenu
{


    static Object[] selection;


    //[MenuItem("Assets/Set Global Mipmap Bias", true)]
    //static bool ValidateSetBias()
    //{
    //    selection = Selection.GetFiltered(typeof(Texture2D), SelectionMode.DeepAssets);
    //    return (selection.Length > 0);
    //}
    [MenuItem("Assets/Set Selected Texture Mipmap Bias/Highest Qality (-1.5)", false, 1011)]
    static void SetBiasToHighest()
    {
        SetBiasTo(-1.5f);
    }
    [MenuItem("Assets/Set Selected Texture Mipmap Bias/High Qality (-0.5)", false, 1011)]
    static void SetBiasToHigh()
    {
        SetBiasTo(-0.5f);
    }
    [MenuItem("Assets/Set Selected Texture Mipmap Bias/Default Qality (0.0)", false, 1011)]
    static void SetBiasDefault()
    {
        SetBiasTo(0);
    }
    [MenuItem("Assets/Set Selected Texture Mipmap Bias/Show current value in debug.log", false, 1011)]
    static void ShowCurrent()
    {
        selection = Selection.GetFiltered(typeof(Texture2D), SelectionMode.DeepAssets);
        foreach (Texture texture in selection)
        {
            string path = AssetDatabase.GetAssetPath(texture);
            Debug.Log($"{texture.name}'s mipmap = {(AssetImporter.GetAtPath(path) as TextureImporter).mipMapBias}");
        }
    }

    static void SetBiasTo(float val)
    {
        selection = Selection.GetFiltered(typeof(Texture2D), SelectionMode.DeepAssets);
        foreach (Texture texture in selection)
        {
            string path = AssetDatabase.GetAssetPath(texture);
            (AssetImporter.GetAtPath(path) as TextureImporter).mipMapBias = val;
            AssetDatabase.ImportAsset(path);
        }
    }
}