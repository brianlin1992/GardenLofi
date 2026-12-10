using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Plays the music: two decks (A and B) that crossfade with an equal-power curve, a <see cref="MusicQueue"/>
/// for shuffle and history, built-in tracks (streamed clips) and imported ones (<see cref="UserMusicLibrary"/>).
/// No Update(): a coroutine ticks every 0.25 s of real time, so it works the same at 10 fps.
/// Created by <see cref="LofiAudio"/>. Keeps playing when the window loses focus.
/// </summary>
public class MusicPlayer : MonoBehaviour
{
    public static MusicPlayer Instance { get; private set; }

    public const float TickSeconds = 0.25f;
    const float PreloadAhead = 10f;
    const float ShortFade = 0.5f;

    public event Action<LofiTrackRef> OnTrackStarted;
    public event Action<bool> OnPlayStateChanged;
    public event Action<string> OnPlaylistChanged;
    /// <summary>Favorites, hidden tracks, mode, crossfade or external mode changed.</summary>
    public event Action OnOptionsChanged;
    /// <summary>Short messages for the HUD ("couldn't play x").</summary>
    public static event Action<string> OnToast;

    LofiMusicLibrary library;
    readonly MusicDeck[] decks = new MusicDeck[2];
    int active;
    readonly MusicQueue queue = new MusicQueue();
    readonly HashSet<AudioClip> userClips = new HashSet<AudioClip>();
    readonly MusicSettings fallback = new MusicSettings();

    bool playing, switching, restoring;
    Coroutine fadeRoutine, switchRoutine, preloadRoutine;
    float startedRealtime, lastKnownTime;
    string playlistId;
    string preloadId;
    AudioClip preloadClip;
    bool brokenToastShown;

    public LofiMusicLibrary Library => library;
    public MusicQueue Queue => queue;
    public LofiTrackRef Current => decks[active]?.Track;
    public bool IsPlaying => playing;
    public float Position => decks[active] != null ? decks[active].Time : 0f;
    public float Length => decks[active] != null ? decks[active].Length : 0f;
    public string PlaylistId => playlistId;
    public MusicDeck DeckA => decks[0];
    public MusicDeck DeckB => decks[1];
    public bool IsCrossfading => fadeRoutine != null;

    MusicSettings S => SaveSetting.Current?.Music ?? fallback;

    public void Init(LofiMusicLibrary lib)
    {
        Instance = this;
        library = lib;
        decks[0] = new MusicDeck(transform, "DeckA", AudioVolumes.Group("DeckA"));
        decks[1] = new MusicDeck(transform, "DeckB", AudioVolumes.Group("DeckB"));
        queue.Mode = S.Mode;
        queue.WeightFavorites = S.WeightFavorites;
        AudioSettings.OnAudioConfigurationChanged += OnAudioConfigurationChanged;
        UserMusicLibrary.OnScanned += RefreshSource;
        StartCoroutine(Tick());
    }

    /// <summary>Sets the saved playlist and resumes the last track (and position) if music is on.</summary>
    public void Begin()
    {
        SetPlaylist(S.ActivePlaylistId, false);
        AudioVolumes.ExternalMusic = S.ExternalMusicMode;
        if (!S.MusicOn || S.ExternalMusicMode) return;
        if (!string.IsNullOrEmpty(S.LastTrackId) && IsPlayable(S.LastTrackId))
        {
            queue.PlayNow(S.LastTrackId);
            StartTrack(S.LastTrackId, 2f, Mathf.Max(0f, S.LastTrackPosition));
        }
        else Next(2f);
    }

    void OnDestroy()
    {
        AudioSettings.OnAudioConfigurationChanged -= OnAudioConfigurationChanged;
        UserMusicLibrary.OnScanned -= RefreshSource;
        foreach (var c in userClips) if (c != null) Destroy(c);
        userClips.Clear();
        if (Instance == this) Instance = null;
    }

    // ============================================================
    // Playlists
    // ============================================================

    public const string AllId = "all", FavoritesId = "favorites", ImportedId = "imported", MoodPrefix = "mood:";

    /// <summary>The track ids a playlist id stands for.</summary>
    public IReadOnlyList<string> Resolve(string id)
    {
        if (string.IsNullOrEmpty(id) || id == AllId)
        {
            var all = new List<string>(library != null ? library.AllTrackIds : Array.Empty<string>());
            all.AddRange(UserMusicLibrary.EnabledIds);
            return all;
        }
        if (id.StartsWith(MoodPrefix, StringComparison.Ordinal))
            return library != null ? library.TrackIdsInMood(id.Substring(MoodPrefix.Length)) : Array.Empty<string>();
        if (id == FavoritesId) return S.Favorites;
        if (id == ImportedId) return UserMusicLibrary.EnabledIds;
        var user = S.Playlists.Find(p => p.Id == id);
        return user != null ? (IReadOnlyList<string>)user.TrackIds : Resolve(AllId);
    }

    public string PlaylistName(string id)
    {
        if (string.IsNullOrEmpty(id) || id == AllId) return "All music";
        if (id == FavoritesId) return "Favorites";
        if (id == ImportedId) return "My music";
        if (id.StartsWith(MoodPrefix, StringComparison.Ordinal))
        {
            var mood = library != null ? library.GetMood(id.Substring(MoodPrefix.Length)) : null;
            return mood != null ? mood.DisplayName : id.Substring(MoodPrefix.Length);
        }
        var user = S.Playlists.Find(p => p.Id == id);
        return user != null ? user.Name : "All music";
    }

    /// <summary>Unlocked, not hidden, licence allowed (streamer-safe), and for imports: file present, folder on, not broken.</summary>
    public bool IsPlayable(string id)
    {
        if (string.IsNullOrEmpty(id) || S.Hidden.Contains(id)) return false;
        if (UserMusicLibrary.IsUserId(id))
        {
            var e = UserMusicLibrary.Get(id);
            return e != null && !UserMusicLibrary.IsBroken(id) && UserMusicLibrary.IsFolderEnabled(e.Folder);
        }
        var t = library != null ? library.GetTrack(id) : null;
        return t != null && t.Clip != null && MusicUnlocks.IsUnlocked(t.UnlockId) && (!S.StreamerSafe || t.StreamerSafe);
    }

    public bool IsFavorite(string id) => S.Favorites.Contains(id);
    public bool IsHidden(string id) => S.Hidden.Contains(id);

    /// <summary>Switch playlist. startNow = crossfade now; otherwise the change is heard at the next track.</summary>
    public void SetPlaylist(string id, bool startNow = true)
    {
        playlistId = string.IsNullOrEmpty(id) ? AllId : id;
        S.ActivePlaylistId = playlistId;
        queue.SetSource(Resolve(playlistId), IsPlayable, IsFavorite);
        LofiAudio.MarkSettingsDirty();
        OnPlaylistChanged?.Invoke(playlistId);
        if (startNow) Next();
    }

    /// <summary>Re-read the current playlist (imports rescanned, a user playlist edited).</summary>
    public void RefreshSource()
    {
        if (playlistId == null) return;
        queue.SetSource(Resolve(playlistId), IsPlayable, IsFavorite);
    }

    // ============================================================
    // Transport
    // ============================================================

    /// <summary>Resume, or start the queue.</summary>
    public void Play()
    {
        S.MusicOn = true;
        LofiAudio.MarkSettingsDirty();
        if (S.ExternalMusicMode) { SetExternalMusicMode(false); return; }
        ResumeInternal();
    }

    public void Pause(float fade = 0.5f)
    {
        S.MusicOn = false;
        LofiAudio.MarkSettingsDirty();
        PauseInternal(fade);
    }

    public void TogglePlay()
    {
        if (playing) Pause(); else Play();
    }

    /// <summary>Next song. fade -1 = the crossfade setting.</summary>
    public void Next(float fade = -1f)
    {
        string id = queue.Next();
        if (id == null)
        {
            Toast("Nothing to play in " + PlaylistName(playlistId));
            PauseInternal(ShortFade);
            return;
        }
        StartTrack(id, fade < 0f ? S.CrossfadeSeconds : fade, 0f);
    }

    /// <summary>Restart if more than 3 s in, else the previous track in history.</summary>
    public void Previous()
    {
        if (Position > 3f || Current == null) { Seek(0f); return; }
        string id = queue.Previous();
        if (id == null) { Seek(0f); return; }
        StartTrack(id, ShortFade, 0f);
    }

    public void Seek(float seconds)
    {
        var d = decks[active];
        if (d.Clip == null) return;
        float max = d.Length > 0.2f ? d.Length - 0.1f : 0f;
        d.Source.time = Mathf.Clamp(seconds, 0f, max);
        lastKnownTime = d.Source.time;
    }

    /// <summary>Jump to a track; the queue continues after it.</summary>
    public void PlayTrack(string trackId)
    {
        if (!IsPlayable(trackId)) { Toast("That song can't play right now"); return; }
        S.MusicOn = true;
        if (S.ExternalMusicMode) { S.ExternalMusicMode = false; AudioVolumes.ExternalMusic = false; OnOptionsChanged?.Invoke(); }
        queue.PlayNow(trackId);
        StartTrack(trackId, Mathf.Min(S.CrossfadeSeconds, 1.5f), 0f);
    }

    public void SetMode(MusicPlayMode mode)
    {
        S.Mode = mode;
        queue.Mode = mode;
        queue.ResetBag();
        LofiAudio.MarkSettingsDirty();
        OnOptionsChanged?.Invoke();
    }

    public void SetCrossfade(float seconds)
    {
        S.CrossfadeSeconds = Mathf.Clamp(seconds, 0f, 8f);
        LofiAudio.MarkSettingsDirty();
        OnOptionsChanged?.Invoke();
    }

    public void SetStreamerSafe(bool on)
    {
        S.StreamerSafe = on;
        queue.ResetBag();
        LofiAudio.MarkSettingsDirty();
        OnOptionsChanged?.Invoke();
        if (playing && Current != null && !IsPlayable(Current.Id)) Next(ShortFade);
    }

    public void ToggleFavorite(string id)
    {
        if (string.IsNullOrEmpty(id)) return;
        if (!S.Favorites.Remove(id)) S.Favorites.Add(id);
        LofiAudio.MarkSettingsDirty();
        OnOptionsChanged?.Invoke();
    }

    /// <summary>"Never play this" (or undo it). Hiding the current song skips it.</summary>
    public void ToggleHidden(string id)
    {
        if (string.IsNullOrEmpty(id)) return;
        bool hide = !S.Hidden.Remove(id);
        if (hide) S.Hidden.Add(id);
        queue.ResetBag();
        LofiAudio.MarkSettingsDirty();
        OnOptionsChanged?.Invoke();
        if (hide && playing && Current != null && Current.Id == id) Next(ShortFade);
    }

    /// <summary>"Use my own music app": mutes the Music group and pauses the decks; ambient and chimes keep playing.</summary>
    public void SetExternalMusicMode(bool on)
    {
        S.ExternalMusicMode = on;
        AudioVolumes.ExternalMusic = on;
        LofiAudio.MarkSettingsDirty();
        if (on) PauseInternal(ShortFade);
        else if (S.MusicOn) ResumeInternal();
        OnOptionsChanged?.Invoke();
    }

    void ResumeInternal()
    {
        var d = decks[active];
        if (d.Track == null || d.Clip == null) { Next(1f); return; }
        if (!playing) { playing = true; OnPlayStateChanged?.Invoke(true); }
        StopFade();
        if (d.Source.time > 0f && !d.Source.isPlaying) d.Source.UnPause();
        if (!d.Source.isPlaying) d.Source.Play();
        startedRealtime = Time.realtimeSinceStartup;
        fadeRoutine = StartCoroutine(FadeTo(d, 1f, ShortFade, false));
    }

    void PauseInternal(float fade)
    {
        if (switchRoutine != null) { StopCoroutine(switchRoutine); switchRoutine = null; switching = false; }
        if (!playing) return;
        playing = false;
        StopFade();
        fadeRoutine = StartCoroutine(FadeTo(decks[active], 0f, fade, true));
        OnPlayStateChanged?.Invoke(false);
    }

    void StopFade()
    {
        if (fadeRoutine == null) return;
        StopCoroutine(fadeRoutine);
        fadeRoutine = null;
        // A crossfade was running: the deck fading out goes now.
        ReleaseDeck(decks[1 - active]);
    }

    public static void Toast(string msg) => OnToast?.Invoke(msg);

    // ============================================================
    // Switching and crossfade
    // ============================================================

    void StartTrack(string id, float fade, float startAt)
    {
        if (switchRoutine != null) StopCoroutine(switchRoutine);
        switchRoutine = StartCoroutine(SwitchTo(id, fade, startAt));
    }

    IEnumerator SwitchTo(string id, float fade, float startAt)
    {
        switching = true;
        var track = LofiTrackRef.From(id, library);
        AudioClip clip = null;
        if (track != null && track.IsUser)
        {
            if (preloadId == id && preloadClip != null) { clip = preloadClip; preloadClip = null; preloadId = null; }
            else yield return UserMusicLibrary.LoadClip(id, c => clip = c);
            if (clip != null) userClips.Add(clip);
        }
        else if (track != null)
        {
            clip = track.Track.Clip;
            if (clip != null && clip.loadState != AudioDataLoadState.Loaded) clip.LoadAudioData();
        }

        if (clip == null)
        {
            if (track != null && track.IsUser) UserMusicLibrary.MarkBroken(id);
            if (!brokenToastShown) { brokenToastShown = true; Toast("Couldn't play \"" + (track != null ? track.Title : id) + "\", skipping it"); }
            switching = false;
            switchRoutine = null;
            string next = queue.Next();
            if (next != null && next != id) StartTrack(next, fade, 0f);
            yield break;
        }

        float waitUntil = Time.realtimeSinceStartup + 5f;
        while (clip.loadState == AudioDataLoadState.Loading && Time.realtimeSinceStartup < waitUntil) yield return null;

        StopFade();
        var from = decks[active];
        var to = decks[1 - active];
        ReleaseDeck(to);
        to.Load(track, clip);
        if (startAt > 0f && clip.length > 0f && startAt < clip.length - 2f) to.Source.time = startAt;
        if (clip.length > 0f && clip.length < fade * 2f) fade = ShortFade;
        bool fromAudible = from.Track != null && from.Source.isPlaying && from.Fade > 0.001f;

        active = 1 - active;
        to.Source.Play();
        startedRealtime = Time.realtimeSinceStartup;
        lastKnownTime = startAt;
        if (fromAudible && fade > 0.01f) fadeRoutine = StartCoroutine(Crossfade(from, to, fade));
        else
        {
            ReleaseDeck(from);
            if (fade > 0.01f) fadeRoutine = StartCoroutine(FadeTo(to, 1f, fade, false));
            else to.SetFade(1f);
        }

        if (preloadId == id) preloadId = null;
        switching = false;
        switchRoutine = null;
        S.LastTrackId = id;
        S.LastTrackPosition = startAt;
        if (!playing) { playing = true; OnPlayStateChanged?.Invoke(true); }
        OnTrackStarted?.Invoke(track);
    }

    /// <summary>Equal-power crossfade: a = cos(t·π/2), b = sin(t·π/2), so the loudness doesn't dip in the middle.</summary>
    IEnumerator Crossfade(MusicDeck from, MusicDeck to, float seconds)
    {
        float fromStart = from.Fade;
        to.SetFade(0f);
        float t = 0f;
        while (t < seconds)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / seconds) * Mathf.PI * 0.5f;
            from.SetFade(fromStart * Mathf.Cos(k));
            to.SetFade(Mathf.Sin(k));
            yield return null;
        }
        to.SetFade(1f);
        fadeRoutine = null;
        ReleaseDeck(from);
    }

    IEnumerator FadeTo(MusicDeck deck, float target, float seconds, bool pauseAtEnd)
    {
        float start = deck.Fade;
        float t = 0f;
        while (t < seconds)
        {
            t += Time.unscaledDeltaTime;
            deck.SetFade(Mathf.Lerp(start, target, Mathf.Clamp01(t / seconds)));
            yield return null;
        }
        deck.SetFade(target);
        if (pauseAtEnd) deck.Source.Pause();
        fadeRoutine = null;
    }

    /// <summary>Empties a deck. Its clip is unloaded (built-in) or destroyed (imported) unless something still uses it.</summary>
    void ReleaseDeck(MusicDeck deck)
    {
        var clip = deck.Clear();
        if (clip == null || clip == decks[0].Clip || clip == decks[1].Clip || clip == preloadClip) return;
        if (userClips.Remove(clip)) Destroy(clip);
        else if (preloadId == null || library.GetTrack(preloadId)?.Clip != clip) clip.UnloadAudioData();
    }

    // ============================================================
    // Tick (4 Hz, real time)
    // ============================================================

    IEnumerator Tick()
    {
        var wait = new WaitForSecondsRealtime(TickSeconds);
        while (true)
        {
            yield return wait;
            if (!playing || switching || restoring) continue;
            var d = decks[active];
            if (d.Track == null || d.Clip == null) continue;
            if (d.Source.isPlaying) lastKnownTime = d.Source.time;

            bool loadedOrFailed = d.Clip.loadState == AudioDataLoadState.Loaded || d.Clip.loadState == AudioDataLoadState.Failed;
            if (!d.Source.isPlaying && fadeRoutine == null && loadedOrFailed && Time.realtimeSinceStartup - startedRealtime > 1f)
            {
                Next(0f); // ended without a crossfade (unknown length, or crossfade 0)
                continue;
            }
            float length = d.Length;
            if (length <= 0f) continue;

            float cf = S.CrossfadeSeconds;
            if (length < cf * 2f) cf = ShortFade;
            float remaining = length - d.Source.time;
            if (remaining <= cf + PreloadAhead) Preload();
            if (fadeRoutine == null && cf > 0.01f && remaining <= cf + 0.5f) Next(cf);
        }
    }

    /// <summary>About 10 s before the fade, load the next song's data so it starts without a gap.</summary>
    void Preload()
    {
        string id = queue.Peek();
        if (id == null || id == preloadId || (Current != null && id == Current.Id && !UserMusicLibrary.IsUserId(id))) return;
        DropPreload();
        preloadId = id;
        if (UserMusicLibrary.IsUserId(id))
            preloadRoutine = StartCoroutine(UserMusicLibrary.LoadClip(id, c =>
            {
                preloadRoutine = null;
                if (c == null) { UserMusicLibrary.MarkBroken(id); return; }
                if (preloadId != id) { Destroy(c); return; }
                userClips.Add(c);
                preloadClip = c;
            }));
        else
        {
            var clip = library.GetTrack(id)?.Clip;
            if (clip != null && clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
        }
    }

    void DropPreload()
    {
        if (preloadRoutine != null) { StopCoroutine(preloadRoutine); preloadRoutine = null; }
        if (preloadClip != null && preloadClip != decks[0].Clip && preloadClip != decks[1].Clip)
        {
            userClips.Remove(preloadClip);
            Destroy(preloadClip);
        }
        preloadClip = null;
        preloadId = null;
    }

    // ============================================================
    // Audio device changes (headphones unplugged, Bluetooth switch)
    // ============================================================

    void OnAudioConfigurationChanged(bool deviceWasChanged)
    {
        if (this != null && isActiveAndEnabled) StartCoroutine(RestoreAfterReset());
    }

    IEnumerator RestoreAfterReset()
    {
        restoring = true;
        float at = lastKnownTime;
        yield return null; // let Unity finish resetting
        if (fadeRoutine != null) { StopCoroutine(fadeRoutine); fadeRoutine = null; ReleaseDeck(decks[1 - active]); }
        var d = decks[active];
        if (d.Clip != null && playing)
        {
            d.Source.Play();
            if (d.Length > 0f && at < d.Length - 1f) d.Source.time = at;
            d.SetFade(1f);
        }
        AudioVolumes.ApplyAll();
        if (AmbientMixer.Instance != null) AmbientMixer.Instance.RestartAll();
        startedRealtime = Time.realtimeSinceStartup;
        restoring = false;
        Debug.Log($"[Music] Audio device reset: resumed {(d.Track != null ? d.Track.Id : "nothing")} at {at:0.0}s");
    }
}
