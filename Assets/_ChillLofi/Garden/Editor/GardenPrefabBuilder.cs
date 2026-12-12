using System.Collections.Generic;
using System.IO;
using Exoa.Designer;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Turns the Forma models in Garden/Models into garden module prefabs under
/// Garden/Resources/GardenModules, set up like the RoomEditor's interior modules
/// (Module tag and layer, ModuleController for the outline) plus GardenItem data.
/// Menu: ChillLofi/Garden/Build Module Prefabs. Safe to run again: prefabs are rebuilt in place.
/// </summary>
public static class GardenPrefabBuilder
{
    const string ModelsFolder = "Assets/_ChillLofi/Garden/Models";
    const string PrefabRoot = "Assets/_ChillLofi/Garden/Resources/" + GardenCatalog.Folder;

    struct Spec
    {
        public string Id, Name, Folder;
        public GardenItemKind Kind;
        public int Comfort;
        public float Light, Weight;
        public string Requires;
        public string[] Loves;
        public GardenInteraction Interaction;
        public Color LightColor;
        /// <summary>Model file, when not the same as the id (species share models).</summary>
        public string Model;
        /// <summary>Petal colour for species (alpha 0: no tint).</summary>
        public Color Tint;
        public string GrowsInto, Produce;
        public float Cooldown;
        public string[] Drops;
        /// <summary>Plants: seconds per stage and watering settings.</summary>
        public float[] StageSeconds;
        public float WaterCooldown;
    }

    /// <summary>Items with a flat top: a dragged coin can rest on them.</summary>
    static readonly HashSet<string> FlatTops = new HashSet<string>
    {
        "Crate", "Bucket", "Stump", "Bench", "Rock", "Bush", "Sundial", "ItemChest", "SeedPot", "Tent",
    };

    // Flower species share the seed packet, the four stage models and the cut flower; only colour and times differ
    struct Species
    {
        public string Key, Name;
        public Color Petal;
        public float[] Stages;
        public float WaterCooldown;
    }

    static readonly Species[] Flowers =
    {
        new Species { Key = "Daisy", Name = "Daisy", Petal = new Color(1f, 0.96f, 0.88f), Stages = new[] { 15f, 25f, 35f }, WaterCooldown = 8f },
        new Species { Key = "Poppy", Name = "Poppy", Petal = new Color(0.95f, 0.3f, 0.25f), Stages = new[] { 30f, 45f, 60f }, WaterCooldown = 12f },
        new Species { Key = "Bluebell", Name = "Bluebell", Petal = new Color(0.45f, 0.58f, 1f), Stages = new[] { 60f, 90f, 120f }, WaterCooldown = 20f },
    };

    static IEnumerable<Spec> AllSpecs()
    {
        foreach (var spec in Specs) yield return spec;

        var seedIds = new List<string>();
        foreach (var f in Flowers) seedIds.Add("Seed_" + f.Key);
        yield return new Spec { Id = "SeedPot", Name = "Seed pot", Folder = "Core", Kind = GardenItemKind.SeedPot, Cooldown = 45f,
            Drops = seedIds.ToArray(), Interaction = GardenInteraction.Wobble };
        yield return new Spec { Id = "ItemChest", Name = "Item chest", Folder = "Core", Kind = GardenItemKind.Chest, Interaction = GardenInteraction.Wobble };
        yield return new Spec { Id = "MysteryBox", Name = "Mystery box", Folder = "Core", Kind = GardenItemKind.MysteryBox };

        foreach (var f in Flowers)
        {
            yield return new Spec { Id = "Seed_" + f.Key, Name = f.Name + " seeds", Folder = "Plants", Kind = GardenItemKind.Seed, Model = "SeedPacket",
                Tint = f.Petal, GrowsInto = "Plant_" + f.Key, Comfort = 0 };
            yield return new Spec { Id = "Plant_" + f.Key, Name = f.Name, Folder = "Plants", Kind = GardenItemKind.Plant, Model = "Plant_S",
                Tint = f.Petal, Produce = "Flower_" + f.Key, Requires = "Tile_Soil", Comfort = 2, StageSeconds = f.Stages, WaterCooldown = f.WaterCooldown };
            yield return new Spec { Id = "Flower_" + f.Key, Name = f.Name + " bunch", Folder = "Plants", Kind = GardenItemKind.Produce, Model = "CutFlower",
                Tint = f.Petal, Comfort = 1 };
        }
    }

    static Spec Tile(string id, string name) => new Spec { Id = id, Name = name, Folder = "Tiles", Kind = GardenItemKind.Tile, Weight = 0 };

    static Spec Item(string id, string name, int comfort, float weight = 1f, GardenInteraction interaction = GardenInteraction.Wobble,
        float light = 0f, string requires = null, string[] loves = null)
        => new Spec
        {
            Id = id, Name = name, Folder = "Items", Kind = GardenItemKind.Item, Comfort = comfort, Weight = weight,
            Interaction = light > 0 ? GardenInteraction.Toggle : interaction, Light = light, Requires = requires, Loves = loves,
            LightColor = new Color(1f, 0.72f, 0.38f),
        };

    static readonly Spec[] Specs =
    {
        Tile("Tile_Grass", "Grass"),
        Tile("Tile_Wood", "Wood deck"),
        Tile("Tile_Stone", "Stone slabs"),
        Tile("Tile_Sand", "Sand"),
        Tile("Tile_Soil", "Garden bed"),
        Tile("Tile_Water", "Pond"),

        new Spec { Id = "GeneratorPot", Name = "Magic pot", Folder = "Core", Kind = GardenItemKind.Generator, Weight = 0,
            Interaction = GardenInteraction.Wobble, Light = 0f },
        new Spec { Id = "Coin", Name = "Coin", Folder = "Core", Kind = GardenItemKind.Coin, Weight = 0 },

        Item("Lantern", "Lantern", 2, 1.2f, light: 1.5f),
        Item("StoneLantern", "Stone lantern", 3, 0.7f, light: 1.5f),
        Item("Campfire", "Campfire", 3, 0.5f, light: 2.3f),
        Item("PineTree", "Pine tree", 2, 1.2f),
        Item("RoundTree", "Round tree", 2, 1.0f),
        Item("Bush", "Berry bush", 1, 1.2f),
        Item("CactusPot", "Potted cactus", 2, 1.0f),
        Item("LavenderPot", "Lavender pot", 2, 1.0f),
        Item("Mushrooms", "Mushrooms", 1, 1.0f),
        Item("Cabbage", "Cabbage", 2, 1.0f, requires: "Tile_Soil"),
        Item("CarrotPatch", "Carrots", 2, 1.0f, requires: "Tile_Soil"),
        Item("Beehive", "Beehive", 3, 0.6f, loves: new[] { "LavenderPot", "Bush", "CactusPot" }),
        Item("Scarecrow", "Scarecrow", 2, 0.6f, loves: new[] { "Cabbage", "CarrotPatch" }),
        Item("Bucket", "Water bucket", 1, 0.8f),
        Item("Sundial", "Sundial", 2, 0.6f, GardenInteraction.Spin),
        Item("Weathervane", "Weathervane", 2, 0.6f, GardenInteraction.Spin),
        Item("Tent", "Tent", 3, 0.6f),
        Item("Fence", "Rope fence", 1, 1.0f),
        Item("Bench", "Bench", 2, 0.8f, loves: new[] { "RoundTree", "PineTree", "Lantern" }),
        Item("Crate", "Apple crate", 1, 1.0f),
        Item("Rock", "Mossy rock", 1, 1.0f),
        Item("Stump", "Tree stump", 1, 0.8f),
    };

    [MenuItem("ChillLofi/Garden/Build Module Prefabs")]
    public static void BuildAll()
    {
        int built = 0;
        var missing = new List<string>();
        foreach (var spec in AllSpecs())
        {
            if (Build(spec)) built++;
            else missing.Add(spec.Id);
        }
        if (!BuildFairy()) missing.Add("Fairy");
        foreach (var c in Critters) if (!BuildCritter(c)) missing.Add(c.Name);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[Garden] Built {built} module prefabs in {PrefabRoot}" + (missing.Count > 0 ? $"; missing models: {string.Join(", ", missing)}" : ""));
    }

    static bool Build(Spec spec)
    {
        bool isPlant = spec.Kind == GardenItemKind.Plant;
        string modelName = string.IsNullOrEmpty(spec.Model) ? spec.Id : spec.Model;
        // Plants: one model per stage (Plant_S0..Plant_S3)
        var models = new List<GameObject>();
        for (int i = 0; i < (isPlant ? 4 : 1); i++)
        {
            string modelPath = $"{ModelsFolder}/{modelName}{(isPlant ? i.ToString() : "")}.formaglb";
            var m = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (m == null) return false;
            models.Add(m);
        }

        string folder = $"{PrefabRoot}/{spec.Folder}";
        Directory.CreateDirectory(folder);
        string prefabPath = $"{folder}/{spec.Id}.prefab";

        var root = new GameObject(spec.Id);
        try
        {
            var stages = new List<GameObject>();
            GameObject modelInstance = null;
            for (int i = 0; i < models.Count; i++)
            {
                modelInstance = (GameObject)PrefabUtility.InstantiatePrefab(models[i]);
                modelInstance.name = isPlant ? $"Stage{i}" : "Model";
                modelInstance.transform.SetParent(root.transform, false);
                stages.Add(modelInstance);
            }

            // Collider from the model bounds (plants: the full-grown one); tiles fill the whole cell, coins get a bigger hit area
            var renderer = modelInstance.GetComponent<MeshRenderer>();
            Bounds b = renderer != null ? renderer.bounds : new Bounds(Vector3.up * 0.25f, Vector3.one * 0.5f);
            var col = root.AddComponent<BoxCollider>();
            if (spec.Kind == GardenItemKind.Tile)
            {
                col.center = new Vector3(0f, GardenGrid.TileHeight * 0.5f, 0f);
                col.size = new Vector3(1f, GardenGrid.TileHeight, 1f);
            }
            else
            {
                Vector3 size = b.size;
                size.x = Mathf.Clamp(size.x, 0.3f, 0.95f);
                size.z = Mathf.Clamp(size.z, 0.3f, 0.95f);
                size.y = Mathf.Max(size.y, spec.Kind == GardenItemKind.Coin ? 0.4f : 0.2f);
                if (spec.Kind == GardenItemKind.Coin) { size.x = size.z = 0.7f; }
                col.center = new Vector3(0f, size.y * 0.5f, 0f);
                col.size = size;
            }

            var mc = root.AddComponent<ModuleController>();
            mc.snapOnGrid = true;
            mc.isGroundTile = spec.Kind == GardenItemKind.Tile;

            var gi = root.AddComponent<GardenItem>();
            gi.Id = spec.Id;
            gi.DisplayName = spec.Name;
            gi.Kind = spec.Kind;
            gi.Comfort = spec.Comfort;
            gi.LightRadius = spec.Light;
            gi.PotWeight = spec.Weight;
            gi.RequiredTile = spec.Requires;
            gi.LovesNeighbours = spec.Loves ?? new string[0];
            gi.Interaction = spec.Interaction;
            gi.GrowsInto = spec.GrowsInto;
            gi.Cooldown = spec.Cooldown > 0 ? spec.Cooldown : 45f;
            gi.Drops = spec.Drops ?? new string[0];
            gi.CoinsOnTop = spec.Kind == GardenItemKind.Coin || FlatTops.Contains(spec.Id);

            if (isPlant)
            {
                var plant = root.AddComponent<GardenPlant>();
                plant.StageSeconds = spec.StageSeconds;
                plant.WaterCooldown = spec.WaterCooldown;
                plant.WaterCut = 0.3f;
                plant.ProduceId = spec.Produce;
                plant.Stages = stages.ToArray();
                plant.ShowStage(GardenPlant.Seeded);
            }
            if (spec.Tint.a > 0f)
                root.AddComponent<GardenTint>().Color = spec.Tint;

            AddAnchors(spec, root, stages);

            if (spec.Light > 0f)
            {
                var lightGo = new GameObject("Light");
                lightGo.transform.SetParent(root.transform, false);
                lightGo.transform.localPosition = new Vector3(0f, Mathf.Max(0.35f, b.size.y * 0.7f), 0f);
                var l = lightGo.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = spec.LightColor;
                l.range = spec.Light + 0.8f;
                l.intensity = 0.7f;
                l.shadows = LightShadows.None;
            }

            root.tag = "Module";
            SetLayer(root, LayerMask.NameToLayer("Module"));

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            return true;
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    /// <summary>The wandering visitor (not a module): Resources/GardenVisitors/Fairy.</summary>
    static bool BuildFairy()
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsFolder}/Fairy.formaglb");
        if (model == null) return false;
        const string folder = "Assets/_ChillLofi/Garden/Resources/GardenVisitors";
        Directory.CreateDirectory(folder);
        var root = new GameObject("Fairy");
        try
        {
            var body = new GameObject("Body");
            body.transform.SetParent(root.transform, false);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
            inst.name = "Model";
            inst.transform.SetParent(body.transform, false);
            var col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 0.22f, 0f);
            col.radius = 0.2f;
            col.height = 0.5f;
            var lightGo = new GameObject("Light");
            lightGo.transform.SetParent(body.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.36f, 0f);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.75f, 0.3f);
            l.range = 1.2f;
            l.intensity = 0.6f;
            l.shadows = LightShadows.None;
            root.AddComponent<GardenVisitor>();
            SetLayer(root, 2); // Ignore Raycast: fairies never block module picks (the designer raycasts them on their own)
            PrefabUtility.SaveAsPrefabAsset(root, $"{folder}/Fairy.prefab");
            return true;
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    // ============================================================
    // Ambient anchors (GardenAmbience): where birds land, where bees and butterflies visit, where bees live
    // ============================================================

    enum AnchorPlace { Top, Front }

    struct AnchorDef
    {
        public string Name;
        /// <summary>Across the model's bounds, -0.5..0.5 (x right, z forward).</summary>
        public float X, Z;
        /// <summary>Front only: height as a part of the model's height.</summary>
        public float Height;
        public AnchorPlace Place;
        public AnchorDef(string name, float x, float z) { Name = name; X = x; Z = z; Height = 0f; Place = AnchorPlace.Top; }
    }

    static AnchorDef Bird(float x = 0f, float z = 0f) => new AnchorDef(GardenAnchors.BirdLanding, x, z);
    static AnchorDef Flower(float x = 0f, float z = 0f) => new AnchorDef(GardenAnchors.Flower, x, z);

    /// <summary>
    /// Anchors per item id. Top anchors sit on the model's real surface (a ray cast down onto the mesh at that spot),
    /// so a bird lands on the bench's backrest, a tree's branch or a scarecrow's arm rather than in the air.
    /// </summary>
    static readonly Dictionary<string, AnchorDef[]> Anchors = new Dictionary<string, AnchorDef[]>
    {
        { "PineTree", new[] { Bird() } },   // the tip: its sloped sides would bury a bird in the needles
        { "RoundTree", new[] { Bird(0f, 0f), Bird(0.26f, -0.1f) } },
        { "Lantern", new[] { Bird() } },
        { "StoneLantern", new[] { Bird() } },
        { "Scarecrow", new[] { Bird(0.42f, 0f), Bird(-0.42f, 0f) } },
        { "Fence", new[] { Bird(0.45f, 0f), Bird(-0.45f, 0f) } },
        { "Bench", new[] { Bird(0.35f, 0.42f), Bird(-0.35f, 0.42f) } },   // the backrest is on +Z
        { "Rock", new[] { Bird() } },
        { "Stump", new[] { Bird() } },
        { "Crate", new[] { Bird(0.2f, 0f) } },
        { "Bucket", new[] { Bird(0.38f, 0f) } },
        { "Sundial", new[] { Bird(0.3f, 0f) } },
        { "Weathervane", new[] { Bird() } },
        { "Tent", new[] { Bird() } },
        { "Mushrooms", new[] { Bird() } },
        { "Beehive", new[] { Bird(), new AnchorDef(GardenAnchors.BeeHome, 0f, -0.5f) { Height = 0.4f, Place = AnchorPlace.Front } } },
        { "LavenderPot", new[] { Flower(0f, 0f), Flower(0.18f, 0.1f) } },
        { "Bush", new[] { Flower(0f, 0f), Flower(0.22f, -0.15f) } },
        { "CactusPot", new[] { Flower() } },
    };

    static void AddAnchors(Spec spec, GameObject root, List<GameObject> stages)
    {
        // Flowers: grown stages only (anchors under inactive stages are inactive, so bees skip young plants)
        if (spec.Kind == GardenItemKind.Plant)
        {
            for (int i = GardenPlant.Growing; i < stages.Count; i++) AddAnchor(stages[i], stages[i], Flower());
            return;
        }
        if (spec.Kind == GardenItemKind.Produce && spec.Id.StartsWith("Flower_")) { AddAnchor(root, stages[0], Flower()); return; }
        if (!Anchors.TryGetValue(spec.Id, out var defs)) return;
        foreach (var d in defs) AddAnchor(root, stages[0], d);
    }

    static void AddAnchor(GameObject parent, GameObject model, AnchorDef def)
    {
        var mf = model.GetComponentInChildren<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return;
        // Everything in the parent's space (the model sits at the parent's origin, unrotated)
        var toParent = parent.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
        var b = mf.sharedMesh.bounds;
        Vector3 min = toParent.MultiplyPoint3x4(b.min), max = toParent.MultiplyPoint3x4(b.max);
        var lo = Vector3.Min(min, max); var hi = Vector3.Max(min, max);
        float x = Mathf.Lerp(lo.x, hi.x, def.X + 0.5f), z = Mathf.Lerp(lo.z, hi.z, def.Z + 0.5f);

        Vector3 pos;
        if (def.Place == AnchorPlace.Front)
        {
            float y = Mathf.Lerp(lo.y, hi.y, def.Height);
            // From outside the front face, toward the middle
            Vector3 origin = new Vector3(x, y, z < (lo.z + hi.z) * 0.5f ? lo.z - 1f : hi.z + 1f);
            Vector3 dir = new Vector3(0f, 0f, origin.z < lo.z ? 1f : -1f);
            pos = RayMesh(mf.sharedMesh, toParent, origin, dir, out var hit) ? hit : new Vector3(x, y, z);
        }
        else
        {
            Vector3 origin = new Vector3(x, hi.y + 1f, z);
            pos = RayMesh(mf.sharedMesh, toParent, origin, Vector3.down, out var hit) ? hit : new Vector3(x, hi.y, z);
        }

        var go = new GameObject(def.Name);
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = pos;
    }

    /// <summary>Nearest hit of a ray on a mesh (Möller–Trumbore). No colliders or physics needed.</summary>
    static bool RayMesh(Mesh mesh, Matrix4x4 toSpace, Vector3 origin, Vector3 dir, out Vector3 hit)
    {
        hit = default;
        var v = mesh.vertices;
        for (int i = 0; i < v.Length; i++) v[i] = toSpace.MultiplyPoint3x4(v[i]);
        float best = float.MaxValue;
        for (int s = 0; s < mesh.subMeshCount; s++)
        {
            var t = mesh.GetTriangles(s);
            for (int i = 0; i + 2 < t.Length; i += 3)
            {
                Vector3 a = v[t[i]], e1 = v[t[i + 1]] - a, e2 = v[t[i + 2]] - a;
                Vector3 p = Vector3.Cross(dir, e2);
                float det = Vector3.Dot(e1, p);
                if (Mathf.Abs(det) < 1e-9f) continue;
                float inv = 1f / det;
                Vector3 o = origin - a;
                float u = Vector3.Dot(o, p) * inv;
                if (u < 0f || u > 1f) continue;
                Vector3 q = Vector3.Cross(o, e1);
                float w = Vector3.Dot(dir, q) * inv;
                if (w < 0f || u + w > 1f) continue;
                float d = Vector3.Dot(e2, q) * inv;
                if (d > 0f && d < best) best = d;
            }
        }
        if (best == float.MaxValue) return false;
        hit = origin + dir * best;
        return true;
    }

    // ============================================================
    // Critters (GardenAmbience): a body model and two flapping wings, in Resources/GardenAmbience
    // ============================================================

    struct CritterDef
    {
        public string Name, Body, Wing;
        /// <summary>Left wing root (Unity space, x right); the right wing mirrors it.</summary>
        public Vector3 WingRoot;
    }

    static readonly CritterDef[] Critters =
    {
        new CritterDef { Name = "Bird", Body = "Bird_Body", Wing = "Bird_Wing", WingRoot = new Vector3(0.036f, 0.09f, 0.01f) },
        new CritterDef { Name = "Bee", Body = "Bee_Body", Wing = "Bee_Wing", WingRoot = new Vector3(0.004f, 0.044f, 0.006f) },
        new CritterDef { Name = "Butterfly", Body = "Butterfly_Body", Wing = "Butterfly_Wing", WingRoot = new Vector3(0.003f, 0.022f, 0f) },
    };

    static bool BuildCritter(CritterDef def)
    {
        var body = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsFolder}/{def.Body}.formaglb");
        var wing = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsFolder}/{def.Wing}.formaglb");
        if (body == null || wing == null) return false;
        const string folder = "Assets/_ChillLofi/Garden/Resources/" + GardenAmbience.Folder;
        Directory.CreateDirectory(folder);
        var root = new GameObject(def.Name);
        try
        {
            // Body > (model, WingL, WingR): the critter code tilts Body and turns the wings around their roots
            var bodyGo = new GameObject("Body");
            bodyGo.transform.SetParent(root.transform, false);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(body);
            model.name = "Model";
            model.transform.SetParent(bodyGo.transform, false);
            for (int side = 0; side < 2; side++)
            {
                var pivot = new GameObject(side == 0 ? "WingL" : "WingR");
                pivot.transform.SetParent(bodyGo.transform, false);
                pivot.transform.localPosition = new Vector3(side == 0 ? def.WingRoot.x : -def.WingRoot.x, def.WingRoot.y, def.WingRoot.z);
                if (side == 1) pivot.transform.localScale = new Vector3(-1f, 1f, 1f);
                var w = (GameObject)PrefabUtility.InstantiatePrefab(wing);
                w.name = "Model";
                w.transform.SetParent(pivot.transform, false);
            }
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                // Birds cast a little shadow (it grounds them when perched); bees and butterflies are too small to bother
                r.shadowCastingMode = def.Name == "Bird" ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            SetLayer(root, 2); // Ignore Raycast: never in the way of picking items
            PrefabUtility.SaveAsPrefabAsset(root, $"{folder}/{def.Name}.prefab");
            return true;
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    static void SetLayer(GameObject go, int layer)
    {
        if (layer < 0) return;
        go.layer = layer;
        foreach (Transform t in go.transform) SetLayer(t.gameObject, layer);
    }
}
