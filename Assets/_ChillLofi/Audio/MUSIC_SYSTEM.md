# Lofi music system: design and build spec

The Garden's music player, ambient sound mixer and presets: the design, and how it is built.
Written 2026-12-10, built the same day. Unity 6000.3.22f1, Windows standalone, Mono.

Everything new is in `Assets/_ChillLofi/Audio/`. **Section 18 says what is built, what differs from this plan, and what is still open.** Section 19 explains how to run it with the demo audio.

---

## 0. Goals and rules

**Goals (from what players of similar games praise and complain about)**
1. Plenty of music that doesn't all sound the same, and room to add more (free track packs, imports).
2. Real playlists, shuffle without repeats, favorites and "never play this".
3. An ambient sound mixer that works with the music off.
4. One-click presets (music + ambient + weather + time of day).
5. Music that follows the focus timer, if the player wants.
6. Volume and settings available on the very first frame, before any intro.
7. Almost no CPU or memory cost. The game runs for hours next to other work.

**Rules**
- Keep the existing `AudioControl` (ltLibs) for one-shot SFX, UI sounds and voice. The new system owns **music and ambient sound only**. `AudioControl` plays one BGM AudioSource with no crossfade, no queue and no mixer, so it isn't a good base for this.
- All new audio goes through one AudioMixer (`LofiAudioMixer`). Route `AudioControl`'s groups into it too (section 3), so a single Master slider affects everything.
- No work in `Update()` for audio logic. Use coroutines that tick every 0.25 s, or events. The Garden drops to 10 fps when unfocused (`GardenPerformance.BackgroundFps`), so audio logic must not depend on frame rate.
- Use unscaled time everywhere (`Time.unscaledDeltaTime`, `WaitForSecondsRealtime`).
- `Application.runInBackground` is already on in Player Settings (`runInBackground: 1`). Keep it on.
- Test through the Unity MCP only (see `Garden/GARDEN_SYSTEM.md`, section 1).

---

## 1. Folder layout

```
Assets/_ChillLofi/Audio/
  MUSIC_SYSTEM.md                (this file)
  Mixer/LofiAudioMixer.mixer     built by menu ChillLofi/Audio/Build Audio Mixer
  Resources/LofiMusicLibrary.asset  the one library the game loads (Resources.Load)
  Data/                          ScriptableObject assets, made by the library builder
    Tracks/Track_<id>.asset
    Moods/Mood_<id>.asset
    Ambient/Amb_<id>.asset
    Presets/Preset_<id>.asset
  Music/<moodId>/*.ogg|wav       source files for real tracks (empty for now)
  Ambient/Loops/<id>.wav         seamless ambient loops (empty for now)
  Ambient/OneShots/<id>_*.wav    one-shots for layer <id>: bird calls, chimes, thunder
  SFX/chime*.wav                 the focus timer chime (none yet)
  Scripts/
    Data/      LofiTrack, LofiMood, LofiAmbientLayer, LofiPreset (+ PresetData, AmbientLevel), LofiMusicLibrary
    Core/      LofiAudio (starts everything, saves settings), MusicPlayer, MusicDeck (+ LofiTrackRef),
               MusicQueue, AmbientMixer, AmbientLayerPlayer, AudioVolumes, PresetService (+ ILofiEnvironment),
               UserMusicLibrary, MusicBeat, MusicUnlocks
    Timer/     FocusPhase (+ FocusEvents), FocusMusicDirector
    Save/      MusicSettings (+ PlaylistData, TimerMusicRules, MusicProgress, MusicPlayMode, MusicSwitchStyle)
    UI/        LofiUI (uGUI helpers), NowPlayingWidget, UIMusicPlayerDialog, UIAudioSettingsDialog
  Editor/
    LofiAudioImportRules.cs      AssetPostprocessor that sets import settings by folder
    LofiMixerBuilder.cs          menu: build the mixer (internal Unity API, by reflection)
    LofiLibraryBuilder.cs        menus: apply import rules; scan the folders, create or refresh the SO assets
    LofiMusicDialogBuilder.cs    menu: build the two UIMan dialog prefabs
```

Demo audio lives outside this folder, in `Assets/_ChillLofi/Resources/BGM` and `/Ambience` (section 19).

---

## 2. Audio import settings (enforced by `LofiAudioImportRules`)

An `AssetPostprocessor.OnPreprocessAudio` sets these by folder, so nobody has to remember them.

| Folder | Load type | Format | Preload audio data | Load in background | Why |
|---|---|---|---|---|---|
| `Music/` | **Streaming** | Vorbis, quality 0.6–0.7 | **Off** | On | A 3-minute song decoded in memory is about 30 MB; streaming keeps roughly 200 KB per playing track |
| `Ambient/Loops/` | Compressed In Memory | Vorbis 0.5 | On | On | Several play at once and loop forever; small and cheap to decode |
| `Ambient/OneShots/`, `SFX/` | Decompress On Load | ADPCM or PCM | On | Off | Short and played instantly |
| Demo: `_ChillLofi/Resources/BGM` | as `Music/` (files named `*sfx_rain*` as ambient loops) | | | | |
| Demo: `_ChillLofi/Resources/Ambience` | as `Ambient/Loops/` | | | | |

**Source files:**
- Deliver **WAV** (or OGG) masters, never MP3, for anything that loops. MP3 adds silence at the start and end, so loops click. Unity re-encodes to Vorbis, which loops seamlessly.
- **Loudness:** normalize every track to about **−16 LUFS integrated**, with peaks below −1 dBTP. Fix outliers with `LofiTrack.GainDb` rather than re-exporting.
- **Length:** tracks 2–4 minutes. Ambient loops 30–90 s, cut at zero crossings with no fade, so the loop point is inaudible.

---

## 3. AudioMixer layout (`LofiAudioMixer.mixer`)

```
Master                       exposed: VolMaster
├── Music                    exposed: VolMusic       (player's music slider)
│   ├── DeckA                exposed: DeckA          (crossfade, set by code)
│   └── DeckB                exposed: DeckB
├── Ambient                  exposed: VolAmbient
├── Voice                    exposed: VolVoice       (AudioControl "Voice", "VoiceBG")
├── SFX                      exposed: VolSFX         (AudioControl "SFX", "SFXUnique", ...)
└── UI                       exposed: VolUI          (timer chimes, clicks)
```

- Set mixer **Update Mode = Unscaled Time**.
- Point `AudioControl`'s existing `AudioGroup.MixerGroup` fields at the Voice and SFX groups. Leave AudioControl's own "BGM" group unused in the Garden scene.
- **Ducking (optional, phase 2):** add a *Duck Volume* effect on Music, side-chained from Voice, so music drops about 6 dB while she speaks.
- **Slider to decibels.** Sliders are 0–1. Never write the linear value into the mixer:

```csharp
public static float ToDb(float linear) => linear <= 0.0001f ? -80f : Mathf.Log10(linear) * 20f;
```

`AudioVolumes.cs` owns every `mixer.SetFloat` call. It reads `SaveSetting.Current` on startup and when a slider changes.

**Change to `SaveSetting`** (device settings file `settings.json`):
- Add `volumeMaster = 1f`, `volumeAmbient = 0.8f`, `volumeUI = 0.8f` with defaults. Old files simply lack them (Newtonsoft keeps the defaults).
- `volumeMusic`, `volumeSFX` and `volumeVoice` stay where they are.
- In `UpdateToGame()`, also call `AudioVolumes.ApplyAll(this)`. Keep AudioControl's per-source volumes at 1 so the mixer is the only volume control.

---

## 4. Data model (ScriptableObjects)

### `LofiTrack`
```csharp
[CreateAssetMenu(menuName = "ChillLofi/Audio/Track")]
public class LofiTrack : ScriptableObject
{
    public string Id;                 // stable, never renamed: "morning_dew_01"
    public string Title;
    public string Artist;
    public AudioClip Clip;            // Streaming + Preload off, so referencing it costs nothing until played
    public string[] MoodIds;          // a track can sit in several moods
    [Range(0, 1)] public float Energy = 0.5f; // 0 = sleepy, 1 = upbeat; used for focus/break picking
    public bool HasBeat = true;       // false = "No Beat" deep-focus tracks
    public float Bpm = 80;            // drives garden sway without audio analysis (section 10)
    public float GainDb;              // loudness correction, -6..+6
    public bool StreamerSafe = true;  // licence allows streaming / YouTube
    public string UnlockId;           // empty = unlocked from the start; else an unlock key (section 11)
    [TextArea] public string LicenseNote; // where it came from, licence terms; never shown in game
}
```

### `LofiMood`
```csharp
public class LofiMood : ScriptableObject
{
    public string Id;                 // "morning_dew"
    public string DisplayName;        // localized key if LocalizeManager is used
    public Sprite Icon;
    public Color Tint;
    public string SuggestedAmbientPresetId; // optional, e.g. "rainy_greenhouse" suggests rain
}
```

Starting moods: `morning_dew` (bright), `afternoon_sun` (warm, upbeat), `rainy_greenhouse` (soft), `night_garden` (very calm), `no_beat` (ambient, deep focus).

### `LofiAmbientLayer`
```csharp
public class LofiAmbientLayer : ScriptableObject
{
    public string Id;                 // "rain", "wind", "birds", "insects", "stream", "chimes", "thunder", "fans", "cafe"
    public string DisplayName;
    public Sprite Icon;
    public AudioClip Loop;            // optional bed
    public AudioClip[] OneShots;      // optional random details on top
    public Vector2 OneShotInterval = new(8, 30); // seconds between details
    public Vector2 OneShotVolume = new(0.4f, 0.9f);
    public float StereoSpread = 0.6f; // random pan range for one-shots
    [Range(0, 1)] public float DefaultVolume = 0.5f;
    public string UnlockId;
}
```

### `LofiPreset` (built-in) and `PresetData` (saved; same fields)
```csharp
[Serializable]
public class PresetData
{
    public string Id;
    public string Name;
    public string PlaylistId;            // or a mood id: "mood:rainy_greenhouse"
    public bool MusicOn = true;
    public List<AmbientLevel> Ambient = new(); // only the layers that are on
    public string Weather;               // "clear" | "rain" | "snow"... passed to the garden
    public string TimeOfDay;             // "auto" | "morning" | "day" | "evening" | "night"
}
[Serializable] public class AmbientLevel { public string LayerId; public float Volume; }

public class LofiPreset : ScriptableObject { public PresetData Data; public Sprite Icon; }
```

Built-in presets: *Morning Study*, *Rainy Greenhouse*, *Exam Mode* (no-beat music, soft rain, no visitors' chatter), *Night Garden*, *Nature Only* (music off, birds and stream), *Café Corner*.

### `LofiMusicLibrary`
One asset, in `Resources/` or referenced by a scene object, listing every track, mood, ambient layer and built-in preset, with lookups by id. `LofiLibraryBuilder` refreshes it.

---

## 5. Playlists, queue and shuffle

### Sources a playlist can hold
- Built-in track ids: `"morning_dew_01"`
- Imported tracks: `"user:<hash>"` (section 7)
- Every playlist is a list of ids. **Mood playlists** are built automatically (`"mood:<moodId>"`) and can't be edited.
- `"all"` means every unlocked track.

```csharp
[Serializable]
public class PlaylistData
{
    public string Id;            // guid for user playlists
    public string Name;
    public List<string> TrackIds = new();
}
```

### `MusicQueue` (plain C#, no MonoBehaviour, so it's easy to test)
- **Shuffle bag:** shuffle the playlist (Fisher–Yates), play it through, then reshuffle. After a reshuffle, the first new track must not be one of the last `min(3, count/2)` played. This removes the "same song again" complaint.
- **Skip-forever:** ids in `MusicSettings.Hidden` are never added to a bag.
- **Favorites:** optionally weight them (appear twice per bag). Off by default.
- **Modes:** `ShuffleAll`, `InOrder`, `RepeatOne`.
- **History:** keep the last 50 played ids, so "Previous" works after a shuffle.
- Locked tracks and imports whose file is missing are skipped silently.

```csharp
public sealed class MusicQueue
{
    readonly List<string> bag = new();
    readonly LinkedList<string> history = new();
    readonly System.Random rng = new();
    IReadOnlyList<string> source;
    Func<string, bool> isPlayable;      // unlocked, not hidden, file exists
    public MusicPlayMode Mode = MusicPlayMode.ShuffleAll;

    public void SetSource(IReadOnlyList<string> ids, Func<string, bool> playable) { source = ids; isPlayable = playable; bag.Clear(); }

    public string Next()
    {
        if (Mode == MusicPlayMode.RepeatOne && history.Count > 0) return history.Last.Value;
        if (bag.Count == 0) Refill();
        if (bag.Count == 0) return null;          // nothing playable
        string id = bag[0]; bag.RemoveAt(0);
        history.AddLast(id); if (history.Count > 50) history.RemoveFirst();
        return id;
    }

    void Refill()
    {
        foreach (var id in source) if (isPlayable(id)) bag.Add(id);
        if (Mode == MusicPlayMode.InOrder) return;
        for (int i = bag.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (bag[i], bag[j]) = (bag[j], bag[i]); }
        // keep the most recent tracks out of the first slots
        int guard = Mathf.Min(3, bag.Count / 2);
        var recent = history.Reverse().Take(guard).ToHashSet();
        for (int i = 0; i < guard && i < bag.Count; i++)
            if (recent.Contains(bag[i]))
            {
                int swap = bag.FindIndex(guard, x => !recent.Contains(x));
                if (swap >= 0) (bag[i], bag[swap]) = (bag[swap], bag[i]);
            }
    }
}
```

---

## 6. `MusicPlayer` and `MusicDeck`: playback and crossfade

### Structure
- `MusicPlayer` (one per scene, on an `Audio` GameObject) owns two `MusicDeck`s: A and B.
- Each `MusicDeck` wraps one AudioSource routed to mixer group DeckA or DeckB, with `playOnAwake = false`, `loop = false`, `spatialBlend = 0`, `priority = 0`.
- The **active** deck plays the current track. To change track, load the next clip on the **idle** deck, start it, and crossfade.

### Public API
```csharp
public class MusicPlayer : MonoBehaviour
{
    public static MusicPlayer Instance { get; private set; }

    public LofiTrackRef Current { get; }        // built-in or imported track info
    public bool IsPlaying { get; }
    public float Position { get; }              // seconds into the current track
    public float Length { get; }

    public event Action<LofiTrackRef> OnTrackStarted;
    public event Action<bool> OnPlayStateChanged;
    public event Action<string> OnPlaylistChanged;

    public void Play();                         // resume, or start the queue
    public void Pause(float fade = 0.5f);
    public void TogglePlay();
    public void Next(float fade = -1);          // -1 = use the setting's crossfade time
    public void Previous();                     // restart if > 3 s in, else previous track in history
    public void Seek(float seconds);
    public void SetPlaylist(string playlistId, bool startNow = true);
    public void PlayTrack(string trackId);      // jump to a track; the queue continues after it
    public void SetMode(MusicPlayMode mode);
    public void SetExternalMusicMode(bool on);  // section 9
}
```

### Crossfade
- **Default length:** 3 s; the setting allows 0–8 s.
- A coroutine ticks every 0.25 s (unscaled). When `remaining <= crossfade + 0.5` on the active deck, it prepares the next track on the idle deck and starts the fade.
- Fade with an **equal-power curve**, so the volume doesn't dip in the middle: `a = cos(t·π/2)`, `b = sin(t·π/2)`. Write it to the deck's AudioSource `volume` each frame of the fade coroutine.
- At 10 fps (window unfocused) a 3 s fade still gets 30 steps, which should sound smooth. **Check this by ear in a build.** If it zippers, switch the fade to two mixer snapshots (`DeckA_On`, `DeckB_On`) with `TransitionTo(seconds)`.
- Apply `GainDb` per track: `deck.source.volume = fade * DbToLinear(track.GainDb)`.
- Short or missing clip: if `clip.length < crossfade * 2`, use a 0.5 s fade.

### Streaming clips
- Clips with Load Type Streaming load when played. Call `clip.LoadAudioData()` on the idle deck about 10 s before the fade, then `UnloadAudioData()` on the old clip after the fade.
- **Imported tracks:** destroy the old `AudioClip` with `Destroy(clip)` once it's no longer on either deck.

### Audio device changes (headphones unplugged, Bluetooth switch)
- Unity resets audio on `AudioSettings.OnAudioConfigurationChanged(bool deviceWasChanged)`, and AudioSources stop.
- **Handle it:** remember the track id and position, wait one frame, then restart the active deck at that position and re-apply all mixer volumes. Do the same for ambient layers.

### Pause on focus loss?
**No.** This is a background app. Music keeps playing when the window is unfocused or minimized.

---

## 7. Imported music (`UserMusicLibrary`)

Unity has no native file picker at runtime, so use a **managed music folder**. It's simpler than a file-dialog plugin and it gives players folders for free.

- **Folder:** `Documents/GardenLofi/Music/`, created on first launch.
  - Use `Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)`, so players can find it easily (not `persistentDataPath`, which is hidden in AppData).
- **Each subfolder is a "folder"** the player can switch on or off. Files directly in `Music/` go into an "Unsorted" folder.
- **Supported formats:** `.mp3`, `.ogg`, `.wav` (also `.aiff`). FLAC and M4A aren't supported by Unity: show "x files skipped (unsupported format)".
- **Buttons in the UI:**
  - **Open music folder**: `Application.OpenURL("file:///" + path)`.
  - **Rescan**: scan again. Also rescan on startup and when the dialog opens.
- **Optional:** a `FileSystemWatcher` that sets a "changed" flag, so the dialog can show "New songs found, rescan?". Don't reload automatically, because the watcher's events arrive on another thread.
- **Id:** `"user:" + stable hash of the path relative to the Music folder` (for example the first 16 hex characters of SHA-1). Renaming the file changes the id, which is acceptable.
- **Title:** the file name without extension, with `_` and `-` turned into spaces. Reading ID3 tags is a later nice-to-have (no library for now).

### Loading a clip
```csharp
IEnumerator LoadUserClip(string fullPath, Action<AudioClip> done)
{
    var type = Path.GetExtension(fullPath).ToLowerInvariant() switch
    {
        ".mp3" => AudioType.MPEG, ".ogg" => AudioType.OGGVORBIS, ".wav" => AudioType.WAV,
        ".aif" or ".aiff" => AudioType.AIFF, _ => AudioType.UNKNOWN
    };
    var uri = new Uri(fullPath).AbsoluteUri;   // handles spaces and non-ASCII names
    using var req = UnityWebRequestMultimedia.GetAudioClip(uri, type);
    var dh = (DownloadHandlerAudioClip)req.downloadHandler;
    dh.streamAudio = true;     // don't decode the whole file into memory
    dh.compressed = true;      // keep it compressed if it must be held
    yield return req.SendWebRequest();
    if (req.result != UnityWebRequest.Result.Success) { done(null); yield break; }
    var clip = DownloadHandlerAudioClip.GetContent(req);
    clip.name = Path.GetFileNameWithoutExtension(fullPath);
    done(clip);
}
```
- Load **only the current and the next track**, never the whole library.
- If a file fails to load, mark it `broken` for this session, skip it, and show a small toast once.
- **Check:** confirm in a build that `streamAudio` with `file://` gives a correct `clip.length` for MP3. If the length is 0, wait until `clip.loadState == Loaded` before scheduling the crossfade, or fall back to `streamAudio = false` with `compressed = true`.

---

## 8. Ambient mixer (`AmbientMixer`, `AmbientLayerPlayer`)

- **One `AmbientLayerPlayer` per layer that is switched on.** It holds:
  - an AudioSource for the loop, routed to the Ambient group, `loop = true`;
  - a small pool of 2 AudioSources for one-shots.
- **Turning a layer on or off** fades over 1.5 s. Volume 0 means the layer is off: stop the source and unload the loop's data.
- **One-shots:** a coroutine waits `Random.Range(interval)`, picks a clip (never the same twice in a row), and plays it with a random volume and `panStereo` within ±`StereoSpread`.
- **Small natural variation (optional):** every 20–60 s, ease the loop volume ±10% over 10 s. The ear then stops hearing a fixed recording.
- **Limit:** at most 6 layers on at once. Each loop is Compressed In Memory, so the cost is a few MB and very little CPU.
- **Ambient keeps playing** when music is off or in external music mode.
- **Weather link:** when the garden weather is rain and the player hasn't touched the rain slider in this session, fade in the `rain` layer. If the player has set the rain slider, their choice wins. The rule is: **never override a choice the player has made.**

---

## 9. Presets and external music mode

### `PresetService`
- `Apply(PresetData p)`:
  - set the playlist, crossfading at the next track, not mid-song;
  - fade ambient layers to the preset's levels and turn off layers it doesn't list;
  - set weather and time of day on the garden (through an interface, so audio doesn't depend on garden code);
  - remember `ActivePresetId`.
- `CaptureCurrent(string name)`: create a `PresetData` from the current state. It goes into `MusicSettings.UserPresets`.
- **When the player changes any slider after applying a preset,** the UI shows the preset as "modified" (an asterisk) and offers to update or save as new.
- Built-in presets can't be deleted; user presets can be renamed and deleted.

### External music mode ("use my own music app")
- Mutes the Music group (`VolMusic` to −80 dB) and pauses the decks, so they don't stream while unheard.
- Ambient sound, timer chimes and her voice keep playing.
- Show it as a clear toggle in the music panel and on the now-playing widget ("Playing your own music").
- **No Spotify integration.** Their terms restrict it, Premium is required, and it isn't worth the work.

---

## 10. Links to the rest of the game

### Focus timer (`FocusMusicDirector`)
There's no Pomodoro timer in the code yet. Define the contract now, so the music side can be built and tested with a fake timer:

```csharp
public enum FocusPhase { Idle, Focus, ShortBreak, LongBreak }

public static class FocusEvents
{
    public static event Action<FocusPhase, FocusPhase> PhaseChanged; // (from, to)
    public static void Raise(FocusPhase from, FocusPhase to) => PhaseChanged?.Invoke(from, to);
}
```

`FocusMusicDirector` listens and applies the player's choices from `MusicSettings.TimerRules`:

| Setting | Default | Effect |
|---|---|---|
| `FollowTimer` | on | Master switch for everything below |
| `FocusPlaylistId` | `"mood:no_beat"` or the player's choice | Playlist while focusing |
| `BreakPlaylistId` | `"mood:afternoon_sun"` | Playlist on a break |
| `SwitchStyle` | `AtNextTrack` | `AtNextTrack` (gentle) or `Immediately` (3 s crossfade) |
| `PauseMusicOnBreak` | off | For people who want silence during breaks |
| `PhaseChime` | on | Soft chime on the UI group at each phase change; music dips 6 dB for 1.5 s |

`FollowTimer` off means the timer never touches the music.

### Companion reactions
- `MusicPlayer.OnTrackStarted` is the only hook. The companion system decides whether to react, so audio doesn't depend on it.
- **Suggested rule:** only during breaks or idle, at most once every 30 minutes, and only for tracks marked as her favorites (a list on her side, not on `LofiTrack`).

### Garden reacting to music (`MusicBeat`)
- **No spectrum analysis.** Built-in tracks have a `Bpm`, so `MusicBeat.Phase` (0–1 per beat) is computed from `AudioSource.time × Bpm / 60`. This costs nothing.
- Leaves sway and fireflies pulse in time, read through a single global shader value (`Shader.SetGlobalFloat("_LofiBeat", …)`) set at most 15 times per second.
- **Imported tracks have no BPM:** use a gentle fixed 75 BPM sway, or none.
- **Turned off** when `GardenPerformance` is at `BackgroundFps`, and when the player picks a low-power option.
- **Watch out for the billboard baker:** baked items are static pictures, so beat-driven sway applies only to things drawn live (particles, fireflies, shader-based foliage on non-baked objects). Don't move transforms to the beat, because that would drop items out of their billboards (see `GARDEN_SYSTEM.md`, section 5).

---

## 11. Unlocking tracks and layers

- `LofiTrack.UnlockId` / `LofiAmbientLayer.UnlockId`: empty means available from the start.
- **Unlocked ids are saved per save slot** in `SaveData` (new `Music` section, below), because unlocks are game progress.
- **Ways to unlock:** a story chapter, a completed flower set, total focus hours. The unlocking system calls `MusicUnlocks.Unlock(id)`, which raises an event, so the UI can show "New track: *Morning Dew II*" and add it to its mood playlists.
- **Start with enough:** about 15 tracks and 4–5 ambient layers unlocked from the start, so nobody is stuck with a few songs. Unlocks are a bonus, not a wall.

---

## 12. What is saved where

### Device settings: `SaveSetting` (`settings.json`)
Volumes (section 3) plus a new `MusicSettings Music = new()` field. Playlists, imports and favorites are personal and tied to this PC, not to a game slot.

```csharp
[Serializable]
public class MusicSettings
{
    public string ActivePlaylistId = "mood:morning_dew";
    public MusicPlayMode Mode = MusicPlayMode.ShuffleAll;
    public float CrossfadeSeconds = 3f;
    public bool MusicOn = true;
    public bool ExternalMusicMode;
    public bool StreamerSafe;               // filter tracks without StreamerSafe

    public string LastTrackId;              // resume where the player left off
    public float LastTrackPosition;

    public List<PlaylistData> Playlists = new();
    public List<string> Favorites = new();
    public List<string> Hidden = new();     // "never play"
    public List<string> DisabledUserFolders = new();

    public string ActivePresetId;
    public List<PresetData> UserPresets = new();
    public List<AmbientLevel> Ambient = new();   // current mix

    public TimerMusicRules TimerRules = new();
}
```

- **When to save:** mark settings dirty on any change and write at most once every 10 s, plus on quit. Also save `LastTrackPosition` every 30 s while playing, so a crash resumes close to where it stopped.
- Saving goes through `SaveLoad.SaveGameSetting()`. Note that it calls `RefreshCurrent()`, which reads volumes back from `AudioControl`. Once the mixer owns volume, make `RefreshCurrent()` stop overwriting the music volume from AudioControl's BGM source.

### Game progress: `SaveData` (per slot)
```csharp
[Serializable]
public class MusicProgress
{
    public List<string> UnlockedIds = new();
}
// in SaveData: public MusicProgress Music = new();
```

---

## 13. User interface

The project uses UIMan. Make the panel a UIMan dialog like `UIGardenTimersDialog`, built by an editor menu like `GardenDialogBuilder`.

### Now-playing widget (always on screen, small, bottom corner of the HUD)
- Title and artist, play/pause, next, a heart (favorite), and a button that opens the full panel.
- A thin progress line. Update it 4 times per second, not every frame, and put it on its own canvas (see the HUD note in `GARDEN_SYSTEM.md`, section 8).
- In external music mode it shows "Playing your own music" and an ambient button.

### Music panel (`UIMusicPlayerDialog`), three tabs
1. **Music:** mood tiles, then playlists, then the track list of the selected one. Each row: title, artist, heart, "never play", and a lock icon with the unlock hint if locked. Buttons: shuffle mode, crossfade length, "Streamer-safe", "Use my own music app".
2. **Ambient:** one slider per layer with an icon; layers that are on are highlighted. A "Mute all" button.
3. **Presets:** built-in and user presets as cards. Buttons: Save current, rename, delete.

**Imported music** has its own section on the Music tab: folders with on/off toggles, **Open music folder** and **Rescan**.

### Settings
- Volume sliders (Master, Music, Ambient, Voice, SFX, UI) live in the main settings screen.
- **The settings screen and volume must be reachable from the first frame**, including during any intro or splash.
- **Keyboard media keys** (play/pause, next, previous) through the Input System. These only work while the window is focused; global media keys would need a native hook and are out of scope.

---

## 14. Performance budget

| Item | Budget |
|---|---|
| CPU for the whole audio system | under 0.3 ms per frame on the Intel HD 620 test PC |
| Music in memory | about 2 streaming tracks at once |
| Ambient in memory | under 10 MB with 6 layers on |
| Main-thread work | coroutines at 4 Hz; no `Update()`; no `GetSpectrumData` |
| Garbage | none per frame. Cache strings for the UI, and update the progress text only when the displayed second changes |

Measure with the Profiler's Audio module in a build. DSP CPU should stay under 2%.

---

## 15. Build order and when each step is done

### Step 1: Mixer, volumes and the music player
- `LofiAudioMixer`, `AudioVolumes`, `LofiTrack`, `LofiMood`, `LofiMusicLibrary`, `MusicDeck`, `MusicQueue`, `MusicPlayer`, import rules, library builder menu.
- Test content: 6 placeholder tracks in 2 moods.

**Done when:**
- Play, pause, next and previous work.
- Tracks crossfade with no gap or click.
- Shuffle never repeats a track within a bag, and never right after a reshuffle.
- Volume sliders change the sound in dB, and 0 is silent.
- Unplugging headphones resumes playback on the new device.
- Music keeps playing at 10 fps when the window is unfocused, in a build.

### Step 2: Ambient mixer
- `LofiAmbientLayer`, `AmbientLayerPlayer`, `AmbientMixer`, 4–5 layers.

**Done when:** layers fade in and out, one-shots play at random intervals, ambient works with music off, and 6 layers stay within budget.

### Step 3: Saving and resuming
- `MusicSettings` in `SaveSetting`, new volume fields, resuming the last track and position.

**Done when:** quitting and relaunching resumes the same playlist, track (within 30 s) and ambient mix, and an old `settings.json` without these fields loads with defaults.

### Step 4: Presets, focus timer link, external music mode
- `PresetService`, built-in presets, `FocusEvents`, `FocusMusicDirector`, external mode.

**Done when:**
- Applying a preset changes music (at the next track) and ambient together.
- User presets save and load.
- A fake timer raising phase events switches playlists according to the rules, and does nothing when `FollowTimer` is off.

### Step 5: Imported music
- `UserMusicLibrary`, the managed folder, folder toggles, rescan.

**Done when:**
- MP3, OGG and WAV files in the folder appear and play.
- Subfolders toggle on and off.
- A broken or unsupported file is skipped with a single toast.
- Memory stays flat after 20 imported tracks have played.

### Step 6: User interface
- Now-playing widget, music panel (3 tabs), settings sliders, media keys.

### Step 7: Extras
- Unlocks (`MusicProgress`), `MusicBeat` with the shader global, companion hook, streamer-safe filter, side-chain ducking.

---

## 16. Testing (Unity MCP only)

- **`MusicQueue` is plain C#.** Test it from a `Unity_RunCommand` script, for example: run 1,000 `Next()` calls on a 10-track playlist and assert no track repeats within a bag, and no track from the last 3 starts a new bag.
- **Playback:** enter Play Mode, then call `MusicPlayer.Instance.Next()` from `Unity_RunCommand` and read `Current` and `Position`. Check `Unity_GetConsoleLogs` for errors.
- **Crossfade:** log both deck volumes from an `EditorApplication.update` callback during a fade (statics don't survive between commands, callbacks do), then confirm A + B power stays about constant.
- **Builds:** add a launch flag in the style of `-gardenScreenshot`, for example `-musicCheck`, that logs `[Music] track, position, deck volumes, loaded clips, memory` every 10 s to `Player.log`. Run it with the window unfocused, to check playback at 10 fps.
- **Listen by ear** for clicks at loop points, at crossfades, and when ambient layers fade at 10 fps.

---

## 17. Content checklist (for the music side of production)

- [ ] 30–40 tracks at launch (about 2–3 hours), spread across the 5 moods, with real variety in instruments and tempo
- [ ] At least 6 "no beat" tracks for deep focus
- [ ] 8–9 ambient layers: rain, wind, birds, insects/cicadas, stream, wind chimes, distant thunder, greenhouse fans, café murmur
- [ ] Timer chimes: focus start, break start, session done (soft; under 1.5 s)
- [ ] Every track: WAV master, about −16 LUFS, BPM noted, licence written in `LicenseNote`, streamer-safe flag checked
- [ ] Plan the first free track pack for about a month after launch
- [ ] Soundtrack DLC later (needs the licence to allow selling it separately)

---

## 18. Build status (2026-12-10)

All seven build steps have code. Tested in the editor through the Unity MCP; **not yet tested in a Windows build**.

### What was checked, and the result
| Check | Result |
|---|---|
| `MusicQueue`, 20 runs × 1,000 `Next()` on 10 tracks | 0 repeats within a bag, 0 recent tracks at the start of a new bag, 0 same-song-twice |
| Favorites ×2, 50 runs × 1,200 | each favorite exactly twice per bag, never twice in a row |
| Hidden tracks, `Previous`, `InOrder`, `RepeatOne`, empty playlist | all as specified (`Next` on an empty list returns null and the player pauses with a toast) |
| Crossfade, recorded every frame | equal power: A² + B² stayed at 1.000 over 201 frames of a 3 s fade |
| Preset *Rainy Greenhouse* | the playlist changed at the next song (the current one kept playing); rain and rain-on-glass faded in; changing a slider marks it modified (*) |
| Focus timer through `FocusEvents` | Focus → No Beat, break → Afternoon Sun, Idle → the playlist from before; nothing changes with `FollowTimer` off |
| External music mode | `VolMusic` −80 dB, decks paused, ambient kept playing; off again resumes at the slider's level |
| Volumes | slider 0 → −80 dB, 0.5 → −6 dB, 0.7 → −3.1 dB |
| Audio device reset (`AudioSettings.Reset`) | music resumed at the remembered position, all ambient loops restarted |
| Save and resume | `settings.json` got the new volume fields and `Music`; the next Play Mode resumed the same song at 18.7 s (saved at 16.8 s), the same playlist and the 3 ambient layers |
| UI | widget, music panel (Music and Presets tabs) and sound settings were checked in screenshots; the Ambient tab was not opened on screen |

### Not tested yet
- **A build:** music at 10 fps with the window unfocused, the `-musicCheck` log, clicks at crossfades by ear, CPU and memory against section 14.
- **Imported music:** the folder `Documents/GardenLofi/Music` is created and scanned (0 songs), but no MP3/OGG/WAV file has been played from it. That includes the `streamAudio` + MP3 `clip.length` question in section 7.
- Unplugging real headphones (only the simulated reset above was tested).

### Where the build differs from the plan above
- **Startup:** no scene object. `LofiAudio` creates a `LofiAudio` GameObject (DontDestroyOnLoad) after a scene listed in `LofiMusicLibrary.AutoStartScenes` (`Garden`) loads, and removes it when another scene loads. So the Garden scene file wasn't changed. Other scenes can call `LofiAudio.Ensure()`.
- **The library** is at `Audio/Resources/LofiMusicLibrary.asset` and references the mixer, so there's nothing to wire in the scene.
- **The enum is `MusicPlayMode`**, not `PlayMode`, which clashes with `UnityEngine.PlayMode`.
- **Panels are UIMan dialogs**, built by the menu `ChillLofi/Audio/Build Music Dialogs` into `A1UIMan/Resources/Dialogs`:
  - `UIMusicPlayerDialog`: tabs Music, Ambient and Presets, as in section 13. The prefab holds the frame (panel, title, close button, tabs, scroll list); rows are built in code. Open it with `UIMan.Instance.ShowDialog<UIMusicPlayerDialog>(tab)`.
  - `UIAudioSettingsDialog`: the six volume sliders and the focus timer rules, with buttons to try the timer phases. The game has no main settings screen yet, so the sliders live here.
- **Now-playing widget:** `NowPlayingWidget.Create` is called from `GardenHUD.Build`, under the mystery box (380 × 132, its own canvas). Its "Vol" button opens the sound settings and "♫ Music" opens the music panel. `GardenHUD` also shows `MusicPlayer.OnToast` messages.
- **Extras:** a "Favorites ×2" toggle (`MusicSettings.WeightFavorites`). Back to Idle restores the playlist that was on before the timer started.
- **`SaveSetting`:** `UpdateToGame()` calls `AudioVolumes.ApplyAll`. AudioControl's Voice and SFX sources are set to 1 and routed into the mixer only when an `AudioControl` exists in the scene; the Garden has none. Without the mixer route (RoomEditor), the old per-source volumes still apply. `RefreshCurrent()` skips reading AudioControl once the mixer is routed.
- **Positive `GainDb` is capped:** `AudioSource.volume` can't go above 1, so a + gain only shows once the fade is below 1/gain. Use negative corrections, or turn the master down.

### Still open
- **Keyboard media keys** (section 13): the Input System has no media-key controls, so these would need a native hook. Not done.
- **Side-chain ducking under her voice** (section 3, phase 2). Not done.
- **Timer chime:** no clip yet. Put `chime*.wav` in `Audio/SFX/` and rebuild the library; the duck and the rule already work.
- **Weather and time of day:** presets call `PresetService.Environment` (`ILofiEnvironment`), which nothing implements, because the garden has no weather or day cycle yet. `AmbientMixer.OnWeatherChanged("rain")` is ready for when it does.
- **The companion hook** is just `MusicPlayer.OnTrackStarted` (no companion system yet). `MusicBeat` writes `_LofiBeat`, but no shader reads it yet.
- **Dialog look:** UIMan dialogs let the garden show through the panel (the existing Timers dialog does the same).
- **Wiring:** nothing calls `MusicUnlocks.Unlock` or `MusicBeat.LowPower` yet.

---

## 19. Running it with the demo audio

The demo uses the files in `Assets/_ChillLofi/Resources/` (not licensed for this game: every demo track has `StreamerSafe = false` and a licence note saying to replace it).

1. **Menu `ChillLofi/Audio/Build Music Library`.** This builds the mixer if it's missing, applies the import rules and scans the folders. The first run re-encoded all ~85 demo files to Vorbis streaming, which took several minutes.
2. **Menu `ChillLofi/Audio/Build Music Dialogs`** (only needed again if the dialog frames change).
3. Open `Garden/Scenes/Garden.unity` and press Play. Music starts with the saved playlist (first time: *Morning Dew*).

**How the demo was sorted** (`LofiLibraryBuilder.DemoRules`, by file name; the first match wins):

| Mood | Tracks | Examples |
|---|---|---|
| Morning Dew | 7 | home, main menu, beach, chapter 1–2 menus |
| Afternoon Sun | 14 | dim sum shop, hotpot, Shanghai, TV station, chill battle |
| Rainy Greenhouse | 5 | Yunnan forest, Jiangnan, chapter 3–4 menus |
| Night Garden | 7 | dark, dark forest, tomb, chapter 5–6 menus |
| No Beat | 6 | elegant, museum, cloud, Tibet |
| Lively (demo) | 42 | every boss, battle and comic theme, kept out of the calm moods |

**Ambient layers:** `rain` (Rain Ambience), `forest` (Forest Ambience, shown as "Forest birds") and `rain_window` (`916630_sfx_rain_bg` from the BGM folder, "Rain on the glass"). There are no one-shots in the demo.

**Real content later:** put tracks in `Audio/Music/<moodId>/` and loops in `Audio/Ambient/Loops/<id>.wav`, then run the builder again. Existing assets keep the fields you edited by hand. To drop the demo, delete the demo `Track_`/`Amb_` assets and the `demo_lively` mood, or remove the files from `Resources/BGM`, then rebuild.

**Useful calls from `Unity_RunCommand` in Play Mode:**
- `MusicPlayer.Instance.Next()`, `.Current`, `.Position`
- `PresetService.Apply("rainy_greenhouse")`
- `FocusEvents.Set(FocusPhase.Focus)`
- `AmbientMixer.Instance.SetLevel("rain", 0.6f)`
- `UIMan.Instance.ShowDialog<UIMusicPlayerDialog>(1)`
