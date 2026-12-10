using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Creates Audio/Mixer/LofiAudioMixer.mixer with the layout of MUSIC_SYSTEM.md section 3:
/// Master > Music (DeckA, DeckB), Ambient, Voice, SFX, UI, each volume exposed (VolMaster, VolMusic, DeckA,
/// DeckB, VolAmbient, VolVoice, VolSFX, VolUI), Update Mode = Unscaled Time.
/// Unity has no public API for building mixers, so this calls the editor's internal AudioMixerController
/// by reflection. If a Unity upgrade breaks it, build the same layout by hand in the Audio Mixer window.
/// </summary>
public static class LofiMixerBuilder
{
    public const string MixerPath = "Assets/_ChillLofi/Audio/Mixer/LofiAudioMixer.mixer";
    const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

    public static readonly string[] Exposed = { "VolMaster", "VolMusic", "DeckA", "DeckB", "VolAmbient", "VolVoice", "VolSFX", "VolUI" };

    [MenuItem("ChillLofi/Audio/Build Audio Mixer")]
    public static void BuildMenu()
    {
        var m = Ensure(true);
        Debug.Log(m != null ? "[Music] Mixer ready: " + MixerPath : "[Music] Mixer could not be built, see the error above");
    }

    /// <summary>Returns the mixer, building it if it is missing (or always, when rebuild is set).</summary>
    public static AudioMixer Ensure(bool rebuild = false)
    {
        var existing = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
        if (existing != null && !rebuild && HasAllParameters(existing)) return existing;
        if (existing != null) AssetDatabase.DeleteAsset(MixerPath);
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(MixerPath));
        AssetDatabase.Refresh();
        try
        {
            return Build();
        }
        catch (Exception e)
        {
            Debug.LogError("[Music] Building the mixer failed (internal Unity API changed?): " + e);
            return null;
        }
    }

    public static bool HasAllParameters(AudioMixer mixer)
    {
        foreach (var p in Exposed)
            if (!mixer.GetFloat(p, out _)) return false;
        return true;
    }

    static AudioMixer Build()
    {
        var asm = typeof(Editor).Assembly;
        var ctrlType = asm.GetType("UnityEditor.Audio.AudioMixerController", true);
        var create = ctrlType.GetMethod("CreateMixerControllerAtPath", All);
        var ctrl = create.Invoke(null, new object[] { MixerPath });
        var mixer = (AudioMixer)ctrl;

        var master = ctrlType.GetProperty("masterGroup", All).GetValue(ctrl);
        object Group(string name, object parent)
        {
            var g = Call(ctrlType, ctrl, "CreateNewGroup", name, false);
            Call(ctrlType, ctrl, "AddChildToParent", g, parent);
            try { Call(ctrlType, ctrl, "AddGroupToCurrentView", g); }
            catch (Exception) { /* a new mixer has no view yet; views only filter the Audio Mixer window */ }
            return g;
        }

        var music = Group("Music", master);
        var deckA = Group("DeckA", music);
        var deckB = Group("DeckB", music);
        var ambient = Group("Ambient", master);
        var voice = Group("Voice", master);
        var sfx = Group("SFX", master);
        var ui = Group("UI", master);

        Expose(asm, ctrlType, ctrl, master, "VolMaster");
        Expose(asm, ctrlType, ctrl, music, "VolMusic");
        Expose(asm, ctrlType, ctrl, deckA, "DeckA");
        Expose(asm, ctrlType, ctrl, deckB, "DeckB");
        Expose(asm, ctrlType, ctrl, ambient, "VolAmbient");
        Expose(asm, ctrlType, ctrl, voice, "VolVoice");
        Expose(asm, ctrlType, ctrl, sfx, "VolSFX");
        Expose(asm, ctrlType, ctrl, ui, "VolUI");

        mixer.updateMode = AudioMixerUpdateMode.UnscaledTime;
        EditorUtility.SetDirty(mixer);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(MixerPath);
        var saved = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
        Debug.Log("[Music] Built " + MixerPath + (HasAllParameters(saved) ? " with all exposed parameters" : " BUT some parameters are missing"));
        return saved;
    }

    static object Call(Type type, object target, string method, params object[] args)
    {
        foreach (var m in type.GetMethods(All))
        {
            if (m.Name != method || m.GetParameters().Length != args.Length) continue;
            return m.Invoke(target, args);
        }
        throw new MissingMethodException(type.Name, method);
    }

    static void Expose(Assembly asm, Type ctrlType, object ctrl, object group, string name)
    {
        var guid = Call(group.GetType(), group, "GetGUIDForVolume");
        var pathType = asm.GetType("UnityEditor.Audio.AudioGroupParameterPath", true);
        object path = null;
        foreach (var c in pathType.GetConstructors(All))
            if (c.GetParameters().Length == 2) { path = c.Invoke(new[] { group, guid }); break; }
        Call(ctrlType, ctrl, "AddExposedParameter", path);

        var prop = ctrlType.GetProperty("exposedParameters", All);
        var arr = (Array)prop.GetValue(ctrl);
        for (int i = 0; i < arr.Length; i++)
        {
            object item = arr.GetValue(i);
            var guidField = item.GetType().GetField("guid", All);
            if (!guidField.GetValue(item).Equals(guid)) continue;
            item.GetType().GetField("name", All).SetValue(item, name);
            arr.SetValue(item, i);
        }
        prop.SetValue(ctrl, arr);
    }
}
