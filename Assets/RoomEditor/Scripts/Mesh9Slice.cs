using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// 9-slice for a 3D mesh, like a Sliced Image on a Canvas: the 4 corners keep their geometry
// and the edges fill the new size. The source mesh needs Read/Write enabled in its import settings.
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter))]
public class Mesh9Slice : MonoBehaviour
{
    public enum Axis { X, Y, Z }
    public enum FillMode { Stretch, Repeat }

    public Mesh SourceMesh;

    [Header("Mesh axes to slice along")]
    public Axis WidthAxis = Axis.X;
    public Axis DepthAxis = Axis.Y;

    [Header("Slice lines in source mesh units: x = start, y = end")]
    public Vector2 WidthSlice;
    public Vector2 DepthSlice;

    [Header("Final size in world units, grown from the mesh center")]
    public Vector2 Size;

    [Tooltip("Repeat keeps the middle's shape, best when the slice spans whole tiles. Stretch widens it.")]
    public FillMode Fill = FillMode.Repeat;

    [Tooltip("Repeat only: where copies meet, vertices within this distance are merged across the seam, in source mesh units. 0 turns it off.")]
    public float WeldDistance = 0.01f;

    struct Vertex
    {
        public Vector3 Position;
        public Vector3 Normal;
        public Vector4 Tangent;
        public Vector2 Uv;
    }

    struct Slice
    {
        public float Start;
        public float End;
        public float Delta;
        public int Count;
        public float TileSize;

        public float Scale => TileSize / (End - Start);

        public float Remap(float value, int cell, int repeat)
        {
            if (cell == 0) return value - Delta;
            if (cell == 2) return value + Delta;
            return Start - Delta + ((value - Start) / (End - Start) + repeat) * TileSize;
        }
    }

    const float SeamTolerance = 0.0001f;
    const float MinSnapFacing = 0.7f;
    const float MaxSnapUvDistance = 0.2f;

    Mesh generatedMesh;
    Mesh builtFromMesh;
    bool isDirty;

    void Reset()
    {
        // Unity can call Reset after the first build, when the filter already holds the generated mesh
        Mesh filterMesh = GetComponent<MeshFilter>().sharedMesh;
        SourceMesh = filterMesh == generatedMesh ? builtFromMesh : filterMesh;
        if (SourceMesh == null) return;
        Vector3 size = Vector3.Scale(SourceMesh.bounds.size, transform.lossyScale);
        Size = new Vector2(size[(int)WidthAxis], size[(int)DepthAxis]);
        WidthSlice = MiddleThird((int)WidthAxis);
        DepthSlice = MiddleThird((int)DepthAxis);
    }

    Vector2 MiddleThird(int axis)
    {
        Bounds bounds = SourceMesh.bounds;
        return new Vector2(bounds.center[axis] - bounds.size[axis] / 6f, bounds.center[axis] + bounds.size[axis] / 6f);
    }

    void OnEnable()
    {
        // A newly added component enables before the editor calls Reset
        if (SourceMesh == null) Reset();
        if (SourceMesh != null) Rebuild();
    }

    void OnDisable()
    {
        GetComponent<MeshFilter>().sharedMesh = SourceMesh;
    }

    void OnDestroy()
    {
        if (generatedMesh == null) return;
        if (Application.isPlaying) Destroy(generatedMesh);
        else DestroyImmediate(generatedMesh);
    }

    void OnValidate()
    {
        isDirty = true;
    }

    void Update()
    {
        if (isDirty) Rebuild();
    }

    public void Rebuild()
    {
        isDirty = false;
        int width = (int)WidthAxis;
        int depth = (int)DepthAxis;

        Slice sliceU = MakeSlice(WidthSlice, width, Size.x);
        Slice sliceV = MakeSlice(DepthSlice, depth, Size.y);

        Vector3[] vertices = SourceMesh.vertices;
        Vector3[] normals = SourceMesh.normals;
        Vector4[] tangents = SourceMesh.tangents;
        Vector2[] uvs = SourceMesh.uv;

        var positions = new List<Vector3>();
        var outNormals = new List<Vector3>();
        var outTangents = new List<Vector4>();
        var outUvs = new List<Vector2>();
        var submeshes = new List<int>[SourceMesh.subMeshCount];

        SeamSnap snapU = MakeSeamSnap(ref sliceU, width, vertices, normals, tangents, uvs);
        SeamSnap snapV = MakeSeamSnap(ref sliceV, depth, vertices, normals, tangents, uvs);

        var poly = new List<Vertex>(3);
        var cellsU = new[] { new List<Vertex>(), new List<Vertex>(), new List<Vertex>() };
        var cellsV = new[] { new List<Vertex>(), new List<Vertex>(), new List<Vertex>() };
        var rest = new List<Vertex>();

        for (int sub = 0; sub < SourceMesh.subMeshCount; sub++)
        {
            var triangles = new List<int>();
            submeshes[sub] = triangles;
            int[] indices = SourceMesh.GetTriangles(sub);

            for (int i = 0; i < indices.Length; i += 3)
            {
                poly.Clear();
                for (int corner = 0; corner < 3; corner++)
                {
                    int index = indices[i + corner];
                    poly.Add(new Vertex { Position = vertices[index], Normal = normals[index], Tangent = tangents[index], Uv = uvs[index] });
                }

                Split(poly, width, sliceU.Start, cellsU[0], rest);
                Split(rest, width, sliceU.End, cellsU[1], cellsU[2]);

                for (int u = 0; u < 3; u++)
                {
                    Split(cellsU[u], depth, sliceV.Start, cellsV[0], rest);
                    Split(rest, depth, sliceV.End, cellsV[1], cellsV[2]);

                    for (int v = 0; v < 3; v++)
                    {
                        if (cellsV[v].Count < 3) continue;
                        int repeatsU = u == 1 ? sliceU.Count : 1;
                        int repeatsV = v == 1 ? sliceV.Count : 1;
                        for (int ru = 0; ru < repeatsU; ru++)
                            for (int rv = 0; rv < repeatsV; rv++)
                                Emit(cellsV[v], u, v, ru, rv, ref sliceU, ref sliceV, snapU, snapV, width, depth, positions, outNormals, outTangents, outUvs, triangles);
                    }
                }
            }
        }

        if (generatedMesh == null)
        {
            generatedMesh = new Mesh { name = SourceMesh.name + " (9-slice)", hideFlags = HideFlags.DontSave, indexFormat = IndexFormat.UInt32 };
        }
        generatedMesh.Clear();
        generatedMesh.SetVertices(positions);
        generatedMesh.SetNormals(outNormals);
        generatedMesh.SetTangents(outTangents);
        generatedMesh.SetUVs(0, outUvs);
        generatedMesh.subMeshCount = submeshes.Length;
        for (int sub = 0; sub < submeshes.Length; sub++)
            generatedMesh.SetTriangles(submeshes[sub], sub);
        generatedMesh.RecalculateBounds();

        builtFromMesh = SourceMesh;
        GetComponent<MeshFilter>().sharedMesh = generatedMesh;
    }

    // The two ends of the middle never match exactly on a hand-modeled mesh, so copies leave slits.
    // Snaps each copy's end onto the start profile, which is what the next copy begins with.
    class SeamSnap
    {
        struct Segment
        {
            public Vector3 A;
            public Vector3 B;
            public Vector3 Normal;
            public Vector2 Uv;
        }

        readonly int axis;
        readonly float start;
        readonly float end;
        readonly float distance;
        readonly List<Segment> segments = new List<Segment>();
        readonly Dictionary<(Vector3, Vector3, Vector2), Vector3> snapped = new Dictionary<(Vector3, Vector3, Vector2), Vector3>();

        public SeamSnap(int axis, float start, float end, float distance)
        {
            this.axis = axis;
            this.start = start;
            this.end = end;
            this.distance = distance;
        }

        public void AddTriangle(List<Vertex> triangle)
        {
            int crossings = 0;
            Vector3 first = Vector3.zero;
            Vector3 second = Vector3.zero;
            Vector3 normal = Vector3.zero;
            Vector2 uv = Vector2.zero;

            for (int i = 0; i < 3; i++)
            {
                Vertex a = triangle[i];
                Vertex b = triangle[(i + 1) % 3];
                float sideA = a.Position[axis] - start;
                float sideB = b.Position[axis] - start;
                if (sideA * sideB >= 0f) continue;

                Vertex crossing = Lerp(a, b, sideA / (sideA - sideB));
                if (crossings == 0) first = crossing.Position;
                else second = crossing.Position;
                normal += crossing.Normal;
                uv += crossing.Uv;
                crossings++;
            }

            if (crossings == 2)
                segments.Add(new Segment { A = first, B = second, Normal = normal.normalized, Uv = uv * 0.5f });
        }

        // Same facing and same texture region, so geometry hidden behind another part stays hidden
        static bool IsSameSurface(Segment segment, Vector3 normal, Vector2 uv)
        {
            return Vector3.Dot(segment.Normal, normal) >= MinSnapFacing && (segment.Uv - uv).sqrMagnitude <= MaxSnapUvDistance * MaxSnapUvDistance;
        }

        public bool IsOnEnd(Vector3 position)
        {
            return Mathf.Abs(position[axis] - end) < SeamTolerance;
        }

        public Vector3 Snap(Vector3 position, Vector3 normal, Vector2 uv)
        {
            if (snapped.TryGetValue((position, normal, uv), out Vector3 result))
                return result;

            result = position;
            Vector3 flat = position;
            flat[axis] = start;
            float maxSqr = distance * distance;
            float bestSqr = maxSqr;

            // Corners first: both faces of a hard edge must land on the same point or the edge cracks
            foreach (Segment segment in segments)
            {
                if (!IsSameSurface(segment, normal, uv)) continue;

                float sqrA = (segment.A - flat).sqrMagnitude;
                if (sqrA < bestSqr)
                {
                    bestSqr = sqrA;
                    result = segment.A;
                }
                float sqrB = (segment.B - flat).sqrMagnitude;
                if (sqrB < bestSqr)
                {
                    bestSqr = sqrB;
                    result = segment.B;
                }
            }

            if (bestSqr < maxSqr)
            {
                result[axis] = position[axis];
                snapped[(position, normal, uv)] = result;
                return result;
            }

            foreach (Segment segment in segments)
            {
                if (!IsSameSurface(segment, normal, uv)) continue;

                Vector3 line = segment.B - segment.A;
                float t = line.sqrMagnitude > 0f ? Mathf.Clamp01(Vector3.Dot(flat - segment.A, line) / line.sqrMagnitude) : 0f;
                Vector3 closest = segment.A + line * t;
                float sqr = (closest - flat).sqrMagnitude;
                if (sqr >= bestSqr) continue;

                bestSqr = sqr;
                result = closest;
                result[axis] = position[axis];
            }

            snapped[(position, normal, uv)] = result;
            return result;
        }
    }

    SeamSnap MakeSeamSnap(ref Slice slice, int axis, Vector3[] vertices, Vector3[] normals, Vector4[] tangents, Vector2[] uvs)
    {
        if (WeldDistance <= 0f || slice.Count < 2) return null;

        var seamSnap = new SeamSnap(axis, slice.Start, slice.End, WeldDistance);
        var triangle = new List<Vertex> { default, default, default };
        foreach (int[] indices in AllTriangles())
        {
            for (int i = 0; i < indices.Length; i += 3)
            {
                for (int corner = 0; corner < 3; corner++)
                {
                    int index = indices[i + corner];
                    triangle[corner] = new Vertex { Position = vertices[index], Normal = normals[index], Tangent = tangents[index], Uv = uvs[index] };
                }
                seamSnap.AddTriangle(triangle);
            }
        }
        return seamSnap;
    }

    IEnumerable<int[]> AllTriangles()
    {
        for (int sub = 0; sub < SourceMesh.subMeshCount; sub++)
            yield return SourceMesh.GetTriangles(sub);
    }

    Slice MakeSlice(Vector2 slice, int axis, float worldSize)
    {
        float sourceSize = SourceMesh.bounds.size[axis];
        float targetSize = worldSize / transform.lossyScale[axis];
        float middle = slice.y - slice.x;
        float delta = (targetSize - sourceSize) * 0.5f;
        float newMiddle = Mathf.Max(middle + delta * 2f, 0f);
        int count = Fill == FillMode.Repeat ? Mathf.Max(1, Mathf.RoundToInt(newMiddle / middle)) : 1;
        return new Slice { Start = slice.x, End = slice.y, Delta = delta, Count = count, TileSize = newMiddle / count };
    }

    static void Emit(List<Vertex> polygon, int cellU, int cellV, int repeatU, int repeatV, ref Slice sliceU, ref Slice sliceV,
        SeamSnap snapU, SeamSnap snapV, int width, int depth, List<Vector3> positions, List<Vector3> normals, List<Vector4> tangents, List<Vector2> uvs, List<int> triangles)
    {
        int first = positions.Count;
        float scaleU = cellU == 1 ? sliceU.Scale : 1f;
        float scaleV = cellV == 1 ? sliceV.Scale : 1f;

        // The last copy meets the corner, which already matches its end
        bool canSnapU = snapU != null && cellU == 1 && repeatU < sliceU.Count - 1;
        bool canSnapV = snapV != null && cellV == 1 && repeatV < sliceV.Count - 1;

        foreach (Vertex vertex in polygon)
        {
            Vector3 position = vertex.Position;
            if (canSnapU && snapU.IsOnEnd(position)) position = snapU.Snap(position, vertex.Normal, vertex.Uv);
            if (canSnapV && snapV.IsOnEnd(position)) position = snapV.Snap(position, vertex.Normal, vertex.Uv);

            position[width] = sliceU.Remap(position[width], cellU, repeatU);
            position[depth] = sliceV.Remap(position[depth], cellV, repeatV);
            positions.Add(position);

            Vector3 normal = vertex.Normal;
            normal[width] /= Mathf.Max(scaleU, 0.001f);
            normal[depth] /= Mathf.Max(scaleV, 0.001f);
            normals.Add(normal.normalized);

            tangents.Add(vertex.Tangent);
            uvs.Add(vertex.Uv);
        }

        for (int i = 1; i < polygon.Count - 1; i++)
        {
            triangles.Add(first);
            triangles.Add(first + i);
            triangles.Add(first + i + 1);
        }
    }

    static void Split(List<Vertex> polygon, int axis, float cut, List<Vertex> below, List<Vertex> above)
    {
        below.Clear();
        var result = new List<Vertex>(polygon.Count + 1);
        above.Clear();

        for (int i = 0; i < polygon.Count; i++)
        {
            Vertex current = polygon[i];
            Vertex next = polygon[(i + 1) % polygon.Count];
            float currentSide = current.Position[axis] - cut;
            float nextSide = next.Position[axis] - cut;

            if (currentSide <= 0f) below.Add(current);
            if (currentSide >= 0f) result.Add(current);

            if (currentSide * nextSide < 0f)
            {
                Vertex crossing = Lerp(current, next, currentSide / (currentSide - nextSide));
                below.Add(crossing);
                result.Add(crossing);
            }
        }
        above.AddRange(result);
    }

    static Vertex Lerp(Vertex a, Vertex b, float t)
    {
        return new Vertex
        {
            Position = Vector3.Lerp(a.Position, b.Position, t),
            Normal = Vector3.Lerp(a.Normal, b.Normal, t).normalized,
            Tangent = Vector4.Lerp(a.Tangent, b.Tangent, t),
            Uv = Vector2.Lerp(a.Uv, b.Uv, t),
        };
    }

    void OnDrawGizmosSelected()
    {
        if (SourceMesh == null) return;

        Bounds bounds = SourceMesh.bounds;
        Gizmos.color = Color.cyan;
        Gizmos.matrix = transform.localToWorldMatrix;
        DrawSliceLine(WidthAxis, WidthSlice.x, DepthAxis, bounds);
        DrawSliceLine(WidthAxis, WidthSlice.y, DepthAxis, bounds);
        DrawSliceLine(DepthAxis, DepthSlice.x, WidthAxis, bounds);
        DrawSliceLine(DepthAxis, DepthSlice.y, WidthAxis, bounds);
    }

    static void DrawSliceLine(Axis axis, float value, Axis along, Bounds bounds)
    {
        Vector3 from = bounds.center;
        from[(int)axis] = value;
        Vector3 to = from;
        from[(int)along] = bounds.min[(int)along];
        to[(int)along] = bounds.max[(int)along];
        Gizmos.DrawLine(from, to);
    }
}
