using UnityEngine;

/// <summary>
/// Recolours the submeshes whose material name contains <see cref="MaterialKey"/> (the "petal" parts of the
/// flower models), so one set of models serves every flower species.
/// </summary>
public class GardenTint : MonoBehaviour
{
    public string MaterialKey = "petal";
    public Color Color = Color.white;

    static MaterialPropertyBlock mpb;

    void Start() => Apply();

    public void Apply()
    {
        mpb ??= new MaterialPropertyBlock();
        foreach (var r in GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null || !mats[i].name.Contains(MaterialKey)) continue;
                mpb.Clear();
                mpb.SetColor("_BaseColor", Color);
                r.SetPropertyBlock(mpb, i);
            }
        }
        GardenBaker.Invalidate(GetComponentInParent<GardenItem>());
    }
}
