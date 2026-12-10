using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Keeps the garden light: caps the frame rate (full while the player interacts, lower when idle,
/// very low when the window is in the background) and swaps in a lean render pipeline asset
/// (Resources/GardenRenderPipeline) for as long as the garden is open, restoring the old one after.
/// It also skips work the garden never needs: cameras that render nothing (UIMan's BGCamera only
/// clears the screen the main camera clears again) and the physics simulation (the garden has no
/// rigidbodies, it only raycasts). Everything is restored when the garden closes.
/// Added by <see cref="GardenDesigner"/>.
/// </summary>
[DefaultExecutionOrder(-1000)]
public class GardenPerformance : MonoBehaviour
{
    [Tooltip("While the player is doing something.")]
    public int ActiveFps = 60;
    [Tooltip("After IdleAfter seconds without input. The garden only bobs and sways then.")]
    public int IdleFps = 30;
    [Tooltip("When the window is not focused (left running in the background).")]
    public int BackgroundFps = 10;
    public float IdleAfter = 8f;

    RenderPipelineAsset previousPipeline;
    UniversalRenderPipelineAsset runtimeCopy;
    bool swapped;
    int previousTargetFps, previousVSync;
    float lastActive;
    GardenDesigner designer;
    readonly System.Collections.Generic.List<Camera> disabledCameras = new System.Collections.Generic.List<Camera>();
    SimulationMode previousSimulation;
    bool previousAutoSync;

    void Awake()
    {
        designer = GetComponent<GardenDesigner>();
        previousTargetFps = Application.targetFrameRate;
        previousVSync = QualitySettings.vSyncCount;
        QualitySettings.vSyncCount = 0; // targetFrameRate is ignored while vSync is on

        var lean = HasArg("-gardenNoPipelineSwap") ? null
            : Application.isEditor ? Resources.Load<RenderPipelineAsset>("GardenRenderPipeline")
            : LeanCopyOfCurrent();
        if (lean != null)
        {
            previousPipeline = QualitySettings.renderPipeline;
            QualitySettings.renderPipeline = lean;
            swapped = true;
        }
        lastActive = Time.unscaledTime;
        Apply(ActiveFps);

        // Physics: queries only. Transforms are synced once a frame in Update (this runs first).
        previousSimulation = Physics.simulationMode;
        previousAutoSync = Physics.autoSyncTransforms;
        Physics.simulationMode = SimulationMode.Script;
        Physics.autoSyncTransforms = false;
    }

    void Start()
    {
        // Cameras that draw nothing, besides the main one (other scripts set theirs up in Awake).
        var main = designer != null && designer.Cam != null ? designer.Cam : Camera.main;
        foreach (var cam in Camera.allCameras)
            if (cam != main && cam.cullingMask == 0 && cam.targetTexture == null)
            {
                cam.enabled = false;
                disabledCameras.Add(cam);
            }

        // Build check: GardenLofi.exe -gardenScreenshot C:/path/shot.png saves a screenshot after 15 s
        // and logs what the garden is doing. Nothing happens without the argument.
        var args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == "-gardenScreenshot") { StartCoroutine(BuildCheck(args[i + 1])); break; }
    }

    // In a build the Resources/GardenRenderPipeline asset can't be used: Unity only compiles the shader
    // variants of pipeline assets listed in Quality settings, so swapping it in left shaders missing and
    // the GPU (Intel HD 620, D3D11) hung or reset on the first frames. Instead, copy the project's own
    // pipeline (whose variants are built) and give the copy the same lean settings.
    UniversalRenderPipelineAsset LeanCopyOfCurrent()
    {
        var current = (QualitySettings.renderPipeline ?? GraphicsSettings.defaultRenderPipeline) as UniversalRenderPipelineAsset;
        if (current == null) return null;
        runtimeCopy = Instantiate(current);
        runtimeCopy.name = "GardenRenderPipeline (runtime)";
        runtimeCopy.supportsCameraDepthTexture = false;
        runtimeCopy.supportsCameraOpaqueTexture = false;
        runtimeCopy.supportsHDR = false;
        runtimeCopy.maxAdditionalLightsCount = 2;
        runtimeCopy.shadowCascadeCount = 1;
        runtimeCopy.shadowDistance = 40f;
        runtimeCopy.shadowNormalBias = 0.3f;
        return runtimeCopy;
    }

    // Diagnostic launch flags (builds): -gardenNoPipelineSwap, -gardenNoBillboards, -gardenScreenshot <file>.
    public static bool HasArg(string name) => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), name) >= 0;

    System.Collections.IEnumerator BuildCheck(string path)
    {
        yield return new WaitForSecondsRealtime(15f);
        var baker = GardenBaker.Instance;
        Debug.Log($"[Garden] build check: frame {Time.frameCount}, {Time.realtimeSinceStartup:0}s, " +
                  $"pipeline {(QualitySettings.renderPipeline != null ? QualitySettings.renderPipeline.name : GraphicsSettings.currentRenderPipeline?.name)}, " +
                  $"billboards {(baker != null ? baker.BillboardCount + "/" + baker.ItemCount + ", bakes " + baker.TotalBakes : "no baker")}");
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(path);
        Debug.Log("[Garden] build check: screenshot " + path);
    }

    void OnDestroy()
    {
        foreach (var cam in disabledCameras) if (cam != null) cam.enabled = true;
        Physics.simulationMode = previousSimulation;
        Physics.autoSyncTransforms = previousAutoSync;
        if (swapped) QualitySettings.renderPipeline = previousPipeline;
        if (runtimeCopy != null) Destroy(runtimeCopy);
        QualitySettings.vSyncCount = previousVSync;
        Application.targetFrameRate = previousTargetFps;
    }

    void Update()
    {
        Physics.SyncTransforms(); // moved items, before anyone raycasts this frame
        if (HasInput() || (designer != null && designer.IsBusy)) lastActive = Time.unscaledTime;
        // In the editor an unfocused cap would throttle the whole editor (and its tooling), so only builds use it.
        bool background = !Application.isFocused && !Application.isEditor;
        int fps = background ? BackgroundFps
            : Time.unscaledTime - lastActive > IdleAfter ? IdleFps
            : ActiveFps;
        Apply(fps);
    }

    static void Apply(int fps)
    {
        if (Application.targetFrameRate != fps) Application.targetFrameRate = fps;
    }

    /// <summary>Wake to full rate (e.g. a timer finished and something animates).</summary>
    public void Wake() => lastActive = Time.unscaledTime;

    static bool HasInput()
    {
#if ENABLE_INPUT_SYSTEM
        var mouse = Mouse.current;
        if (mouse != null && (mouse.delta.ReadValue().sqrMagnitude > 0f || mouse.scroll.ReadValue().sqrMagnitude > 0f
            || mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.middleButton.isPressed))
            return true;
        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.anyKey.isPressed) return true;
        var touch = Touchscreen.current;
        if (touch != null && touch.primaryTouch.press.isPressed) return true;
        return false;
#else
        return Input.anyKey || Input.mouseScrollDelta.sqrMagnitude > 0f
            || Input.GetAxisRaw("Mouse X") != 0f || Input.GetAxisRaw("Mouse Y") != 0f;
#endif
    }
}
