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

    static void SetLayer(GameObject go, int layer)
    {
        if (layer < 0) return;
        go.layer = layer;
        foreach (Transform t in go.transform) SetLayer(t.gameObject, layer);
    }
}
