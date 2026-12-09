using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class ScrollRectItemHelper : MonoBehaviour
{
    public ScrollRect scrollRect;
    [SerializeField, Min(0f)] private float padding = 8f;
    [SerializeField, Min(0.01f)] private float smoothDuration = 0.2f;

    private void Start()
    {
        if (scrollRect == null)
            scrollRect = GetComponent<ScrollRect>();
    }

    private Coroutine scrollCoroutine;

    /// <summary>
    /// Scrolls only when any part of the item is outside the viewport.
    /// Call this after selecting/focusing an item.
    /// </summary>
    public void ScrollToIfHidden(RectTransform item, bool smooth = true)
    {
        if (item == null || scrollRect == null || scrollRect.content == null)
            return;

        if (!item.IsChildOf(scrollRect.content))
        {
            Debug.LogWarning(
                $"{item.name} is not a child of {scrollRect.content.name}.",
                item);
            return;
        }

        Canvas.ForceUpdateCanvases();

        Vector2 requiredMovement = GetRequiredMovement(item);

        if (requiredMovement.sqrMagnitude <= 0.001f)
            return;

        if (scrollCoroutine != null)
            StopCoroutine(scrollCoroutine);

        if (smooth)
        {
            scrollCoroutine = StartCoroutine(
                MoveContentRoutine(requiredMovement));
        }
        else
        {
            MoveContent(requiredMovement);
        }
    }

    /// <summary>
    /// Useful when layout groups have not finished rebuilding yet.
    /// </summary>
    public IEnumerator ScrollToIfHiddenNextFrame(
        RectTransform item,
        bool smooth = true)
    {
        yield return null;

        LayoutRebuilder.ForceRebuildLayoutImmediate(scrollRect.content);
        Canvas.ForceUpdateCanvases();

        ScrollToIfHidden(item, smooth);
    }

    private Vector2 GetRequiredMovement(RectTransform item)
    {
        RectTransform viewport = GetViewport();

        Bounds itemBounds =
            RectTransformUtility.CalculateRelativeRectTransformBounds(
                viewport,
                item);

        Rect viewportRect = viewport.rect;

        float viewportLeft = viewportRect.xMin + padding;
        float viewportRight = viewportRect.xMax - padding;
        float viewportBottom = viewportRect.yMin + padding;
        float viewportTop = viewportRect.yMax - padding;

        Vector2 movement = Vector2.zero;

        if (scrollRect.horizontal)
        {
            bool hiddenLeft = itemBounds.min.x < viewportLeft;
            bool hiddenRight = itemBounds.max.x > viewportRight;

            if (hiddenLeft && !hiddenRight)
            {
                movement.x = viewportLeft - itemBounds.min.x;
            }
            else if (hiddenRight && !hiddenLeft)
            {
                movement.x = viewportRight - itemBounds.max.x;
            }
        }

        if (scrollRect.vertical)
        {
            bool hiddenBottom = itemBounds.min.y < viewportBottom;
            bool hiddenTop = itemBounds.max.y > viewportTop;

            if (hiddenBottom && !hiddenTop)
            {
                movement.y = viewportBottom - itemBounds.min.y;
            }
            else if (hiddenTop && !hiddenBottom)
            {
                movement.y = viewportTop - itemBounds.max.y;
            }
        }

        return ClampMovementToScrollBounds(movement);
    }
    private Vector2 ClampMovementToScrollBounds(Vector2 requestedMovement)
    {
        RectTransform viewport = GetViewport();

        Bounds contentBounds =
            RectTransformUtility.CalculateRelativeRectTransformBounds(
                viewport,
                scrollRect.content);

        Rect viewportRect = viewport.rect;

        Vector2 clampedMovement = requestedMovement;

        if (scrollRect.horizontal)
        {
            float contentWidth = contentBounds.size.x;
            float viewportWidth = viewportRect.width;

            if (contentWidth <= viewportWidth)
            {
                // The content cannot scroll on this axis.
                clampedMovement.x = 0f;
            }
            else
            {
                /*
                 * After movement:
                 *
                 * contentBounds.max.x + movement.x >= viewportRect.xMax
                 * contentBounds.min.x + movement.x <= viewportRect.xMin
                 */
                float minMovement =
                    viewportRect.xMax - contentBounds.max.x;

                float maxMovement =
                    viewportRect.xMin - contentBounds.min.x;

                clampedMovement.x = Mathf.Clamp(
                    clampedMovement.x,
                    minMovement,
                    maxMovement);
            }
        }
        else
        {
            clampedMovement.x = 0f;
        }

        if (scrollRect.vertical)
        {
            float contentHeight = contentBounds.size.y;
            float viewportHeight = viewportRect.height;

            if (contentHeight <= viewportHeight)
            {
                // The content cannot scroll on this axis.
                clampedMovement.y = 0f;
            }
            else
            {
                float minMovement =
                    viewportRect.yMax - contentBounds.max.y;

                float maxMovement =
                    viewportRect.yMin - contentBounds.min.y;

                clampedMovement.y = Mathf.Clamp(
                    clampedMovement.y,
                    minMovement,
                    maxMovement);
            }
        }
        else
        {
            clampedMovement.y = 0f;
        }

        return clampedMovement;
    }
    private RectTransform GetViewport()
    {
        return scrollRect.viewport != null
            ? scrollRect.viewport
            : scrollRect.GetComponent<RectTransform>();
    }
    private void MoveContent(Vector2 viewportLocalMovement)
    {
        RectTransform viewport = GetViewport();
        Transform contentParent = scrollRect.content.parent;

        Vector3 worldMovement =
            viewport.TransformVector(viewportLocalMovement);

        Vector3 parentLocalMovement =
            contentParent.InverseTransformVector(worldMovement);

        scrollRect.StopMovement();

        scrollRect.content.anchoredPosition +=
            (Vector2)parentLocalMovement;
    }

    private IEnumerator MoveContentRoutine(Vector2 requiredMovement)
    {
        float elapsed = 0f;
        Vector2 previousMovement = Vector2.zero;

        scrollRect.StopMovement();

        while (elapsed < smoothDuration)
        {
            elapsed += Time.unscaledDeltaTime;

            float progress = Mathf.Clamp01(elapsed / smoothDuration);
            float easedProgress = 1f - Mathf.Pow(1f - progress, 3f);

            Vector2 currentMovement =
                Vector2.Lerp(Vector2.zero, requiredMovement, easedProgress);

            Vector2 frameMovement =
                currentMovement - previousMovement;

            MoveContent(frameMovement);

            previousMovement = currentMovement;
            yield return null;
        }

        Vector2 remainingMovement =
            requiredMovement - previousMovement;

        MoveContent(remainingMovement);
        scrollCoroutine = null;
    }
}