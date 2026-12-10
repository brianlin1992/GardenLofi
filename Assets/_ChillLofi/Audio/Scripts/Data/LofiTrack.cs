using UnityEngine;

/// <summary>One built-in song. Made or refreshed by ChillLofi/Audio/Build Music Library (LofiLibraryBuilder).</summary>
[CreateAssetMenu(menuName = "ChillLofi/Audio/Track")]
public class LofiTrack : ScriptableObject
{
    [Tooltip("Stable, never renamed: \"morning_dew_01\".")]
    public string Id;
    public string Title;
    public string Artist;
    [Tooltip("Streaming with Preload off, so referencing it costs nothing until it is played.")]
    public AudioClip Clip;
    [Tooltip("A track can sit in several moods.")]
    public string[] MoodIds;
    [Range(0, 1), Tooltip("0 = sleepy, 1 = upbeat. Used for focus and break picking.")]
    public float Energy = 0.5f;
    [Tooltip("False for \"No Beat\" deep-focus tracks.")]
    public bool HasBeat = true;
    [Tooltip("Drives the garden sway (MusicBeat) without audio analysis.")]
    public float Bpm = 80;
    [Range(-6, 6), Tooltip("Loudness correction in dB.")]
    public float GainDb;
    [Tooltip("The licence allows streaming / YouTube.")]
    public bool StreamerSafe = true;
    [Tooltip("Empty = unlocked from the start, else an unlock key (MusicUnlocks).")]
    public string UnlockId;
    [TextArea, Tooltip("Where it came from and its licence terms. Never shown in game.")]
    public string LicenseNote;
}
