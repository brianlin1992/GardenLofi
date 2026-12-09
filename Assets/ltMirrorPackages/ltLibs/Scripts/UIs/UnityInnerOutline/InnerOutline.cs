using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Adds an inward-only outline to a Unity UI Image.
/// The effect is implemented by a private material instance, not duplicated geometry.
///
/// Render On Top = false: the outline is composited into the Image itself, so child
///   graphics (drawn after the parent) cover it.
/// Render On Top = true: the Image keeps its own material and the outline is drawn by a
///   hidden overlay Image kept as the last child, so it renders above the Image's children.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(Image))]
[AddComponentMenu("UI/Effects/Inner Outline")]
public sealed class InnerOutline : MonoBehaviour
{
    private const string k_ShaderName = "UI/InnerOutline";
    private const string k_MaterialName = "Inner Outline (Instance)";
    private const string k_OverlayName = "__InnerOutlineOverlay";

    [SerializeField] private Color m_EffectColor = Color.black;
    [SerializeField] private Vector2 m_EffectDistance = new Vector2(1f, 1f);
    [SerializeField] private bool m_UseGraphicAlpha = true;
    [SerializeField, Range(0f, 1f)] private float m_AlphaThreshold = 0.1f;
    [SerializeField, Tooltip("Draw the outline with a hidden overlay child so it renders above this Image's children.")]
    private bool m_RenderOnTop = false;

    private Image m_Image;
    private Material m_OriginalMaterial;
    private Material m_InstanceMaterial;
    private Image m_Overlay;
    private bool m_InstalledOnTop;
    private bool m_HierarchyUpdatePending;
    private bool m_CoverMaskEdge;

    public Color effectColor
    {
        get => m_EffectColor;
        set { m_EffectColor = value; UpdateProperties(); }
    }

    /// <summary>Outline thickness in horizontal/vertical texture pixels (0 to 8).</summary>
    public Vector2 effectDistance
    {
        get => m_EffectDistance;
        set { m_EffectDistance = ClampDistance(value); UpdateProperties(); }
    }

    public bool useGraphicAlpha
    {
        get => m_UseGraphicAlpha;
        set { m_UseGraphicAlpha = value; UpdateProperties(); }
    }

    public float alphaThreshold
    {
        get => m_AlphaThreshold;
        set { m_AlphaThreshold = Mathf.Clamp01(value); UpdateProperties(); }
    }

    /// <summary>When true, the outline renders above this Image's child graphics.</summary>
    public bool renderOnTop
    {
        get => m_RenderOnTop;
        set
        {
            if (m_RenderOnTop == value) return;
            m_RenderOnTop = value;
            if (isActiveAndEnabled) Reinstall();
        }
    }

    /// <summary>
    /// Rebuilds the material and re-syncs the overlay from the current Image state.
    /// Use after changing the Image in ways the component cannot detect (e.g. adding/removing a Mask).
    /// </summary>
    [ContextMenu("Refresh")]
    public void Refresh()
    {
        if (!isActiveAndEnabled) return;
        if (m_Image == null) m_Image = GetComponent<Image>();
        Uninstall(destroyOverlay: !m_RenderOnTop);
        Install();
    }

    private static Vector2 ClampDistance(Vector2 distance) =>
        new Vector2(Mathf.Clamp(Mathf.Abs(distance.x), 0f, 8f),
                    Mathf.Clamp(Mathf.Abs(distance.y), 0f, 8f));

    // ------------------------------------------------------------------ lifecycle

    private void OnEnable()
    {
        m_Image = GetComponent<Image>();
        Install();
    }

    private void OnDisable() => Uninstall(destroyOverlay: false);

    private void OnDestroy() => Uninstall(destroyOverlay: true);

    private void OnValidate()
    {
        m_EffectDistance = ClampDistance(m_EffectDistance);
        m_AlphaThreshold = Mathf.Clamp01(m_AlphaThreshold);
        if (!isActiveAndEnabled) return;

        if (m_Image == null) m_Image = GetComponent<Image>();
        if (m_InstanceMaterial != null && m_InstalledOnTop == m_RenderOnTop)
        {
            UpdateProperties();
            return;
        }

#if UNITY_EDITOR
        // Mode switches touch the hierarchy, which is not allowed inside OnValidate.
        UnityEditor.EditorApplication.delayCall -= DeferredReinstall;
        UnityEditor.EditorApplication.delayCall += DeferredReinstall;
#endif
    }

#if UNITY_EDITOR
    private void DeferredReinstall()
    {
        if (this == null || !isActiveAndEnabled) return;
        Reinstall();
    }
#endif

    private void LateUpdate()
    {
        if (m_Overlay == null || m_Image == null) return;
        if (m_Overlay.enabled != m_Image.enabled) m_Overlay.enabled = m_Image.enabled;
        if (!IsOverlayLastSibling()) RequestHierarchyUpdate();
        if (ShouldCoverMaskEdge() != m_CoverMaskEdge) UpdateProperties();
    }

    private void OnTransformChildrenChanged()
    {
        if (m_InstalledOnTop && m_InstanceMaterial != null) RequestHierarchyUpdate();
    }

    // ------------------------------------------------------------------ install

    private void Reinstall()
    {
        Uninstall(destroyOverlay: !m_RenderOnTop);
        Install();
    }

    private void Install()
    {
        if (m_Image == null || m_InstanceMaterial != null) return;

        Shader shader = Shader.Find(k_ShaderName);
        if (shader == null)
        {
            Debug.LogError("InnerOutline: Could not find shader " + k_ShaderName + ". " +
                           "Import InnerOutline.shader into the project.", this);
            return;
        }

        m_InstanceMaterial = new Material(shader)
        {
            name = k_MaterialName,
            hideFlags = HideFlags.HideAndDontSave
        };
        m_InstalledOnTop = m_RenderOnTop;

        if (m_RenderOnTop)
        {
            // Reuse an overlay left over from a domain reload or a cloned hierarchy.
            if (m_Overlay == null) m_Overlay = FindExistingOverlay();
            m_Image.RegisterDirtyVerticesCallback(SyncOverlay);
            SyncOverlay();
            // Creating / reordering children is deferred: Unity forbids hierarchy
            // changes while the parent is being activated.
            RequestHierarchyUpdate();
        }
        else
        {
            Material current = m_Image.material;
            m_OriginalMaterial = IsOwnOrDefaultMaterial(current) ? null : current;
            m_Image.material = m_InstanceMaterial;
        }

        UpdateProperties();
    }

    private void Uninstall(bool destroyOverlay)
    {
        CancelHierarchyUpdate();

        if (m_Image != null)
        {
            m_Image.UnregisterDirtyVerticesCallback(SyncOverlay);
            if (m_InstanceMaterial != null && m_Image.material == m_InstanceMaterial)
                m_Image.material = m_OriginalMaterial;
        }

        if (m_Overlay != null)
        {
            if (destroyOverlay)
            {
                DestroyDeferred(m_Overlay.gameObject);
                m_Overlay = null;
            }
            else
            {
                m_Overlay.enabled = false;
            }
        }

        if (m_InstanceMaterial != null)
        {
            if (Application.isPlaying) Destroy(m_InstanceMaterial);
            else DestroyImmediate(m_InstanceMaterial);
        }

        m_InstanceMaterial = null;
        m_OriginalMaterial = null;
    }

    private bool IsOwnOrDefaultMaterial(Material material) =>
        material == null ||
        material == m_Image.defaultMaterial ||
        (material.name == k_MaterialName && material.shader != null && material.shader.name == k_ShaderName);

    private void UpdateProperties()
    {
        if (m_InstanceMaterial == null) return;

        m_InstanceMaterial.SetColor("_EffectColor", m_EffectColor);
        m_InstanceMaterial.SetVector("_EffectDistance", m_EffectDistance);
        m_InstanceMaterial.SetFloat("_UseGraphicAlpha", m_UseGraphicAlpha ? 1f : 0f);
        m_InstanceMaterial.SetFloat("_AlphaThreshold", m_AlphaThreshold);
        m_InstanceMaterial.SetFloat("_OutlineOnly", m_InstalledOnTop ? 1f : 0f);
        m_CoverMaskEdge = ShouldCoverMaskEdge();
        m_InstanceMaterial.SetFloat("_CoverMaskEdge", m_CoverMaskEdge ? 1f : 0f);

        if (m_InstalledOnTop)
        {
            if (m_Overlay != null) m_Overlay.SetMaterialDirty();
        }
        else if (m_Image != null)
        {
            m_Image.SetMaterialDirty();
        }
    }

    /// <summary>
    /// A Mask lets children draw wherever this Image's alpha &gt; 0.001, fully opaque.
    /// The overlay must then cover that whole area, or the children's outermost pixels leak.
    /// </summary>
    private bool ShouldCoverMaskEdge()
    {
        if (!m_InstalledOnTop) return false;
        Mask mask = GetComponent<Mask>();
        return mask != null && mask.MaskEnabled();
    }

    // ------------------------------------------------------------------ overlay

    private Image FindExistingOverlay()
    {
        Image found = null;
        Transform t = transform;
        for (int i = t.childCount - 1; i >= 0; i--)
        {
            Transform child = t.GetChild(i);
            if (child.name != k_OverlayName) continue;

            Image img = child.GetComponent<Image>();
            if (img != null && found == null) found = img;
            else DestroyDeferred(child.gameObject); // stray duplicate
        }
        return found;
    }

    private void RequestHierarchyUpdate()
    {
        if (m_HierarchyUpdatePending) return;
        m_HierarchyUpdatePending = true;
        Canvas.willRenderCanvases += ApplyHierarchyUpdate;
        // Make sure a canvas render (and therefore the callback) happens in edit mode too.
        if (m_Image != null) m_Image.SetVerticesDirty();
    }

    private void CancelHierarchyUpdate()
    {
        if (!m_HierarchyUpdatePending) return;
        m_HierarchyUpdatePending = false;
        Canvas.willRenderCanvases -= ApplyHierarchyUpdate;
    }

    private void ApplyHierarchyUpdate()
    {
        CancelHierarchyUpdate();
        if (this == null || !isActiveAndEnabled || !m_InstalledOnTop || m_InstanceMaterial == null) return;

        if (m_Overlay == null) m_Overlay = FindExistingOverlay() ?? CreateOverlay();
        if (!IsOverlayLastSibling()) m_Overlay.transform.SetAsLastSibling();
        SyncOverlay();
        UpdateProperties();
    }

    private bool IsOverlayLastSibling()
    {
        Transform t = m_Overlay.transform;
        return t.parent == transform && t.GetSiblingIndex() == transform.childCount - 1;
    }

    private Image CreateOverlay()
    {
        var go = new GameObject(k_OverlayName, typeof(RectTransform), typeof(Image), typeof(LayoutElement))
        {
            hideFlags = HideFlags.HideAndDontSave,
            layer = gameObject.layer
        };

        var rt = (RectTransform)go.transform;
        rt.SetParent(transform, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        rt.pivot = ((RectTransform)transform).pivot;

        // Don't let a LayoutGroup on this Image treat the overlay as a layout element.
        go.GetComponent<LayoutElement>().ignoreLayout = true;

        var image = go.GetComponent<Image>();
        image.raycastTarget = false;
        return image;
    }

    /// <summary>Mirror everything that affects the parent's mesh onto the overlay.</summary>
    private void SyncOverlay()
    {
        if (m_Overlay == null || m_Image == null) return;

        // Image/Graphic setters ignore unchanged values, so this is cheap when nothing changed.
        Image o = m_Overlay;
        o.sprite = m_Image.overrideSprite; // active sprite (override or base)
        o.type = m_Image.type;
        o.preserveAspect = m_Image.preserveAspect;
        o.fillCenter = m_Image.fillCenter;
        o.fillMethod = m_Image.fillMethod;
        o.fillAmount = m_Image.fillAmount;
        o.fillClockwise = m_Image.fillClockwise;
        o.fillOrigin = m_Image.fillOrigin;
        o.useSpriteMesh = m_Image.useSpriteMesh;
        o.pixelsPerUnitMultiplier = m_Image.pixelsPerUnitMultiplier;
        o.maskable = m_Image.maskable;
        o.color = m_Image.color;
        o.raycastTarget = false;
        o.material = m_InstanceMaterial;
        o.enabled = m_Image.enabled;
    }

    private static void DestroyDeferred(GameObject go)
    {
        if (go == null) return;
        // Rename so FindExistingOverlay never reuses an object that is about to be destroyed.
        go.name = k_OverlayName + " (destroyed)";
        if (Application.isPlaying)
        {
            Destroy(go);
            return;
        }
#if UNITY_EDITOR
        // DestroyImmediate is not allowed while the hierarchy is being (de)activated or destroyed.
        UnityEditor.EditorApplication.delayCall += () => { if (go != null) DestroyImmediate(go); };
#else
        DestroyImmediate(go);
#endif
    }
}

#if UNITY_EDITOR
[UnityEditor.CustomEditor(typeof(InnerOutline))]
[UnityEditor.CanEditMultipleObjects]
internal sealed class InnerOutlineEditor : UnityEditor.Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        UnityEditor.EditorGUILayout.Space();
        if (GUILayout.Button("Refresh"))
        {
            foreach (Object t in targets)
            {
                if (t is InnerOutline outline) outline.Refresh();
            }
            UnityEditor.SceneView.RepaintAll();
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }
    }
}
#endif
