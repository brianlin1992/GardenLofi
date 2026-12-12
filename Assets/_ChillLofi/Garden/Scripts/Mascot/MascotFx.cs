using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The mascot's small particle effects (MASCOT_SYSTEM.md, section 7.7): teleport and wand sparkles, Zzz, hearts,
/// music notes, confetti and night fireflies. Each stays under 30 particles and uses an unlit material made from
/// GardenDesigner.UnlitTemplate (never Shader.Find). At most two systems play at once.
/// </summary>
public class MascotFx
{
    public enum Kind { Sparkles, Zzz, Hearts, Notes, Confetti, Fireflies, CastGlow }

    readonly Transform root;
    readonly Dictionary<Kind, ParticleSystem> systems = new Dictionary<Kind, ParticleSystem>();
    readonly List<Material> materials = new List<Material>();
    readonly List<ParticleSystem> playing = new List<ParticleSystem>(4);

    public MascotFx(Transform root) { this.root = root; }

    public void Burst(Kind kind, Vector3 at)
    {
        var ps = Get(kind);
        ps.transform.position = at;
        Limit(ps);
        ps.Play(true);
    }

    /// <summary>Starts or stops a looping effect that follows <paramref name="follow"/>, <paramref name="offset"/> metres above it.</summary>
    public void Loop(Kind kind, bool on, Transform follow = null, Vector3 offset = default)
    {
        if (!on)
        {
            if (systems.TryGetValue(kind, out var s) && s != null && s.isPlaying) s.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            return;
        }
        var ps = Get(kind);
        Transform parent = follow != null ? follow : root;
        // World-space offset: the mascot's root is scaled, and particle sizes ignore parent scale (Local scaling)
        ps.transform.SetParent(parent, true);
        ps.transform.position = parent.position + offset;
        if (!ps.isPlaying) { Limit(ps); ps.Play(true); }
    }

    // Never more than two systems at once: the oldest stops
    void Limit(ParticleSystem ps)
    {
        playing.RemoveAll(p => p == null || !p.IsAlive(true));
        playing.Remove(ps);
        while (playing.Count >= 2) { playing[0].Stop(true, ParticleSystemStopBehavior.StopEmitting); playing.RemoveAt(0); }
        playing.Add(ps);
    }

    ParticleSystem Get(Kind kind)
    {
        if (systems.TryGetValue(kind, out var ps) && ps != null) return ps;
        switch (kind)
        {
            case Kind.Sparkles: ps = Make("Sparkles", new Color(1f, 0.9f, 0.5f), 0.05f, 1.2f, 0.6f, 24, burst: 24, gravity: -0.1f, radius: 0.25f); break;
            case Kind.CastGlow: ps = Make("CastGlow", new Color(0.6f, 0.85f, 1f), 0.04f, 0.4f, 0.7f, 16, rate: 14f, gravity: -0.2f, radius: 0.05f); break;
            case Kind.Zzz: ps = Make("Zzz", new Color(0.75f, 0.85f, 1f), 0.07f, 0.15f, 2.2f, 6, rate: 1.2f, gravity: -0.12f, radius: 0.05f); break;
            case Kind.Hearts: ps = Make("Hearts", new Color(1f, 0.45f, 0.6f), 0.07f, 0.5f, 1.2f, 10, burst: 8, gravity: -0.3f, radius: 0.15f); break;
            case Kind.Notes: ps = Make("Notes", new Color(0.55f, 0.4f, 0.9f), 0.06f, 0.3f, 1.6f, 8, rate: 2f, gravity: -0.15f, radius: 0.1f); break;
            case Kind.Confetti: ps = Make("Confetti", Color.white, 0.05f, 2.2f, 1.6f, 30, burst: 30, gravity: 0.6f, radius: 0.2f, rainbow: true); break;
            default: ps = Make("Fireflies", new Color(1f, 0.95f, 0.45f), 0.035f, 0.12f, 3f, 8, rate: 2.5f, gravity: 0f, radius: 0.35f); break;
        }
        systems[kind] = ps;
        return ps;
    }

    ParticleSystem Make(string name, Color color, float size, float speed, float life, int max,
        int burst = 0, float rate = 0f, float gravity = 0f, float radius = 0.1f, bool rainbow = false)
    {
        var go = new GameObject("Fx_" + name);
        go.transform.SetParent(root, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = burst == 0;
        main.duration = burst > 0 ? 0.2f : 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.7f, size);
        main.maxParticles = Mathf.Min(max, 30);
        main.gravityModifier = gravity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startColor = rainbow
            ? new ParticleSystem.MinMaxGradient(new Color(1f, 0.5f, 0.5f), new Color(0.5f, 0.7f, 1f)) { mode = ParticleSystemGradientMode.RandomColor }
            : new ParticleSystem.MinMaxGradient(color);
        if (rainbow)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.45f, 0.45f), 0f), new GradientColorKey(new Color(1f, 0.9f, 0.4f), 0.33f),
                new GradientColorKey(new Color(0.45f, 0.9f, 0.55f), 0.66f), new GradientColorKey(new Color(0.45f, 0.65f, 1f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(g) { mode = ParticleSystemGradientMode.RandomColor };
        }

        var emission = ps.emission;
        emission.rateOverTime = rate;
        if (burst > 0) emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)burst) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = radius;

        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        var fg = new Gradient();
        fg.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
        fade.color = fg;

        var r = go.GetComponent<ParticleSystemRenderer>();
        var template = GardenDesigner.UnlitTemplate(true);
        if (template != null)
        {
            var mat = new Material(template) { name = "MascotFx_" + name };
            // URP Unlit ignores vertex colour: tint the material instead (white for confetti, whose colour can't show)
            mat.SetColor("_BaseColor", rainbow ? new Color(1f, 0.85f, 0.6f) : color);
            materials.Add(mat);
            r.sharedMaterial = mat;
        }
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return ps;
    }

    public void Dispose()
    {
        foreach (var m in materials) if (m != null) Object.Destroy(m);
    }
}
