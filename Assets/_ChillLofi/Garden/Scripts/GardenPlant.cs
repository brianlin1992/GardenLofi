using UnityEngine;

/// <summary>
/// Growth settings and stage visuals of a plant prefab. The runtime state (stage, timers) lives on its
/// GardenItem so it saves with the cell. Stages: Seeded, Sprouting, Growing, Harvestable.
/// </summary>
[RequireComponent(typeof(GardenItem))]
public class GardenPlant : MonoBehaviour
{
    public const int Seeded = 0, Sprouting = 1, Growing = 2, Harvestable = 3;
    public static readonly string[] StageNames = { "Seeded", "Sprouting", "Growing", "Harvestable" };

    [Tooltip("Seconds to leave each stage: Seeded, Sprouting, Growing.")]
    public float[] StageSeconds = { 20f, 30f, 40f };
    [Tooltip("Each watering takes this part of the current stage's full time off the timer.")]
    [Range(0f, 1f)] public float WaterCut = 0.3f;
    [Tooltip("Seconds before the plant can be watered again.")]
    public float WaterCooldown = 12f;
    [Tooltip("Item id dropped when harvested.")]
    public string ProduceId;
    [Tooltip("One model per stage, same order as the stages.")]
    public GameObject[] Stages;

    public float StageDuration(int stage) =>
        StageSeconds != null && stage >= 0 && stage < StageSeconds.Length ? Mathf.Max(1f, StageSeconds[stage]) : 0f;

    public void ShowStage(int stage)
    {
        if (Stages == null) return;
        for (int i = 0; i < Stages.Length; i++)
            if (Stages[i] != null) Stages[i].SetActive(i == Mathf.Clamp(stage, 0, Stages.Length - 1));
    }
}
