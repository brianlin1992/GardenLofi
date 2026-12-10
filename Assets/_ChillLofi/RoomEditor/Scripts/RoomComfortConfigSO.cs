using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

[CreateAssetMenu(fileName = "RoomComfortConfig", menuName = "A2/Room Comfort Config")]
public class RoomComfortConfigSO : ScriptableObject
{
    public enum TestRoomSizeOption { Current, X1_5, X2 }

    [Serializable]
    public class ItemComfort
    {
        public string PrefabName;
        public int Comfort;
    }

    [Header("Comfort from items (each item type counts once)")]
    public int ApplianceComfort = 5;
    public int FurnitureComfort = 10;
    public List<ItemComfort> ItemOverrides = new List<ItemComfort>();

    [Header("Required comfort: the Nth unit adds N x this value")]
    public int RequiredPerUnit = 10;

    [Header("Unit money")]
    public int MoneyPerCollect = 5000;
    public float CollectMinutes = 10f;

    [Header("Comfort fills the whole HUD bar")]
    [FormerlySerializedAs("TripleMoneyChance")]
    [Range(0f, 1f)]
    public float BonusChance = 0.25f;
    [Min(1)]
    public int BonusMultiplier = 3;

    [Header("Coins flying to the koban counter; a bonus multiplies these too")]
    [Min(1)]
    public int CoinsPerDrop = 3;

    [Header("HUD bar: where the required comfort sits, 0.7 = bar max is required / 0.7")]
    [Range(0.1f, 1f)]
    public float BarTargetRatio = 0.7f;

    [Header("Test")]
    [Tooltip("Every unit shows its bubble, ignoring comfort and timers. Editor and development builds only.")]
    [SerializeField] bool TestShowAllBubbles;

    [Tooltip("Resizes the room from its saved size, live in play mode. Editor and development builds only.")]
    [SerializeField] TestRoomSizeOption TestRoomSize = TestRoomSizeOption.Current;

    public bool ShowAllBubbles => TestShowAllBubbles && Debug.isDebugBuild;

    public float RoomScale
    {
        get
        {
            if (!Debug.isDebugBuild) return 1f;
            if (TestRoomSize == TestRoomSizeOption.X1_5) return 1.5f;
            if (TestRoomSize == TestRoomSizeOption.X2) return 2f;
            return 1f;
        }
    }
}
