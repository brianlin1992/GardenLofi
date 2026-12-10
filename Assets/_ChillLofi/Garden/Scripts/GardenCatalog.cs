using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Every garden prefab under Resources/GardenModules, by id. The garden's counterpart of
/// the RoomEditor's Resources/InteriorModules furniture list.
/// </summary>
public static class GardenCatalog
{
    public const string Folder = "GardenModules";

    static Dictionary<string, GardenItem> byId;
    static List<GardenItem> all;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        byId = null;
        all = null;
    }

    public static IReadOnlyList<GardenItem> All
    {
        get { Load(); return all; }
    }

    public static GardenItem Get(string id)
    {
        Load();
        return id != null && byId.TryGetValue(id, out var item) ? item : null;
    }

    public static IEnumerable<GardenItem> OfKind(GardenItemKind kind)
    {
        Load();
        foreach (var item in all)
            if (item.Kind == kind) yield return item;
    }

    /// <summary>Weighted random pick among the items the pot can make.</summary>
    public static GardenItem RandomPotItem()
    {
        Load();
        float total = 0f;
        foreach (var item in all)
            if (item.Kind == GardenItemKind.Item) total += Mathf.Max(0f, item.PotWeight);
        float roll = Random.value * total;
        foreach (var item in all)
        {
            if (item.Kind != GardenItemKind.Item || item.PotWeight <= 0f) continue;
            roll -= item.PotWeight;
            if (roll <= 0f) return item;
        }
        return null;
    }

    static void Load()
    {
        if (all != null) return;
        all = new List<GardenItem>();
        byId = new Dictionary<string, GardenItem>();
        foreach (var go in Resources.LoadAll<GameObject>(Folder))
        {
            var item = go.GetComponent<GardenItem>();
            if (item == null || string.IsNullOrEmpty(item.Id)) continue;
            if (byId.ContainsKey(item.Id))
            {
                Debug.LogWarning($"[GardenCatalog] Duplicate id {item.Id} on {go.name}");
                continue;
            }
            byId[item.Id] = item;
            all.Add(item);
        }
        all.Sort((a, b) => a.Kind != b.Kind ? a.Kind.CompareTo(b.Kind) : string.CompareOrdinal(a.Id, b.Id));
    }
}
