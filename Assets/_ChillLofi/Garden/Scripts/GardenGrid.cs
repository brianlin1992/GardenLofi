using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The island: a square grid of cells, each with a stack of tiles and at most one thing on top.
/// One cell is 1 m wide, one tile 0.5 m high. Cell (x, y) is centred on world (x, *, y).
/// </summary>
public class GardenGrid
{
    public const float CellSize = 1f;
    public const float TileHeight = 0.5f;
    public const int MaxHeight = 3;

    public class Cell
    {
        public readonly Vector2Int Pos;
        public readonly List<GardenItem> Tiles = new List<GardenItem>();
        public GardenItem Occupant; // item, pot or coin
        /// <summary>Coins resting on the occupant, bottom to top. Empty when there is no occupant.</summary>
        public readonly List<GardenItem> Coins = new List<GardenItem>();
        public bool Lit;

        public Cell(Vector2Int pos) { Pos = pos; }

        public int Height => Tiles.Count;
        public GardenItem TopTile => Tiles.Count > 0 ? Tiles[Tiles.Count - 1] : null;
        public bool HasGround => Tiles.Count > 0;
    }

    readonly Dictionary<Vector2Int, Cell> cells = new Dictionary<Vector2Int, Cell>();

    public static readonly Vector2Int[] Neighbours4 =
    {
        Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down,
    };

    public IEnumerable<Cell> Cells => cells.Values;
    public int Count => cells.Count;

    public Cell Get(Vector2Int pos) => cells.TryGetValue(pos, out var c) ? c : null;

    public Cell GetOrCreate(Vector2Int pos)
    {
        if (!cells.TryGetValue(pos, out var c))
            cells[pos] = c = new Cell(pos);
        return c;
    }

    public void RemoveIfEmpty(Vector2Int pos)
    {
        if (cells.TryGetValue(pos, out var c) && c.Tiles.Count == 0 && c.Occupant == null && c.Coins.Count == 0)
            cells.Remove(pos);
    }

    public void Clear() => cells.Clear();

    public static Vector3 CellToWorld(Vector2Int pos, int height)
    {
        return new Vector3(pos.x * CellSize, height * TileHeight, pos.y * CellSize);
    }

    public static Vector2Int WorldToCell(Vector3 world)
    {
        return new Vector2Int(Mathf.RoundToInt(world.x / CellSize), Mathf.RoundToInt(world.z / CellSize));
    }

    /// <summary>Top of the ground at this cell (0 where there is no tile).</summary>
    public float SurfaceY(Vector2Int pos)
    {
        var c = Get(pos);
        return (c != null ? c.Height : 0) * TileHeight;
    }

    public bool IsNextToGround(Vector2Int pos)
    {
        foreach (var d in Neighbours4)
        {
            var n = Get(pos + d);
            if (n != null && n.HasGround) return true;
        }
        return false;
    }

    /// <summary>Free cells with ground, nearest to <paramref name="from"/> first.</summary>
    public List<Cell> FreeGroundCells(Vector2Int from, System.Func<Cell, bool> accept = null)
    {
        var list = new List<Cell>();
        foreach (var c in cells.Values)
            if (c.HasGround && c.Occupant == null && (accept == null || accept(c)))
                list.Add(c);
        list.Sort((a, b) => (a.Pos - from).sqrMagnitude.CompareTo((b.Pos - from).sqrMagnitude));
        return list;
    }
}
