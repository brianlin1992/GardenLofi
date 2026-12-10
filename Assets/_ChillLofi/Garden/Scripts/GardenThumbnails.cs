using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Renders a small icon of each garden module once, with a temporary camera far below the island.
/// Used by the HUD for the tile stack and the catalog bar.
/// </summary>
public static class GardenThumbnails
{
    const int Size = 128;
    static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();
    static Camera cam;
    static Light keyLight;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        cache.Clear();
        cam = null;
        keyLight = null;
    }

    public static Texture2D Get(GardenItem prefab)
    {
        if (prefab == null) return null;
        if (cache.TryGetValue(prefab.Id, out var tex) && tex != null) return tex;
        tex = Render(prefab);
        cache[prefab.Id] = tex;
        return tex;
    }

    static Texture2D Render(GardenItem prefab)
    {
        int layer = LayerMask.NameToLayer("FurniturePreview");
        if (layer < 0) layer = LayerMask.NameToLayer("UI");
        EnsureRig(layer);

        Vector3 origin = new Vector3(0f, -500f, 0f);
        var go = Object.Instantiate(prefab.gameObject, origin, Quaternion.identity);
        go.name = "[thumb] " + prefab.Id;
        foreach (var tint in go.GetComponentsInChildren<GardenTint>(true)) tint.Apply();
        var plant = go.GetComponent<GardenPlant>();
        if (plant != null) plant.ShowStage(GardenPlant.Harvestable);
        foreach (var b in go.GetComponentsInChildren<MonoBehaviour>(true)) b.enabled = false;
        foreach (var l in go.GetComponentsInChildren<Light>(true)) l.enabled = false;
        foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;

        Bounds b0 = new Bounds(origin, Vector3.zero);
        bool any = false;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            if (!any) { b0 = r.bounds; any = true; }
            else b0.Encapsulate(r.bounds);
        }

        Quaternion rot = Quaternion.Euler(30f, 45f, 0f);
        cam.transform.rotation = rot;
        cam.transform.position = b0.center - rot * Vector3.forward * 20f;
        cam.orthographicSize = Mathf.Max(b0.extents.magnitude, 0.2f) * 1.05f;
        keyLight.transform.rotation = Quaternion.Euler(50f, 20f, 0f);

        var rt = RenderTexture.GetTemporary(Size, Size, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 4;
        cam.targetTexture = rt;
        keyLight.enabled = true;
        cam.Render();
        keyLight.enabled = false;

        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { name = "thumb_" + prefab.Id };
        tex.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        cam.targetTexture = null;
        RenderTexture.ReleaseTemporary(rt);
        Object.DestroyImmediate(go);
        return tex;
    }

    static void EnsureRig(int layer)
    {
        if (cam != null) return;
        var go = new GameObject("[GardenThumbnailCamera]") { hideFlags = HideFlags.HideAndDontSave };
        cam = go.AddComponent<Camera>();
        cam.enabled = false;
        cam.orthographic = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
        cam.cullingMask = 1 << layer;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 60f;

        var lightGo = new GameObject("[GardenThumbnailLight]") { hideFlags = HideFlags.HideAndDontSave };
        keyLight = lightGo.AddComponent<Light>();
        keyLight.type = LightType.Directional;
        keyLight.intensity = 1.1f;
        keyLight.cullingMask = 1 << layer;
        keyLight.shadows = LightShadows.None;
        keyLight.enabled = false;
    }
}
