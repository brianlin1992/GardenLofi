using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Starts the music and ambient system. It creates itself after a scene listed in the library's
/// AutoStartScenes loads (the Garden), so volumes and music are ready on the first frame without any
/// scene object: a "LofiAudio" GameObject (DontDestroyOnLoad) with <see cref="MusicPlayer"/>,
/// <see cref="AmbientMixer"/>, <see cref="FocusMusicDirector"/>, <see cref="MusicBeat"/> and a UI source.
/// Loading another scene removes it. Also writes the settings: at most every 10 s when changed, the
/// playing position every 30 s, and on quit.
/// Launch flag -musicCheck logs "[Music] ..." every 10 s to the player log.
/// </summary>
[DefaultExecutionOrder(-900)]
public class LofiAudio : MonoBehaviour
{
    public static LofiAudio Instance { get; private set; }

    public const float SaveEvery = 10f;
    public const float PositionEvery = 30f;

    public LofiMusicLibrary Library { get; private set; }
    public MusicPlayer Player { get; private set; }
    public AmbientMixer Ambient { get; private set; }
    public AudioSource UiSource { get; private set; }

    static bool settingsDirty;
    float lastWrite, lastPosition;

    /// <summary>Changed music settings: written within SaveEvery seconds.</summary>
    public static void MarkSettingsDirty() => settingsDirty = true;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoStart()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        var lib = Resources.Load<LofiMusicLibrary>(LofiMusicLibrary.ResourcePath);
        bool wanted = lib != null && Array.IndexOf(lib.AutoStartScenes, scene.name) >= 0;
        if (wanted) Ensure();
        else if (Instance != null) Destroy(Instance.gameObject);
    }

    /// <summary>Starts the system if it isn't running. Returns null when there is no library.</summary>
    public static LofiAudio Ensure()
    {
        if (Instance != null) return Instance;
        var lib = Resources.Load<LofiMusicLibrary>(LofiMusicLibrary.ResourcePath);
        if (lib == null)
        {
            Debug.LogWarning("[Music] No Resources/" + LofiMusicLibrary.ResourcePath + ". Run ChillLofi/Audio/Build Music Library.");
            return null;
        }
        var go = new GameObject("LofiAudio");
        DontDestroyOnLoad(go);
        var audio = go.AddComponent<LofiAudio>();
        audio.Setup(lib);
        return audio;
    }

    void Setup(LofiMusicLibrary lib)
    {
        Instance = this;
        Library = lib;
        if (SaveSetting.Current == null) SaveLoad.LoadGameSetting();
        if (SaveSetting.Current.Music == null) SaveSetting.Current.Music = new MusicSettings();

        AudioVolumes.Init(lib.Mixer);
        AudioVolumes.ApplyAll();
        UserMusicLibrary.Rescan();

        UiSource = gameObject.AddComponent<AudioSource>();
        UiSource.playOnAwake = false;
        UiSource.spatialBlend = 0f;
        UiSource.outputAudioMixerGroup = AudioVolumes.Group("UI");

        Player = gameObject.AddComponent<MusicPlayer>();
        Player.Init(lib);
        Ambient = gameObject.AddComponent<AmbientMixer>();
        Ambient.Init(lib);
        gameObject.AddComponent<FocusMusicDirector>().Init(lib, UiSource);
        gameObject.AddComponent<MusicBeat>();
        lastWrite = lastPosition = Time.realtimeSinceStartup;
    }

    void Start()
    {
        // Mixer values set during the first Awake can be dropped; set them again now.
        AudioVolumes.ApplyAll();
        Player.Begin();
        Ambient.Begin();
        StartCoroutine(SaveLoop());
        if (GardenPerformance.HasArg("-musicCheck")) StartCoroutine(MusicCheck());
    }

    IEnumerator SaveLoop()
    {
        var wait = new WaitForSecondsRealtime(1f);
        while (true)
        {
            yield return wait;
            float now = Time.realtimeSinceStartup;
            if (Player.IsPlaying && now - lastPosition >= PositionEvery)
            {
                lastPosition = now;
                CapturePosition();
            }
            if (settingsDirty && now - lastWrite >= SaveEvery) Write();
        }
    }

    void CapturePosition()
    {
        var s = SaveSetting.Current?.Music;
        var cur = Player != null ? Player.Current : null;
        if (s == null || cur == null) return;
        s.LastTrackId = cur.Id;
        s.LastTrackPosition = Player.Position;
        settingsDirty = true;
    }

    void Write()
    {
        settingsDirty = false;
        lastWrite = Time.realtimeSinceStartup;
        SaveLoad.SaveGameSetting(false);
    }

    void OnApplicationQuit()
    {
        CapturePosition();
        if (settingsDirty) Write();
    }

    void OnDestroy()
    {
        if (Instance != this) return;
        CapturePosition();
        if (settingsDirty && SaveSetting.Current != null) Write();
        AudioVolumes.MusicDuckDb = 0f;
        Instance = null;
    }

    /// <summary>A UI click or chime on the UI group.</summary>
    public void PlayUi(AudioClip clip, float volume = 1f)
    {
        if (clip != null && UiSource != null) UiSource.PlayOneShot(clip, volume);
    }

    IEnumerator MusicCheck()
    {
        var wait = new WaitForSecondsRealtime(10f);
        while (true)
        {
            yield return wait;
            var cur = Player.Current;
            int loaded = 0;
            foreach (var t in Library.Tracks)
                if (t != null && t.Clip != null && t.Clip.loadState == AudioDataLoadState.Loaded) loaded++;
            Debug.Log($"[Music] {(cur != null ? cur.Id : "-")} {Player.Position:0.0}/{Player.Length:0.0}s playing {Player.IsPlaying}, " +
                      $"deckA {Player.DeckA.Source.volume:0.00} deckB {Player.DeckB.Source.volume:0.00}, loaded clips {loaded}, " +
                      $"ambient {Ambient.ActiveCount}, fps {1f / Mathf.Max(0.0001f, Time.unscaledDeltaTime):0}, " +
                      $"mono {UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() / 1048576}MB, " +
                      $"total {UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576}MB");
        }
    }
}
