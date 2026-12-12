using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Serialization;

internal sealed class FfdMeshTool : EditorWindow
{
    const string MenuPath = "ChillLofi/Garden/FFD Mesh Tool";
    static readonly string[] Resolutions = { "2 × 2 × 2", "3 × 3 × 3", "4 × 4 × 4" };

    enum PointTool { Move, Rotate, Scale }
    enum MirrorAxis { X, Y, Z }

    [SerializeField] MeshFilter target;
    [SerializeField] PointTool pointTool;
    [SerializeField] MirrorAxis mirrorAxis;
    [SerializeField, HideInInspector, FormerlySerializedAs("source")] Mesh previousSource;
    [SerializeField, HideInInspector, FormerlySerializedAs("resolution")] int previousResolution = 4;
    [SerializeField, HideInInspector, FormerlySerializedAs("offsets")] Vector3[] previousOffsets;

    readonly HashSet<int> selectedPoints = new();
    string error;
    int dragControl;
    int dragUndoGroup;
    SceneView dragView;
    Vector3 dragPivot;
    Vector3[] dragOffsets;

    FfdMeshModifier Modifier => target ? target.GetComponent<FfdMeshModifier>() : null;

    [MenuItem(MenuPath)]
    static void Open()
    {
        FfdMeshTool window = GetWindow<FfdMeshTool>("FFD Mesh Tool");
        window.MigrateWindowLattice();
        if (Selection.activeGameObject && Selection.activeGameObject.GetComponent<MeshFilter>() is MeshFilter selected)
            window.SetTarget(selected);
    }

    void OnEnable()
    {
        minSize = new Vector2(355f, 350f);
        SceneView.duringSceneGui += DrawSceneHandles;
        Undo.undoRedoPerformed += OnUndoRedo;
        EditorApplication.delayCall += MigrateWindowLattice;
    }

    void OnDisable()
    {
        SceneView.duringSceneGui -= DrawSceneHandles;
        Undo.undoRedoPerformed -= OnUndoRedo;
        EditorApplication.delayCall -= MigrateWindowLattice;
        EndPointDrag();
        SceneView.RepaintAll();
    }

    void MigrateWindowLattice()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        if (previousOffsets != null && Array.Exists(previousOffsets, value => value.sqrMagnitude > 0f)
            && IsEditableTarget() && target.sharedMesh == previousSource && !Modifier
            && previousResolution >= 2 && previousResolution <= 4
            && previousOffsets.Length == previousResolution * previousResolution * previousResolution)
        {
            FfdMeshModifier modifier = Undo.AddComponent<FfdMeshModifier>(target.gameObject);
            Undo.RecordObject(modifier, "Restore FFD Lattice");
            modifier.ResetLattice(previousResolution);
            for (int i = 0; i < previousOffsets.Length; i++)
                modifier.SetPointOffset(i, previousOffsets[i]);

            Refresh(modifier);
        }

        previousSource = null;
        previousOffsets = null;
    }

    void OnGUI()
    {
        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
        {
            EditorGUI.BeginChangeCheck();
            var newTarget = (MeshFilter)EditorGUILayout.ObjectField("Target", target, typeof(MeshFilter), true);
            if (EditorGUI.EndChangeCheck())
                SetTarget(newTarget);

            using (new EditorGUI.DisabledScope(!Selection.activeGameObject))
            {
                if (GUILayout.Button("Use Selected Object"))
                    SetTarget(Selection.activeGameObject.GetComponent<MeshFilter>());
            }

            if (!IsEditableTarget())
            {
                EditorGUILayout.HelpBox("Choose a scene or Prefab Mode object with a Mesh Filter, Mesh Renderer, and a non-empty static mesh without blend shapes.", MessageType.Info);
                return;
            }

            FfdMeshModifier modifier = Modifier;
            Mesh source = target.sharedMesh;
            if (!source.isReadable)
                DrawReadWriteControl(source, modifier);

            if (modifier)
                DrawModifierControls(modifier);
            else if (source.isReadable && GUILayout.Button("Add FFD Component"))
                Undo.AddComponent<FfdMeshModifier>(target.gameObject);

            if (error != null)
                EditorGUILayout.HelpBox(error, MessageType.Error);
        }
    }

    void DrawReadWriteControl(Mesh source, FfdMeshModifier modifier)
    {
        EditorGUILayout.HelpBox("Live FFD in builds and Play Mode requires Read/Write on the source mesh.", MessageType.Warning);
        string label = modifier ? "Enable Read/Write on Source Model" : "Enable Read/Write and Add FFD Component";
        if (AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(source)) is ModelImporter importer
            && GUILayout.Button(label))
        {
            EndPointDrag();
            try
            {
                importer.isReadable = true;
                importer.SaveAndReimport();
                if (!Modifier && IsEditableTarget() && target.sharedMesh.isReadable)
                    Undo.AddComponent<FfdMeshModifier>(target.gameObject);
                if (Modifier)
                    Refresh(Modifier);
            }
            catch (Exception exception)
            {
                error = $"Could not enable Read/Write. {exception.Message}";
            }

            GUIUtility.ExitGUI();
        }
    }

    void DrawModifierControls(FfdMeshModifier modifier)
    {
        int newResolution = EditorGUILayout.Popup("Lattice", modifier.Resolution - 2, Resolutions) + 2;
        if (newResolution != modifier.Resolution && (!modifier.HasDeformation || EditorUtility.DisplayDialog(
            "Change FFD Lattice", "Changing the lattice size resets the current deformation.", "Change Size", "Cancel")))
        {
            ChangeLattice(modifier, newResolution, "Change FFD Lattice");
        }

        pointTool = (PointTool)EditorGUILayout.EnumPopup("Point Tool", pointTool);
        EditorGUILayout.HelpBox("Click points in the Scene view. Shift-click to select more points.", MessageType.Info);

        mirrorAxis = (MirrorAxis)EditorGUILayout.EnumPopup("Local Mirror Axis", mirrorAxis);
        using (new EditorGUI.DisabledScope(!modifier.HasDeformation))
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Mirror − to +"))
                    Mirror(modifier, false);
                if (GUILayout.Button("Mirror + to −"))
                    Mirror(modifier, true);
            }

            if (GUILayout.Button("Reset Lattice"))
                ChangeLattice(modifier, modifier.Resolution, "Reset FFD Lattice");

            if (GUILayout.Button("Bake to New Mesh…"))
                SaveMesh(modifier);
        }

        if (GUILayout.Button("Delete FFD Component"))
        {
            EndPointDrag();
            Undo.DestroyObjectImmediate(modifier);
            selectedPoints.Clear();
            error = null;
            SceneView.RepaintAll();
        }
    }

    void SetTarget(MeshFilter meshFilter)
    {
        EndPointDrag();
        target = meshFilter;
        selectedPoints.Clear();
        error = null;
        if (!EditorApplication.isPlayingOrWillChangePlaymode && IsEditableTarget() && target.sharedMesh.isReadable && !Modifier)
            Undo.AddComponent<FfdMeshModifier>(target.gameObject);

        SceneView.RepaintAll();
    }

    bool IsEditableTarget() => target && !EditorUtility.IsPersistent(target) && target.gameObject.scene.isLoaded
        && target.GetComponent<MeshRenderer>() && FfdMeshModifier.SupportsMesh(target.sharedMesh);

    void ChangeLattice(FfdMeshModifier modifier, int resolution, string undoLabel)
    {
        EndPointDrag();
        Undo.RecordObject(modifier, undoLabel);
        modifier.ResetLattice(resolution);
        selectedPoints.Clear();
        Refresh(modifier);
    }

    void Mirror(FfdMeshModifier modifier, bool fromPositiveSide)
    {
        EndPointDrag();
        Undo.RecordObject(modifier, "Mirror FFD Values");
        modifier.MirrorOffsets((int)mirrorAxis, fromPositiveSide);
        Refresh(modifier);
    }

    void DrawSceneHandles(SceneView view)
    {
        if (dragView == view && (Event.current.rawType == EventType.MouseUp || GUIUtility.hotControl == 0))
            EndPointDrag();

        if (EditorApplication.isPlayingOrWillChangePlaymode || !IsEditableTarget()
            || StageUtility.GetStageHandle(target.gameObject) != StageUtility.GetCurrentStageHandle())
            return;

        FfdMeshModifier modifier = Modifier;
        if (!modifier)
            return;

        Matrix4x4 localToWorld = target.transform.localToWorldMatrix;
        CompareFunction originalZTest = Handles.zTest;
        Handles.zTest = CompareFunction.Always;
        try
        {
            DrawCage(view, modifier, localToWorld);
        }
        finally
        {
            Handles.zTest = originalZTest;
        }

        if (selectedPoints.Count > 0 && Mathf.Abs(localToWorld.determinant) > 1e-12f)
            DrawPointTool(view, modifier, localToWorld);
    }

    void DrawCage(SceneView view, FfdMeshModifier modifier, Matrix4x4 localToWorld)
    {
        int resolution = modifier.Resolution;
        int layerSize = resolution * resolution;
        using (new Handles.DrawingScope(new Color(0.25f, 0.85f, 1f, 0.7f)))
        {
            for (int i = 0; i < modifier.PointCount; i++)
            {
                Vector3 point = localToWorld.MultiplyPoint3x4(GetPoint(modifier, i));
                if (i % resolution < resolution - 1)
                    Handles.DrawLine(point, localToWorld.MultiplyPoint3x4(GetPoint(modifier, i + 1)));
                if (i / resolution % resolution < resolution - 1)
                    Handles.DrawLine(point, localToWorld.MultiplyPoint3x4(GetPoint(modifier, i + resolution)));
                if (i / layerSize < resolution - 1)
                    Handles.DrawLine(point, localToWorld.MultiplyPoint3x4(GetPoint(modifier, i + layerSize)));
            }
        }

        for (int i = 0; i < modifier.PointCount; i++)
        {
            Vector3 point = localToWorld.MultiplyPoint3x4(GetPoint(modifier, i));
            float size = HandleUtility.GetHandleSize(point) * 0.045f;
            Color color = selectedPoints.Contains(i) ? Color.yellow : new Color(0.25f, 0.85f, 1f);
            using (new Handles.DrawingScope(color))
            {
                if (!Handles.Button(point, Quaternion.identity, size, size, Handles.DotHandleCap))
                    continue;

                if (!Event.current.shift)
                    selectedPoints.Clear();
                if (!Event.current.shift || !selectedPoints.Remove(i))
                    selectedPoints.Add(i);
                view.Repaint();
            }
        }
    }

    static Vector3 GetPoint(FfdMeshModifier modifier, int index) => modifier.GetRestPoint(index) + modifier.GetPointOffset(index);

    void DrawPointTool(SceneView view, FfdMeshModifier modifier, Matrix4x4 localToWorld)
    {
        Vector3 pivot = Vector3.zero;
        foreach (int index in selectedPoints)
            pivot += GetPoint(modifier, index);
        pivot = localToWorld.MultiplyPoint3x4(pivot / selectedPoints.Count);

        Quaternion orientation = target.transform.rotation;
        Vector3 translation = Vector3.zero;
        Quaternion rotation = Quaternion.identity;
        Vector3 scale = Vector3.one;
        EditorGUI.BeginChangeCheck();
        switch (pointTool)
        {
            case PointTool.Move:
                translation = Handles.PositionHandle(pivot, orientation) - pivot;
                break;
            case PointTool.Rotate:
                rotation = Handles.RotationHandle(orientation, pivot) * Quaternion.Inverse(orientation);
                break;
            case PointTool.Scale:
                scale = Handles.ScaleHandle(Vector3.one, pivot, orientation, HandleUtility.GetHandleSize(pivot));
                break;
        }

        if (!EditorGUI.EndChangeCheck())
            return;

        if (dragView != view || dragControl != GUIUtility.hotControl || dragOffsets == null)
        {
            EndPointDrag();
            Undo.IncrementCurrentGroup();
            dragUndoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Deform Mesh");
            dragView = view;
            dragControl = GUIUtility.hotControl;
            dragPivot = pivot;
            dragOffsets = new Vector3[modifier.PointCount];
            foreach (int index in selectedPoints)
                dragOffsets[index] = modifier.GetPointOffset(index);
        }

        Undo.RecordObject(modifier, "Deform Mesh");
        Matrix4x4 worldToLocal = localToWorld.inverse;
        Quaternion inverseOrientation = Quaternion.Inverse(orientation);
        Vector3 localTranslation = worldToLocal.MultiplyVector(translation);
        foreach (int index in selectedPoints)
        {
            if (pointTool == PointTool.Move)
            {
                modifier.SetPointOffset(index, modifier.GetPointOffset(index) + localTranslation);
                continue;
            }

            Vector3 rest = modifier.GetRestPoint(index);
            Vector3 start = localToWorld.MultiplyPoint3x4(rest + dragOffsets[index]);
            Vector3 relative = inverseOrientation * (start - dragPivot);
            Vector3 moved = dragPivot + rotation * (orientation * Vector3.Scale(relative, scale));
            modifier.SetPointOffset(index, worldToLocal.MultiplyPoint3x4(moved) - rest);
        }

        Refresh(modifier);
    }

    void EndPointDrag()
    {
        if (dragOffsets == null)
            return;

        Undo.CollapseUndoOperations(dragUndoGroup);
        dragOffsets = null;
        dragView = null;
    }

    void SaveMesh(FfdMeshModifier modifier)
    {
        EndPointDrag();
        Mesh source = modifier.SourceMesh;
        string path = EditorUtility.SaveFilePanelInProject("Bake Deformed Mesh", source.name + "_FFD", "asset", "Choose where to save the new mesh.");
        if (string.IsNullOrEmpty(path) || !IsEditableTarget() || modifier != Modifier || source != modifier.SourceMesh)
            return;

        path = AssetDatabase.GenerateUniqueAssetPath(path);
        Mesh saved = null;
        try
        {
            saved = modifier.CreateBakedMesh();
            saved.name = System.IO.Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(saved, path);
            if (!AssetDatabase.Contains(saved))
                throw new InvalidOperationException($"Unity did not create {path}.");

            AssetDatabase.SaveAssetIfDirty(saved);
        }
        catch (Exception exception)
        {
            if (saved && !AssetDatabase.Contains(saved))
                DestroyImmediate(saved);
            error = $"Could not save the mesh. {exception.Message}";
            return;
        }

        Undo.RecordObjects(new UnityEngine.Object[] { target, modifier }, "Bake FFD Mesh");
        modifier.ResetLattice(modifier.Resolution);
        target.sharedMesh = saved;
        PrefabUtility.RecordPrefabInstancePropertyModifications(target);
        selectedPoints.Clear();
        Refresh(modifier);
        EditorGUIUtility.PingObject(saved);
    }

    void Refresh(FfdMeshModifier modifier)
    {
        modifier.RefreshMesh();
        PrefabUtility.RecordPrefabInstancePropertyModifications(modifier);
        error = null;
        Repaint();
        SceneView.RepaintAll();
    }

    void OnUndoRedo()
    {
        dragOffsets = null;
        dragView = null;
        selectedPoints.Clear();
        error = null;
        Repaint();
        SceneView.RepaintAll();
    }
}
