using Sirenix.OdinInspector;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[ExecuteAlways]
[AddComponentMenu("Layout/Tween Horizontal Layout Group")]
public class TweenHorizontalLayoutGroup : LayoutGroup
{
    [SerializeField] private float m_Spacing = 0f;
    [SerializeField] private float m_TweenDuration = 0.5f;

    private Coroutine tweenCoroutine;

    public float spacing
    {
        get => m_Spacing;
        set => SetProperty(ref m_Spacing, value);
    }

    public float TweenDuration
    {
        get => m_TweenDuration;
        set => SetProperty(ref m_TweenDuration, Mathf.Max(0f, value));
    }

    public override void CalculateLayoutInputHorizontal()
    {
        base.CalculateLayoutInputHorizontal();
    }

    public override void CalculateLayoutInputVertical()
    {
    }

    public override void SetLayoutHorizontal()
    {
        // Manual only
    }

    public override void SetLayoutVertical()
    {
        // Manual only
    }

    public void Trigger()
    {
        if (!IsActive())
            return;

        StopCurrentTween();

        if (Application.isPlaying)
        {
            tweenCoroutine = StartCoroutine(TweenToLiveTargets(m_TweenDuration));
        }
        else
        {
            TriggerImmediately();
        }
    }

    public void TriggerImmediately()
    {
        if (!IsActive())
            return;

        StopCurrentTween();
        ApplyTargetsImmediately(BuildTargets());
    }

    private List<ChildTarget> BuildTargets()
    {
        CalculateLayoutInputHorizontal();

        List<ChildTarget> targets = new List<ChildTarget>();

        float totalChildrenWidth = 0f;

        for (int i = 0; i < rectChildren.Count; i++)
        {
            RectTransform child = rectChildren[i];
            float childWidth = child.rect.width;

            totalChildrenWidth += childWidth;
            if (i > 0)
                totalChildrenWidth += m_Spacing;
        }

        float startX = GetStartOffset(0, totalChildrenWidth);

        for (int i = 0; i < rectChildren.Count; i++)
        {
            RectTransform child = rectChildren[i];

            float childWidth = child.rect.width;
            float childHeight = child.rect.height;

            float posY = GetStartOffset(1, childHeight);

            child.anchorMin = new Vector2(0f, 1f);
            child.anchorMax = new Vector2(0f, 1f);

            Vector2 targetAnchoredPos;
            targetAnchoredPos.x = startX + childWidth * child.pivot.x;
            targetAnchoredPos.y = -posY - childHeight * (1f - child.pivot.y);

            targets.Add(new ChildTarget
            {
                rect = child,
                to = targetAnchoredPos
            });

            startX += childWidth + m_Spacing;
        }

        return targets;
    }

    private void ApplyTargetsImmediately(List<ChildTarget> targets)
    {
        for (int i = 0; i < targets.Count; i++)
        {
            if (targets[i].rect == null)
                continue;

            targets[i].rect.anchoredPosition = targets[i].to;

#if UNITY_EDITOR
            if (!Application.isPlaying)
                UnityEditor.EditorUtility.SetDirty(targets[i].rect);
#endif
        }

#if UNITY_EDITOR
        if (!Application.isPlaying)
            UnityEditor.EditorUtility.SetDirty(this);
#endif
    }

    private IEnumerator TweenToLiveTargets(float duration)
    {
        if (duration <= 0f)
        {
            ApplyTargetsImmediately(BuildTargets());
            tweenCoroutine = null;
            yield break;
        }

        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            // Smooth "catch-up" factor per frame
            float eased = Mathf.SmoothStep(0f, 1f, t);

            List<ChildTarget> liveTargets = BuildTargets();

            for (int i = 0; i < liveTargets.Count; i++)
            {
                RectTransform rect = liveTargets[i].rect;
                if (rect == null)
                    continue;

                Vector2 current = rect.anchoredPosition;
                Vector2 target = liveTargets[i].to;

                rect.anchoredPosition = Vector2.Lerp(current, target, eased);
            }

            yield return null;
        }

        ApplyTargetsImmediately(BuildTargets());
        tweenCoroutine = null;
    }

    private void StopCurrentTween()
    {
        if (tweenCoroutine != null)
        {
            StopCoroutine(tweenCoroutine);
            tweenCoroutine = null;
        }
    }

    protected override void OnEnable()
    {
        base.OnEnable();
    }

    protected override void OnDisable()
    {
        StopCurrentTween();
        base.OnDisable();
    }

#if UNITY_EDITOR
    protected override void OnValidate()
    {
        base.OnValidate();
        m_TweenDuration = Mathf.Max(0f, m_TweenDuration);
    }

    [Button("Trigger Immediately")]
    private void ContextTriggerImmediately()
    {
        TriggerImmediately();
    }

    [Button("Trigger Tween")]
    private void ContextTrigger()
    {
        Trigger();
    }
#endif

    private struct ChildTarget
    {
        public RectTransform rect;
        public Vector2 to;
    }
}