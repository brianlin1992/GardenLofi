using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Text))]
public class LegacyTextMaximizer : MonoBehaviour
{
    public int minSize = 14;
    public int maxSize = 40;

    Text t;
    RectTransform rt;

    void Awake()
    {
        t = GetComponent<Text>();
        rt = GetComponent<RectTransform>();
        t.resizeTextForBestFit = false; // we do it ourselves
    }

    void OnEnable() => Fit();
    void OnRectTransformDimensionsChange() => Fit();

    public void Fit()
    {
        if (!isActiveAndEnabled) return;

        float w = rt.rect.width;
        float h = rt.rect.height;
        if (w <= 0 || h <= 0) return;

        // Ensure wrapping is allowed
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Truncate;

        // Binary search for best size
        int lo = minSize, hi = maxSize, best = minSize;
        var settings = t.GetGenerationSettings(new Vector2(w, h));

        while (lo <= hi)
        {
            int mid = (lo + hi) / 2;
            t.fontSize = mid;

            settings.fontSize = mid;
            settings.scaleFactor = 1f;

            float prefH = t.cachedTextGeneratorForLayout.GetPreferredHeight(t.text, settings) / t.pixelsPerUnit;
            // preferred height is the key constraint for multi-line
            if (prefH <= h + 0.01f)
            {
                best = mid;
                lo = mid + 1;
            }
            else
            {
                hi = mid - 1;
            }
        }

        t.fontSize = best;
    }
}
