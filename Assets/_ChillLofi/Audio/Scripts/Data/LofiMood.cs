using UnityEngine;

/// <summary>A mood: an automatic playlist ("mood:&lt;Id&gt;") of every track that lists it.</summary>
[CreateAssetMenu(menuName = "ChillLofi/Audio/Mood")]
public class LofiMood : ScriptableObject
{
    public string Id;
    public string DisplayName;
    public Sprite Icon;
    public Color Tint = Color.white;
    [Tooltip("Optional preset id the UI can suggest with this mood.")]
    public string SuggestedAmbientPresetId;
}
