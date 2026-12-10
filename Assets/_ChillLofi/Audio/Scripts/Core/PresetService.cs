using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>What presets can change in the garden, so audio doesn't depend on garden code. Set PresetService.Environment.</summary>
public interface ILofiEnvironment
{
    /// <summary>"clear" | "rain" | "snow"...</summary>
    void SetWeather(string weather);
    /// <summary>"auto" | "morning" | "day" | "evening" | "night".</summary>
    void SetTimeOfDay(string timeOfDay);
}

/// <summary>
/// One-click presets: playlist + ambient mix + weather + time of day. Built-in presets come from the library
/// and can't be deleted; user presets live in MusicSettings.UserPresets.
/// </summary>
public static class PresetService
{
    /// <summary>The garden's weather and time of day. Null = presets only change sound.</summary>
    public static ILofiEnvironment Environment;
    public static event Action OnChanged;

    static MusicSettings S => SaveSetting.Current?.Music;
    static LofiMusicLibrary Library => MusicPlayer.Instance != null ? MusicPlayer.Instance.Library : null;

    public static string ActivePresetId => S?.ActivePresetId;

    public static IEnumerable<PresetData> BuiltIn
    {
        get
        {
            var lib = Library;
            if (lib == null) yield break;
            foreach (var p in lib.Presets) if (p != null && p.Data != null) yield return p.Data;
        }
    }

    public static IEnumerable<PresetData> User
    {
        get
        {
            if (S == null) yield break;
            foreach (var p in S.UserPresets) yield return p;
        }
    }

    public static bool IsBuiltIn(string id) => Library?.GetPreset(id) != null;

    public static PresetData Find(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        var lib = Library?.GetPreset(id);
        if (lib != null) return lib.Data;
        return S?.UserPresets.Find(p => p.Id == id);
    }

    /// <summary>Apply: the playlist changes at the next track (not mid-song), ambient fades to the preset's levels.</summary>
    public static void Apply(PresetData p)
    {
        if (p == null || S == null) return;
        var player = MusicPlayer.Instance;
        if (player != null)
        {
            if (!string.IsNullOrEmpty(p.PlaylistId)) player.SetPlaylist(p.PlaylistId, false);
            if (p.MusicOn)
            {
                if (!player.IsPlaying && !S.ExternalMusicMode) player.Play();
            }
            else if (player.IsPlaying) player.Pause(1.5f);
        }
        AmbientMixer.Instance?.ApplyLevels(p.Ambient);
        if (Environment != null)
        {
            if (!string.IsNullOrEmpty(p.Weather)) Environment.SetWeather(p.Weather);
            if (!string.IsNullOrEmpty(p.TimeOfDay)) Environment.SetTimeOfDay(p.TimeOfDay);
        }
        S.ActivePresetId = p.Id;
        LofiAudio.MarkSettingsDirty();
        OnChanged?.Invoke();
    }

    public static void Apply(string id) => Apply(Find(id));

    /// <summary>A preset from the current state (not saved yet).</summary>
    public static PresetData Capture(string name)
    {
        var player = MusicPlayer.Instance;
        return new PresetData
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = string.IsNullOrWhiteSpace(name) ? "My preset" : name.Trim(),
            PlaylistId = player != null ? player.PlaylistId : S?.ActivePlaylistId,
            MusicOn = player != null ? player.IsPlaying || (S != null && S.MusicOn) : true,
            Ambient = AmbientMixer.Instance != null ? AmbientMixer.Instance.CurrentLevels() : new List<AmbientLevel>(),
        };
    }

    /// <summary>Save the current state as a new user preset, which becomes the active one.</summary>
    public static PresetData CaptureCurrent(string name)
    {
        if (S == null) return null;
        var p = Capture(name);
        S.UserPresets.Add(p);
        S.ActivePresetId = p.Id;
        LofiAudio.MarkSettingsDirty();
        OnChanged?.Invoke();
        return p;
    }

    /// <summary>Overwrite a user preset with the current state.</summary>
    public static void UpdateFromCurrent(string id)
    {
        var p = S?.UserPresets.Find(x => x.Id == id);
        if (p == null) return;
        var now = Capture(p.Name);
        p.PlaylistId = now.PlaylistId;
        p.MusicOn = now.MusicOn;
        p.Ambient = now.Ambient;
        LofiAudio.MarkSettingsDirty();
        OnChanged?.Invoke();
    }

    public static void Rename(string id, string name)
    {
        var p = S?.UserPresets.Find(x => x.Id == id);
        if (p == null || string.IsNullOrWhiteSpace(name)) return;
        p.Name = name.Trim();
        LofiAudio.MarkSettingsDirty();
        OnChanged?.Invoke();
    }

    public static void Delete(string id)
    {
        if (S == null || IsBuiltIn(id)) return;
        S.UserPresets.RemoveAll(x => x.Id == id);
        if (S.ActivePresetId == id) S.ActivePresetId = null;
        LofiAudio.MarkSettingsDirty();
        OnChanged?.Invoke();
    }

    /// <summary>True when the player changed the playlist or ambient mix since applying the active preset (shown with an asterisk).</summary>
    public static bool IsModified()
    {
        var p = Find(ActivePresetId);
        if (p == null) return false;
        var player = MusicPlayer.Instance;
        if (player != null && !string.IsNullOrEmpty(p.PlaylistId) && player.PlaylistId != p.PlaylistId) return true;
        var now = AmbientMixer.Instance != null ? AmbientMixer.Instance.CurrentLevels() : new List<AmbientLevel>();
        if (now.Count != p.Ambient.Count) return true;
        foreach (var a in p.Ambient)
        {
            var match = now.Find(x => x.LayerId == a.LayerId);
            if (match == null || Mathf.Abs(match.Volume - a.Volume) > 0.02f) return true;
        }
        return false;
    }
}
