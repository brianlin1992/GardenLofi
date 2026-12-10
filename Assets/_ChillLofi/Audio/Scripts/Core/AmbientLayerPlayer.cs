using System.Collections;
using UnityEngine;

/// <summary>
/// One ambient layer that is on: a looping AudioSource on the Ambient group, plus two pooled sources for
/// random one-shots. Fades over 1.5 s; at volume 0 it stops and unloads its loop. A slow ±10% drift every
/// 20–60 s keeps the loop from sounding like a fixed recording. Made by <see cref="AmbientMixer"/>.
/// </summary>
public class AmbientLayerPlayer : MonoBehaviour
{
    public LofiAmbientLayer Layer { get; private set; }
    /// <summary>The level the player chose, 0..1. 0 = off.</summary>
    public float Target { get; private set; }
    public bool IsOn => Target > 0f;

    AudioSource loop;
    readonly AudioSource[] shots = new AudioSource[2];
    int nextShot;
    float current, drift = 1f;
    Coroutine fade, oneShots, variation;
    int lastShotIndex = -1;

    public void Init(LofiAmbientLayer layer)
    {
        Layer = layer;
        var group = AudioVolumes.Group("Ambient");
        loop = MakeSource("Loop", group);
        loop.loop = true;
        for (int i = 0; i < shots.Length; i++) shots[i] = MakeSource("OneShot" + i, group);
    }

    AudioSource MakeSource(string name, UnityEngine.Audio.AudioMixerGroup group)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var s = go.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.spatialBlend = 0f;
        s.priority = 64;
        s.volume = 0f;
        s.outputAudioMixerGroup = group;
        return s;
    }

    /// <summary>Fade to a level (0 = off).</summary>
    public void SetLevel(float level, float seconds = 1.5f)
    {
        level = Mathf.Clamp01(level);
        bool wasOn = IsOn;
        Target = level;
        if (level > 0f && !wasOn) StartPlaying();
        if (fade != null) StopCoroutine(fade);
        fade = StartCoroutine(FadeTo(level, seconds));
    }

    void StartPlaying()
    {
        if (Layer.Loop != null && !loop.isPlaying)
        {
            loop.clip = Layer.Loop;
            if (Layer.Loop.loadState == AudioDataLoadState.Unloaded) Layer.Loop.LoadAudioData();
            // start at a random point so two sessions never begin the same way
            if (Layer.Loop.length > 1f) loop.time = Random.Range(0f, Layer.Loop.length * 0.9f);
            loop.Play();
        }
        if (oneShots == null && Layer.OneShots != null && Layer.OneShots.Length > 0) oneShots = StartCoroutine(OneShots());
        if (variation == null) variation = StartCoroutine(Variation());
    }

    void StopPlaying()
    {
        if (oneShots != null) { StopCoroutine(oneShots); oneShots = null; }
        if (variation != null) { StopCoroutine(variation); variation = null; }
        loop.Stop();
        foreach (var s in shots) s.Stop();
        if (Layer.Loop != null) Layer.Loop.UnloadAudioData();
        loop.clip = null;
        drift = 1f;
    }

    IEnumerator FadeTo(float target, float seconds)
    {
        float start = current, t = 0f;
        while (t < seconds)
        {
            t += Time.unscaledDeltaTime;
            current = Mathf.Lerp(start, target, Mathf.Clamp01(t / seconds));
            loop.volume = current * drift;
            yield return null;
        }
        current = target;
        loop.volume = current * drift;
        fade = null;
        if (target <= 0f) StopPlaying();
    }

    IEnumerator OneShots()
    {
        while (true)
        {
            yield return new WaitForSecondsRealtime(Random.Range(Layer.OneShotInterval.x, Layer.OneShotInterval.y));
            var clips = Layer.OneShots;
            if (clips == null || clips.Length == 0 || current <= 0f) continue;
            int i = Random.Range(0, clips.Length);
            if (clips.Length > 1 && i == lastShotIndex) i = (i + 1) % clips.Length; // never the same twice in a row
            lastShotIndex = i;
            if (clips[i] == null) continue;
            var s = shots[nextShot];
            nextShot = (nextShot + 1) % shots.Length;
            s.panStereo = Random.Range(-Layer.StereoSpread, Layer.StereoSpread);
            s.volume = current * Random.Range(Layer.OneShotVolume.x, Layer.OneShotVolume.y);
            s.clip = clips[i];
            s.Play();
        }
    }

    // Every 20–60 s, ease the loop ±10% over 10 s.
    IEnumerator Variation()
    {
        while (true)
        {
            yield return new WaitForSecondsRealtime(Random.Range(20f, 60f));
            float from = drift, to = Random.Range(0.9f, 1.1f), t = 0f;
            var tick = new WaitForSecondsRealtime(0.25f);
            while (t < 10f)
            {
                yield return tick;
                t += 0.25f;
                drift = Mathf.Lerp(from, to, t / 10f);
                if (fade == null) loop.volume = Mathf.Clamp01(current * drift);
            }
        }
    }

    /// <summary>After an audio device reset: start the loop again.</summary>
    public void Restart()
    {
        if (!IsOn || Layer.Loop == null) return;
        loop.clip = Layer.Loop;
        loop.Play();
        loop.volume = current * drift;
    }
}
