using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Owns every mixer.SetFloat call (LofiAudioMixer). Sliders are 0..1 and are turned into decibels here,
/// never written to the mixer as they are. Reads SaveSetting.Current on startup and whenever a slider changes.
/// Also routes AudioControl's Voice and SFX groups into the mixer when an AudioControl is in the scene.
/// </summary>
public static class AudioVolumes
{
    public const string Master = "VolMaster", Music = "VolMusic", Ambient = "VolAmbient",
        Voice = "VolVoice", SFX = "VolSFX", UI = "VolUI";

    public static AudioMixer Mixer { get; private set; }
    /// <summary>True when AudioControl's sources output into the mixer, so the mixer is the only volume control.</summary>
    public static bool RoutesAudioControl { get; private set; }

    static readonly Dictionary<string, AudioMixerGroup> groups = new Dictionary<string, AudioMixerGroup>();
    static bool externalMusic;
    static float musicDuckDb;

    public static float ToDb(float linear) => linear <= 0.0001f ? -80f : Mathf.Log10(linear) * 20f;
    public static float DbToLinear(float db) => db <= -79.9f ? 0f : Mathf.Pow(10f, db / 20f);

    public static void Init(AudioMixer mixer)
    {
        Mixer = mixer;
        groups.Clear();
    }

    /// <summary>The mixer group with this exact name ("Music", "DeckA", "Ambient", "UI"...), or null without a mixer.</summary>
    public static AudioMixerGroup Group(string name)
    {
        if (Mixer == null) return null;
        if (groups.TryGetValue(name, out var g)) return g;
        foreach (var found in Mixer.FindMatchingGroups(name))
            if (found.name == name) { g = found; break; }
        groups[name] = g;
        return g;
    }

    /// <summary>External music mode: the Music group goes to -80 dB.</summary>
    public static bool ExternalMusic
    {
        get => externalMusic;
        set { externalMusic = value; ApplyMusic(); }
    }

    /// <summary>Temporary dip on the music in dB (0 = none), e.g. while a timer chime plays.</summary>
    public static float MusicDuckDb
    {
        get => musicDuckDb;
        set { musicDuckDb = value; ApplyMusic(); }
    }

    public static void ApplyAll() => ApplyAll(SaveSetting.Current);

    public static void ApplyAll(SaveSetting s)
    {
        if (s == null || Mixer == null) return;
        Set(Master, s.volumeMaster);
        ApplyMusic();
        Set(Ambient, s.volumeAmbient);
        Set(Voice, s.volumeVoice);
        Set(SFX, s.volumeSFX);
        Set(UI, s.volumeUI);
        RouteAudioControl();
    }

    static void ApplyMusic()
    {
        var s = SaveSetting.Current;
        if (s == null || Mixer == null) return;
        float db = externalMusic ? -80f : ToDb(s.volumeMusic);
        if (db > -80f) db = Mathf.Max(-80f, db + musicDuckDb);
        Mixer.SetFloat(Music, db);
    }

    static void Set(string param, float linear) => Mixer.SetFloat(param, ToDb(linear));

    /// <summary>Points AudioControl's Voice and SFX groups at the mixer. Its BGM group is left alone.</summary>
    static void RouteAudioControl()
    {
        var audio = Object.FindFirstObjectByType<AudioControl>();
        RoutesAudioControl = false;
        if (audio == null || audio.Groups == null || Mixer == null) return;
        foreach (var g in audio.Groups)
        {
            if (g == null || string.IsNullOrEmpty(g.Codename)) continue;
            string target = g.Codename.StartsWith("Voice") ? "Voice" : g.Codename.StartsWith("SFX") ? "SFX" : null;
            if (target == null) continue;
            var group = Group(target);
            if (group == null) continue;
            g.MixerGroup = group;
            if (g.Source != null) g.Source.outputAudioMixerGroup = group;
            RoutesAudioControl = true;
        }
    }
}
