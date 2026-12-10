using System.Collections.Generic;
using UnityEngine;

/// <summary>Keeps <see cref="Count"/> fairies on the island; a new one wanders in a while after one leaves.</summary>
public class GardenVisitors : MonoBehaviour
{
    public int Count = 2;
    public float ArriveDelay = 6f;

    readonly List<GardenVisitor> visitors = new List<GardenVisitor>();
    GameObject prefab;
    GardenDesigner designer;
    float nextArrival;

    public IReadOnlyList<GardenVisitor> All => visitors;

    void Start()
    {
        designer = GetComponent<GardenDesigner>();
        prefab = Resources.Load<GameObject>("GardenVisitors/Fairy");
        if (prefab == null) Debug.LogWarning("[Garden] Resources/GardenVisitors/Fairy is missing: run ChillLofi/Garden/Build Module Prefabs");
        nextArrival = Time.time + 0.5f;
    }

    void Update()
    {
        if (prefab == null || designer == null || visitors.Count >= Count || Time.time < nextArrival) return;
        nextArrival = Time.time + ArriveDelay;
        var free = new List<Vector2Int>();
        foreach (var c in designer.Cells)
            if (designer.IsWalkable(c.Pos) && !IsTaken(c.Pos, null)) free.Add(c.Pos);
        if (free.Count == 0) return;
        var go = Instantiate(prefab, transform);
        go.name = "Fairy";
        var v = go.GetComponent<GardenVisitor>();
        visitors.Add(v);
        v.Init(this, designer, free[Random.Range(0, free.Count)]);
    }

    public bool IsTaken(Vector2Int cell, GardenVisitor except)
    {
        foreach (var v in visitors)
            if (v != null && v != except && v.Cell == cell) return true;
        return false;
    }

    public void Forget(GardenVisitor v)
    {
        visitors.Remove(v);
        nextArrival = Time.time + ArriveDelay;
    }
}
