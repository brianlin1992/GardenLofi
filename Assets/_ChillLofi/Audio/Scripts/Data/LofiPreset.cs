using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>A one-click setup: playlist, ambient mix, weather and time of day. Saved user presets use the same data.</summary>
[Serializable]
public class PresetData
{
    public string Id;
    public string Name;
    [Tooltip("A playlist id: \"all\", \"mood:<id>\", \"favorites\", \"imported\" or a user playlist guid.")]
    public string PlaylistId;
    public bool MusicOn = true;
    [Tooltip("Only the layers that are on.")]
    public List<AmbientLevel> Ambient = new List<AmbientLevel>();
    [Tooltip("\"clear\" | \"rain\" | \"snow\"... passed to the garden. Empty = leave it.")]
    public string Weather;
    [Tooltip("\"auto\" | \"morning\" | \"day\" | \"evening\" | \"night\". Empty = leave it.")]
    public string TimeOfDay;

    public PresetData Clone()
    {
        var p = (PresetData)MemberwiseClone();
        p.Ambient = new List<AmbientLevel>();
        foreach (var a in Ambient) p.Ambient.Add(new AmbientLevel { LayerId = a.LayerId, Volume = a.Volume });
        return p;
    }
}

[Serializable]
public class AmbientLevel
{
    public string LayerId;
    public float Volume;
}

/// <summary>A built-in preset asset. Built-in presets can't be deleted.</summary>
[CreateAssetMenu(menuName = "ChillLofi/Audio/Preset")]
public class LofiPreset : ScriptableObject
{
    public PresetData Data = new PresetData();
    public Sprite Icon;
}
