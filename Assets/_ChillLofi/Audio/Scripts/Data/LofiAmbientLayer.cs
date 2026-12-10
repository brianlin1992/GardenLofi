using UnityEngine;

/// <summary>One ambient sound: an optional looping bed plus optional random one-shots on top.</summary>
[CreateAssetMenu(menuName = "ChillLofi/Audio/Ambient Layer")]
public class LofiAmbientLayer : ScriptableObject
{
    [Tooltip("\"rain\", \"wind\", \"birds\", \"insects\", \"stream\", \"chimes\", \"thunder\", \"fans\", \"cafe\"...")]
    public string Id;
    public string DisplayName;
    public Sprite Icon;
    [Tooltip("Optional looping bed.")]
    public AudioClip Loop;
    [Tooltip("Optional random details played over the loop.")]
    public AudioClip[] OneShots;
    [Tooltip("Seconds between one-shots (min, max).")]
    public Vector2 OneShotInterval = new Vector2(8, 30);
    public Vector2 OneShotVolume = new Vector2(0.4f, 0.9f);
    [Tooltip("Random pan range for one-shots.")]
    public float StereoSpread = 0.6f;
    [Range(0, 1)] public float DefaultVolume = 0.5f;
    public string UnlockId;
}
