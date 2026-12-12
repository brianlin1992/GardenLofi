using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Named empty GameObjects on item prefabs that tell the ambient critters where to go (GardenAmbience):
/// <list type="bullet">
/// <item><see cref="BirdLanding"/>: a bird perches here (tree branch, bench backrest, lantern top, scarecrow arm...).</item>
/// <item><see cref="Flower"/>: bees and butterflies visit here (grown plants, lavender, berry bush...).</item>
/// <item><see cref="BeeHome"/>: bees live here and fly out from it (the beehive's entrance).</item>
/// </list>
/// GardenPrefabBuilder adds them (its Anchors table). An anchor under an inactive child (a plant stage not shown yet)
/// is skipped, so bees only visit plants that have grown flowers.
/// </summary>
public static class GardenAnchors
{
    public const string BirdLanding = "Anchor_BirdLanding";
    public const string Flower = "Anchor_Flower";
    public const string BeeHome = "Anchor_BeeHome";

    /// <summary>Every active anchor with this name on the items standing on the island.</summary>
    public static void Collect(GardenDesigner d, string name, List<Transform> into)
    {
        into.Clear();
        foreach (var c in d.Cells)
        {
            var o = c.Occupant;
            if (o != null) Find(o.transform, name, into);
        }
    }

    static void Find(Transform t, string name, List<Transform> into)
    {
        foreach (Transform child in t)
        {
            if (!child.gameObject.activeSelf) continue;
            if (child.name == name) into.Add(child);
            else if (child.childCount > 0) Find(child, name, into);
        }
    }

    /// <summary>Still there and shown (not removed, not under a hidden plant stage).</summary>
    public static bool Usable(Transform anchor) => anchor != null && anchor.gameObject.activeInHierarchy;
}
