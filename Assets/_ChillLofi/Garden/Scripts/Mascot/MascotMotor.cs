using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

/// <summary>
/// Moves her over the grid (MASCOT_SYSTEM.md, section 9): A* on the 4-neighbour grid, a walk between cell
/// centres, a hop for a one-tile step, and a teleport for long trips, gaps, water and blocked paths.
/// She never occupies cells; the grid doesn't know about her.
/// </summary>
public class MascotMotor
{
    readonly MascotController m;
    readonly Transform t;

    // path state
    readonly List<Vector2Int> path = new List<Vector2Int>(32);
    int pathIndex;
    Vector3 segFrom, segTo;
    float segT, segLength;
    bool segHop, running, waitingForTurn;
    float speed;
    Action onArrive;
    Vector2Int destination;

    // A* buffers (reused: no allocations per search beyond growth)
    readonly Dictionary<Vector2Int, Vector2Int> cameFrom = new Dictionary<Vector2Int, Vector2Int>();
    readonly Dictionary<Vector2Int, int> cost = new Dictionary<Vector2Int, int>();
    readonly List<Vector2Int> open = new List<Vector2Int>(64);
    readonly Queue<Vector2Int> flood = new Queue<Vector2Int>(64);

    public bool Moving { get; private set; }
    public bool Teleporting { get; private set; }
    public Vector2Int Destination => destination;
    /// <summary>The cell under her (by position).</summary>
    public Vector2Int Cell => m.Designer != null ? GardenGrid.WorldToCell(m.Designer.ModulesContainer.InverseTransformPoint(t.position)) : default;

    float targetYaw;
    bool turning;
    float yawVelocity;

    public MascotMotor(MascotController m)
    {
        this.m = m;
        t = m.transform;
    }

    GardenDesigner D => m.Designer;

    // ------------------------------------------------------------
    // Walkability
    // ------------------------------------------------------------

    /// <summary>She can stand here: ground, not water, nothing on it (coins excepted when passing).</summary>
    public bool CanStand(Vector2Int pos, bool passing = false)
    {
        var c = D.GetCell(pos);
        if (c == null || !c.HasGround || c.TopTile.Id == "Tile_Water") return false;
        if (c.Occupant == null) return true;
        return passing && c.Occupant.Kind == GardenItemKind.Coin;
    }

    int HeightOf(Vector2Int pos) { var c = D.GetCell(pos); return c != null ? c.Height : 0; }

    bool CanStep(Vector2Int from, Vector2Int to, Vector2Int goal)
    {
        var fromItem = D.GetCell(from)?.Occupant;
        if (fromItem != null && fromItem.Id == "Bench" && to != BenchFront(fromItem)) return false;
        if (to == goal && goalAllowsOccupant)
        {
            var item = D.GetCell(to)?.Occupant;
            if (item != null && item.Id == "Bench" && from != BenchFront(item)) return false;
        }
        if (to != goal && !CanStand(to, passing: true)) return false;
        if (to == goal && !CanStand(to) && !goalAllowsOccupant) return false;
        return Mathf.Abs(HeightOf(to) - HeightOf(from)) <= 1;
    }

    bool goalAllowsOccupant;
    const float BenchFrontOffset = 0.36f;

    static Vector2Int BenchFront(GardenItem bench)
    {
        Vector3 front = Quaternion.Euler(0f, bench.Turns * 90f, 0f) * Vector3.back;
        return bench.Cell + new Vector2Int(Mathf.RoundToInt(front.x), Mathf.RoundToInt(front.z));
    }

    Vector3 BenchApproach(GardenItem bench)
    {
        return StandPoint(bench.Cell) - bench.transform.forward * BenchFrontOffset;
    }

    GardenItem targetBench;

    Vector3 DestinationPoint(Vector2Int cell)
    {
        return targetBench != null && cell == destination ? BenchApproach(targetBench) : StandPoint(cell);
    }

    /// <summary>A* from her cell. False when there is no path within MaxPathVisits.</summary>
    public bool FindPath(Vector2Int from, Vector2Int goal, List<Vector2Int> result, bool goalMayBeOccupied = false)
    {
        result.Clear();
        goalAllowsOccupant = goalMayBeOccupied;
        if (from == goal) { result.Add(goal); return true; }
        cameFrom.Clear(); cost.Clear(); open.Clear();
        cost[from] = 0;
        open.Add(from);
        int visits = 0, max = m.Config.MaxPathVisits;
        while (open.Count > 0 && visits++ < max)
        {
            int best = 0, bestF = int.MaxValue;
            for (int i = 0; i < open.Count; i++)
            {
                var p = open[i];
                int f = cost[p] + Mathf.Abs(goal.x - p.x) + Mathf.Abs(goal.y - p.y);
                if (f < bestF) { bestF = f; best = i; }
            }
            var cur = open[best];
            open.RemoveAt(best);
            if (cur == goal)
            {
                for (var p = goal; p != from; p = cameFrom[p]) result.Add(p);
                result.Reverse();
                return true;
            }
            foreach (var d in GardenGrid.Neighbours4)
            {
                var n = cur + d;
                if (!CanStep(cur, n, goal)) continue;
                int c = cost[cur] + 1;
                if (cost.TryGetValue(n, out int old) && old <= c) continue;
                cost[n] = c;
                cameFrom[n] = cur;
                if (!open.Contains(n)) open.Add(n);
            }
        }
        return false;
    }

    /// <summary>Steps from her cell to every cell she can walk to (flood fill); unreachable cells are absent.</summary>
    public void Distances(Dictionary<Vector2Int, int> result)
    {
        result.Clear();
        var start = Cell;
        result[start] = 0;
        flood.Clear();
        flood.Enqueue(start);
        while (flood.Count > 0)
        {
            var cur = flood.Dequeue();
            int d = result[cur];
            if (d >= 40) continue;
            foreach (var dir in GardenGrid.Neighbours4)
            {
                var n = cur + dir;
                if (result.ContainsKey(n) || !CanStand(n, passing: true)) continue;
                if (Mathf.Abs(HeightOf(n) - HeightOf(cur)) > 1) continue;
                result[n] = d + 1;
                flood.Enqueue(n);
            }
        }
    }

    // ------------------------------------------------------------
    // Commands
    // ------------------------------------------------------------

    /// <summary>
    /// Walks to a cell (or teleports when the path is missing or long). <paramref name="goalMayBeOccupied"/>: the
    /// goal is an item she stands on (bench, rock). False if the cell can't be reached even by teleport.
    /// </summary>
    public bool GoTo(Vector2Int goal, Action arrived, bool run = false, bool goalMayBeOccupied = false)
    {
        Stop();
        destination = goal;
        onArrive = arrived;
        var c = D.GetCell(goal);
        if (c == null || !c.HasGround) return false;
        targetBench = goalMayBeOccupied && c.Occupant != null && c.Occupant.Id == "Bench" ? c.Occupant : null;
        bool behindOnSameTile = targetBench != null && Cell == goal &&
            targetBench.transform.InverseTransformPoint(t.position).z > -0.15f;
        if (behindOnSameTile || !FindPath(Cell, goal, path, goalMayBeOccupied) ||
            (targetBench == null && path.Count > m.Config.TeleportBeyondCells))
        {
            Teleport(goal, arrived, targetBench);
            return true;
        }
        running = run;
        speed = run ? m.Config.RunSpeed : m.Config.WalkSpeed;
        pathIndex = 0;
        Moving = true;
        StartSegment();
        return true;
    }

    public void Stop()
    {
        if (Moving) { Moving = false; m.Anim.Play("Idle", 0.25f); }
        onArrive = null;
    }

    void StartSegment()
    {
        if (pathIndex >= path.Count)
        {
            Moving = false;
            m.Anim.Play("Idle", 0.25f);
            var cb = onArrive; onArrive = null;
            cb?.Invoke();
            return;
        }
        var next = path[pathIndex];
        segFrom = t.position;
        segTo = DestinationPoint(next);
        segLength = Vector3.Distance(new Vector3(segFrom.x, 0f, segFrom.z), new Vector3(segTo.x, 0f, segTo.z));
        segHop = Mathf.Abs(segTo.y - segFrom.y) > 0.2f;
        segT = 0f;
        Face(segTo);
        waitingForTurn = !segHop && turning && Mathf.Abs(Mathf.DeltaAngle(t.eulerAngles.y, targetYaw)) > 12f;
        if (segHop) m.Anim.Play(segTo.y > segFrom.y ? "HopUp" : "HopDown", 0.1f);
        else if (waitingForTurn) m.Anim.Play("Idle", 0.1f);
        else StartGait();
    }

    void StartGait()
    {
        if (m.Anim.Current != (running ? "Run" : "Walk"))
            m.Anim.StartGait(running, speed, m.Config.WalkClipSpeed);
    }

    /// <summary>Where she stands on a cell: the centre of the ground top.</summary>
    public Vector3 StandPoint(Vector2Int pos) => D.CellTopWorld(pos);

    public void Teleport(Vector2Int goal, Action arrived, GardenItem bench = null)
    {
        Moving = false;
        Teleporting = true;
        destination = goal;
        float half = m.Config.TeleportTime;
        Vector3 scale = m.BaseScale;
        t.DOKill();
        m.Anim.Play("TeleportOut", 0.1f);
        m.Fx.Burst(MascotFx.Kind.Sparkles, t.position + Vector3.up * 0.5f);
        var seq = DOTween.Sequence().SetLink(m.gameObject);
        seq.Append(t.DOScale(scale * 0.05f, half).SetEase(Ease.InBack));
        seq.Join(t.DORotate(new Vector3(0f, 540f, 0f), half, RotateMode.LocalAxisAdd).SetEase(Ease.InQuad));
        seq.AppendCallback(() =>
        {
            t.position = bench != null ? BenchApproach(bench) : StandPoint(goal);
            m.Fx.Burst(MascotFx.Kind.Sparkles, t.position + Vector3.up * 0.5f);
            m.Anim.Play("TeleportIn", 0.05f);
        });
        seq.Append(t.DOScale(scale, half).SetEase(Ease.OutBack));
        seq.Join(t.DORotate(new Vector3(0f, 360f, 0f), half, RotateMode.LocalAxisAdd).SetEase(Ease.OutQuad));
        seq.OnComplete(() =>
        {
            Teleporting = false;
            targetYaw = t.eulerAngles.y;
            m.Anim.Play("Idle", 0.3f);
            arrived?.Invoke();
        });
    }

    /// <summary>Appear at a cell with the teleport-in effect (spawning).</summary>
    public void AppearAt(Vector2Int pos)
    {
        t.position = StandPoint(pos);
        t.localScale = m.BaseScale * 0.05f;
        Teleporting = true;
        m.Fx.Burst(MascotFx.Kind.Sparkles, t.position + Vector3.up * 0.5f);
        m.Anim.Play("TeleportIn", 0f);
        t.DOScale(m.BaseScale, m.Config.TeleportTime).SetEase(Ease.OutBack).SetLink(m.gameObject)
            .OnComplete(() => { Teleporting = false; m.Anim.Play("Idle", 0.3f); });
    }

    /// <summary>Turn the body toward a point over TurnTime.</summary>
    public void Face(Vector3 world)
    {
        Vector3 dir = world - t.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return;
        targetYaw = Quaternion.LookRotation(dir).eulerAngles.y;
        turning = true;
    }

    public void FaceYaw(float yaw) { targetYaw = yaw; turning = true; }

    public void PrepareToSit(float yaw)
    {
        Stop();
        t.DOKill();
        FaceYaw(yaw);
    }

    /// <summary>Back down onto the ground of her cell (after sitting on something, or when the tile changed).</summary>
    public void SnapToGround(float time = 0.3f)
    {
        var c = D.GetCell(Cell);
        if (c == null || !c.HasGround) return;
        Vector3 p = c.Occupant != null && c.Occupant.Id == "Bench" ? BenchApproach(c.Occupant) : StandPoint(Cell);
        // Step off whatever she sat on, onto the cell centre
        t.DOKill();
        if (time <= 0f) t.position = p;
        else t.DOMove(p, time).SetEase(Ease.OutQuad).SetLink(m.gameObject);
    }

    public void Tick(float dt)
    {
        if (turning)
        {
            float yaw = Mathf.SmoothDampAngle(t.eulerAngles.y, targetYaw, ref yawVelocity, m.Config.TurnTime * 0.5f);
            t.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (Mathf.Abs(Mathf.DeltaAngle(yaw, targetYaw)) < 0.5f) turning = false;
        }
        if (!Moving) return;

        if (waitingForTurn && Mathf.Abs(Mathf.DeltaAngle(t.eulerAngles.y, targetYaw)) <= 12f)
        {
            waitingForTurn = false;
            StartGait();
        }
        if (!segHop) return;
        segT += dt / Mathf.Max(0.05f, m.Config.HopTime);
        AdvanceSegment();
    }

    public void AdvanceOnFoot(float dt)
    {
        if (!Moving || segHop || waitingForTurn || dt <= 0f) return;
        float distance = m.Anim.StepDistance(speed * dt);
        segT = segLength > 0.0001f ? segT + distance / segLength : 1f;
        AdvanceSegment();
    }

    void AdvanceSegment()
    {
        float u = Mathf.Clamp01(segT);
        Vector3 p = Vector3.Lerp(segFrom, segTo, u);
        if (segHop) p.y += Mathf.Sin(u * Mathf.PI) * m.Config.HopHeight;
        t.position = p;
        if (u >= 1f)
        {
            pathIndex++;
            // The next cell may have changed under her (tile removed, item placed): search again
            if (pathIndex < path.Count && !CanStep(path[pathIndex - 1], path[pathIndex], destination))
            {
                var dest = destination; var cb = onArrive;
                GoTo(dest, cb, running, goalAllowsOccupant);
                return;
            }
            StartSegment();
        }
    }

    /// <summary>Nearest cell she can stand on, at least <paramref name="minDistance"/> from a point (in cells).</summary>
    public bool NearestFreeCell(Vector3 awayFrom, float minDistance, out Vector2Int best)
    {
        best = default;
        var from = Cell;
        var away = GardenGrid.WorldToCell(D.ModulesContainer.InverseTransformPoint(awayFrom));
        float bestD = float.MaxValue;
        bool found = false;
        foreach (var c in D.Cells)
        {
            if (!CanStand(c.Pos)) continue;
            if ((c.Pos - away).magnitude < minDistance) continue;
            float d = (c.Pos - from).sqrMagnitude;
            if (d < bestD) { bestD = d; best = c.Pos; found = true; }
        }
        return found;
    }
}
