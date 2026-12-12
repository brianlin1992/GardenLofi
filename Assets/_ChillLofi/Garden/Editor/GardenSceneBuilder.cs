using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Creates the Garden scene: isometric camera, warm light, ModulesContainer, GardenDesigner and HUD.
/// Menu: ChillLofi/Garden/Create Garden Scene. Overwrites the scene file if it exists.
/// </summary>
public static class GardenSceneBuilder
{
    public const string ScenePath = "Assets/_ChillLofi/Garden/Scenes/Garden.unity";

    [MenuItem("ChillLofi/Garden/Create Garden Scene")]
    public static void CreateScene()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("[Garden] Leave Play Mode before creating the scene.");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        CreateScene(additive: false);
    }

    /// <summary>
    /// Additive builds the scene next to the open ones (leaving their unsaved edits alone), saves it and closes it again.
    /// </summary>
    public static void CreateScene(bool additive)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
        Scene previousActive = SceneManager.GetActiveScene();
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, additive ? NewSceneMode.Additive : NewSceneMode.Single);
        SceneManager.SetActiveScene(scene);

        // Lighting: soft warm ambient, no skybox
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.93f, 0.9f, 0.84f);
        RenderSettings.ambientEquatorColor = new Color(0.78f, 0.74f, 0.66f);
        RenderSettings.ambientGroundColor = new Color(0.5f, 0.44f, 0.38f);
        RenderSettings.fog = false;

        var lightGo = new GameObject("Sun");
        var sun = lightGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1f, 0.94f, 0.82f);
        sun.intensity = 1.25f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.55f;
        lightGo.transform.rotation = Quaternion.Euler(52f, -35f, 0f);

        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.91f, 0.87f, 0.79f);
        cam.orthographic = true;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 100f;
        cam.cullingMask &= ~(1 << LayerMask.NameToLayer("FurniturePreview"));
        camGo.AddComponent<AudioListener>();
        camGo.AddComponent<GardenCamera>();

        var container = new GameObject("ModulesContainer");

        var garden = new GameObject("Garden");
        var designer = garden.AddComponent<GardenDesigner>();
        designer.ModulesContainer = container.transform;
        designer.Cam = cam;
        // The HUD is UIMainGameplayScreen (a UIMan prefab), shown by the designer on start.

        AddMascot();

        EditorSceneManager.SaveScene(scene, ScenePath);
        AddToBuildSettings(ScenePath);
        if (additive)
        {
            if (previousActive.IsValid()) SceneManager.SetActiveScene(previousActive);
            EditorSceneManager.CloseScene(scene, true);
        }
        Debug.Log($"[Garden] Created {ScenePath}");
    }

    [MenuItem("ChillLofi/Garden/Build Prefabs And Scene")]
    public static void BuildEverything()
    {
        GardenPrefabBuilder.BuildAll();
        CreateScene();
    }

    [MenuItem("ChillLofi/Garden/Create Garden Scene (keep open scenes)")]
    public static void CreateSceneAdditive()
    {
        if (EditorApplication.isPlaying) return;
        CreateScene(additive: true);
    }

    /// <summary>
    /// The mage girl (MASCOT_SYSTEM.md). She waits in the scene until GardenDesigner.Start has built the island,
    /// then teleports in next to the pot. Without this instance the designer spawns her from Resources anyway.
    /// </summary>
    public static void AddMascot()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_ChillLofi/Garden/Resources/Mascot/MageGirl.prefab");
        if (prefab == null)
        {
            Debug.LogWarning("[Garden] No mascot prefab yet: run ChillLofi/Garden/Build Mascot Animations");
            return;
        }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, SceneManager.GetActiveScene());
        go.name = "MageGirl";
        go.transform.position = new Vector3(0f, 0.5f, 0f);
    }

    static void AddToBuildSettings(string path)
    {
        var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        if (scenes.Exists(s => s.path == path)) return;
        scenes.Add(new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    static Type FindType(string fullName)
    {
        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            var t = asm.GetType(fullName);
            if (t != null) return t;
        }
        return null;
    }
}
