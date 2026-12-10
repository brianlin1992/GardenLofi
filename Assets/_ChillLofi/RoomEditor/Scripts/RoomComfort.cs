using Exoa.Designer;
using System.Collections.Generic;
using UnityEngine;

public static class RoomComfort
{
    static RoomComfortConfigSO config;
    static Dictionary<string, int> itemComfort;
    static HashSet<string> characterPrefabs;

    static int cachedFrame = -1;
    static int cachedScore;
    static int cachedUnits;
    static readonly HashSet<string> placedPrefabs = new HashSet<string>();

    public static RoomComfortConfigSO Config
    {
        get
        {
            if (config == null) config = Resources.Load<RoomComfortConfigSO>("RoomComfortConfig");
            return config;
        }
    }

    public static int Score { get { Refresh(); return cachedScore; } }
    public static int UnitCount { get { Refresh(); return cachedUnits; } }
    public static int RequiredNow => GetRequired(UnitCount);
    public static bool IsMet => Score >= RequiredNow;
    public static float BarMax => RequiredNow / Config.BarTargetRatio;
    public static bool IsMaxed => UnitCount > 0 && Score >= BarMax;

    public static bool IsPlaced(string prefabName)
    {
        Refresh();
        return placedPrefabs.Contains(prefabName);
    }

    public static int GetRequired(int units)
    {
        return Config.RequiredPerUnit * units * (units + 1) / 2;
    }

    // Registry holds placed objects only, so ghosts never count
    static void Refresh()
    {
        if (cachedFrame == Time.frameCount) return;
        cachedFrame = Time.frameCount;
        if (itemComfort == null) LoadItems();

        cachedScore = 0;
        cachedUnits = 0;
        placedPrefabs.Clear();
        foreach (var so in InteriorDesigner.instance.PlacedObjects)
        {
            bool isFirstCopy = placedPrefabs.Add(so.prefabName);
            if (characterPrefabs.Contains(so.prefabName))
                cachedUnits++;
            else if (isFirstCopy && itemComfort.TryGetValue(so.prefabName, out int comfort))
                cachedScore += comfort;
        }
    }

    static void LoadItems()
    {
        itemComfort = new Dictionary<string, int>();
        foreach (var prefab in Resources.LoadAll<GameObject>(HDSettings.MODULES_FOLDER + FurnitureType.Appliances))
            itemComfort[prefab.name] = Config.ApplianceComfort;
        foreach (var prefab in Resources.LoadAll<GameObject>(HDSettings.MODULES_FOLDER + FurnitureType.Furniture))
            itemComfort[prefab.name] = Config.FurnitureComfort;
        foreach (var item in Config.ItemOverrides)
            itemComfort[item.PrefabName] = item.Comfort;

        characterPrefabs = new HashSet<string>();
        foreach (var prefab in Resources.LoadAll<GameObject>(HDSettings.MODULES_FOLDER + FurnitureType.Characters))
            characterPrefabs.Add(prefab.name);
    }
}
