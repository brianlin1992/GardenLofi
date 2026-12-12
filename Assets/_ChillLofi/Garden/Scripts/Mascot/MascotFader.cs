using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Fades her out of the way when she hides the item the player selected or drags (MASCOT_SYSTEM.md, section 9).
/// Checked a few times a second. While faded her renderers use a see-through unlit copy of her texture made from
/// GardenDesigner.UnlitTemplate(true): she draws after the opaque billboards, so there is nothing to sort against.
/// </summary>
public class MascotFader
{
    readonly MascotController m;
    readonly List<Renderer> renderers = new List<Renderer>();
    readonly List<Material[]> originals = new List<Material[]>();
    readonly List<Material[]> faded = new List<Material[]>();
    readonly List<Material> fadeMats = new List<Material>();
    float nextCheck, alpha = 1f, target = 1f;
    bool usingFaded;
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");

    public MascotFader(MascotController m)
    {
        this.m = m;
        var template = GardenDesigner.UnlitTemplate(true);
        var made = new Dictionary<Material, Material>();
        foreach (var r in m.GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer) continue;
            var mats = r.sharedMaterials;
            var copy = new Material[mats.Length];
            for (int i = 0; i < mats.Length; i++)
            {
                var src = mats[i];
                if (src == null) continue;
                if (!made.TryGetValue(src, out var fm))
                {
                    fm = template != null ? new Material(template) : new Material(src);
                    fm.name = src.name + " (faded)";
                    if (src.HasProperty(BaseMapId) && fm.HasProperty(BaseMapId)) fm.SetTexture(BaseMapId, src.GetTexture(BaseMapId));
                    made[src] = fm;
                    fadeMats.Add(fm);
                }
                copy[i] = fm;
            }
            renderers.Add(r);
            originals.Add(mats);
            faded.Add(copy);
        }
    }

    public void Tick(float dt)
    {
        if (Time.unscaledTime >= nextCheck)
        {
            nextCheck = Time.unscaledTime + 1f / Mathf.Max(1f, m.Config.FadeChecksPerSecond);
            target = HidesPlayersItem() ? m.Config.FadedAlpha : 1f;
        }
        if (Mathf.Approximately(alpha, target)) return;
        alpha = Mathf.MoveTowards(alpha, target, dt / 0.25f);
        bool wantFaded = alpha < 0.999f;
        if (wantFaded != usingFaded)
        {
            usingFaded = wantFaded;
            for (int i = 0; i < renderers.Count; i++)
                if (renderers[i] != null) renderers[i].sharedMaterials = wantFaded ? faded[i] : originals[i];
        }
        foreach (var fm in fadeMats) fm.SetColor(BaseColorId, new Color(1f, 1f, 1f, alpha));
    }

    bool HidesPlayersItem()
    {
        var d = m.Designer;
        if (d == null || d.Cam == null || m.Hidden) return false;
        var item = d.Moving != null ? d.Moving : d.Selected;
        if (item == null) return false;
        var cam = d.Cam;
        if (!ScreenRect(m.BodyBounds(), cam, out Rect mine, out float myDepth)) return false;
        if (!ScreenRect(Bounds(item), cam, out Rect theirs, out float theirDepth)) return false;
        return myDepth < theirDepth && mine.Overlaps(theirs);
    }

    static Bounds Bounds(GardenItem item)
    {
        var rs = item.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(item.transform.position, Vector3.one * 0.5f);
        var b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    static readonly Vector3[] corners = new Vector3[8];

    static bool ScreenRect(Bounds b, Camera cam, out Rect rect, out float depth)
    {
        Vector3 c = b.center, e = b.extents;
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        int n = 0;
        for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
                for (int z = -1; z <= 1; z += 2)
                    corners[n++] = c + Vector3.Scale(e, new Vector3(x, y, z));
        for (int i = 0; i < 8; i++)
        {
            Vector3 s = cam.WorldToScreenPoint(corners[i]);
            minX = Mathf.Min(minX, s.x); maxX = Mathf.Max(maxX, s.x);
            minY = Mathf.Min(minY, s.y); maxY = Mathf.Max(maxY, s.y);
        }
        rect = Rect.MinMaxRect(minX, minY, maxX, maxY);
        depth = Vector3.Dot(c - cam.transform.position, cam.transform.forward);
        return depth > 0f;
    }

    public void Dispose()
    {
        foreach (var fm in fadeMats) if (fm != null) Object.Destroy(fm);
    }
}
