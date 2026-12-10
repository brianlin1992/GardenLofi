using System;
using System.Collections.Generic;

public enum MusicPlayMode { ShuffleAll, InOrder, RepeatOne }
public enum MusicSwitchStyle { AtNextTrack, Immediately }

/// <summary>
/// Music and ambient settings, kept in the device settings file (SaveSetting.Music in settings.json):
/// playlists, imports and favorites are personal and tied to this PC, not to a game slot.
/// Plain data; Newtonsoft fills in the defaults for fields an old file lacks.
/// </summary>
[Serializable]
public class MusicSettings
{
    public string ActivePlaylistId = "mood:morning_dew";
    public MusicPlayMode Mode = MusicPlayMode.ShuffleAll;
    public float CrossfadeSeconds = 3f;
    public bool MusicOn = true;
    public bool ExternalMusicMode;
    /// <summary>Only play tracks whose licence allows streaming.</summary>
    public bool StreamerSafe;
    /// <summary>Favorites appear twice in each shuffle bag.</summary>
    public bool WeightFavorites;

    /// <summary>Resume where the player left off.</summary>
    public string LastTrackId;
    public float LastTrackPosition;

    public List<PlaylistData> Playlists = new List<PlaylistData>();
    public List<string> Favorites = new List<string>();
    /// <summary>"Never play this".</summary>
    public List<string> Hidden = new List<string>();
    public List<string> DisabledUserFolders = new List<string>();

    public string ActivePresetId;
    public List<PresetData> UserPresets = new List<PresetData>();
    /// <summary>The current ambient mix: only layers that are on.</summary>
    public List<AmbientLevel> Ambient = new List<AmbientLevel>();

    public TimerMusicRules TimerRules = new TimerMusicRules();
}

[Serializable]
public class PlaylistData
{
    /// <summary>A guid for user playlists.</summary>
    public string Id;
    public string Name;
    public List<string> TrackIds = new List<string>();
}

/// <summary>How the music follows the focus timer (FocusMusicDirector).</summary>
[Serializable]
public class TimerMusicRules
{
    /// <summary>Master switch: off means the timer never touches the music.</summary>
    public bool FollowTimer = true;
    public string FocusPlaylistId = "mood:no_beat";
    public string BreakPlaylistId = "mood:afternoon_sun";
    public MusicSwitchStyle SwitchStyle = MusicSwitchStyle.AtNextTrack;
    public bool PauseMusicOnBreak;
    public bool PhaseChime = true;
}

/// <summary>Game progress for music, per save slot (SaveData.Music).</summary>
[Serializable]
public class MusicProgress
{
    public List<string> UnlockedIds = new List<string>();
}
