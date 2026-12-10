using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// The one library the game loads (Resources/LofiMusicLibrary): every track, mood, ambient layer and
/// built-in preset, the mixer and the chimes, with lookups by id. Refreshed by ChillLofi/Audio/Build Music Library.
/// </summary>
[CreateAssetMenu(menuName = "ChillLofi/Audio/Music Library")]
public class LofiMusicLibrary : ScriptableObject
{
    public const string ResourcePath = "LofiMusicLibrary";

    public AudioMixer Mixer;
    [Tooltip("Scenes where the audio system starts by itself and plays music. Others can call LofiAudio.Ensure().")]
    public string[] AutoStartScenes = { "Garden" };
    [Tooltip("Soft chime on the UI group at each focus timer phase change. Optional.")]
    public AudioClip PhaseChime;

    public List<LofiTrack> Tracks = new List<LofiTrack>();
    public List<LofiMood> Moods = new List<LofiMood>();
    public List<LofiAmbientLayer> AmbientLayers = new List<LofiAmbientLayer>();
    public List<LofiPreset> Presets = new List<LofiPreset>();

    Dictionary<string, LofiTrack> tracks;
    Dictionary<string, List<string>> moodTracks;
    List<string> allIds;

    void OnEnable() => tracks = null;

    void Index()
    {
        if (tracks != null) return;
        tracks = new Dictionary<string, LofiTrack>();
        moodTracks = new Dictionary<string, List<string>>();
        allIds = new List<string>();
        foreach (var t in Tracks)
        {
            if (t == null || string.IsNullOrEmpty(t.Id) || tracks.ContainsKey(t.Id)) continue;
            tracks.Add(t.Id, t);
            allIds.Add(t.Id);
            if (t.MoodIds == null) continue;
            foreach (var m in t.MoodIds)
            {
                if (!moodTracks.TryGetValue(m, out var list)) moodTracks[m] = list = new List<string>();
                list.Add(t.Id);
            }
        }
    }

    public LofiTrack GetTrack(string id)
    {
        Index();
        return id != null && tracks.TryGetValue(id, out var t) ? t : null;
    }

    static readonly List<string> Empty = new List<string>();

    /// <summary>Ids of every built-in track in a mood, in library order.</summary>
    public IReadOnlyList<string> TrackIdsInMood(string moodId)
    {
        Index();
        return moodId != null && moodTracks.TryGetValue(moodId, out var l) ? l : Empty;
    }

    public IReadOnlyList<string> AllTrackIds { get { Index(); return allIds; } }

    public LofiMood GetMood(string id) => Moods.Find(m => m != null && m.Id == id);
    public LofiAmbientLayer GetLayer(string id) => AmbientLayers.Find(l => l != null && l.Id == id);
    public LofiPreset GetPreset(string id) => Presets.Find(p => p != null && p.Data != null && p.Data.Id == id);
}
