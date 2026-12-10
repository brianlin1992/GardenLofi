using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Menu ChillLofi/Audio/Build Music Library: makes the mixer if it is missing, applies the import rules,
/// then scans the audio folders and creates or refreshes the ScriptableObjects and the one library
/// (Audio/Resources/LofiMusicLibrary.asset). Safe to run again: existing assets keep their hand-edited
/// fields (title, moods, BPM, gain, licence...); only missing clips are filled in.
///
/// Sources:
/// - Audio/Music/&lt;moodId&gt;/*      real tracks; the folder names the mood
/// - Audio/Ambient/Loops/&lt;id&gt;.*   ambient loops; Audio/Ambient/OneShots/&lt;id&gt;_*.* are that layer's one-shots
/// - Audio/SFX/chime*.*          the focus timer chime
/// - _ChillLofi/Resources/BGM and /Ambience: DEMO placeholders, sorted into moods by file name.
///   They are marked not streamer-safe, with a licence note saying to replace them before release.
/// </summary>
public static class LofiLibraryBuilder
{
    const string Root = "Assets/_ChillLofi/Audio";
    const string DataFolder = Root + "/Data";
    const string LibraryPath = Root + "/Resources/LofiMusicLibrary.asset";
    const string MusicFolder = Root + "/Music";
    const string LoopsFolder = Root + "/Ambient/Loops";
    const string OneShotsFolder = Root + "/Ambient/OneShots";
    const string SfxFolder = Root + "/SFX";
    const string DemoMusic = "Assets/_ChillLofi/Resources/BGM";
    const string DemoAmbient = "Assets/_ChillLofi/Resources/Ambience";
    const string DemoNote = "DEMO placeholder from _ChillLofi/Resources. Not licensed for this game: replace before release.";

    struct MoodDef
    {
        public string Id, Name, Preset;
        public Color Tint;
        public float Energy, Bpm;
        public bool Beat;
        public MoodDef(string id, string name, Color tint, float energy, float bpm, bool beat, string preset)
        { Id = id; Name = name; Tint = tint; Energy = energy; Bpm = bpm; Beat = beat; Preset = preset; }
    }

    static readonly MoodDef[] Moods =
    {
        new MoodDef("morning_dew", "Morning Dew", new Color(0.75f, 0.9f, 1f), 0.5f, 80, true, "morning_study"),
        new MoodDef("afternoon_sun", "Afternoon Sun", new Color(1f, 0.82f, 0.45f), 0.65f, 88, true, "cafe_corner"),
        new MoodDef("rainy_greenhouse", "Rainy Greenhouse", new Color(0.6f, 0.75f, 0.7f), 0.35f, 72, true, "rainy_greenhouse"),
        new MoodDef("night_garden", "Night Garden", new Color(0.45f, 0.45f, 0.75f), 0.25f, 66, true, "night_garden"),
        new MoodDef("no_beat", "No Beat", new Color(0.85f, 0.8f, 0.95f), 0.15f, 60, false, "exam_mode"),
        // Demo only: the placeholder folder has many battle and boss themes. Keeps them out of the calm moods.
        new MoodDef("demo_lively", "Lively (demo)", new Color(0.95f, 0.5f, 0.4f), 0.9f, 120, true, null),
    };

    // Demo sorting by file name. First match wins, so the specific names come before the broad words.
    static readonly (string mood, string[] words)[] DemoRules =
    {
        ("afternoon_sun", new[] { "chill_battle", "dimsumshop", "hotpot", "shanghai", "tvstation", "evtsummer", "gameplay1", "monsterlink_home", "rlm_home", "bossrush_home", "evtbgm_tetris", "bgm_tetris", "comic_01" }),
        ("no_beat", new[] { "elegant", "museum", "cloud", "tibet" }),
        ("night_garden", new[] { "forestdark", "dark", "insidetomb", "fortressgate", "chapter5", "chapter6", "before_the_storm" }),
        ("rainy_greenhouse", new[] { "yunnanforest", "chapter3", "chapter4", "eughq", "jiangnan" }),
        ("morning_dew", new[] { "home", "main_menu", "beach", "chapter1", "chapter2", "roomeditor", "h1_bgm" }),
        ("demo_lively", new[] { "boss", "battle", "intense", "epic", "burning", "flame", "encounter", "floor", "chartheme", "detail", "comic", "lyrics" }),
    };

    public static bool IsDemoAmbient(string lowerFileName) => lowerFileName.Contains("sfx_rain");

    [MenuItem("ChillLofi/Audio/Apply Audio Import Rules")]
    public static void ApplyImportRules()
    {
        var paths = AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/_ChillLofi" }).Select(AssetDatabase.GUIDToAssetPath).ToList();
        var stale = new List<string>();
        foreach (var p in paths)
            if (AssetImporter.GetAtPath(p) is AudioImporter imp && !LofiAudioImportRules.Matches(imp)) stale.Add(p);
        if (stale.Count == 0) { Debug.Log("[Music] Import settings already match the rules"); return; }
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (var p in stale) AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate);
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }
        Debug.Log($"[Music] Reimported {stale.Count} audio files with the import rules");
    }

    [MenuItem("ChillLofi/Audio/Build Music Library")]
    public static void Build()
    {
        foreach (var f in new[] { DataFolder + "/Tracks", DataFolder + "/Moods", DataFolder + "/Ambient", DataFolder + "/Presets",
                     Root + "/Resources", MusicFolder, LoopsFolder, OneShotsFolder, SfxFolder })
            Directory.CreateDirectory(f);
        AssetDatabase.Refresh();

        var mixer = LofiMixerBuilder.Ensure();
        ApplyImportRules();

        var lib = AssetDatabase.LoadAssetAtPath<LofiMusicLibrary>(LibraryPath);
        if (lib == null)
        {
            lib = ScriptableObject.CreateInstance<LofiMusicLibrary>();
            AssetDatabase.CreateAsset(lib, LibraryPath);
        }
        lib.Mixer = mixer;

        lib.Moods = Moods.Select(MakeMood).ToList();
        lib.Tracks = BuildTracks();
        lib.AmbientLayers = BuildLayers();
        lib.Presets = BuildPresets(lib.AmbientLayers);
        lib.PhaseChime = Clips(SfxFolder).FirstOrDefault(c => c.name.ToLowerInvariant().Contains("chime"));

        EditorUtility.SetDirty(lib);
        AssetDatabase.SaveAssets();
        var report = new StringBuilder($"[Music] Library: {lib.Tracks.Count} tracks, {lib.Moods.Count} moods, {lib.AmbientLayers.Count} ambient layers, {lib.Presets.Count} presets.");
        foreach (var m in lib.Moods) report.Append($" {m.Id}={lib.Tracks.Count(t => t.MoodIds.Contains(m.Id))}");
        Debug.Log(report.ToString());
    }

    static IEnumerable<AudioClip> Clips(string folder)
    {
        if (!AssetDatabase.IsValidFolder(folder)) yield break;
        foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { folder }))
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(guid));
            if (clip != null) yield return clip;
        }
    }

    static T LoadOrCreate<T>(string path, out bool created) where T : ScriptableObject
    {
        var a = AssetDatabase.LoadAssetAtPath<T>(path);
        created = a == null;
        if (created)
        {
            a = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(a, path);
        }
        return a;
    }

    static string Sanitize(string s)
    {
        var sb = new StringBuilder();
        foreach (char c in s.ToLowerInvariant()) sb.Append(char.IsLetterOrDigit(c) ? c : '_');
        return sb.ToString().Trim('_');
    }

    static string Prettify(string fileName)
    {
        string s = fileName;
        int us = s.IndexOf('_');
        if (us > 0 && s.Substring(0, us).All(char.IsDigit)) s = s.Substring(us + 1); // "1231932_boss" -> "boss"
        foreach (var cut in new[] { "bgm_", "BGM_", "evtbgm_" }) if (s.StartsWith(cut)) s = s.Substring(cut.Length);
        foreach (var cut in new[] { "_bgm", "_BGM" }) if (s.EndsWith(cut)) s = s.Substring(0, s.Length - cut.Length);
        var words = s.Replace('-', ' ').Split(new[] { '_', ' ' }, System.StringSplitOptions.RemoveEmptyEntries)
            .Select(w => char.ToUpperInvariant(w[0]) + w.Substring(1));
        return string.Join(" ", words);
    }

    static LofiMood MakeMood(MoodDef d)
    {
        var m = LoadOrCreate<LofiMood>($"{DataFolder}/Moods/Mood_{d.Id}.asset", out bool created);
        if (created)
        {
            m.Id = d.Id;
            m.DisplayName = d.Name;
            m.Tint = d.Tint;
            m.SuggestedAmbientPresetId = d.Preset;
            EditorUtility.SetDirty(m);
        }
        return m;
    }

    static string DemoMood(string lowerName)
    {
        foreach (var (mood, words) in DemoRules)
            if (words.Any(lowerName.Contains)) return mood;
        return "afternoon_sun";
    }

    static List<LofiTrack> BuildTracks()
    {
        var tracks = new List<LofiTrack>();
        var sources = new List<(AudioClip clip, string mood, bool demo)>();
        if (AssetDatabase.IsValidFolder(MusicFolder))
            foreach (var sub in AssetDatabase.GetSubFolders(MusicFolder))
                foreach (var c in Clips(sub)) sources.Add((c, Path.GetFileName(sub), false));
        foreach (var c in Clips(DemoMusic))
        {
            string lower = c.name.ToLowerInvariant();
            if (!IsDemoAmbient(lower)) sources.Add((c, DemoMood(lower), true));
        }

        foreach (var (clip, mood, demo) in sources.OrderBy(s => s.mood).ThenBy(s => s.clip.name))
        {
            string id = Sanitize(clip.name);
            var t = LoadOrCreate<LofiTrack>($"{DataFolder}/Tracks/Track_{id}.asset", out bool created);
            if (created)
            {
                var def = Moods.FirstOrDefault(m => m.Id == mood);
                t.Id = id;
                t.Title = Prettify(clip.name);
                t.Artist = demo ? "Demo track" : "";
                t.MoodIds = new[] { mood };
                t.Energy = def.Id != null ? def.Energy : 0.5f;
                t.HasBeat = def.Id == null || def.Beat;
                t.Bpm = def.Id != null ? def.Bpm : 80;
                t.StreamerSafe = !demo;
                t.LicenseNote = demo ? DemoNote : "";
            }
            if (t.Clip == null || t.Clip != clip) t.Clip = clip;
            EditorUtility.SetDirty(t);
            tracks.Add(t);
        }
        return tracks;
    }

    static List<LofiAmbientLayer> BuildLayers()
    {
        var layers = new List<LofiAmbientLayer>();
        var oneShots = Clips(OneShotsFolder).ToList();
        var sources = new List<(AudioClip clip, string id, string name)>();
        foreach (var c in Clips(LoopsFolder)) sources.Add((c, Sanitize(c.name), Prettify(c.name)));
        foreach (var c in Clips(DemoAmbient))
        {
            string lower = c.name.ToLowerInvariant();
            if (lower.Contains("rain")) sources.Add((c, "rain", "Rain"));
            else if (lower.Contains("forest")) sources.Add((c, "forest", "Forest birds"));
            else sources.Add((c, Sanitize(c.name), Prettify(c.name)));
        }
        foreach (var c in Clips(DemoMusic))
            if (IsDemoAmbient(c.name.ToLowerInvariant())) sources.Add((c, "rain_window", "Rain on the glass"));

        foreach (var (clip, id, name) in sources)
        {
            if (layers.Any(l => l.Id == id)) continue;
            var l = LoadOrCreate<LofiAmbientLayer>($"{DataFolder}/Ambient/Amb_{id}.asset", out bool created);
            if (created)
            {
                l.Id = id;
                l.DisplayName = name;
                l.DefaultVolume = 0.5f;
            }
            if (l.Loop == null) l.Loop = clip;
            var shots = oneShots.Where(s => Sanitize(s.name).StartsWith(id + "_")).ToArray();
            if (shots.Length > 0) l.OneShots = shots;
            EditorUtility.SetDirty(l);
            layers.Add(l);
        }
        return layers;
    }

    static PresetData Preset(string id, string name, string playlist, bool musicOn, string weather, string time, params (string layer, float vol)[] amb) =>
        new PresetData
        {
            Id = id, Name = name, PlaylistId = playlist, MusicOn = musicOn, Weather = weather, TimeOfDay = time,
            Ambient = amb.Select(a => new AmbientLevel { LayerId = a.layer, Volume = a.vol }).ToList(),
        };

    static List<LofiPreset> BuildPresets(List<LofiAmbientLayer> layers)
    {
        var defs = new[]
        {
            Preset("morning_study", "Morning Study", "mood:morning_dew", true, "clear", "morning", ("forest", 0.35f)),
            Preset("rainy_greenhouse", "Rainy Greenhouse", "mood:rainy_greenhouse", true, "rain", "day", ("rain", 0.55f), ("rain_window", 0.3f)),
            Preset("exam_mode", "Exam Mode", "mood:no_beat", true, "", "", ("rain_window", 0.3f)),
            Preset("night_garden", "Night Garden", "mood:night_garden", true, "clear", "night", ("forest", 0.2f)),
            Preset("nature_only", "Nature Only", "mood:morning_dew", false, "clear", "", ("forest", 0.7f), ("rain", 0.15f)),
            Preset("cafe_corner", "Café Corner", "mood:afternoon_sun", true, "", "evening", ("rain_window", 0.2f)),
        };
        var list = new List<LofiPreset>();
        foreach (var d in defs)
        {
            var p = LoadOrCreate<LofiPreset>($"{DataFolder}/Presets/Preset_{d.Id}.asset", out bool created);
            if (created) p.Data = d;
            // only layers that exist
            p.Data.Ambient.RemoveAll(a => !layers.Any(l => l.Id == a.LayerId));
            EditorUtility.SetDirty(p);
            list.Add(p);
        }
        return list;
    }
}
