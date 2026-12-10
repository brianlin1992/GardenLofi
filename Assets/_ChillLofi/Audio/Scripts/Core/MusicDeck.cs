using UnityEngine;
using UnityEngine.Audio;

/// <summary>A playing (or loaded) song: built-in (Track set) or imported from the player's music folder.</summary>
public sealed class LofiTrackRef
{
    public string Id;
    public string Title;
    public string Artist;
    public LofiTrack Track;
    public bool IsUser;
    public float Bpm;
    public float GainDb;
    public bool HasBeat = true;

    /// <summary>Imported tracks have no BPM: the garden sways at this gentle tempo.</summary>
    public const float DefaultUserBpm = 75f;

    public static LofiTrackRef From(string id, LofiMusicLibrary library)
    {
        if (UserMusicLibrary.IsUserId(id))
        {
            var e = UserMusicLibrary.Get(id);
            return e == null ? null : new LofiTrackRef
            {
                Id = id, Title = e.Title, Artist = e.Folder == UserMusicLibrary.Unsorted ? "My music" : e.Folder,
                IsUser = true, Bpm = DefaultUserBpm,
            };
        }
        var t = library != null ? library.GetTrack(id) : null;
        return t == null ? null : new LofiTrackRef
        {
            Id = t.Id, Title = string.IsNullOrEmpty(t.Title) ? t.Id : t.Title, Artist = t.Artist,
            Track = t, Bpm = t.Bpm, GainDb = t.GainDb, HasBeat = t.HasBeat,
        };
    }
}

/// <summary>
/// One of the music player's two AudioSources (routed to mixer group DeckA or DeckB). The active deck plays
/// the current song; the next song starts on the idle deck and the two crossfade.
/// </summary>
public sealed class MusicDeck
{
    public readonly AudioSource Source;
    public LofiTrackRef Track { get; private set; }
    public float Fade { get; private set; }
    float gain = 1f;

    public MusicDeck(Transform parent, string name, AudioMixerGroup group)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Source = go.AddComponent<AudioSource>();
        Source.playOnAwake = false;
        Source.loop = false;
        Source.spatialBlend = 0f;
        Source.priority = 0;
        Source.volume = 0f;
        Source.bypassReverbZones = true;
        Source.outputAudioMixerGroup = group;
    }

    public AudioClip Clip => Source.clip;
    public float Length => Source.clip != null ? Source.clip.length : 0f;
    public float Time => Source.clip != null ? Source.time : 0f;

    public void Load(LofiTrackRef track, AudioClip clip)
    {
        Track = track;
        Source.clip = clip;
        // An AudioSource can't go above 1, so positive gain only takes effect once the fade is below 1/gain.
        gain = AudioVolumes.DbToLinear(track != null ? track.GainDb : 0f);
        SetFade(0f);
    }

    /// <summary>Fade 0..1, times the track's loudness correction.</summary>
    public void SetFade(float fade)
    {
        Fade = fade;
        Source.volume = Mathf.Clamp01(fade * gain);
    }

    /// <summary>Stops and empties the deck; returns the clip it held so the player can unload it.</summary>
    public AudioClip Clear()
    {
        Source.Stop();
        var clip = Source.clip;
        Source.clip = null;
        Track = null;
        SetFade(0f);
        return clip;
    }
}
