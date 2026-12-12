using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Code-driven Animator (MASCOT_SYSTEM.md, section 8): state ids map to hashes, everything is a crossfade.
/// The Base layer plays locomotion, activities and full-body reactions. The Upper layer (avatar mask) stays at
/// weight 0 and fades to 1 only while an upper-body reaction plays, so she can clap while walking or sitting.
/// State names match the clip names made by MascotAnimationBuilder.
/// </summary>
public class MascotAnimator
{
    public const int BaseLayer = 0, UpperLayer = 1;
    static readonly int WalkSpeedId = Animator.StringToHash("WalkSpeed");

    /// <summary>States whose playback speed isn't 1 (kept in step with MascotAnimationBuilder).</summary>
    static readonly Dictionary<string, float> Speeds = new Dictionary<string, float>
    {
        { "TeleportOut", 2f }, { "TeleportIn", 2f }, { "React_Clap", 1.3f }, { "React_WandFlick", 1.5f },
    };

    /// <summary>How long an upper-body reaction shows before the layer fades out (the pack's clips run long).</summary>
    static readonly Dictionary<string, float> UpperDurations = new Dictionary<string, float>
    {
        { "React_Clap", 2.2f }, { "React_Surprised", 1.2f }, { "React_Wave", 2.0f }, { "React_Point", 2.2f },
        { "React_Nod", 1.3f }, { "React_Oops", 1.6f }, { "React_Giggle", 1.8f }, { "React_WandFlick", 1.2f },
    };

    readonly Animator animator;
    readonly Dictionary<string, float> lengths = new Dictionary<string, float>();
    readonly HashSet<string> upperStates = new HashSet<string>(UpperDurations.Keys);
    readonly Queue<string> upperQueue = new Queue<string>();
    float upperWeight, upperTarget, upperEndsAt;

    public string Current { get; private set; }
    public string CurrentUpper { get; private set; }
    public bool UpperBusy => CurrentUpper != null || upperQueue.Count > 0;
    readonly Transform leftToe, rightToe;
    float previousLeft, previousRight;
    bool hasSample;

    public MascotAnimator(Animator animator)
    {
        this.animator = animator;
        var ctrl = animator.runtimeAnimatorController;
        if (ctrl != null)
            foreach (var c in ctrl.animationClips) lengths[c.name] = c.length;
        animator.SetLayerWeight(UpperLayer, 0f);
        if (animator.isHuman)
        {
            leftToe = animator.GetBoneTransform(HumanBodyBones.LeftToes);
            rightToe = animator.GetBoneTransform(HumanBodyBones.RightToes);
        }
    }

    public static int Hash(string id) => Animator.StringToHash(id);

    public bool IsPlayingOrBlendingTo(string id)
    {
        int state = Hash(id);
        return animator.GetCurrentAnimatorStateInfo(BaseLayer).shortNameHash == state ||
               (animator.IsInTransition(BaseLayer) && animator.GetNextAnimatorStateInfo(BaseLayer).shortNameHash == state);
    }

    public bool IsUpper(string id) => upperStates.Contains(id);

    /// <summary>Seconds a state takes at its playback speed (0 if unknown).</summary>
    public float Length(string id)
    {
        if (id == null || !lengths.TryGetValue(id, out float l)) return 0f;
        return Speeds.TryGetValue(id, out float s) ? l / s : l;
    }

    public void Play(string id, float fade = 0.2f)
    {
        if (string.IsNullOrEmpty(id)) return;
        if (IsUpper(id)) { PlayUpper(id); return; }
        Current = id;
        animator.CrossFadeInFixedTime(Hash(id), fade, BaseLayer);
    }

    /// <summary>Plays an upper-body reaction (queued after the one playing).</summary>
    public void PlayUpper(string id)
    {
        if (CurrentUpper != null) { upperQueue.Enqueue(id); return; }
        StartUpper(id);
    }

    void StartUpper(string id)
    {
        CurrentUpper = id;
        upperTarget = 1f;
        float d = UpperDurations.TryGetValue(id, out float dur) ? dur : Mathf.Min(2f, Length(id));
        upperEndsAt = Time.time + d;
        animator.CrossFadeInFixedTime(Hash(id), upperWeight > 0.5f ? 0.2f : 0f, UpperLayer);
    }

    public void StopUpper()
    {
        upperQueue.Clear();
        CurrentUpper = null;
        upperTarget = 0f;
    }

    public float UpperLength(string id) => UpperDurations.TryGetValue(id, out float d) ? d : Mathf.Min(2f, Length(id));

    public void StartGait(bool running, float speed, float walkClipSpeed)
    {
        // Both clips are in-place. Toe travel per second at playback 1, measured
        // on the garden avatar (humanScale 0.4015), normalized by human scale.
        float naturalSpeed = (running ? 2.22f : 0.87f) * animator.humanScale * animator.transform.lossyScale.z;
        if (!running && walkClipSpeed > 0f) naturalSpeed = walkClipSpeed;
        animator.SetFloat(WalkSpeedId, speed / Mathf.Max(0.05f, naturalSpeed));
        hasSample = false;
        Play(running ? "Run" : "Walk", 0.14f);
    }

    // Sample after animation and IK. The supporting toe moves backwards relative
    // to the body. Advancing by that distance keeps it planted on the path.
    public float StepDistance(float expected)
    {
        if (!leftToe || !rightToe || !animator.isActiveAndEnabled) return expected;
        var root = animator.transform;
        float left = Vector3.Dot(leftToe.position - root.position, root.forward);
        float right = Vector3.Dot(rightToe.position - root.position, root.forward);
        float travel = Mathf.Max(previousLeft - left, previousRight - right);
        previousLeft = left;
        previousRight = right;
        if (!hasSample)
        {
            hasSample = true;
            return 0f;
        }
        // Limit sudden changes from crossfades and interrupted poses.
        return Mathf.Clamp(travel, 0f, expected * 1.6f);
    }

    public void Tick(float dt)
    {
        if (CurrentUpper != null && Time.time >= upperEndsAt)
        {
            CurrentUpper = null;
            if (upperQueue.Count > 0) StartUpper(upperQueue.Dequeue());
            else upperTarget = 0f;
        }
        if (!Mathf.Approximately(upperWeight, upperTarget))
        {
            upperWeight = Mathf.MoveTowards(upperWeight, upperTarget, dt / (upperTarget > upperWeight ? 0.15f : 0.3f));
            animator.SetLayerWeight(UpperLayer, upperWeight);
        }
    }
}
