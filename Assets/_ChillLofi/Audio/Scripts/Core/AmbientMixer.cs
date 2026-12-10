using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The ambient sound mixer: one <see cref="AmbientLayerPlayer"/> per layer that is on, at most
/// <see cref="MaxLayers"/> at once. Works with the music off or in external music mode.
/// The current mix is kept in MusicSettings.Ambient. Weather link: rain fades in the "rain" layer unless
/// the player has set the rain slider this session. The player's choice always wins.
/// </summary>
public class AmbientMixer : MonoBehaviour
{
    public static AmbientMixer Instance { get; private set; }
    public const int MaxLayers = 6;
    public const string RainLayer = "rain";

    public event Action OnChanged;

    LofiMusicLibrary library;
    readonly Dictionary<string, AmbientLayerPlayer> players = new Dictionary<string, AmbientLayerPlayer>();
    readonly HashSet<string> touchedThisSession = new HashSet<string>();
    readonly MusicSettings fallback = new MusicSettings();
    MusicSettings S => SaveSetting.Current?.Music ?? fallback;

    public void Init(LofiMusicLibrary lib)
    {
        Instance = this;
        library = lib;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>Restores the saved mix.</summary>
    public void Begin()
    {
        foreach (var a in S.Ambient.ToArray())
            SetLevelInternal(a.LayerId, a.Volume, 3f);
    }

    public IEnumerable<LofiAmbientLayer> Layers
    {
        get
        {
            if (library == null) yield break;
            foreach (var l in library.AmbientLayers) if (l != null) yield return l;
        }
    }

    public bool IsAvailable(LofiAmbientLayer layer) => layer != null && MusicUnlocks.IsUnlocked(layer.UnlockId);

    public float GetLevel(string id) => players.TryGetValue(id, out var p) ? p.Target : 0f;

    public int ActiveCount
    {
        get { int n = 0; foreach (var p in players.Values) if (p.IsOn) n++; return n; }
    }

    /// <summary>The player moved a slider. Returns false if it would exceed MaxLayers.</summary>
    public bool SetLevel(string id, float level, float fade = 1.5f)
    {
        touchedThisSession.Add(id);
        return SetLevelInternal(id, level, fade);
    }

    bool SetLevelInternal(string id, float level, float fade)
    {
        var layer = library != null ? library.GetLayer(id) : null;
        if (layer == null || !IsAvailable(layer)) return false;
        level = Mathf.Clamp01(level);
        bool wasOn = GetLevel(id) > 0f;
        if (level > 0f && !wasOn && ActiveCount >= MaxLayers)
        {
            MusicPlayerToast($"Up to {MaxLayers} sounds at once");
            return false;
        }
        if (!players.TryGetValue(id, out var player))
        {
            if (level <= 0f) return true;
            var go = new GameObject("Amb_" + id);
            go.transform.SetParent(transform, false);
            player = go.AddComponent<AmbientLayerPlayer>();
            player.Init(layer);
            players[id] = player;
        }
        player.SetLevel(level, fade);
        SaveMix();
        OnChanged?.Invoke();
        return true;
    }

    static void MusicPlayerToast(string msg) => MusicPlayer.Toast(msg);

    public void MuteAll(float fade = 1.5f)
    {
        foreach (var p in players.Values)
        {
            if (!p.IsOn) continue;
            touchedThisSession.Add(p.Layer.Id);
            p.SetLevel(0f, fade);
        }
        SaveMix();
        OnChanged?.Invoke();
    }

    /// <summary>Fade to exactly these levels; layers not listed turn off (presets).</summary>
    public void ApplyLevels(IList<AmbientLevel> levels, float fade = 2f)
    {
        var wanted = new Dictionary<string, float>();
        if (levels != null) foreach (var a in levels) if (a != null && !string.IsNullOrEmpty(a.LayerId)) wanted[a.LayerId] = a.Volume;
        foreach (var p in players.Values)
            if (p.IsOn && !wanted.ContainsKey(p.Layer.Id)) p.SetLevel(0f, fade);
        foreach (var kv in wanted) SetLevelInternal(kv.Key, kv.Value, fade);
        SaveMix();
        OnChanged?.Invoke();
    }

    public List<AmbientLevel> CurrentLevels()
    {
        var list = new List<AmbientLevel>();
        foreach (var p in players.Values)
            if (p.IsOn) list.Add(new AmbientLevel { LayerId = p.Layer.Id, Volume = p.Target });
        return list;
    }

    void SaveMix()
    {
        S.Ambient = CurrentLevels();
        LofiAudio.MarkSettingsDirty();
    }

    /// <summary>The garden's weather changed. Rain fades in the rain layer unless the player set it this session.</summary>
    public void OnWeatherChanged(string weather)
    {
        if (touchedThisSession.Contains(RainLayer) || library?.GetLayer(RainLayer) == null) return;
        bool rain = weather == "rain" || weather == "storm";
        float level = rain ? Mathf.Max(GetLevel(RainLayer), library.GetLayer(RainLayer).DefaultVolume) : 0f;
        SetLevelInternal(RainLayer, level, 4f);
    }

    /// <summary>After an audio device reset.</summary>
    public void RestartAll()
    {
        foreach (var p in players.Values) p.Restart();
    }
}
