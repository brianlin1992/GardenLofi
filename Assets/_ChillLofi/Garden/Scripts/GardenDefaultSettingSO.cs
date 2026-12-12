using UnityEngine;

/// <summary>
/// Garden tuning values edited in the Inspector. The asset lives at
/// Resources/GardenDefaultSetting so the game can load it without a scene reference.
/// </summary>
[CreateAssetMenu(fileName = "GardenDefaultSetting", menuName = "ChillLofi/Garden Default Setting")]
public class GardenDefaultSettingSO : ScriptableObject
{
    const string ResourcePath = "GardenDefaultSetting";

    [Header("Outline")]
    [Tooltip("Width of the white outline around dragged, hovered and selected items, in world units. Applies to every item, coins included, and can be changed while playing.")]
    [Range(0f, 0.2f)]
    public float OutlineThickness = 0.02f;

    static GardenDefaultSettingSO instance;

    /// <summary>The asset in Resources, or default values if it is missing.</summary>
    public static GardenDefaultSettingSO Instance
    {
        get
        {
            if (instance == null)
            {
                instance = Resources.Load<GardenDefaultSettingSO>(ResourcePath);
                if (instance == null)
                {
                    Debug.LogWarning($"[Garden] No {ResourcePath} asset in Resources; using defaults.");
                    instance = CreateInstance<GardenDefaultSettingSO>();
                }
            }
            return instance;
        }
    }
}
