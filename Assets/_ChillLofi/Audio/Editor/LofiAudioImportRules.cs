using UnityEditor;
using UnityEngine;

/// <summary>
/// Sets audio import settings by folder so nobody has to remember them (MUSIC_SYSTEM.md section 2):
/// music streams (Vorbis 0.65, no preload), ambient loops are compressed in memory (Vorbis 0.5),
/// one-shots and SFX are decompressed on load (ADPCM). The demo folders under _ChillLofi/Resources
/// (BGM, Ambience) follow the same rules.
/// </summary>
public class LofiAudioImportRules : AssetPostprocessor
{
    public enum Kind { None, Music, AmbientLoop, OneShot }

    public static Kind KindFor(string path)
    {
        path = path.Replace('\\', '/');
        string file = System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
        if (path.Contains("/_ChillLofi/Audio/Music/")) return Kind.Music;
        if (path.Contains("/_ChillLofi/Audio/Ambient/Loops/") || path.Contains("/_ChillLofi/Resources/Ambience/")) return Kind.AmbientLoop;
        if (path.Contains("/_ChillLofi/Audio/Ambient/OneShots/") || path.Contains("/_ChillLofi/Audio/SFX/")) return Kind.OneShot;
        if (path.Contains("/_ChillLofi/Resources/BGM/"))
            return LofiLibraryBuilder.IsDemoAmbient(file) ? Kind.AmbientLoop : Kind.Music;
        return Kind.None;
    }

    public static AudioImporterSampleSettings SettingsFor(Kind kind, AudioImporterSampleSettings s)
    {
        switch (kind)
        {
            case Kind.Music:
                s.loadType = AudioClipLoadType.Streaming;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.65f;
                s.preloadAudioData = false;
                break;
            case Kind.AmbientLoop:
                s.loadType = AudioClipLoadType.CompressedInMemory;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.5f;
                s.preloadAudioData = true;
                break;
            case Kind.OneShot:
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.ADPCM;
                s.preloadAudioData = true;
                break;
        }
        s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
        return s;
    }

    /// <summary>True if the importer already matches its folder's rules.</summary>
    public static bool Matches(AudioImporter importer)
    {
        var kind = KindFor(importer.assetPath);
        if (kind == Kind.None) return true;
        var want = SettingsFor(kind, importer.defaultSampleSettings);
        var have = importer.defaultSampleSettings;
        return have.loadType == want.loadType && have.compressionFormat == want.compressionFormat
            && Mathf.Approximately(have.quality, want.quality) && have.preloadAudioData == want.preloadAudioData
            && importer.loadInBackground == (kind != Kind.OneShot) && !importer.forceToMono;
    }

    public static void Apply(AudioImporter importer)
    {
        var kind = KindFor(importer.assetPath);
        if (kind == Kind.None) return;
        importer.defaultSampleSettings = SettingsFor(kind, importer.defaultSampleSettings);
        importer.loadInBackground = kind != Kind.OneShot;
        importer.forceToMono = false;
        importer.ambisonic = false;
    }

    void OnPreprocessAudio() => Apply((AudioImporter)assetImporter);
}
