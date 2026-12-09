using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Spectrum bars driven by the BGM. Draws every column in one mesh, so changing ColumnCount needs no child objects.
/// Must live under a Canvas. Low frequencies are on the left.
/// </summary>
public class AudioBGMVisualizer : MaskableGraphic
{
    public enum VisualType
    {
        Both, // grows from the center line
        Top,  // grows up from the bottom edge
        Down, // grows down from the top edge
    }

    const int SpectrumSize = 1024;
    const string BGMGroup = "BGM";
    const float SourceLookupInterval = 1f;

    [Tooltip("Leave empty to follow the BGM group of AudioControl")]
    public AudioSource Source;

    [Header("Layout")]
    [Min(1)] public int ColumnCount = 16;
    public VisualType Visual = VisualType.Both;
    [Min(0)] public float Spacing = 6f;
    [Range(0f, 1f)] public float MinHeight = 0.04f;

    [Header("Response")]
    [Min(1f)] public float MinFrequency = 60f;
    [Min(1f)] public float MaxFrequency = 12000f;
    [Tooltip("Loudness that reaches an empty bar")]
    public float FloorDb = -60f;
    [Tooltip("Loudness that reaches a full bar")]
    public float CeilingDb = -18f;
    [Tooltip("Extra gain at the right-most column, music is much quieter in the highs")]
    [Min(0f)] public float HighBoostDb = 18f;
    [Min(0f)] public float RiseSpeed = 12f;
    [Min(0f)] public float FallSpeed = 2.5f;

    readonly float[] spectrum = new float[SpectrumSize];
    float[] heights;
    float nextSourceLookup;

    void Update()
    {
        EnsureHeights();
        var source = GetSource();
        bool bPlaying = source != null && source.isPlaying;
        if (bPlaying)
            source.GetSpectrumData(spectrum, 0, FFTWindow.BlackmanHarris);

        bool bChanged = false;
        for (int i = 0; i < heights.Length; i++)
        {
            float target = bPlaying ? GetColumnLevel(i, source.volume) : 0f;
            float speed = target > heights[i] ? RiseSpeed : FallSpeed;
            // Unscaled so the bars keep moving while the game is paused, the music does too
            float height = Mathf.MoveTowards(heights[i], target, speed * Time.unscaledDeltaTime);
            bChanged |= height != heights[i];
            heights[i] = height;
        }

        if (bChanged)
            SetVerticesDirty();
    }

    AudioSource GetSource()
    {
        if (Source == null && Time.unscaledTime >= nextSourceLookup)
        {
            nextSourceLookup = Time.unscaledTime + SourceLookupInterval;
            // Not AudioControl.Instance, that spawns an empty AudioControl when the real one isn't loaded yet
            var control = FindObjectOfType<AudioControl>();
            var group = control != null ? control.GetGroupByCodename(BGMGroup) : null;
            if (group != null)
                Source = group.Source;
        }
        return Source;
    }

    float GetColumnLevel(int column, float volume)
    {
        float t0 = column / (float)ColumnCount;
        float t1 = (column + 1) / (float)ColumnCount;
        float binHz = AudioSettings.outputSampleRate * 0.5f / SpectrumSize;
        int first = Mathf.Clamp(Mathf.FloorToInt(GetFrequency(t0) / binHz), 0, SpectrumSize - 1);
        int last = Mathf.Clamp(Mathf.CeilToInt(GetFrequency(t1) / binHz), first + 1, SpectrumSize);

        float peak = 0f;
        for (int i = first; i < last; i++)
            peak = Mathf.Max(peak, spectrum[i]);

        // The spectrum is measured after the source volume, undo it so the option slider doesn't shrink the bars
        if (volume > 0f)
            peak /= volume;
        if (peak <= 0f)
            return 0f;

        float db = 20f * Mathf.Log10(peak) + HighBoostDb * t0;
        return Mathf.InverseLerp(FloorDb, CeilingDb, db);
    }

    // Columns are spaced evenly in octaves, otherwise the bass only gets the first column
    float GetFrequency(float t)
    {
        return MinFrequency * Mathf.Pow(MaxFrequency / MinFrequency, t);
    }

    void EnsureHeights()
    {
        int count = Mathf.Max(1, ColumnCount);
        if (heights == null || heights.Length != count)
            heights = new float[count];
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        EnsureHeights();

        var rect = rectTransform.rect;
        float columnWidth = (rect.width - Spacing * (heights.Length - 1)) / heights.Length;
        if (columnWidth <= 0f)
            return;

        for (int i = 0; i < heights.Length; i++)
        {
            float height = Mathf.Lerp(MinHeight, 1f, heights[i]) * rect.height;
            float xMin = rect.xMin + i * (columnWidth + Spacing);
            float yMin, yMax;
            switch (Visual)
            {
                case VisualType.Top:
                    yMin = rect.yMin;
                    yMax = rect.yMin + height;
                    break;
                case VisualType.Down:
                    yMin = rect.yMax - height;
                    yMax = rect.yMax;
                    break;
                default:
                    yMin = rect.center.y - height * 0.5f;
                    yMax = rect.center.y + height * 0.5f;
                    break;
            }
            AddColumn(vh, xMin, xMin + columnWidth, yMin, yMax);
        }
    }

    void AddColumn(VertexHelper vh, float xMin, float xMax, float yMin, float yMax)
    {
        int start = vh.currentVertCount;
        vh.AddVert(new Vector3(xMin, yMin), color, Vector2.zero);
        vh.AddVert(new Vector3(xMin, yMax), color, Vector2.up);
        vh.AddVert(new Vector3(xMax, yMax), color, Vector2.one);
        vh.AddVert(new Vector3(xMax, yMin), color, Vector2.right);
        vh.AddTriangle(start, start + 1, start + 2);
        vh.AddTriangle(start + 2, start + 3, start);
    }

#if UNITY_EDITOR
    protected override void OnValidate()
    {
        base.OnValidate();
        SetVerticesDirty();
    }
#endif
}
