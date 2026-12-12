using System;
using Newtonsoft.Json;
using UnityEngine;

/// <summary>
/// Device settings, saved apart from game slots (settings.json). Trimmed from A2: only what N6 used.
/// Field names match A2 so ltLibs' Options.cs works unchanged.
/// </summary>
[Serializable]
public class SaveSetting
{
    [JsonIgnore]
    public static SaveSetting Current;

    public float volumeMusic = 0.7f;
    public float volumeSFX = 1f;
    public float volumeVoice = 1f;
    /// <summary>Lofi audio mixer (AudioVolumes): Master scales everything; Ambient and UI are the garden's own groups.</summary>
    public float volumeMaster = 1f;
    public float volumeAmbient = 0.8f;
    public float volumeUI = 0.8f;
    /// <summary>Music player, ambient mix, playlists, presets and timer rules (personal, tied to this PC).</summary>
    public MusicSettings Music = new MusicSettings();
    public int language;
    public int voiceLang;
    public int lastSlotIndex = 1;

    public int screenWidth = 1920;
    public bool fullscreen = true;

    /// <summary>Garden mascot (MASCOT_SYSTEM.md, section 10): shown, gives hints, calm mode.</summary>
    public bool mascotOn = true;
    public bool mascotHints = true;
    public bool mascotCalm = false;

    /// <summary>Copies live values (audio volumes, language) into this setting before it is written.</summary>
    public void RefreshCurrent()
    {
        var localize = UnityEngine.Object.FindFirstObjectByType<LocalizeManager>();
        if (localize != null)
            language = (int)localize.language;

        // Once the lofi mixer owns volume, AudioControl's sources sit at 1: don't read them back.
        var audio = AudioVolumes.RoutesAudioControl ? null : UnityEngine.Object.FindFirstObjectByType<AudioControl>();
        if (audio != null)
        {
            volumeMusic = GetVolume(audio, "BGM", volumeMusic);
            volumeSFX = GetVolume(audio, "SFX", volumeSFX);
            volumeVoice = GetVolume(audio, "Voice", volumeVoice);
        }
    }

    /// <summary>Applies this setting to the running game. Systems that are not in the scene are skipped.</summary>
    public void UpdateToGame()
    {
        LocalizeManager.ChangeLanguage(language);
        if (Music == null) Music = new MusicSettings();
        AudioVolumes.ApplyAll(this);

        // FindFirstObjectByType, not AudioControl.Instance: Instance would create an empty AudioControl
        var audio = UnityEngine.Object.FindFirstObjectByType<AudioControl>();
        if (audio == null)
            return;
        if (AudioVolumes.RoutesAudioControl)
        {
            // The mixer is the only volume control for Voice and SFX; AudioControl's BGM isn't routed.
            SetVolume(audio, "BGM", volumeMusic);
            foreach (var g in new[] { "SFX", "SFXUnique", "SFXBattle", "Voice", "VoiceBG" }) SetVolume(audio, g, 1f);
            return;
        }
        SetVolume(audio, "BGM", volumeMusic);
        SetVolume(audio, "SFX", volumeSFX);
        SetVolume(audio, "SFXUnique", volumeSFX);
        SetVolume(audio, "SFXBattle", volumeSFX);
        SetVolume(audio, "Voice", volumeVoice);
        SetVolume(audio, "VoiceBG", volumeVoice);
    }

    public void SetupNewSetting()
    {
        volumeMusic = 0.7f;
        volumeSFX = 1f;
        volumeVoice = 1f;
        volumeMaster = 1f;
        volumeAmbient = 0.8f;
        volumeUI = 0.8f;
        lastSlotIndex = 1;
        language = (int)LanguageFromSystem(Application.systemLanguage);
    }

    public void ResetVolume()
    {
        volumeMusic = 0.7f;
        volumeSFX = 1f;
        volumeVoice = 1f;
        volumeMaster = 1f;
        volumeAmbient = 0.8f;
        volumeUI = 0.8f;
        UpdateToGame();
    }

    public void MuteVolume()
    {
        volumeMaster = 0;
        volumeMusic = 0;
        volumeSFX = 0;
        volumeVoice = 0;
        UpdateToGame();
    }

    static LocalizeManager.Language LanguageFromSystem(SystemLanguage lang)
    {
        switch (lang)
        {
            case SystemLanguage.Vietnamese: return LocalizeManager.Language.VN;
            case SystemLanguage.Chinese:
            case SystemLanguage.ChineseSimplified: return LocalizeManager.Language.ZH;
            case SystemLanguage.ChineseTraditional: return LocalizeManager.Language.ZH_TW;
            case SystemLanguage.Japanese: return LocalizeManager.Language.JP;
            case SystemLanguage.Korean: return LocalizeManager.Language.KR;
            case SystemLanguage.Thai: return LocalizeManager.Language.TH;
            case SystemLanguage.Russian: return LocalizeManager.Language.RU;
            case SystemLanguage.Spanish: return LocalizeManager.Language.ES;
            default: return LocalizeManager.Language.EN;
        }
    }

    static float GetVolume(AudioControl audio, string group, float fallback)
    {
        var g = audio.GetGroupByCodename(group);
        return g != null && g.Source != null ? g.Source.volume : fallback;
    }

    static void SetVolume(AudioControl audio, string group, float value)
    {
        if (audio.GetGroupByCodename(group) != null)
            audio.ChangeDefaultVolumeOfGroup(group, value);
    }
}
