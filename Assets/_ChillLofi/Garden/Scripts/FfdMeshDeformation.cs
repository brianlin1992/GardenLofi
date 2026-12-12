using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

internal sealed class FfdMeshDeformation
{
    readonly Vector3[] vertices;
    readonly Vector3[] normals;
    readonly Vector4[] tangents;
    readonly Vector3[] deformedVertices;
    readonly Vector3[] deformedNormals;
    readonly Vector4[] deformedTangents;
    readonly List<ControlPoint> movedPoints = new();
    readonly float[] weights;
    readonly float[] derivatives;
    readonly int resolution;

    struct ControlPoint
    {
        public int X, Y, Z;
        public Vector3 Offset;
    }

    public FfdMeshDeformation(Mesh mesh, Bounds bounds, int resolution)
    {
        this.resolution = resolution;
        vertices = mesh.vertices;
        normals = mesh.normals;
        tangents = mesh.tangents;
        deformedVertices = new Vector3[vertices.Length];
        deformedNormals = new Vector3[normals.Length];
        deformedTangents = new Vector4[tangents.Length];
        weights = new float[vertices.Length * resolution * 3];
        derivatives = new float[weights.Length];
        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3 fromMin = vertices[i] - bounds.min;
            int start = i * resolution * 3;
            FillBasis(start, fromMin.x, bounds.size.x);
            FillBasis(start + resolution, fromMin.y, bounds.size.y);
            FillBasis(start + 2 * resolution, fromMin.z, bounds.size.z);
        }
    }

    public void Apply(Mesh mesh, Vector3[] offsets)
    {
        movedPoints.Clear();
        for (int i = 0; i < offsets.Length; i++)
        {
            if (offsets[i].sqrMagnitude == 0f)
                continue;

            movedPoints.Add(new ControlPoint
            {
                X = i % resolution,
                Y = resolution + i / resolution % resolution,
                Z = 2 * resolution + i / (resolution * resolution),
                Offset = offsets[i]
            });
        }

        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3 position = vertices[i];
            Vector3 dx = Vector3.right;
            Vector3 dy = Vector3.up;
            Vector3 dz = Vector3.forward;
            int start = i * resolution * 3;
            foreach (ControlPoint point in movedPoints)
            {
                int x = start + point.X;
                int y = start + point.Y;
                int z = start + point.Z;
                float wx = weights[x];
                float wy = weights[y];
                float wz = weights[z];
                position += point.Offset * (wx * wy * wz);
                dx += point.Offset * (derivatives[x] * wy * wz);
                dy += point.Offset * (wx * derivatives[y] * wz);
                dz += point.Offset * (wx * wy * derivatives[z]);
            }

            deformedVertices[i] = position;
            if (i >= normals.Length && i >= tangents.Length)
                continue;

            // Transform the source shading frame with the local deformation gradient.
            // This keeps imported hard edges and shading across UV seams.
            Vector3 yz = Vector3.Cross(dy, dz);
            float sign = Vector3.Dot(dx, yz) < 0f ? -1f : 1f;
            if (i < normals.Length)
            {
                Vector3 normal = normals[i];
                Vector3 transformed = (yz * normal.x + Vector3.Cross(dz, dx) * normal.y
                    + Vector3.Cross(dx, dy) * normal.z) * sign;
                deformedNormals[i] = transformed.sqrMagnitude > 1e-12f ? transformed.normalized : normal;
            }

            if (i < tangents.Length)
            {
                Vector4 tangent = tangents[i];
                Vector3 transformed = dx * tangent.x + dy * tangent.y + dz * tangent.z;
                transformed = transformed.sqrMagnitude > 1e-12f ? transformed.normalized : (Vector3)tangent;
                deformedTangents[i] = new Vector4(transformed.x, transformed.y, transformed.z, tangent.w * sign);
            }
        }

        // SetVertex API calls retain the cloned mesh's indices, UVs, colors and submeshes.
        mesh.SetVertices(deformedVertices, 0, deformedVertices.Length, MeshUpdateFlags.DontRecalculateBounds);
        if (deformedNormals.Length > 0)
            mesh.SetNormals(deformedNormals);
        if (deformedTangents.Length > 0)
            mesh.SetTangents(deformedTangents);
        mesh.RecalculateBounds();
    }

    void FillBasis(int start, float distance, float size)
    {
        int degree = resolution - 1;
        float t = Mathf.Clamp01(distance / size);
        for (int i = 0; i < resolution; i++)
        {
            weights[start + i] = Bernstein(degree, i, t);
            derivatives[start + i] = degree * (Bernstein(degree - 1, i - 1, t)
                - Bernstein(degree - 1, i, t)) / size;
        }
    }

    static float Bernstein(int degree, int i, float t)
    {
        if (i < 0 || i > degree)
            return 0f;

        int coefficient = degree == 3 && (i == 1 || i == 2) ? 3 : degree == 2 && i == 1 ? 2 : 1;
        return coefficient * Mathf.Pow(t, i) * Mathf.Pow(1f - t, degree - i);
    }
}
