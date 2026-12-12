using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

internal sealed class MainCharacterAnimationWindow : EditorWindow
{
    const string PrefabPath = "Assets/_ChillLofi/Garden/Resources/" + MascotController.PrefabPath + ".prefab";
    static readonly float[] PlaybackSpeeds = { 0.25f, 0.5f, 1f, 1.5f, 2f };
    static readonly string[] PlaybackLabels = { "0.25x", "0.5x", "1x", "1.5x", "2x" };

    sealed class Entry
    {
        public string Layer;
        public AnimatorState State;
        public string Path;
        public AnimationClip Clip;
    }

    readonly List<Entry> entries = new List<Entry>();
    RuntimeAnimatorController controller;
    MainCharacterAnimationPreview preview;
    Entry selected;
    Vector2 listScroll;
    bool playing, loop, footIK;
    float time;
    int speedIndex = 2;
    double lastTick;
    string message;

    [MenuItem("ChillLofi/Garden/Main Character Animation Preview")]
    static void Open()
    {
        var window = GetWindow<MainCharacterAnimationWindow>();
        window.Show();
    }

    void OnEnable()
    {
        titleContent = new GUIContent("Main Character Animations");
        minSize = new Vector2(640, 340);
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        Reload();
    }

    void OnDisable()
    {
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        preview?.Dispose();
        preview = null;
    }

    void OnProjectChange() => Reload();

    void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (change == PlayModeStateChange.ExitingEditMode)
        {
            playing = false;
            preview?.Dispose();
            preview = null;
            Repaint();
        }
        if (change == PlayModeStateChange.EnteredEditMode)
            Reload();
    }

    void Reload()
    {
        var previous = selected;
        preview?.Dispose();
        preview = null;
        playing = false;
        entries.Clear();
        selected = null;
        message = null;

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        var animator = prefab ? prefab.GetComponent<Animator>() : null;
        controller = animator ? animator.runtimeAnimatorController : null;
        if (controller == null)
        {
            message = prefab ? "MageGirl needs an Animator Controller." : "The MageGirl prefab could not be found.";
            Repaint();
            return;
        }

        var overrides = controller as AnimatorOverrideController;
        var stateController = (overrides ? overrides.runtimeAnimatorController : controller) as AnimatorController;
        if (stateController != null)
        {
            foreach (var layer in stateController.layers)
                ReadStates(layer.name, layer.stateMachine, "", overrides);
        }

        if (entries.Count == 0)
            message = "The Animator Controller has no animation clips.";
        else
        {
            var entry = previous == null ? null : entries.Find(candidate =>
                candidate.Layer == previous.Layer && candidate.Path == previous.Path && candidate.Clip == previous.Clip);
            entry ??= entries.Find(candidate => candidate.State.name == "Idle") ?? entries[0];
            if (!EditorApplication.isPlayingOrWillChangePlaymode)
                preview = new MainCharacterAnimationPreview(prefab);
            Select(entry, autoplay: false);
        }
        Repaint();
    }

    void ReadStates(string layer, AnimatorStateMachine machine, string prefix, AnimatorOverrideController overrides)
    {
        foreach (var child in machine.states)
            ReadMotion(layer, child.state, prefix + child.state.name, child.state.motion, overrides);
        foreach (var child in machine.stateMachines)
            ReadStates(layer, child.stateMachine, prefix + child.stateMachine.name + "/", overrides);
    }

    void ReadMotion(string layer, AnimatorState state, string path, Motion motion, AnimatorOverrideController overrides)
    {
        if (motion is BlendTree tree)
        {
            foreach (var child in tree.children)
                ReadMotion(layer, state, path, child.motion, overrides);
        }
        if (motion is AnimationClip clip)
        {
            var effectiveClip = overrides ? overrides[clip] : null;
            entries.Add(new Entry { Layer = layer, State = state, Path = path, Clip = effectiveClip ? effectiveClip : clip });
        }
    }

    void Select(Entry entry, bool autoplay)
    {
        bool clipChanged = selected != entry;
        selected = entry;
        time = 0f;
        loop = autoplay || entry.Clip.isLooping;
        if (clipChanged)
        {
            footIK = entry.State.iKOnFeet;
            preview?.SetClip(entry.Clip, footIK);
        }
        else
            preview?.Sample(0f);

        playing = autoplay && preview != null && entry.Clip.length > 0f;
        lastTick = EditorApplication.timeSinceStartup;
        Repaint();
    }

    void Update()
    {
        if (!playing || preview == null || selected == null)
            return;

        double now = EditorApplication.timeSinceStartup;
        float length = selected.Clip.length;
        time += (float)(now - lastTick) * PlaybackSpeeds[speedIndex];
        lastTick = now;
        if (time >= length)
        {
            if (loop && length > 0f)
                time %= length;
            else
            {
                time = length;
                playing = false;
            }
        }
        preview.Sample(time);
        Repaint();
    }

    void OnGUI()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            DrawList();
            GUILayout.Space(4);
            using (new EditorGUILayout.VerticalScope())
                DrawPreview();
        }
    }

    void DrawList()
    {
        using (new EditorGUILayout.VerticalScope(GUILayout.Width(Mathf.Clamp(position.width * 0.31f, 205, 300))))
        {
            EditorGUILayout.LabelField("In-game animations", EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.ObjectField(controller, typeof(RuntimeAnimatorController), false);

            listScroll = EditorGUILayout.BeginScrollView(listScroll);
            string layer = null;
            foreach (var entry in entries)
            {
                if (layer != entry.Layer)
                {
                    layer = entry.Layer;
                    EditorGUILayout.Space(5);
                    EditorGUILayout.LabelField(layer, EditorStyles.miniBoldLabel);
                }

                string label = entry.State.motion is BlendTree ? $"{entry.Path} / {entry.Clip.name}" : entry.Path;
                EditorGUI.BeginChangeCheck();
                GUILayout.Toggle(entry == selected, new GUIContent(label, entry.Clip.name), EditorStyles.toolbarButton);
                if (EditorGUI.EndChangeCheck())
                    Select(entry, autoplay: true);
            }
            EditorGUILayout.EndScrollView();
        }
    }

    void DrawPreview()
    {
        if (message != null || preview == null || selected == null)
        {
            EditorGUILayout.HelpBox(message ?? "Animation preview is available in Edit Mode.", MessageType.Info);
            return;
        }

        var clip = selected.Clip;
        EditorGUILayout.LabelField(clip.name, EditorStyles.boldLabel);
        string stateSpeed = selected.State.speedParameterActive ? $" × {selected.State.speedParameter}" : "";
        EditorGUILayout.LabelField($"{selected.Layer} / {selected.Path}    •    State speed {selected.State.speed:0.##}{stateSpeed}",
            EditorStyles.miniLabel);

        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            using (new EditorGUI.DisabledScope(clip.length <= 0f))
            {
                if (GUILayout.Button(playing ? "Pause" : "Play", EditorStyles.toolbarButton, GUILayout.Width(50)))
                {
                    playing = !playing;
                    lastTick = EditorApplication.timeSinceStartup;
                    if (playing && time >= clip.length)
                    {
                        time = 0f;
                        preview.Sample(time);
                    }
                }

                EditorGUI.BeginChangeCheck();
                float scrubbed = GUILayout.HorizontalSlider(time, 0f, clip.length, GUILayout.ExpandWidth(true));
                if (EditorGUI.EndChangeCheck())
                {
                    playing = false;
                    time = scrubbed;
                    preview.Sample(time);
                }
            }

            loop = GUILayout.Toggle(loop, "Loop", EditorStyles.toolbarButton, GUILayout.Width(45));
            speedIndex = EditorGUILayout.Popup(speedIndex, PlaybackLabels, EditorStyles.toolbarPopup, GUILayout.Width(60));
            if (preview.SupportsFootIK)
            {
                EditorGUI.BeginChangeCheck();
                footIK = GUILayout.Toggle(footIK,
                    new GUIContent("Foot IK", "Compare Unity's Humanoid foot IK in the preview."),
                    EditorStyles.toolbarButton, GUILayout.Width(55));
                if (EditorGUI.EndChangeCheck())
                    preview.SetFootIK(footIK, time);
            }
            if (GUILayout.Button("Frame", EditorStyles.toolbarButton, GUILayout.Width(48)))
                preview.ResetView();
        }

        Rect viewport = GUILayoutUtility.GetRect(100f, 100f, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
        if (preview.HandleInput(viewport))
            Repaint();
        preview.Draw(viewport);

        int frame = Mathf.FloorToInt(time * clip.frameRate + 0.0001f);
        EditorGUILayout.LabelField($"{time:0.00} / {clip.length:0.00} s    •    Frame {frame}    •    Drag to orbit · Scroll to zoom",
            EditorStyles.centeredGreyMiniLabel);
    }
}

internal sealed class MainCharacterAnimationPreview : IDisposable
{
    readonly PreviewRenderUtility render;
    readonly Animator animator;
    readonly Bounds bounds;
    readonly Mesh grid;
    readonly Material gridMaterial;
    PlayableGraph graph;
    AnimationClipPlayable playable;
    AnimationClip clip;
    Vector2 orbit;
    float zoom;

    public MainCharacterAnimationPreview(GameObject prefab)
    {
        render = new PreviewRenderUtility();
        var instance = render.InstantiatePrefabInScene(prefab);
        instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        foreach (var behaviour in instance.GetComponentsInChildren<MonoBehaviour>(true))
            if (behaviour) behaviour.enabled = false;
        animator = instance.GetComponent<Animator>();
        animator.runtimeAnimatorController = null;
        animator.applyRootMotion = false;
        animator.fireEvents = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        bounds = new Bounds(instance.transform.position, Vector3.zero);
        foreach (var renderer in instance.GetComponentsInChildren<Renderer>())
        {
            if (renderer.enabled)
                bounds.Encapsulate(renderer.bounds);
        }

        render.cameraFieldOfView = 35f;
        render.camera.clearFlags = CameraClearFlags.Color;
        render.camera.backgroundColor = new Color(0.24f, 0.24f, 0.24f);
        render.ambientColor = new Color(0.55f, 0.55f, 0.55f);
        render.lights[0].transform.rotation = Quaternion.Euler(40, 35, 0);
        render.lights[0].intensity = 1.15f;
        render.lights[1].transform.rotation = Quaternion.Euler(330, 220, 0);
        render.lights[1].intensity = 0.6f;

        var shader = GraphicsSettings.currentRenderPipeline
            ? Shader.Find("Universal Render Pipeline/Unlit")
            : Shader.Find("Unlit/Color");
        if (shader)
        {
            gridMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            gridMaterial.color = new Color(0.34f, 0.34f, 0.34f);
            grid = CreateGrid();
        }
        ResetView();
    }

    public bool SupportsFootIK => animator.isHuman;

    public void SetClip(AnimationClip next, bool footIK)
    {
        if (graph.IsValid())
            graph.Destroy();

        clip = next;
        animator.Rebind();
        graph = PlayableGraph.Create("Main Character Animation Preview");
        graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        playable = AnimationClipPlayable.Create(graph, clip);
        playable.SetApplyFootIK(SupportsFootIK && footIK);
        var output = AnimationPlayableOutput.Create(graph, "Main Character", animator);
        output.SetSourcePlayable(playable);
        graph.Play();
        Sample(0f);
    }

    public void SetFootIK(bool enabled, float time)
    {
        playable.SetApplyFootIK(enabled);
        Sample(time);
    }

    public void Sample(float time)
    {
        // Keep the last pose visible when scrubbing a looping clip to its endpoint.
        float lastSample = clip.isLooping ? Mathf.Max(0f, clip.length - 0.0001f) : clip.length;
        playable.SetTime(Mathf.Min(time, lastSample));
        graph.Evaluate(0f);
    }

    public void ResetView()
    {
        orbit = new Vector2(25f, 12f);
        zoom = 1f;
    }

    public bool HandleInput(Rect viewport)
    {
        var evt = Event.current;
        int control = GUIUtility.GetControlID(FocusType.Passive, viewport);
        switch (evt.GetTypeForControl(control))
        {
            case EventType.MouseDown when viewport.Contains(evt.mousePosition) && evt.button == 0:
                GUIUtility.hotControl = control;
                break;
            case EventType.MouseDrag when GUIUtility.hotControl == control:
                orbit.x += evt.delta.x * 0.6f;
                orbit.y = Mathf.Clamp(orbit.y + evt.delta.y * 0.6f, -75f, 85f);
                break;
            case EventType.MouseUp when GUIUtility.hotControl == control:
                GUIUtility.hotControl = 0;
                break;
            case EventType.ScrollWheel when viewport.Contains(evt.mousePosition):
                zoom = Mathf.Clamp(zoom * Mathf.Exp(evt.delta.y * 0.05f), 0.3f, 4f);
                break;
            default:
                return false;
        }
        evt.Use();
        return true;
    }

    public void Draw(Rect viewport)
    {
        if (Event.current.type != EventType.Repaint || viewport.width <= 0f || viewport.height <= 0f)
            return;

        render.BeginPreview(viewport, GUIStyle.none);
        float radius = Mathf.Max(0.1f, bounds.extents.magnitude);
        float fit = Mathf.Max(1f, viewport.height / viewport.width);
        float distance = radius * 3.4f * fit * zoom;
        var rotation = Quaternion.Euler(orbit.y, 180f + orbit.x, 0f);
        var camera = render.camera;
        camera.nearClipPlane = radius * 0.02f;
        camera.farClipPlane = distance + radius * 75f;
        camera.transform.SetPositionAndRotation(bounds.center - rotation * Vector3.forward * distance, rotation);
        if (grid)
        {
            var origin = new Vector3(bounds.center.x, bounds.min.y - radius * 0.01f, bounds.center.z);
            render.DrawMesh(grid, Matrix4x4.TRS(origin, Quaternion.identity, Vector3.one * radius), gridMaterial, 0);
        }
        render.Render(true);
        render.EndAndDrawPreview(viewport);
    }

    static Mesh CreateGrid()
    {
        var vertices = new List<Vector3>();
        const int extent = 40;
        const float spacing = 0.25f;
        float edge = extent * spacing;
        for (int line = -extent; line <= extent; line++)
        {
            float offset = line * spacing;
            vertices.Add(new Vector3(-edge, 0, offset));
            vertices.Add(new Vector3(edge, 0, offset));
            vertices.Add(new Vector3(offset, 0, -edge));
            vertices.Add(new Vector3(offset, 0, edge));
        }

        var indices = new int[vertices.Count];
        for (int i = 0; i < indices.Length; i++)
            indices[i] = i;

        var mesh = new Mesh { name = "Animation Preview Grid", hideFlags = HideFlags.HideAndDontSave };
        mesh.SetVertices(vertices);
        mesh.SetIndices(indices, MeshTopology.Lines, 0);
        return mesh;
    }

    public void Dispose()
    {
        if (graph.IsValid())
            graph.Destroy();
        render.Cleanup();
        Object.DestroyImmediate(grid);
        Object.DestroyImmediate(gridMaterial);
    }
}
