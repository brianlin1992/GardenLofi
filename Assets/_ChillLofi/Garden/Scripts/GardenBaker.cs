using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Turns every resting garden item into a 2D billboard while the camera angle holds still. The view is
/// orthographic, so a picture taken from the camera's own angle is pixel-identical to the mesh.
/// <para>Each item gets its own colour + depth bake. The billboard writes the item's real depth per
/// pixel, so fairies and other items still pass behind and in front of it correctly.</para>
/// <para>An item drops back to its 3D mesh while it moves (tweens, drags, punches) and is baked again
/// once it has been still for <see cref="SettleTime"/>. Rotating the camera drops every item to 3D; when
/// the rotation ends they are rebaked for the new angle, a few per frame. A zoom keeps the billboards
/// and rebakes them at the new resolution once it settles. Neighbours are rebaked when an item moves,
/// so the shadows and lantern light baked into them stay right.</para>
/// <para>Animation: an item can implement <see cref="IAnimatedBillboard"/> to have several frames
/// baked side by side in its texture; the billboard then plays them.</para>
/// </summary>
[DefaultExecutionOrder(10000)]
public class GardenBaker : MonoBehaviour
{
    /// <summary>Implemented by an item (on its root) that wants animation frames in its billboard.</summary>
    public interface IAnimatedBillboard
    {
        int FrameCount { get; }
        float FramesPerSecond { get; }
        /// <summary>Pose the item for frame <paramref name="frame"/> (0..FrameCount-1) before it is baked.</summary>
        void PoseFrame(int frame);
        /// <summary>Put the item back the way it was after baking.</summary>
        void EndPose();
    }

    public static GardenBaker Instance { get; private set; }

    [Tooltip("Off: everything renders as 3D meshes (to compare).")]
    public bool Billboards = true;
    [Tooltip("Seconds an item must rest before it becomes a billboard again.")]
    public float SettleTime = 0.4f;
    [Tooltip("Most items baked in one frame; the rest wait for the next frames.")]
    public int BakesPerFrame = 6;
    [Tooltip("Items this close to one that moved are rebaked (its shadow and light fall on them).")]
    public float NeighbourReach = 1.6f;
    public int MaxTextureSize = 1024;
    [Tooltip("Shadow map size used while baking. The map only covers one item, so 4096 keeps baked shadow edges perfectly clean.")]
    public int BakeShadowResolution = 4096;

    [Header("Live 3D shadows (rotating, dragging)")]
    [Tooltip("Fit the game camera's clip range and the shadow distance tightly around the garden, so the live shadow map isn't spread over empty space.")]
    public bool FitLiveShadows = true;
    [Tooltip("Shadow map size while any item is shown in 3D. Once everything is baked it drops back to the pipeline's own size (only fairies cast live shadows then).")]
    public int LiveShadowResolution = 4096;
    [Tooltip("Room around the garden that still gets shadows and isn't clipped (lifted or dropping items).")]
    public float LiveShadowPadding = 3f;

    /// <summary>Billboards showing now / items known.</summary>
    public int BillboardCount { get; private set; }
    public int ItemCount => entries.Count;
    /// <summary>Items baked since the start (for testing).</summary>
    public int TotalBakes { get; private set; }

    class Entry
    {
        public GardenItem Item;
        public readonly List<Renderer> Renderers = new List<Renderer>();
        public readonly List<Transform> Transforms = new List<Transform>();
        public readonly List<Light> Lights = new List<Light>();
        public float LastChange;
        public int Signature;
        public bool Baked, Dirty = true, Seen, Changed = true, NeighboursCleared;
        public Bounds Bounds;
        public Vector3 BakedPosition;
        public RenderTexture Color, Depth, Shade; // Shade: the same view with the sun blocked (for live shadows)
        public Mesh Quad;
        public MeshRenderer QuadRenderer;
        public int Frames = 1;
        public float Fps;
        public bool Bakeable;
    }

    readonly Dictionary<GardenItem, Entry> entries = new Dictionary<GardenItem, Entry>();
    readonly List<Entry> order = new List<Entry>();
    readonly Dictionary<Renderer, Entry> rendererOwner = new Dictionary<Renderer, Entry>();
    readonly Dictionary<Light, Entry> lightOwner = new Dictionary<Light, Entry>();
    readonly List<GardenItem> itemScratch = new List<GardenItem>();
    readonly List<Renderer> rendererScratch = new List<Renderer>();
    readonly List<Material> materialScratch = new List<Material>();
    readonly List<Entry> queue = new List<Entry>();
    readonly Dictionary<int, Material[]> depthArrays = new Dictionary<int, Material[]>();

    GardenDesigner designer;
    Camera bakeCam;
    UniversalAdditionalCameraData bakeData;
    Material quadMat, depthMat;
    MaterialPropertyBlock mpbField;
    // Created on use: a script reload during Play Mode keeps the component but not this (unserializable) block.
    MaterialPropertyBlock mpb => mpbField ??= new MaterialPropertyBlock();
    Transform quadRoot;
    Quaternion bakedRotation, lastRotation;
    float bakedPixel, lastPixel, viewStillSince, zoomStillSince;
    int frame, signatureCursor;
    bool rescanAll = true, checkAllSignatures;

    static readonly int BakeColorId = Shader.PropertyToID("_BakeColor");
    static readonly int BakeShadeId = Shader.PropertyToID("_BakeShade");
    static readonly int BakeDepthId = Shader.PropertyToID("_BakeDepth");
    static readonly int BakeSizeId = Shader.PropertyToID("_BakeSize");
    static readonly int BakeForwardId = Shader.PropertyToID("_BakeForward");
    static readonly int FrameRectId = Shader.PropertyToID("_FrameRect");
    static readonly int PlaneId = Shader.PropertyToID("_GardenBakePlane");
    static readonly int PlaneForwardId = Shader.PropertyToID("_GardenBakeForward");

    // ------------------------------------------------------------------ public hooks

    /// <summary>Rebake an item whose look changed in a way the baker can't see (property blocks).</summary>
    public static void Invalidate(GardenItem item)
    {
        if (Instance == null || item == null) return;
        if (Instance.entries.TryGetValue(item, out var e)) e.Dirty = true;
    }

    /// <summary>Rebake everything within <paramref name="radius"/> of a point (a light changed, say).</summary>
    public static void InvalidateNear(Vector3 position, float radius)
    {
        if (Instance == null) return;
        var b = new Bounds(position, Vector3.one * radius * 2f);
        foreach (var e in Instance.order) if (e.Bounds.Intersects(b)) e.Dirty = true;
    }

    // ------------------------------------------------------------------ lifecycle

    void Awake()
    {
        Instance = this;
        designer = GetComponent<GardenDesigner>();
        if (GardenPerformance.HasArg("-gardenNoBillboards")) { Billboards = false; FitLiveShadows = false; enabled = false; }
        var quadShader = Resources.Load<Shader>("GardenImpostor");
        var depthShader = Resources.Load<Shader>("GardenImpostorDepth");
        if (quadShader == null || depthShader == null)
        {
            Debug.LogWarning("[GardenBaker] Billboard shaders missing; staying 3D");
            enabled = false;
            return;
        }
        quadMat = new Material(quadShader) { name = "GardenBillboard" };
        depthMat = new Material(depthShader) { name = "GardenBillboardDepth" };
        mpbField = new MaterialPropertyBlock();

        var camGo = new GameObject("BillboardBakeCamera") { hideFlags = HideFlags.HideAndDontSave };
        bakeCam = camGo.AddComponent<Camera>();
        bakeCam.enabled = false;
        bakeCam.orthographic = true;
        bakeCam.clearFlags = CameraClearFlags.SolidColor;
        bakeCam.backgroundColor = new Color(0f, 0f, 0f, 0f);
        bakeCam.allowMSAA = false;
        bakeCam.allowHDR = false;
        bakeData = bakeCam.GetUniversalAdditionalCameraData();
        bakeData.renderPostProcessing = false;
        bakeData.antialiasing = AntialiasingMode.None;
        bakeData.requiresDepthOption = CameraOverrideOption.Off;
        bakeData.requiresColorOption = CameraOverrideOption.Off;

        quadRoot = new GameObject("GardenBillboards").transform;
        RenderPipelineManager.beginCameraRendering += OnBeginCamera;
        RenderPipelineManager.endCameraRendering += OnEndCamera;
    }

    void OnEnable()
    {
        sceneViewShowsBillboards = SceneViewShowsBillboards;
        if (designer != null) designer.OnStateChanged += OnStateChanged;
    }

    void OnDisable()
    {
        RestoreLiveShadows();
        if (designer != null) designer.OnStateChanged -= OnStateChanged;
        foreach (var e in order) ShowMesh(e);
        BillboardCount = 0;
    }

    void OnDestroy()
    {
        RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
        RenderPipelineManager.endCameraRendering -= OnEndCamera;
        foreach (var e in order) Release(e);
        if (bakeCam != null) Destroy(bakeCam.gameObject);
        if (quadRoot != null) Destroy(quadRoot.gameObject);
        if (Instance == this) Instance = null;
    }

    void OnStateChanged() => checkAllSignatures = true;

    // ------------------------------------------------------------------ per frame

    void LateUpdate()
    {
        var cam = designer != null && designer.Cam != null ? designer.Cam : Camera.main;
        if (cam == null || designer.ModulesContainer == null) return;
        float now = Time.unscaledTime;
        frame++;

        if (rescanAll || frame % 15 == 0) Rescan(now);

        // Camera: rotating drops to 3D, a settled new angle or zoom rebakes.
        Quaternion rot = cam.transform.rotation;
        float pixel = PixelSize(cam);
        if (Quaternion.Angle(rot, lastRotation) > 0.0005f) viewStillSince = now;
        if (Mathf.Abs(pixel - lastPixel) > pixel * 1e-4f) zoomStillSince = now;
        lastRotation = rot;
        lastPixel = pixel;
        bool angleChanged = Quaternion.Angle(rot, bakedRotation) > 0.0005f;
        if (angleChanged || !Billboards)
            foreach (var e in order) if (e.Baked) Drop(e, false);
        bool viewReady = Billboards && now - viewStillSince > 0.05f && now - zoomStillSince > 0.15f;
        if (viewReady && (angleChanged || Mathf.Abs(pixel - bakedPixel) > bakedPixel * 0.01f))
        {
            bakedRotation = rot;
            bakedPixel = pixel;
            foreach (var e in order) e.Dirty = true;
        }

        // Look changes (materials, children, lights), a few items per frame or all after a state change.
        int checks = checkAllSignatures ? order.Count : Mathf.Min(order.Count, 6);
        checkAllSignatures = false;
        for (int i = 0; i < checks && order.Count > 0; i++)
        {
            signatureCursor = (signatureCursor + 1) % order.Count;
            CheckSignature(order[signatureCursor], now);
        }

        // Movement
        queue.Clear();
        foreach (var e in order)
        {
            if (e.Item == null) { rescanAll = true; continue; }
            if (Moved(e)) e.LastChange = now;
            bool resting = e.Bakeable && now - e.LastChange >= SettleTime && e.Item != designer.Moving;
            if (!resting)
            {
                if (e.Baked) Drop(e, false);
                // Moved away from where it was baked: neighbours lose its old shadow/light.
                if (!e.NeighboursCleared && (e.Item.transform.position - e.BakedPosition).sqrMagnitude > 0.01f)
                {
                    e.NeighboursCleared = true;
                    InvalidateNeighbours(e);
                }
                e.Changed = true;
                continue;
            }
            if (viewReady && (!e.Baked || e.Dirty)) queue.Add(e);
        }

        if (queue.Count > 0) BakeQueued(cam, now);
        BillboardCount = 0;
        foreach (var e in order) if (e.Baked) BillboardCount++;
        UpdateLiveShadows(cam, frame % 15 == 0);
    }

    // ------------------------------------------------------------------ live shadows

    Bounds gardenBounds;
    bool haveGardenBounds;
    Camera liveCam;
    float restoreNear, restoreFar;
    UniversalRenderPipelineAsset liveUrp;
    int restoreResolution;
    float restoreDistance, restoreBorder;

    // URP spreads the one shadow cascade over the camera's view from the near plane out to the shadow
    // distance. The garden only fills a small slice of that, so clip the camera to a sphere around the
    // garden and end the shadow distance there too: the same shadow map then covers a fraction of the
    // space, and 3D shadows come out several times sharper. The sphere doesn't change while turning,
    // so shadows don't swim during a rotation.
    void UpdateLiveShadows(Camera cam, bool refreshBounds)
    {
        if (!FitLiveShadows) { RestoreLiveShadows(); return; }
        if (refreshBounds || !haveGardenBounds)
        {
            haveGardenBounds = false;
            foreach (var e in order)
            {
                if (e.Item == null || e.Renderers.Count == 0) continue;
                var b = BoundsOf(e);
                if (!haveGardenBounds) { gardenBounds = b; haveGardenBounds = true; }
                else gardenBounds.Encapsulate(b);
            }
        }
        if (!haveGardenBounds) return;

        if (liveCam != cam)
        {
            RestoreLiveCamera();
            liveCam = cam;
            restoreNear = cam.nearClipPlane;
            restoreFar = cam.farClipPlane;
        }
        float radius = gardenBounds.extents.magnitude + LiveShadowPadding;
        Vector3 toCenter = gardenBounds.center - cam.transform.position;
        float depth = Vector3.Dot(toCenter, cam.transform.forward);
        cam.nearClipPlane = Mathf.Max(0.3f, depth - radius);
        // Shadows fade by straight-line distance from the camera, so reach past the farthest garden point.
        cam.farClipPlane = Mathf.Max(cam.nearClipPlane + 1f, toCenter.magnitude + radius);

        var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (urp != liveUrp)
        {
            RestoreLiveUrp();
            liveUrp = urp;
            if (urp == null) return;
            restoreResolution = urp.mainLightShadowmapResolution;
            restoreDistance = urp.shadowDistance;
            restoreBorder = urp.cascadeBorder;
        }
        if (urp == null) return;
        urp.shadowDistance = cam.farClipPlane;
        urp.cascadeBorder = 0f; // no fade band: everything inside the far plane is fully shadowed
        bool any3D = false;
        foreach (var e in order) if (e.Bakeable && !e.Baked) { any3D = true; break; }
        urp.mainLightShadowmapResolution = any3D ? LiveShadowResolution : restoreResolution;
    }

    void RestoreLiveShadows()
    {
        RestoreLiveCamera();
        RestoreLiveUrp();
    }

    void RestoreLiveCamera()
    {
        if (liveCam != null)
        {
            liveCam.nearClipPlane = restoreNear;
            liveCam.farClipPlane = restoreFar;
        }
        liveCam = null;
    }

    void RestoreLiveUrp()
    {
        // The pipeline is an asset: put its saved values back so nothing changes on disk.
        if (liveUrp != null)
        {
            liveUrp.mainLightShadowmapResolution = restoreResolution;
            liveUrp.shadowDistance = restoreDistance;
            liveUrp.cascadeBorder = restoreBorder;
        }
        liveUrp = null;
    }

    static float PixelSize(Camera cam) => 2f * cam.orthographicSize / Mathf.Max(1, cam.pixelHeight);

    // ------------------------------------------------------------------ tracking

    void Rescan(float now)
    {
        rescanAll = false;
        foreach (var e in order) e.Seen = false;
        designer.ModulesContainer.GetComponentsInChildren(false, itemScratch);
        foreach (var item in itemScratch)
        {
            if (!entries.TryGetValue(item, out var e))
            {
                e = new Entry { Item = item, LastChange = now };
                entries.Add(item, e);
                order.Add(e);
                CollectParts(e);
                e.Signature = Signature(e);
                e.Bounds = BoundsOf(e);
            }
            e.Seen = true;
        }
        for (int i = order.Count - 1; i >= 0; i--)
        {
            var e = order[i];
            if (e.Seen && e.Item != null) continue;
            InvalidateNeighbours(e);
            Release(e);
            if (e.Item != null) ShowMesh(e);
            entries.Remove(e.Item);
            order.RemoveAt(i);
        }
        RebuildOwners();
    }

    void RebuildOwners()
    {
        rendererOwner.Clear();
        lightOwner.Clear();
        foreach (var e in order)
        {
            foreach (var r in e.Renderers) if (r != null) rendererOwner[r] = e;
            foreach (var l in e.Lights) if (l != null) lightOwner[l] = e;
        }
    }

    /// <summary>Renderers, transforms and lights that belong to this item (not to coins resting on it).</summary>
    void CollectParts(Entry e)
    {
        bool wasBaked = e.Baked;
        if (wasBaked) ShowMesh(e);
        e.Renderers.Clear();
        e.Transforms.Clear();
        e.Lights.Clear();
        e.Bakeable = true;
        e.Transforms.Add(e.Item.transform);
        e.Item.GetComponentsInChildren(false, rendererScratch);
        foreach (var r in rendererScratch)
        {
            if (!(r is MeshRenderer || r is SkinnedMeshRenderer)) continue; // particles, lines stay live
            if (r.name == "__outline") continue;
            if (r.GetComponentInParent<GardenItem>() != e.Item) continue;
            e.Renderers.Add(r);
            e.Transforms.Add(r.transform);
            r.GetSharedMaterials(materialScratch);
            foreach (var m in materialScratch)
                if (m == null || m.renderQueue >= (int)RenderQueue.AlphaTest + 50) e.Bakeable = false; // see-through ghosts stay live
        }
        foreach (var l in e.Item.GetComponentsInChildren<Light>(false))
            if (l.GetComponentInParent<GardenItem>() == e.Item) e.Lights.Add(l);
        if (e.Renderers.Count == 0) e.Bakeable = false;
        foreach (var t in e.Transforms) t.hasChanged = false;
        if (wasBaked && e.Bakeable) HideMesh(e);
        if (!e.Bakeable && wasBaked) Drop(e, false);
        RebuildOwners();
    }

    int Signature(Entry e)
    {
        unchecked
        {
            int h = 17;
            e.Item.GetComponentsInChildren(false, rendererScratch);
            foreach (var r in rendererScratch)
            {
                if (r.name == "__outline" || !(r is MeshRenderer || r is SkinnedMeshRenderer)) continue;
                if (r.GetComponentInParent<GardenItem>() != e.Item) continue; // coins resting on it
                h = h * 31 + r.GetInstanceID();
                h = h * 31 + (r.enabled ? 1 : 0);
                r.GetSharedMaterials(materialScratch);
                foreach (var m in materialScratch) h = h * 31 + (m != null ? m.GetInstanceID() : 0);
            }
            foreach (var l in e.Lights) if (l != null) h = h * 31 + (l.enabled ? 3 : 5);
            return h;
        }
    }

    void CheckSignature(Entry e, float now)
    {
        if (e.Item == null) return;
        int s = Signature(e);
        if (s == e.Signature) return;
        e.Signature = s;
        CollectParts(e);
        e.Dirty = true;
        e.Changed = true;
    }

    bool Moved(Entry e)
    {
        bool moved = false;
        for (int i = 0; i < e.Transforms.Count; i++)
        {
            var t = e.Transforms[i];
            if (t == null) { moved = true; rescanAll = true; continue; }
            if (t.hasChanged) { moved = true; t.hasChanged = false; }
        }
        if (moved && e.Item != null) e.Bounds = BoundsOf(e);
        return moved;
    }

    static Bounds BoundsOf(Entry e)
    {
        bool any = false;
        var b = new Bounds(e.Item.transform.position, Vector3.zero);
        foreach (var r in e.Renderers)
        {
            if (r == null) continue;
            if (!any) { b = r.bounds; any = true; }
            else b.Encapsulate(r.bounds);
        }
        return b;
    }

    void InvalidateNeighbours(Entry e)
    {
        var b = e.Bounds;
        float reach = NeighbourReach;
        foreach (var l in e.Lights) if (l != null && l.type != LightType.Directional) reach = Mathf.Max(reach, l.range);
        b.Expand(reach * 2f);
        Bounds footprint = bakingPass ? ShadowFootprint(e) : default;
        bool lit = false;
        foreach (var l in e.Lights) if (l != null && l.type != LightType.Directional && l.enabled) lit = true;
        foreach (var o in order)
            if (o != e && o.Bounds.Intersects(b))
            {
                o.Dirty = true;
                // Same frame only where the item's shadow (or its own light) lands; the rest refresh within the normal budget.
                if (bakingPass && (lit || o.Bounds.Intersects(footprint)) && !followUps.Contains(o)) followUps.Add(o);
            }
    }

    // The item's bounds swept along the sun down to the ground: everything its shadow can touch.
    Bounds ShadowFootprint(Entry e)
    {
        Bounds f = e.Bounds;
        Light sun = RenderSettings.sun;
        if (sun == null && sceneLights != null)
            foreach (var l in sceneLights) if (l != null && l.type == LightType.Directional) { sun = l; break; }
        if (sun != null)
        {
            Vector3 dir = sun.transform.forward;
            float groundY = haveGardenBounds ? gardenBounds.min.y : f.min.y - 2f;
            float t = dir.y < -0.05f ? Mathf.Min(20f, (f.max.y - groundY) / -dir.y) : 20f;
            f.Encapsulate(f.min + dir * t);
            f.Encapsulate(f.max + dir * t);
        }
        f.Expand(0.1f);
        return f;
    }

    // Neighbours of an item baked in this pass. They must re-bake in the same frame: the item's mesh
    // (and with it its live shadow) is hidden at the end of the frame, so a neighbour still showing an
    // image baked without the item would lose the item's shadow for a frame.
    readonly List<Entry> followUps = new List<Entry>();
    bool bakingPass;

    // ------------------------------------------------------------------ showing

    void HideMesh(Entry e)
    {
        foreach (var r in e.Renderers) if (r != null) r.forceRenderingOff = true;
        if (e.QuadRenderer != null) e.QuadRenderer.enabled = true;
    }

    void ShowMesh(Entry e)
    {
        foreach (var r in e.Renderers) if (r != null) r.forceRenderingOff = false;
        if (e.QuadRenderer != null) e.QuadRenderer.enabled = false;
    }

    void Drop(Entry e, bool keepTextures)
    {
        e.Baked = false;
        ShowMesh(e);
    }

    void Release(Entry e)
    {
        if (e.Color != null) { e.Color.Release(); Destroy(e.Color); }
        if (e.Depth != null) { e.Depth.Release(); Destroy(e.Depth); }
        if (e.Shade != null) { e.Shade.Release(); Destroy(e.Shade); }
        if (e.Quad != null) Destroy(e.Quad);
        if (e.QuadRenderer != null) Destroy(e.QuadRenderer.gameObject);
        e.Color = e.Depth = e.Shade = null;
    }

    /// <summary>
    /// Editor only: when on, the Scene view shows the billboard quads (what the game draws) instead of
    /// the 3D meshes. Toggle with ChillLofi > Garden > Scene View Shows Billboards, or the checkbox on this
    /// component. Remembered between sessions.
    /// </summary>
    public static bool SceneViewShowsBillboards
    {
        get
        {
#if UNITY_EDITOR
            if (sceneViewPref < 0) sceneViewPref = UnityEditor.EditorPrefs.GetBool(SceneViewPrefKey, false) ? 1 : 0;
            return sceneViewPref == 1;
#else
            return false;
#endif
        }
        set
        {
#if UNITY_EDITOR
            sceneViewPref = value ? 1 : 0;
            UnityEditor.EditorPrefs.SetBool(SceneViewPrefKey, value);
            UnityEditor.SceneView.RepaintAll();
#endif
        }
    }
    const string SceneViewPrefKey = "ChillLofi.Garden.SceneViewShowsBillboards";
    static int sceneViewPref = -1;

    [Tooltip("Editor only: the Scene view shows the billboards instead of the 3D meshes.")]
    [SerializeField] bool sceneViewShowsBillboards;

    void OnValidate()
    {
        if (Application.isPlaying && sceneViewShowsBillboards != SceneViewShowsBillboards)
            SceneViewShowsBillboards = sceneViewShowsBillboards;
    }

    // The scene view (editor) sees the real meshes, unless asked to show the billboards.
    readonly List<Entry> hiddenForOtherCamera = new List<Entry>();
    void OnBeginCamera(ScriptableRenderContext ctx, Camera c)
    {
        if (c.cameraType != CameraType.SceneView || SceneViewShowsBillboards) return;
        hiddenForOtherCamera.Clear();
        foreach (var e in order) if (e.Baked) { ShowMesh(e); hiddenForOtherCamera.Add(e); }
    }

    void OnEndCamera(ScriptableRenderContext ctx, Camera c)
    {
        if (c.cameraType != CameraType.SceneView) return;
        foreach (var e in hiddenForOtherCamera) if (e.Baked) HideMesh(e);
        hiddenForOtherCamera.Clear();
    }

    // ------------------------------------------------------------------ baking

    Renderer[] sceneRenderers;
    bool[] savedOff;
    ShadowCastingMode[] savedShadow;
    Light[] sceneLights;
    bool[] savedLight;

    void BakeQueued(Camera cam, float now)
    {
        // Who is resting decides who may cast shadows into the bakes.
        sceneRenderers = FindObjectsByType<Renderer>(FindObjectsSortMode.None);
        savedOff = new bool[sceneRenderers.Length];
        savedShadow = new ShadowCastingMode[sceneRenderers.Length];
        for (int i = 0; i < sceneRenderers.Length; i++)
        {
            savedOff[i] = sceneRenderers[i].forceRenderingOff;
            savedShadow[i] = sceneRenderers[i].shadowCastingMode;
        }
        sceneLights = FindObjectsByType<Light>(FindObjectsSortMode.None);
        savedLight = new bool[sceneLights.Length];
        for (int i = 0; i < sceneLights.Length; i++)
        {
            var l = sceneLights[i];
            savedLight[i] = l.enabled;
            if (l.type == LightType.Directional) continue;
            // Only lights on resting items are baked in; moving ones (fairies, a dragged lantern) would leave stale glow.
            bool keep = lightOwner.TryGetValue(l, out var owner) && IsResting(owner, now);
            if (!keep) l.enabled = false;
        }

        // Bakes happen rarely, so they can afford a sharp shadow map: no jaggies on baked shadows.
        var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        int savedShadowRes = urp != null ? urp.mainLightShadowmapResolution : 0;
        if (urp != null) urp.mainLightShadowmapResolution = BakeShadowResolution;

        int done = 0;
        followUps.Clear();
        bakingPass = true;
        foreach (var e in queue)
        {
            if (done >= BakesPerFrame) break;
            if (e.Item != null && Bake(e, cam, now)) done++;
        }
        // Over the per-frame budget on purpose: a few extra bakes beat a frame without the shadow.
        for (int i = 0; i < followUps.Count; i++)
        {
            var o = followUps[i];
            if (o.Item != null && o.Dirty && IsResting(o, now)) Bake(o, cam, now);
        }
        bakingPass = false;
        if (urp != null) urp.mainLightShadowmapResolution = savedShadowRes;

        for (int i = 0; i < sceneRenderers.Length; i++)
        {
            if (sceneRenderers[i] == null) continue;
            sceneRenderers[i].forceRenderingOff = savedOff[i];
            sceneRenderers[i].shadowCastingMode = savedShadow[i];
        }
        for (int i = 0; i < sceneLights.Length; i++) if (sceneLights[i] != null) sceneLights[i].enabled = savedLight[i];
        // Freshly baked entries were stored as "shown" above; hide their meshes now.
        foreach (var e in queue) if (e.Baked) HideMesh(e);
        foreach (var e in followUps) if (e.Baked) HideMesh(e);
        followUps.Clear();
    }

    bool IsResting(Entry e, float now) => e.Bakeable && now - e.LastChange >= SettleTime && e.Item != designer.Moving;

    bool Bake(Entry e, Camera cam, float now)
    {
        if (e.Item == null || e.Renderers.Count == 0) return false;
        e.Bounds = BoundsOf(e);
        Bounds b = e.Bounds;

        Quaternion rot = cam.transform.rotation;
        Vector3 R = rot * Vector3.right, U = rot * Vector3.up, F = rot * Vector3.forward;
        float s = PixelSize(cam);

        // Line the bake up with the screen's pixel grid so the billboard maps 1:1 onto pixels.
        Vector3 cp = cam.transform.position;
        float offX = Mod(Vector3.Dot(cp, R) - cam.pixelWidth * 0.5f * s, s);
        float offY = Mod(Vector3.Dot(cp, U) - cam.pixelHeight * 0.5f * s, s);
        float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
        for (int i = 0; i < 8; i++)
        {
            Vector3 c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
            float x = Vector3.Dot(c, R), y = Vector3.Dot(c, U);
            minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x);
            minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y);
        }
        minX = offX + (Mathf.Floor((minX - offX) / s) - 1f) * s;
        maxX = offX + (Mathf.Ceil((maxX - offX) / s) + 1f) * s;
        minY = offY + (Mathf.Floor((minY - offY) / s) - 1f) * s;
        maxY = offY + (Mathf.Ceil((maxY - offY) / s) + 1f) * s;

        var anim = e.Item.GetComponent<IAnimatedBillboard>();
        int frames = anim != null ? Mathf.Max(1, anim.FrameCount) : 1;
        int w = Mathf.Max(1, Mathf.RoundToInt((maxX - minX) / s));
        int h = Mathf.Max(1, Mathf.RoundToInt((maxY - minY) / s));
        if (w * frames > MaxTextureSize || h > MaxTextureSize)
        {
            float k = Mathf.Max(w * frames / (float)MaxTextureSize, h / (float)MaxTextureSize);
            w = Mathf.Max(1, Mathf.FloorToInt(w / k));
            h = Mathf.Max(1, Mathf.FloorToInt(h / k));
        }
        EnsureTextures(e, w * frames, h);

        float planeDepth = Vector3.Dot(b.center, F);
        Vector3 center = R * ((minX + maxX) * 0.5f) + U * ((minY + maxY) * 0.5f) + F * planeDepth;
        float dist = b.extents.magnitude + 1f;
        // URP fits the shadow map to this camera's view from the near plane out to min(shadow distance,
        // far plane), and fades shadows that are far from the camera. A short view just around the item
        // packs the whole shadow map onto it (very sharp), and every point of the item stays well
        // inside the fade-free range (farthest point is about 4.3 x dist away, fading starts at 0.8 x far).
        float back = dist * 3f;
        bakeCam.transform.SetPositionAndRotation(center - F * back, rot);
        bakeCam.orthographicSize = (maxY - minY) * 0.5f;
        bakeCam.nearClipPlane = back - dist;
        bakeCam.farClipPlane = back + dist * 3f;
        bakeCam.cullingMask = cam.cullingMask;
        Shader.SetGlobalVector(PlaneId, center);
        Shader.SetGlobalVector(PlaneForwardId, F);

        RenderTexture colorTmp = null, depthTmp = null, shadeTmp = null;
        if (frames > 1)
        {
            colorTmp = RenderTexture.GetTemporary(ColorDesc(w, h));
            depthTmp = RenderTexture.GetTemporary(DepthDesc(w, h));
            shadeTmp = RenderTexture.GetTemporary(ColorDesc(w, h));
        }
        for (int f = 0; f < frames; f++)
        {
            anim?.PoseFrame(f);
            var colorTarget = frames > 1 ? colorTmp : e.Color;
            var depthTarget = frames > 1 ? depthTmp : e.Depth;
            var shadeTarget = frames > 1 ? shadeTmp : e.Shade;

            // Colour: this item lit as usual; resting neighbours only cast shadows onto it.
            for (int i = 0; i < sceneRenderers.Length; i++)
            {
                var r = sceneRenderers[i];
                if (r == null) continue;
                if (rendererOwner.TryGetValue(r, out var owner))
                {
                    if (owner == e) { r.forceRenderingOff = false; r.shadowCastingMode = savedShadow[i]; continue; }
                    if (IsResting(owner, now) && savedShadow[i] != ShadowCastingMode.Off)
                    {
                        r.forceRenderingOff = false;
                        r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                        continue;
                    }
                }
                r.forceRenderingOff = true;
            }
            bakeCam.targetTexture = colorTarget;
            bakeCam.aspect = (maxX - minX) / (maxY - minY);
            bakeData.renderShadows = true;
            bakeCam.Render();

            // Shade: same view with the sun blocked. The billboard blends towards it wherever a live
            // (3D) item or a fairy shadows it at runtime, so moving things still cast shadows on it.
            for (int i = 0; i < sceneLights.Length; i++)
                if (sceneLights[i] != null && sceneLights[i].type == LightType.Directional) sceneLights[i].enabled = false;
            bakeCam.targetTexture = shadeTarget;
            bakeData.renderShadows = false;
            bakeCam.Render();
            for (int i = 0; i < sceneLights.Length; i++)
                if (sceneLights[i] != null && sceneLights[i].type == LightType.Directional) sceneLights[i].enabled = savedLight[i];

            // Depth: only this item, through the depth shader.
            for (int i = 0; i < sceneRenderers.Length; i++)
            {
                var r = sceneRenderers[i];
                if (r == null) continue;
                bool mine = rendererOwner.TryGetValue(r, out var owner) && owner == e;
                r.forceRenderingOff = !mine;
            }
            var saved = new Material[e.Renderers.Count][];
            for (int i = 0; i < e.Renderers.Count; i++)
            {
                var r = e.Renderers[i];
                if (r == null) continue;
                saved[i] = r.sharedMaterials;
                r.sharedMaterials = DepthArray(saved[i].Length);
            }
            bakeCam.targetTexture = depthTarget;
            bakeCam.aspect = (maxX - minX) / (maxY - minY);
            bakeData.renderShadows = false;
            bakeCam.Render();
            for (int i = 0; i < e.Renderers.Count; i++)
                if (e.Renderers[i] != null && saved[i] != null) e.Renderers[i].sharedMaterials = saved[i];

            if (frames > 1)
            {
                Graphics.CopyTexture(colorTmp, 0, 0, 0, 0, w, h, e.Color, 0, 0, f * w, 0);
                Graphics.CopyTexture(depthTmp, 0, 0, 0, 0, w, h, e.Depth, 0, 0, f * w, 0);
                Graphics.CopyTexture(shadeTmp, 0, 0, 0, 0, w, h, e.Shade, 0, 0, f * w, 0);
            }
        }
        if (anim != null)
        {
            anim.EndPose();
            foreach (var t in e.Transforms) if (t != null) t.hasChanged = false; // posing isn't moving
        }
        bakeCam.targetTexture = null;
        if (colorTmp != null) RenderTexture.ReleaseTemporary(colorTmp);
        if (depthTmp != null) RenderTexture.ReleaseTemporary(depthTmp);
        if (shadeTmp != null) RenderTexture.ReleaseTemporary(shadeTmp);

        BuildQuad(e, center, R * ((maxX - minX) * 0.5f), U * ((maxY - minY) * 0.5f));
        e.Frames = frames;
        e.Fps = anim != null ? anim.FramesPerSecond : 0f;
        mpb.Clear();
        mpb.SetTexture(BakeColorId, e.Color);
        mpb.SetTexture(BakeShadeId, e.Shade);
        mpb.SetTexture(BakeDepthId, e.Depth);
        mpb.SetVector(BakeSizeId, new Vector4(e.Color.width, e.Color.height, 0, 0));
        mpb.SetVector(BakeForwardId, F);
        mpb.SetVector(FrameRectId, new Vector4(0f, 1f / frames, 0, 0));
        e.QuadRenderer.SetPropertyBlock(mpb);

        e.Baked = true;
        e.Dirty = false;
        e.BakedPosition = e.Item.transform.position;
        e.NeighboursCleared = false;
        if (e.Changed)
        {
            e.Changed = false;
            InvalidateNeighbours(e); // its shadow / light lands on them in its new place
            e.Dirty = false;
        }
        TotalBakes++;
        return true;
    }

    void Update()
    {
        // Play baked animation frames.
        foreach (var e in order)
        {
            if (!e.Baked || e.Frames <= 1 || e.Fps <= 0f) continue;
            int f = (int)(Time.time * e.Fps) % e.Frames;
            e.QuadRenderer.GetPropertyBlock(mpb);
            mpb.SetVector(FrameRectId, new Vector4(f / (float)e.Frames, 1f / e.Frames, 0, 0));
            e.QuadRenderer.SetPropertyBlock(mpb);
        }
    }

    static float Mod(float a, float m) => a - Mathf.Floor(a / m) * m;

    static RenderTextureDescriptor ColorDesc(int w, int h)
    {
        var d = new RenderTextureDescriptor(w, h, RenderTextureFormat.ARGB32, 24) { sRGB = QualitySettings.activeColorSpace == ColorSpace.Linear, msaaSamples = 1 };
        return d;
    }

    static RenderTextureDescriptor DepthDesc(int w, int h)
    {
        return new RenderTextureDescriptor(w, h, RenderTextureFormat.RFloat, 24) { sRGB = false, msaaSamples = 1 };
    }

    void EnsureTextures(Entry e, int w, int h)
    {
        if (e.Color != null && e.Shade != null && e.Color.width == w && e.Color.height == h) return;
        if (e.Color != null) { e.Color.Release(); Destroy(e.Color); }
        if (e.Depth != null) { e.Depth.Release(); Destroy(e.Depth); }
        if (e.Shade != null) { e.Shade.Release(); Destroy(e.Shade); }
        e.Shade = new RenderTexture(ColorDesc(w, h)) { name = "BillboardShade_" + e.Item.name, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        e.Shade.Create();
        e.Color = new RenderTexture(ColorDesc(w, h)) { name = "Billboard_" + e.Item.name, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        e.Depth = new RenderTexture(DepthDesc(w, h)) { name = "BillboardDepth_" + e.Item.name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        e.Color.Create();
        e.Depth.Create();
    }

    Material[] DepthArray(int n)
    {
        if (!depthArrays.TryGetValue(n, out var a))
        {
            a = new Material[n];
            for (int i = 0; i < n; i++) a[i] = depthMat;
            depthArrays[n] = a;
        }
        return a;
    }

    void BuildQuad(Entry e, Vector3 center, Vector3 halfRight, Vector3 halfUp)
    {
        if (e.QuadRenderer == null)
        {
            var go = new GameObject("Billboard_" + e.Item.name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(quadRoot, false);
            e.Quad = new Mesh { name = "Billboard" };
            go.GetComponent<MeshFilter>().sharedMesh = e.Quad;
            e.QuadRenderer = go.GetComponent<MeshRenderer>();
            e.QuadRenderer.sharedMaterial = quadMat;
            e.QuadRenderer.shadowCastingMode = ShadowCastingMode.Off;
            e.QuadRenderer.receiveShadows = false;
            e.QuadRenderer.lightProbeUsage = LightProbeUsage.Off;
            e.QuadRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            e.QuadRenderer.enabled = false;
        }
        e.Quad.Clear();
        e.Quad.vertices = new[] { center - halfRight - halfUp, center + halfRight - halfUp, center - halfRight + halfUp, center + halfRight + halfUp };
        e.Quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
        e.Quad.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        e.Quad.RecalculateBounds();
    }
}
