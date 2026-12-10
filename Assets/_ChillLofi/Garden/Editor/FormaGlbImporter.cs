using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Imports the binary glTF files exported by Forma (renamed to .formaglb so a glTF package added later
/// does not fight over .glb). Supports what Forma writes: triangle meshes with POSITION/NORMAL,
/// node TRS hierarchies with shared meshes, and PBR factor materials (no textures).
/// All nodes are baked into one mesh with a submesh per material, using URP Lit materials.
/// </summary>
[ScriptedImporter(2, "formaglb")]
public class FormaGlbImporter : ScriptedImporter
{
    [Tooltip("Uniform scale applied to the model (Forma exports metres; one garden cell is 1 m).")]
    public float Scale = 1f;
    [Tooltip("Multiplier on glTF emissive colours, so glowing parts read as lit under URP.")]
    public float EmissionBoost = 1.6f;

    const uint GlbMagic = 0x46546C67; // "glTF"
    const uint ChunkJson = 0x4E4F534A;
    const uint ChunkBin = 0x004E4942;

    public override void OnImportAsset(AssetImportContext ctx)
    {
        byte[] data = File.ReadAllBytes(ctx.assetPath);
        ParseGlb(data, out JObject gltf, out byte[] bin);

        string baseName = Path.GetFileNameWithoutExtension(ctx.assetPath);
        var materials = BuildMaterials(gltf, baseName);
        foreach (var m in materials) ctx.AddObjectToAsset(m.name, m);

        // material index -> triangle list, all in Unity space
        var positions = new List<Vector3>();
        var normals = new List<Vector3>();
        var trisByMaterial = new Dictionary<int, List<int>>();

        var scenes = gltf["scenes"] as JArray;
        int sceneIndex = gltf["scene"]?.Value<int>() ?? 0;
        if (scenes != null && scenes.Count > 0)
        {
            foreach (var n in (JArray)scenes[sceneIndex]["nodes"])
                AddNode(gltf, bin, n.Value<int>(), Matrix4x4.identity, positions, normals, trisByMaterial);
        }

        var mesh = new Mesh { name = baseName };
        if (positions.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
        mesh.SetVertices(positions);
        mesh.SetNormals(normals);

        var usedMaterials = new List<Material>();
        var keys = new List<int>(trisByMaterial.Keys);
        keys.Sort();
        mesh.subMeshCount = keys.Count;
        for (int i = 0; i < keys.Count; i++)
        {
            mesh.SetTriangles(trisByMaterial[keys[i]], i);
            usedMaterials.Add(keys[i] >= 0 && keys[i] < materials.Count ? materials[keys[i]] : DefaultMaterial(ctx));
        }
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        ctx.AddObjectToAsset("mesh", mesh);

        var root = new GameObject(baseName);
        root.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = root.AddComponent<MeshRenderer>();
        mr.sharedMaterials = usedMaterials.ToArray();
        ctx.AddObjectToAsset("root", root);
        ctx.SetMainObject(root);
    }

    Material defaultMat;
    Material DefaultMaterial(AssetImportContext ctx)
    {
        if (defaultMat != null) return defaultMat;
        defaultMat = new Material(LitShader()) { name = "Default" };
        ctx.AddObjectToAsset("Default", defaultMat);
        return defaultMat;
    }

    static Shader LitShader()
    {
        return Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
    }

    void AddNode(JObject gltf, byte[] bin, int nodeIndex, Matrix4x4 parent,
        List<Vector3> positions, List<Vector3> normals, Dictionary<int, List<int>> trisByMaterial)
    {
        var node = (JObject)gltf["nodes"][nodeIndex];
        Matrix4x4 local = NodeMatrix(node);
        Matrix4x4 world = parent * local;

        if (node["mesh"] != null)
        {
            var mesh = (JObject)gltf["meshes"][node["mesh"].Value<int>()];
            Matrix4x4 normalMatrix = world.inverse.transpose;
            foreach (JObject prim in (JArray)mesh["primitives"])
            {
                int mode = prim["mode"]?.Value<int>() ?? 4;
                if (mode != 4) continue; // triangles only

                var attrs = (JObject)prim["attributes"];
                Vector3[] pos = ReadVec3(gltf, bin, attrs["POSITION"].Value<int>());
                Vector3[] nrm = attrs["NORMAL"] != null ? ReadVec3(gltf, bin, attrs["NORMAL"].Value<int>()) : null;
                int[] idx = prim["indices"] != null ? ReadIndices(gltf, bin, prim["indices"].Value<int>()) : Sequential(pos.Length);
                int matIndex = prim["material"]?.Value<int>() ?? -1;

                int start = positions.Count;
                for (int i = 0; i < pos.Length; i++)
                {
                    Vector3 p = world.MultiplyPoint3x4(pos[i]) * Scale;
                    positions.Add(new Vector3(p.x, p.y, -p.z)); // glTF right-handed -> Unity left-handed
                    Vector3 n = nrm != null ? normalMatrix.MultiplyVector(nrm[i]).normalized : Vector3.up;
                    normals.Add(new Vector3(n.x, n.y, -n.z));
                }

                if (!trisByMaterial.TryGetValue(matIndex, out var tris))
                    trisByMaterial[matIndex] = tris = new List<int>();
                // Mirroring Z flips the winding
                bool mirrored = world.determinant < 0f;
                for (int t = 0; t + 2 < idx.Length; t += 3)
                {
                    if (mirrored)
                    {
                        tris.Add(start + idx[t]); tris.Add(start + idx[t + 1]); tris.Add(start + idx[t + 2]);
                    }
                    else
                    {
                        tris.Add(start + idx[t]); tris.Add(start + idx[t + 2]); tris.Add(start + idx[t + 1]);
                    }
                }
            }
        }

        if (node["children"] is JArray children)
            foreach (var c in children)
                AddNode(gltf, bin, c.Value<int>(), world, positions, normals, trisByMaterial);
    }

    static Matrix4x4 NodeMatrix(JObject node)
    {
        if (node["matrix"] is JArray m && m.Count == 16)
        {
            var mat = new Matrix4x4();
            for (int i = 0; i < 16; i++) mat[i % 4, i / 4] = m[i].Value<float>(); // column-major
            return mat;
        }
        Vector3 t = node["translation"] is JArray ta ? new Vector3(ta[0].Value<float>(), ta[1].Value<float>(), ta[2].Value<float>()) : Vector3.zero;
        Quaternion r = node["rotation"] is JArray ra ? new Quaternion(ra[0].Value<float>(), ra[1].Value<float>(), ra[2].Value<float>(), ra[3].Value<float>()) : Quaternion.identity;
        Vector3 s = node["scale"] is JArray sa ? new Vector3(sa[0].Value<float>(), sa[1].Value<float>(), sa[2].Value<float>()) : Vector3.one;
        return Matrix4x4.TRS(t, r, s);
    }

    List<Material> BuildMaterials(JObject gltf, string baseName)
    {
        var list = new List<Material>();
        if (!(gltf["materials"] is JArray mats)) return list;
        var usedNames = new HashSet<string>();
        for (int i = 0; i < mats.Count; i++)
        {
            var m = (JObject)mats[i];
            string name = m["name"]?.Value<string>() ?? $"mat_{i}";
            if (!usedNames.Add(name)) name = $"{name}_{i}";

            var pbr = m["pbrMetallicRoughness"] as JObject;
            Color baseLinear = Color.white;
            if (pbr?["baseColorFactor"] is JArray bc)
                baseLinear = new Color(bc[0].Value<float>(), bc[1].Value<float>(), bc[2].Value<float>(), bc[3].Value<float>());
            float metallic = pbr?["metallicFactor"]?.Value<float>() ?? 1f;
            float roughness = pbr?["roughnessFactor"]?.Value<float>() ?? 1f;

            var mat = new Material(LitShader()) { name = name };
            // glTF factors are linear; Material.SetColor takes sRGB
            Color baseColor = baseLinear.gamma;
            baseColor.a = baseLinear.a;
            mat.SetColor("_BaseColor", baseColor);
            mat.SetColor("_Color", baseColor);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", 1f - roughness);

            if (m["emissiveFactor"] is JArray ef)
            {
                Color e = new Color(ef[0].Value<float>(), ef[1].Value<float>(), ef[2].Value<float>()).gamma * EmissionBoost;
                if (e.maxColorComponent > 0.001f)
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", e);
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                }
            }

            string alphaMode = m["alphaMode"]?.Value<string>();
            if (baseLinear.a < 0.999f || alphaMode == "BLEND")
                MakeTransparent(mat);

            if (m["doubleSided"]?.Value<bool>() == true)
                mat.SetFloat("_Cull", (float)CullMode.Off);

            list.Add(mat);
        }
        return list;
    }

    static void MakeTransparent(Material mat)
    {
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 0f);
        mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.renderQueue = (int)RenderQueue.Transparent;
    }

    // ---------- buffers ----------

    static void ParseGlb(byte[] data, out JObject gltf, out byte[] bin)
    {
        if (data.Length < 20 || BitConverter.ToUInt32(data, 0) != GlbMagic)
            throw new Exception("Not a binary glTF file");
        int offset = 12;
        gltf = null;
        bin = Array.Empty<byte>();
        while (offset + 8 <= data.Length)
        {
            int len = (int)BitConverter.ToUInt32(data, offset);
            uint type = BitConverter.ToUInt32(data, offset + 4);
            offset += 8;
            if (type == ChunkJson)
                gltf = JObject.Parse(Encoding.UTF8.GetString(data, offset, len));
            else if (type == ChunkBin)
            {
                bin = new byte[len];
                Buffer.BlockCopy(data, offset, bin, 0, len);
            }
            offset += len;
        }
        if (gltf == null) throw new Exception("glTF JSON chunk missing");
    }

    static void AccessorView(JObject gltf, int accessor, out JObject acc, out int byteOffset, out int stride, int elementSize)
    {
        acc = (JObject)gltf["accessors"][accessor];
        var view = (JObject)gltf["bufferViews"][acc["bufferView"].Value<int>()];
        byteOffset = (view["byteOffset"]?.Value<int>() ?? 0) + (acc["byteOffset"]?.Value<int>() ?? 0);
        stride = view["byteStride"]?.Value<int>() ?? elementSize;
    }

    static Vector3[] ReadVec3(JObject gltf, byte[] bin, int accessor)
    {
        AccessorView(gltf, accessor, out var acc, out int off, out int stride, 12);
        int count = acc["count"].Value<int>();
        var result = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            int o = off + i * stride;
            result[i] = new Vector3(BitConverter.ToSingle(bin, o), BitConverter.ToSingle(bin, o + 4), BitConverter.ToSingle(bin, o + 8));
        }
        return result;
    }

    static int[] ReadIndices(JObject gltf, byte[] bin, int accessor)
    {
        var acc0 = (JObject)gltf["accessors"][accessor];
        int componentType = acc0["componentType"].Value<int>();
        int size = componentType == 5125 ? 4 : componentType == 5123 ? 2 : 1;
        AccessorView(gltf, accessor, out var acc, out int off, out int stride, size);
        int count = acc["count"].Value<int>();
        var result = new int[count];
        for (int i = 0; i < count; i++)
        {
            int o = off + i * stride;
            result[i] = size == 4 ? (int)BitConverter.ToUInt32(bin, o) : size == 2 ? BitConverter.ToUInt16(bin, o) : bin[o];
        }
        return result;
    }

    static int[] Sequential(int n)
    {
        var r = new int[n];
        for (int i = 0; i < n; i++) r[i] = i;
        return r;
    }
}
