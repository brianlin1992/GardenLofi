using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnuGames;

/// <summary>
/// Sound settings, a UIMan dialog: the six volume sliders (Master, Music, Ambient, Voice, SFX, UI, in dB
/// through AudioVolumes) and how the music follows the focus timer, with buttons to try the timer phases
/// (there is no timer in the game yet). Prefab: A1UIMan/Resources/Dialogs/UIAudioSettingsDialog, made by
/// ChillLofi/Audio/Build Music Dialogs. Open with UIMan.Instance.ShowDialog&lt;UIAudioSettingsDialog&gt;().
/// </summary>
public class UIAudioSettingsDialog : UIManDialog
{
    [Header("Parts (set by the prefab builder)")]
    public RectTransform Content;
    public Button CloseButton;
    public Text Title;

    bool wired;

    struct Volume
    {
        public string Name;
        public Func<SaveSetting, float> Get;
        public Action<SaveSetting, float> Set;
    }

    static readonly Volume[] Volumes =
    {
        new Volume { Name = "Master", Get = s => s.volumeMaster, Set = (s, v) => s.volumeMaster = v },
        new Volume { Name = "Music", Get = s => s.volumeMusic, Set = (s, v) => s.volumeMusic = v },
        new Volume { Name = "Ambient", Get = s => s.volumeAmbient, Set = (s, v) => s.volumeAmbient = v },
        new Volume { Name = "Voice", Get = s => s.volumeVoice, Set = (s, v) => s.volumeVoice = v },
        new Volume { Name = "Effects", Get = s => s.volumeSFX, Set = (s, v) => s.volumeSFX = v },
        new Volume { Name = "Interface", Get = s => s.volumeUI, Set = (s, v) => s.volumeUI = v },
    };

    public override void OnShow(params object[] args)
    {
        base.OnShow(args);
        if (!wired)
        {
            wired = true;
            if (CloseButton != null) CloseButton.onClick.AddListener(() => UIMan.Instance.HideDialog<UIAudioSettingsDialog>());
        }
        FocusEvents.PhaseChanged += OnPhase;
        Rebuild();
    }

    public override void OnHide()
    {
        base.OnHide();
        FocusEvents.PhaseChanged -= OnPhase;
        LofiAudio.MarkSettingsDirty();
    }

    void OnPhase(FocusPhase from, FocusPhase to) => Rebuild();

    void Rebuild()
    {
        if (Content == null) return;
        LofiUI.Clear(Content);
        var s = SaveSetting.Current;
        if (s == null) return;

        LofiUI.Heading(Content, "Volume");
        foreach (var v in Volumes)
        {
            var vol = v;
            var row = LofiUI.Row(Content, "Vol_" + v.Name, 56, LofiUI.RowColor);
            LofiUI.Label(row, "Name", v.Name, 22, LofiUI.Cream, TextAnchor.MiddleLeft, new Vector2(0, 0.5f), new Vector2(16, 0), new Vector2(200, 40));
            var value = LofiUI.Label(row, "Value", Percent(v.Get(s)), 20, LofiUI.CreamDim, TextAnchor.MiddleRight,
                new Vector2(1, 0.5f), new Vector2(-16, 0), new Vector2(80, 40));
            LofiUI.Slider(row, "Slider", new Vector2(0, 0.5f), new Vector2(230, 0), new Vector2(480, 30), v.Get(s), x =>
            {
                vol.Set(SaveSetting.Current, x);
                value.text = Percent(x);
                AudioVolumes.ApplyAll(SaveSetting.Current);
                LofiAudio.MarkSettingsDirty();
            });
        }
        var reset = LofiUI.FlowRow(Content, "Reset", 48);
        LofiUI.FlowButton(reset, "Reset volumes", 200, 44, () =>
        {
            SaveSetting.Current.ResetVolume();
            LofiAudio.MarkSettingsDirty();
            Rebuild();
        });

        var rules = s.Music?.TimerRules;
        if (rules == null) return;
        LofiUI.Heading(Content, "Music and the focus timer");
        var r1 = LofiUI.FlowRow(Content, "Rules1", 48);
        Toggle(r1, "Follow the timer", 230, rules.FollowTimer, () => rules.FollowTimer = !rules.FollowTimer);
        Toggle(r1, rules.SwitchStyle == MusicSwitchStyle.Immediately ? "Switch: right away" : "Switch: at next song", 260,
            rules.SwitchStyle == MusicSwitchStyle.Immediately,
            () => rules.SwitchStyle = rules.SwitchStyle == MusicSwitchStyle.Immediately ? MusicSwitchStyle.AtNextTrack : MusicSwitchStyle.Immediately);
        Toggle(r1, "Silence on breaks", 220, rules.PauseMusicOnBreak, () => rules.PauseMusicOnBreak = !rules.PauseMusicOnBreak);
        Toggle(r1, "Chime", 120, rules.PhaseChime, () => rules.PhaseChime = !rules.PhaseChime);

        var r2 = LofiUI.FlowRow(Content, "Rules2", 48);
        var player = MusicPlayer.Instance;
        LofiUI.FlowButton(r2, "Focus: " + Name(player, rules.FocusPlaylistId), 400, 44, () => { rules.FocusPlaylistId = NextList(player, rules.FocusPlaylistId); Rebuild(); }, 19);
        LofiUI.FlowButton(r2, "Break: " + Name(player, rules.BreakPlaylistId), 400, 44, () => { rules.BreakPlaylistId = NextList(player, rules.BreakPlaylistId); Rebuild(); }, 19);

        LofiUI.Heading(Content, "Try the timer (now: " + FocusEvents.Current + ")");
        var r3 = LofiUI.FlowRow(Content, "Test", 48);
        foreach (FocusPhase phase in Enum.GetValues(typeof(FocusPhase)))
        {
            var p = phase;
            var b = LofiUI.FlowButton(r3, p == FocusPhase.Idle ? "Stop" : p.ToString(), 170, 44, () => FocusEvents.Set(p));
            LofiUI.SetActive(b, FocusEvents.Current == p);
        }
    }

    void Toggle(Transform row, string label, float width, bool on, Action flip)
    {
        var b = LofiUI.FlowButton(row, label, width, 44, () =>
        {
            flip();
            LofiAudio.MarkSettingsDirty();
            Rebuild();
        }, 19);
        LofiUI.SetActive(b, on);
    }

    static string Percent(float v) => Mathf.RoundToInt(v * 100f) + "%";

    static string Name(MusicPlayer player, string id) => player != null ? player.PlaylistName(id) : id;

    /// <summary>Cycles through the moods, then All music and Favorites.</summary>
    static string NextList(MusicPlayer player, string current)
    {
        var ids = new List<string>();
        if (player != null)
            foreach (var m in player.Library.Moods)
                if (m != null) ids.Add(MusicPlayer.MoodPrefix + m.Id);
        ids.Add(MusicPlayer.AllId);
        ids.Add(MusicPlayer.FavoritesId);
        int i = ids.IndexOf(current);
        return ids[(i + 1) % ids.Count];
    }
}
