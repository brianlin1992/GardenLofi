using UnityEngine;

/// <summary>
/// Head and eye look-at, plus right-hand pointing, through Animator IK (MASCOT_SYSTEM.md, section 8).
/// Targets are world positions, so camera turns change nothing. Weights ease over 0.3 s.
/// </summary>
public class MascotLook
{
    Vector3 target, handTarget;
    bool hasTarget, hasHand;
    float weight, handWeight;
    float until = float.MaxValue, handUntil;

    public bool HasTarget => hasTarget;

    /// <summary>Look at a point, for <paramref name="seconds"/> (or until cleared).</summary>
    public void LookAt(Vector3 world, float seconds = float.MaxValue)
    {
        target = world;
        hasTarget = true;
        until = seconds >= float.MaxValue ? float.MaxValue : Time.time + seconds;
    }

    public void Clear() => hasTarget = false;

    /// <summary>Right hand toward a point for a while (React_Point).</summary>
    public void Point(Vector3 world, float seconds)
    {
        handTarget = world;
        hasHand = true;
        handUntil = Time.time + seconds;
    }

    public void Tick(float dt)
    {
        if (hasTarget && Time.time > until) hasTarget = false;
        if (hasHand && Time.time > handUntil) hasHand = false;
        weight = Mathf.MoveTowards(weight, hasTarget ? 1f : 0f, dt / 0.3f);
        // Ease in, then hold, the way a point lands
        handWeight = Mathf.MoveTowards(handWeight, hasHand ? 0.6f : 0f, dt / 0.3f);
    }

    public void OnAnimatorIK(Animator animator)
    {
        if (weight > 0.001f)
        {
            animator.SetLookAtWeight(0.7f * weight, 0.2f, 0.8f, 1f, 0.5f);
            animator.SetLookAtPosition(target);
        }
        else animator.SetLookAtWeight(0f);

        if (handWeight > 0.001f)
        {
            // Stop the hand at arm's length along the direction of the target
            var shoulder = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            Vector3 from = shoulder != null ? shoulder.position : animator.transform.position + Vector3.up;
            var elbow = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var wrist = animator.GetBoneTransform(HumanBodyBones.RightHand);
            float reach = Vector3.Distance(from, elbow.position) + Vector3.Distance(elbow.position, wrist.position);
            Vector3 goal = from + (handTarget - from).normalized * reach;
            animator.SetIKPositionWeight(AvatarIKGoal.RightHand, handWeight);
            animator.SetIKPosition(AvatarIKGoal.RightHand, goal);
        }
        else animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 0f);
    }
}
