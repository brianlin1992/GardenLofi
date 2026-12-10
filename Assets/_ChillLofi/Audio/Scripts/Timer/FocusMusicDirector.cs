using System.Collections;
using UnityEngine;

/// <summary>
/// Makes the music follow the focus timer (FocusEvents), using MusicSettings.TimerRules:
/// a focus playlist and a break playlist, switched at the next track or right away, optional silence on
/// breaks, and a soft chime on the UI group at each phase change with the music dipped 6 dB for 1.5 s.
/// With FollowTimer off the timer never touches the music. Back to Idle restores the playlist from before.
/// </summary>
public class FocusMusicDirector : MonoBehaviour
{
    public const float ChimeDuckDb = -6f;
    public const float ChimeDuckSeconds = 1.5f;

    LofiMusicLibrary library;
    AudioSource ui;
    string playlistBeforeTimer;
    bool pausedByBreak;
    Coroutine duck;

    public void Init(LofiMusicLibrary lib, AudioSource uiSource)
    {
        library = lib;
        ui = uiSource;
        FocusEvents.PhaseChanged += OnPhase;
    }

    void OnDestroy()
    {
        FocusEvents.PhaseChanged -= OnPhase;
        if (duck != null) AudioVolumes.MusicDuckDb = 0f;
    }

    void OnPhase(FocusPhase from, FocusPhase to)
    {
        var rules = SaveSetting.Current?.Music?.TimerRules;
        var player = MusicPlayer.Instance;
        if (rules == null || !rules.FollowTimer || player == null) return;

        if (rules.PhaseChime && to != FocusPhase.Idle) Chime();

        bool now = rules.SwitchStyle == MusicSwitchStyle.Immediately;
        switch (to)
        {
            case FocusPhase.Focus:
                if (from == FocusPhase.Idle) playlistBeforeTimer = player.PlaylistId;
                if (pausedByBreak) { pausedByBreak = false; player.Play(); }
                Switch(player, rules.FocusPlaylistId, now);
                break;
            case FocusPhase.ShortBreak:
            case FocusPhase.LongBreak:
                if (from == FocusPhase.Idle) playlistBeforeTimer = player.PlaylistId;
                if (rules.PauseMusicOnBreak)
                {
                    if (player.IsPlaying) { pausedByBreak = true; player.Pause(1.5f); }
                }
                else Switch(player, rules.BreakPlaylistId, now);
                break;
            case FocusPhase.Idle:
                if (pausedByBreak) { pausedByBreak = false; player.Play(); }
                if (!string.IsNullOrEmpty(playlistBeforeTimer)) Switch(player, playlistBeforeTimer, false);
                playlistBeforeTimer = null;
                break;
        }
    }

    static void Switch(MusicPlayer player, string playlistId, bool now)
    {
        if (string.IsNullOrEmpty(playlistId) || playlistId == player.PlaylistId) return;
        player.SetPlaylist(playlistId, now && player.IsPlaying);
    }

    void Chime()
    {
        if (library == null || library.PhaseChime == null || ui == null) return;
        ui.PlayOneShot(library.PhaseChime);
        if (duck != null) StopCoroutine(duck);
        duck = StartCoroutine(Duck());
    }

    IEnumerator Duck()
    {
        AudioVolumes.MusicDuckDb = ChimeDuckDb;
        yield return new WaitForSecondsRealtime(ChimeDuckSeconds);
        AudioVolumes.MusicDuckDb = 0f;
        duck = null;
    }
}
