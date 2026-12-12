using DG.Tweening;
using UnityEngine;

/// <summary>
/// The garden mascot, a young mage (MASCOT_SYSTEM.md). Visual only: she reacts, idles and hints, and never changes
/// the game. Owns the brain (2 Hz), motor, animator, look-at, fader and effects. Spawned by GardenDesigner after
/// the island loads, next to the pot, from Resources/Mascot/MageGirl (built by ChillLofi/Garden/Build Mascot Animations).
/// </summary>
[RequireComponent(typeof(Animator))]
public class MascotController : MonoBehaviour
{
    public const string PrefabPath = "Mascot/MageGirl";

    public static MascotController Instance { get; private set; }

    public MascotConfig Config { get; private set; }
    public GardenDesigner Designer { get; private set; }
    public MascotMotor Motor { get; private set; }
    public MascotBrain Brain { get; private set; }
    public MascotAnimator Anim { get; private set; }
    public MascotLook Look { get; private set; }
    public MascotFx Fx { get; private set; }
    public Transform WandTip { get; private set; }
    public Vector3 BaseScale { get; private set; }
    public bool Hidden { get; private set; }
    MeshRenderer baseHead;
    MeshRenderer boyHair, girlHair;
    public enum HairStyle { Bald, Boy, Girl }
    public HairStyle CurrentHair =>
        girlHair != null && girlHair.gameObject.activeSelf ? HairStyle.Girl :
        boyHair != null && boyHair.gameObject.activeSelf ? HairStyle.Boy : HairStyle.Bald;
    public bool CanCycleHair => boyHair != null && girlHair != null;

    public void CycleHair()
    {
        if (!CanCycleHair) return;
        var next = CurrentHair switch
        {
            HairStyle.Bald => HairStyle.Boy,
            HairStyle.Boy => HairStyle.Girl,
            _ => HairStyle.Bald
        };
        // SetHidden can re-enable renderers, so switch the attachments themselves.
        boyHair.gameObject.SetActive(next == HairStyle.Boy);
        girlHair.gameObject.SetActive(next == HairStyle.Girl);
    }

    void InitHair(Transform headBone)
    {
        baseHead = headBone.Find("BaseHead")?.GetComponent<MeshRenderer>();
        boyHair = headBone.Find("Hair")?.GetComponent<MeshRenderer>();
        girlHair = headBone.Find("WavyLob")?.GetComponent<MeshRenderer>();
    }

    Animator animator;
    MascotFader fader;
    SkinnedMeshRenderer[] skins;
    Renderer[] allRenderers;
    float brainTimer;
    string returnState;
    float returnAt = float.MaxValue;
    bool fireflies;
    float nextContextCheck;

    /// <summary>Creates her next to the pot (with a teleport-in), unless the MascotOn setting is off.</summary>
    public static MascotController Spawn(GardenDesigner designer)
    {
        bool on = SaveSetting.Current == null || SaveSetting.Current.mascotOn;
        if (Instance != null)
        {
            // One placed in the scene: it starts now that the island exists
            if (!on) { Instance.gameObject.SetActive(false); return null; }
            if (!Instance.initialized) Instance.Init(designer);
            return Instance;
        }
        if (!on) return null;
        var prefab = Resources.Load<GameObject>(PrefabPath);
        if (prefab == null)
        {
            Debug.LogWarning("[Mascot] Resources/" + PrefabPath + " is missing: run ChillLofi/Garden/Build Mascot Animations");
            return null;
        }
        var go = Instantiate(prefab);
        go.name = "MageGirl";
        var m = go.GetComponent<MascotController>();
        if (m == null) m = go.AddComponent<MascotController>();
        m.Init(designer);
        return m;
    }

    // NonSerialized: a script reload during Play Mode keeps serialized private fields but drops her runtime parts
    // (Motor, Brain...). Without this she would stay "initialized" and throw every frame; now she just stops.
    [System.NonSerialized] bool initialized;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    void Init(GardenDesigner designer)
    {
        initialized = true;
        Instance = this;
        Designer = designer;
        Config = MascotConfig.Load();
        animator = GetComponent<Animator>();
        animator.applyRootMotion = false;
        // Path progress samples the animated feet even when the camera looks away.
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        BaseScale = transform.localScale;
        skins = GetComponentsInChildren<SkinnedMeshRenderer>(true);
        var headBone = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : FindDeep(transform, "head");
        if (headBone != null) InitHair(headBone);
        allRenderers = GetComponentsInChildren<Renderer>(true);
        // Clicks go through her: no colliders on any layer the designer raycasts
        foreach (var c in GetComponentsInChildren<Collider>(true)) Destroy(c);

        WandTip = MakeWandTip();
        Anim = new MascotAnimator(animator);
        Look = new MascotLook();
        Motor = new MascotMotor(this);
        Fx = new MascotFx(new GameObject("MascotFx").transform);
        fader = new MascotFader(this);
        Brain = new MascotBrain(this);

        Motor.AppearAt(SpawnCell());
        Subscribe(true);
    }

    Transform MakeWandTip()
    {
        var wand = FindDeep(transform, "Wand");
        if (wand == null) return transform;
        var mf = wand.GetComponentInChildren<MeshFilter>();
        var tip = new GameObject("WandTip").transform;
        if (mf != null && mf.sharedMesh != null)
        {
            tip.SetParent(mf.transform, false);
            var b = mf.sharedMesh.bounds;
            tip.localPosition = new Vector3(b.center.x, b.max.y, b.center.z);
        }
        else tip.SetParent(wand, false);
        return tip;
    }

    static Transform FindDeep(Transform t, string name)
    {
        if (t.name == name) return t;
        foreach (Transform c in t) { var r = FindDeep(c, name); if (r != null) return r; }
        return null;
    }

    Vector2Int SpawnCell()
    {
        var pot = Designer.Pot;
        Vector2Int near = pot != null ? pot.Cell : Vector2Int.zero;
        Vector2Int best = near;
        float bestD = float.MaxValue;
        foreach (var c in Designer.Cells)
        {
            if (!Motor.CanStand(c.Pos)) continue;
            float d = (c.Pos - near).sqrMagnitude;
            if (d < bestD) { bestD = d; best = c.Pos; }
        }
        return best;
    }

    void Subscribe(bool on)
    {
        if (on)
        {
            GardenEvents.ItemPopped += Brain.OnItemPopped;
            GardenEvents.PlantHarvested += Brain.OnHarvested;
            GardenEvents.PlantStageChanged += Brain.OnStageChanged;
            GardenEvents.SeedPlanted += Brain.OnSeedPlanted;
            GardenEvents.PlantWatered += Brain.OnWatered;
            GardenEvents.BoxArrived += Brain.OnBoxArrived;
            GardenEvents.BoxOpened += Brain.OnBoxOpened;
            GardenEvents.VisitorClicked += Brain.OnVisitor;
            GardenEvents.ItemPlaced += Brain.OnPlaced;
            GardenEvents.EmptyClick += OnEmptyClick;
            FocusEvents.PhaseChanged += Brain.OnPhase;
        }
        else
        {
            GardenEvents.ItemPopped -= Brain.OnItemPopped;
            GardenEvents.PlantHarvested -= Brain.OnHarvested;
            GardenEvents.PlantStageChanged -= Brain.OnStageChanged;
            GardenEvents.SeedPlanted -= Brain.OnSeedPlanted;
            GardenEvents.PlantWatered -= Brain.OnWatered;
            GardenEvents.BoxArrived -= Brain.OnBoxArrived;
            GardenEvents.BoxOpened -= Brain.OnBoxOpened;
            GardenEvents.VisitorClicked -= Brain.OnVisitor;
            GardenEvents.ItemPlaced -= Brain.OnPlaced;
            GardenEvents.EmptyClick -= OnEmptyClick;
            FocusEvents.PhaseChanged -= Brain.OnPhase;
        }
    }

    void OnDestroy()
    {
        if (initialized && Brain != null) Subscribe(false);
        fader?.Dispose();
        Fx?.Dispose();
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        if (!initialized) return; // waits for GardenDesigner.Start to call Spawn
        if (Designer == null) { Destroy(gameObject); return; }
        float dt = Time.deltaTime;
        Motor.Tick(dt);
        Anim.Tick(dt);
        Look.Tick(dt);
        fader.Tick(dt);

        if (returnState != null && Time.time >= returnAt && !Motor.Moving)
        {
            Anim.Play(returnState, 0.3f);
            CancelReturn();
        }

        Brain.Update(dt);
        brainTimer -= Time.unscaledDeltaTime;
        if (brainTimer <= 0f)
        {
            brainTimer = 1f / Mathf.Max(0.5f, Config.BrainHz);
            Brain.Think();
        }

        if (Time.unscaledTime >= nextContextCheck)
        {
            nextContextCheck = Time.unscaledTime + 5f;
            // Night: fireflies around her wand
            bool night = Brain.IsNight && !Hidden;
            if (night != fireflies) { fireflies = night; Fx.Loop(MascotFx.Kind.Fireflies, night, WandTip); }
        }
    }

    void LateUpdate()
    {
        if (initialized && Designer != null) Motor.AdvanceOnFoot(Time.deltaTime);
    }

    void OnAnimatorIK(int layerIndex) => Look?.OnAnimatorIK(animator);

    // ------------------------------------------------------------
    // Helpers for activities
    // ------------------------------------------------------------

    /// <summary>After a one-shot on the Base layer, cross back to <paramref name="state"/>.</summary>
    public void ReturnToAfter(string state, float seconds)
    {
        returnState = state;
        returnAt = Time.time + Mathf.Max(0.2f, seconds);
    }

    public void CancelReturn() { returnState = null; returnAt = float.MaxValue; }

    /// <summary>Shrinks away (into the tent) or comes back.</summary>
    public void SetHidden(bool hidden)
    {
        if (Hidden == hidden) return;
        Hidden = hidden;
        Fx.Burst(MascotFx.Kind.Sparkles, transform.position + Vector3.up * 0.5f);
        transform.DOScale(hidden ? BaseScale * 0.01f : BaseScale, 0.4f).SetEase(hidden ? Ease.InBack : Ease.OutBack)
            .SetLink(gameObject)
            .OnComplete(() => { foreach (var r in allRenderers) if (!(r is ParticleSystemRenderer)) r.enabled = !Hidden; });
        if (!hidden) foreach (var r in allRenderers) r.enabled = true;
    }

    public Bounds BodyBounds()
    {
        if (skins == null || skins.Length == 0) return new Bounds(transform.position + Vector3.up * 0.5f, new Vector3(0.5f, 1f, 0.5f));
        var b = skins[0].bounds;
        for (int i = 1; i < skins.Length; i++) b.Encapsulate(skins[i].bounds);
        // The rigid head and hair no longer contribute to the skinned body's bounds.
        if (baseHead != null && baseHead.gameObject.activeInHierarchy) b.Encapsulate(baseHead.bounds);
        var hair = CurrentHair == HairStyle.Girl ? girlHair : boyHair;
        if (hair != null && hair.gameObject.activeInHierarchy) b.Encapsulate(hair.bounds);
        return b;
    }

    /// <summary>World height of the top of an item's 3D model.</summary>
    public float ItemTop(GardenItem item)
    {
        float top = item.transform.position.y;
        foreach (var r in item.GetComponentsInChildren<MeshRenderer>(true)) top = Mathf.Max(top, r.bounds.max.y);
        return top;
    }

    public bool OnScreen(Vector3 world)
    {
        var cam = Designer.Cam;
        if (cam == null) return true;
        Vector3 v = cam.WorldToViewportPoint(world);
        return v.z > 0f && v.x > 0f && v.x < 1f && v.y > 0f && v.y < 1f;
    }

    /// <summary>An idle variation for the current context (section 7.2).</summary>
    public string PickIdleVariation(bool sleepy)
    {
        if (sleepy || (Brain.IsNight && Random.value < 0.35f)) return "Idle_Yawn";
        var music = MusicPlayer.Instance;
        if (!Brain.InFocus && music != null && music.IsPlaying && Random.value < Config.MusicTapChance) return "Idle_FootTap";
        float r = Random.value;
        if (r < 0.45f) return "Idle_LookAround";
        if (r < 0.7f) return "Idle_Scratch";
        if (r < 0.9f) return "Idle_CheckBook";
        return "Idle_Yawn";
    }

    void OnEmptyClick(Vector2 screen)
    {
        if (Hidden || Designer.Cam == null) return;
        var b = BodyBounds();
        Vector3 min = Designer.Cam.WorldToScreenPoint(b.min), max = Designer.Cam.WorldToScreenPoint(b.max);
        var rect = Rect.MinMaxRect(Mathf.Min(min.x, max.x), Mathf.Min(min.y, max.y), Mathf.Max(min.x, max.x), Mathf.Max(min.y, max.y));
        if (rect.Contains(screen)) Brain.OnClicked();
    }
}
