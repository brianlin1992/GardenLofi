using System;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
using UnityEngine.SceneManagement;
#endif

[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
[AddComponentMenu("ChillLofi/FFD Mesh Modifier")]
public sealed class FfdMeshModifier : MonoBehaviour
{
    [SerializeField, HideInInspector] int resolution = 4;
    [SerializeField, HideInInspector] Vector3[] offsets = new Vector3[64];

    MeshFilter meshFilter;
    Mesh generatedMesh;
    Mesh generatedFrom;
    Mesh lastCheckedSource;
    FfdMeshDeformation deformation;
    int deformationResolution;
    bool playing;
    bool refreshPending = true;

#if UNITY_EDITOR
    GameObject preview;
    MeshRenderer originalRenderer;
    bool originalForceRenderingOff;
#endif

    public int Resolution => resolution;
    public int PointCount => offsets.Length;
    public Mesh SourceMesh
    {
        get
        {
            if (!meshFilter)
                meshFilter = GetComponent<MeshFilter>();

            Mesh assigned = meshFilter ? meshFilter.sharedMesh : null;
            return generatedMesh && assigned == generatedMesh ? generatedFrom : assigned;
        }
    }

    public bool HasDeformation
    {
        get
        {
            foreach (Vector3 offset in offsets)
            {
                if (offset.sqrMagnitude > 0f)
                    return true;
            }

            return false;
        }
    }

    public static bool SupportsMesh(Mesh mesh) => mesh && mesh.vertexCount > 0 && mesh.blendShapeCount == 0;

    public Vector3 GetRestPoint(int index)
    {
        Bounds bounds = GetLatticeBounds(SourceMesh);
        Vector3 cell = new(index % resolution, index / resolution % resolution, index / (resolution * resolution));
        return bounds.min + Vector3.Scale(bounds.size, cell / (resolution - 1));
    }

    public Vector3 GetPointOffset(int index) => offsets[index];

    public void SetPointOffset(int index, Vector3 offset)
    {
        offsets[index] = offset;
        refreshPending = true;
    }

    public void ResetLattice(int pointsPerAxis)
    {
        resolution = Mathf.Clamp(pointsPerAxis, 2, 4);
        offsets = new Vector3[resolution * resolution * resolution];
        ReleaseDerivedMesh();
        refreshPending = true;
    }

    // The symmetry plane passes through the center of the lattice in mesh-local space.
    public void MirrorOffsets(int axis, bool fromPositiveSide)
    {
        if (axis < 0 || axis > 2)
            throw new ArgumentOutOfRangeException(nameof(axis));

        int stride = axis == 0 ? 1 : axis == 1 ? resolution : resolution * resolution;
        for (int i = 0; i < offsets.Length; i++)
        {
            int coordinate = i / stride % resolution;
            int mirror = resolution - 1 - coordinate;
            if (coordinate == mirror)
            {
                offsets[i][axis] = 0f;
                continue;
            }

            if (fromPositiveSide ? coordinate < mirror : coordinate > mirror)
                continue;

            Vector3 reflected = offsets[i];
            reflected[axis] = -reflected[axis];
            offsets[i + (mirror - coordinate) * stride] = reflected;
        }

        refreshPending = true;
    }

    static Bounds GetLatticeBounds(Mesh source)
    {
        Bounds bounds = source.bounds;
        float minimumSize = Mathf.Max(bounds.size.magnitude * 0.02f, 0.0001f);
        bounds.size = Vector3.Max(bounds.size, Vector3.one * minimumSize);
        return bounds;
    }

    void OnEnable()
    {
        refreshPending = true;
#if UNITY_EDITOR
        Undo.undoRedoPerformed += RefreshMesh;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        if (!Application.IsPlaying(gameObject))
        {
            EditorApplication.QueuePlayerLoopUpdate();
            return;
        }
#endif
        RefreshMesh();
    }

    void OnDisable()
    {
#if UNITY_EDITOR
        Undo.undoRedoPerformed -= RefreshMesh;
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
#endif
        ReleaseDerivedMesh();
    }

    void OnValidate() => refreshPending = true;

    void LateUpdate()
    {
        if (refreshPending || lastCheckedSource != SourceMesh || (generatedMesh && playing != Application.IsPlaying(gameObject)))
            RefreshMesh();
    }

    public void RefreshMesh()
    {
        if (gameObject.scene.IsValid() && !gameObject.scene.isLoaded)
            return;

        refreshPending = false;
        Mesh source = SourceMesh;
        lastCheckedSource = source;
        bool isPlaying = Application.IsPlaying(gameObject);
        if (!isActiveAndEnabled || !gameObject.scene.isLoaded || !SupportsMesh(source) || !HasDeformation
            || (isPlaying && !source.isReadable))
        {
            ReleaseDerivedMesh();
            return;
        }

        if (generatedMesh && (source != generatedFrom || isPlaying != playing || deformationResolution != resolution))
            ReleaseDerivedMesh();

        try
        {
            if (!generatedMesh)
            {
                deformation = new FfdMeshDeformation(source, GetLatticeBounds(source), resolution);
                deformationResolution = resolution;
                generatedMesh = Instantiate(source);
                generatedMesh.name = source.name + " (FFD)";
                generatedMesh.hideFlags = HideFlags.HideAndDontSave;
                generatedMesh.MarkDynamic();
                generatedFrom = source;
                playing = isPlaying;
            }

            deformation.Apply(generatedMesh, offsets);
            if (playing)
                meshFilter.sharedMesh = generatedMesh;
#if UNITY_EDITOR
            else if (!preview)
                CreateEditorPreview();
#endif
        }
        catch (Exception exception)
        {
            ReleaseDerivedMesh();
            Debug.LogException(exception, this);
        }
    }

    void ReleaseDerivedMesh()
    {
#if UNITY_EDITOR
        if (originalRenderer)
            originalRenderer.forceRenderingOff = originalForceRenderingOff;
        if (preview)
            DestroyImmediate(preview);
        originalRenderer = null;
        preview = null;
#endif
        if (generatedMesh)
        {
            if (meshFilter && meshFilter.sharedMesh == generatedMesh)
                meshFilter.sharedMesh = generatedFrom;

            if (playing)
                Destroy(generatedMesh);
            else
                DestroyImmediate(generatedMesh);
        }

        generatedMesh = null;
        generatedFrom = null;
        deformation = null;
    }

    public Mesh CreateBakedMesh()
    {
        Mesh source = SourceMesh;
        Mesh result = Instantiate(source);
        try
        {
            new FfdMeshDeformation(source, GetLatticeBounds(source), resolution).Apply(result, offsets);
            result.hideFlags = HideFlags.None;
            return result;
        }
        catch
        {
            if (Application.IsPlaying(gameObject))
                Destroy(result);
            else
                DestroyImmediate(result);
            throw;
        }
    }

#if UNITY_EDITOR
    void CreateEditorPreview()
    {
        originalRenderer = GetComponent<MeshRenderer>();
        originalForceRenderingOff = originalRenderer.forceRenderingOff;
        preview = new GameObject("FFD Preview") { hideFlags = HideFlags.HideAndDontSave, layer = gameObject.layer };
        if (preview.scene != gameObject.scene)
            SceneManager.MoveGameObjectToScene(preview, gameObject.scene);
        preview.transform.SetParent(transform, false);
        preview.AddComponent<MeshFilter>().sharedMesh = generatedMesh;
        MeshRenderer renderer = preview.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = originalRenderer.sharedMaterials;
        renderer.shadowCastingMode = originalRenderer.shadowCastingMode;
        renderer.receiveShadows = originalRenderer.receiveShadows;
        renderer.lightProbeUsage = originalRenderer.lightProbeUsage;
        renderer.reflectionProbeUsage = originalRenderer.reflectionProbeUsage;
        renderer.probeAnchor = originalRenderer.probeAnchor;
        renderer.sortingLayerID = originalRenderer.sortingLayerID;
        renderer.sortingOrder = originalRenderer.sortingOrder;
        renderer.enabled = originalRenderer.enabled;
        renderer.forceRenderingOff = originalForceRenderingOff;

        if (originalRenderer.HasPropertyBlock())
        {
            var properties = new MaterialPropertyBlock();
            originalRenderer.GetPropertyBlock(properties);
            renderer.SetPropertyBlock(properties);
            int materialCount = renderer.sharedMaterials.Length;
            for (int i = 0; i < materialCount; i++)
            {
                originalRenderer.GetPropertyBlock(properties, i);
                renderer.SetPropertyBlock(properties, i);
            }
        }

        originalRenderer.forceRenderingOff = true;
    }

    void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingEditMode || state == PlayModeStateChange.ExitingPlayMode)
        {
            ReleaseDerivedMesh();
            refreshPending = true;
        }
        else
        {
            RefreshMesh();
        }
    }
#endif
}
