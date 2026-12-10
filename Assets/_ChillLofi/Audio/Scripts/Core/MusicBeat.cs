using System.Collections;
using UnityEngine;

/// <summary>
/// The beat for the garden, without spectrum analysis: Phase (0..1 per beat) = AudioSource.time × Bpm / 60.
/// Written to the global shader value _LofiBeat at most 15 times a second, for things drawn live
/// (particles, fireflies, shader foliage). Never move transforms to it: baked billboards would drop to 3D.
/// Off while the window is in the background or when LowPower is set.
/// </summary>
public class MusicBeat : MonoBehaviour
{
    public static readonly int BeatId = Shader.PropertyToID("_LofiBeat");
    public static float Phase { get; private set; }
    /// <summary>Set by a low-power option: no beat at all.</summary>
    public static bool LowPower;
    public const float Rate = 15f;

    void OnEnable() => StartCoroutine(Run());

    IEnumerator Run()
    {
        var wait = new WaitForSecondsRealtime(1f / Rate);
        while (true)
        {
            yield return wait;
            bool background = !Application.isFocused && !Application.isEditor;
            var player = MusicPlayer.Instance;
            var track = player != null ? player.Current : null;
            float phase = 0f;
            if (!LowPower && !background && player != null && player.IsPlaying && track != null && track.HasBeat && track.Bpm > 0f)
            {
                float beats = player.Position * track.Bpm / 60f;
                phase = beats - Mathf.Floor(beats);
            }
            if (!Mathf.Approximately(phase, Phase))
            {
                Phase = phase;
                Shader.SetGlobalFloat(BeatId, phase);
            }
        }
    }
}
