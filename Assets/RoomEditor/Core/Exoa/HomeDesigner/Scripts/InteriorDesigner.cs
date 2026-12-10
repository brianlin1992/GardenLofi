using Exoa.Cameras;
using Exoa.Common;
using Exoa.Designer.Data;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnuGames;
using static Exoa.Designer.DataModel;

namespace Exoa.Designer
{
    public class InteriorDesigner : MonoBehaviour
    {
        private bool initialized;
        public bool Initialized { get { return initialized; } }
        public IEnumerable<SceneObject> PlacedObjects => registry.AllSceneObjects;

        [HideInInspector] public Grid grid;
        public static UnityEvent OnChangeAnything = new UnityEvent();

        [Header("Ghost / Preview")]
        public Material transparentMaterial;
        public float alpha = .6f;

        [Header("Placement Settings")]
        public float delayBetweenPaint = 1f;
        public float ceilHeight = 3f;
        public float scaleMultiplier = 1f;
        public float ghostRotateSpeed = 45f;
        public float moduleRotationStep = 90f;

        [Header("Snap Settings")]
        public float wallDetectionRadius = .8f;
        public float jointDetectionRadius = .8f;
        public float angleToAvoidWall = 140;

        [SerializeField] private bool snapEnabled = true;

        private LayerMask wallMask;
        private LayerMask wallFloorMask;
        private LayerMask jointMask;
        private LayerMask modulesMask;
        private LayerMask ceilMask;
        private LayerMask roomMask;

        private Transform modulesContainer;
        private GameObject[] prefabs;

        private SceneRegistry registry;
        private RaycastService raycastService;
        private SnapService snapService;
        private GhostController ghostController;

        private GameObject selectedObject;
        private GameObject movingObject;
        // Transform of an existing item when its move started; a cancelled move puts it back
        private GameObject moveRevertObject;
        private Vector3 moveRevertPosition;
        private Quaternion moveRevertRotation;
        private Vector3 moveRevertScale;
        private GameObject currentPrefab;
        private ModuleController currentPrefabOptions;

        private float lastPaint;
        private float desiredYaw;

        private float ghostScale = 1f;
        private const float SCALE_STEP_UP = 1.1f;
        private const float SCALE_STEP_DOWN = 0.9f;
        private const float MIN_SCALE = 0.05f;

        private GameObject lastOutlinedObject;

        public static InteriorDesigner instance;

        // =======================
        // Eased rotation system
        // =======================
        [SerializeField] private float rotateEaseDuration = 0.15f;

        // ✅ PATCH: store reference + affectsGhostYaw flag
        private readonly Dictionary<int, RotationTween> rotationTweens = new Dictionary<int, RotationTween>();

        private struct RotationTween
        {
            public GameObject go;
            public float startTime;
            public float duration;
            public float startYaw;
            public float targetYaw;
            public Quaternion initRot;
            public bool affectsGhostYaw; // ✅ PATCH
        }

        private GameObject _pendingCommitAfterEase;

        // ✅ PATCH: skip snap yaw overwrite while easing
        private int _skipSnapRotationFrames = 0;

        [Header("Spawn Effect")]
        [SerializeField] private float spawnPopDuration = 0.5f;
        [SerializeField] private float spawnPopStartScale = 0.3f;
        [SerializeField] private MyEaseType spawnPopStartTweenType = MyEaseType.easeOutBack;

        [Header("Ghost fallback (no snap)")]
        [SerializeField] private float ghostFollowDistance = 4.0f;
        [SerializeField] private bool allowFallbackFollow = true;

        public UIRoomEditorHUDScreen UIRoom;

        private void Awake()
        {
            Init();
        }

        private void OnDestroy()
        {
            AppController.OnAppStateChange -= OnAppStateChange;
        }

        public void Init()
        {
            if (initialized) return;

            grid = FindObjectOfType<Grid>();
            if (grid == null)
            {
                Debug.LogError("[InteriorDesigner] Grid not found.");
                return;
            }
            //InfoPopup.OnClickDelete.AddListener(DeleteSelectedObject);
            //InfoPopup.OnClickMove.AddListener(OnClickMove);

            roomMask.value = Layers.FloorMask | Layers.WallMask | Layers.ModuleMask | Layers.ExteriorWallMask | Layers.RoofMask;
            wallMask.value = Layers.WallMask;
            wallFloorMask.value = Layers.FloorMask | Layers.WallMask;
            jointMask.value = Layers.JoinMask;
            modulesMask.value = Layers.ModuleMask;
            ceilMask.value = Layers.CeilMask;

            registry = new SceneRegistry();
            raycastService = new RaycastService(150f);
            snapService = new SnapService(wallMask, jointMask, wallDetectionRadius, jointDetectionRadius, angleToAvoidWall);

            if (instance == null) instance = this;
            initialized = true;
        }

        private void Start()
        {
            var containerObj = GameObject.Find("ModulesContainer");
            if (containerObj == null)
            {
                Debug.LogError("[InteriorDesigner] ModulesContainer not found.");
                return;
            }

            modulesContainer = containerObj.transform;

            ghostController = new GhostController(transparentMaterial, alpha, modulesContainer, useAlphaPropertyBlock: false);

            prefabs = Resources.LoadAll<GameObject>(HDSettings.MODULES_FOLDER);
            AppController.OnAppStateChange += OnAppStateChange;
        }

        private void OnAppStateChange(AppController.States state)
        {
            if (state == AppController.States.PreviewBuilding)
            {
                UIRoom.HideSelectedMenu();
                MaterialPopup.Instance.Hide();
                ModuleMenuController.Instance.Hide();
                ClearOutline();
            }
            else
            {
                ModuleMenuController.Instance.Show();
            }
        }

        public void SelectPrefab(string name, bool clearSelection = true)
        {
            if (prefabs == null) return;

            // ✅ If we are selecting from menu (new placement), destroy any current ghost
            // ✅ If we are moving an object, we will NOT destroy it (ghost controller will manage it)
            if (clearSelection && ghostController != null && ghostController.GhostObject != null)
            {
                RevertMovingObject();
                ghostController.DestroyGhost();
                SetMovingState(null);
            }

            // ✅ Reset placement state
            currentPrefab = null;
            currentPrefabOptions = null;

            // ✅ Only clear selection when selecting NEW prefab placement
            if (clearSelection)
            {
                selectedObject = null;
                ClearSelectionUI();
                ClearOutline();
            }

            // ✅ Find prefab
            foreach (var p in prefabs)
            {
                if (p != null && p.name == name)
                {
                    currentPrefab = p;
                    currentPrefabOptions = p.GetComponent<ModuleController>();

                    // ✅ Default yaw for NEW placement only
                    if (clearSelection)
                        desiredYaw = 90f;

                    // ✅ Reset scaling for NEW placement only
                    if (clearSelection)
                        ghostScale = 1f;

                    // ✅ clear tween state only for new placement
                    if (clearSelection)
                    {
                        rotationTweens.Clear();
                        _pendingCommitAfterEase = null;
                        _skipSnapRotationFrames = 0;
                    }

                    return;
                }
            }

            Debug.LogError("[InteriorDesigner] No prefab found: " + name);
        }

        private void Update()
        {
            if (!initialized || grid == null) return;
            if (AppController.Instance == null || AppController.Instance.State == AppController.States.PreviewBuilding) return;

            // ✅ Always update rotation tweens early
            UpdateRotationTweens();

            bool overUI = HDInputs.IsOverUI;
            bool altPressed = HDInputs.AltPressed();
            bool isTap = CameraInputs.IsTap() || CameraInputs.IsUp();

            Vector2 screenPos = BaseTouchInput.GetMousePosition();

            Ray ray = Camera.main.ScreenPointToRay(screenPos);

            // ✅ Right-click clears selection
            if (BaseTouchInput.GetMouseWentDown(1))
            {
                ClearSelectionUI();
                ClearOutline();
                selectedObject = null;
                return;
            }

            // ✅ Allow rotate/scale on selected objects when NOT placing
            if (currentPrefabOptions == null && ghostController.GhostObject == null && selectedObject != null && !overUI)
            {
                HandleSelectedObjectTransformInputs(selectedObject);
            }

            // ✅ Toggle snapping only during placement
            if (!overUI && currentPrefabOptions != null && BaseTouchInput.GetKeyWentDown(KeyCode.Tab))
            {
                snapEnabled = !snapEnabled;
            }

            // ✅ Escape cancels placement/move mode
            if (HDInputs.EscapePressed())
            {
                ExitPlacementMode();
                return;
            }

            // ===============================
            // ✅ SELECTION MODE
            // ===============================
            if (!overUI && currentPrefabOptions == null && isTap)
            {
                if (raycastService.TryRaycast(ray, roomMask.value, out RaycastHit hit))
                {
                    HandleSelection(hit.collider.gameObject, altPressed);
                }
                else
                {
                    // click empty => clear selection
                    ClearSelectionUI();
                    ClearOutline();
                    selectedObject = null;
                }
                return;
            }

            // ===============================
            // ✅ PLACEMENT / MOVE MODE
            // ===============================
            if (!overUI && currentPrefabOptions != null)
            {
                // ALT cancels placement/move mode immediately
                if (altPressed)
                {
                    ExitPlacementMode();
                    return;
                }

                // Raycast into the world
                bool hitSomething = raycastService.TryRaycastPriority(
                    ray,
                    modulesMask.value,
                    wallFloorMask.value,
                    ceilMask.value,
                    out RaycastHit hit,
                    out HitCategory cat
                );

                Vector3 ghostPos;
                bool isFallbackFollow = false;

                // ===============================
                // ✅ Decide ghost position
                // ===============================
                if (!hitSomething && allowFallbackFollow)
                {
                    // fallback = fixed distance in front of camera along mouse ray
                    isFallbackFollow = true;

                    ghostPos = GetMouseFollowPosition(ray);

                    // keep it in front of camera
                    if (Vector3.Dot(Camera.main.transform.forward, (ghostPos - Camera.main.transform.position)) < 0f)
                    {
                        ghostPos = Camera.main.transform.position + Camera.main.transform.forward * ghostFollowDistance;
                    }
                }
                else
                {
                    // Normal placement hit point
                    Vector3 point = hit.point;

                    if (currentPrefabOptions.isGroundTile) point.y = 0;
                    if (currentPrefabOptions.isCeilTile) point.y = ceilHeight;

                    bool snapOnGrid = currentPrefabOptions.snapOnGrid;

                    ghostPos = (snapEnabled && snapOnGrid)
                        ? grid.GetNearestPointOnGrid(point)
                        : point;
                }

                // ===============================
                // ✅ Ensure ghost exists at correct position
                // ===============================
                EnsureGhostExists(ghostPos);

                GameObject ghost = ghostController.GhostObject;
                if (ghost == null) return;

                ghost.transform.position = ghostPos;

                // ===============================
                // ✅ Rotation logic (snap/free/ease)
                // ===============================
                bool easing = IsEasingRotation(ghost);

                if (!isFallbackFollow)
                {
                    // normal snap behavior only when we have valid surface hit
                    SnapResult snapResult = snapService.Snap(ghost.transform, ghostPos, snapEnabled);

                    if (snapResult.snapped)
                    {
                        if (_skipSnapRotationFrames > 0)
                        {
                            _skipSnapRotationFrames--;
                        }
                        else
                        {
                            Quaternion initRot = ghost.GetComponent<ModuleController>()?.GetInitRotation() ?? Quaternion.identity;
                            Quaternion rel = Quaternion.Inverse(initRot) * ghost.transform.rotation;
                            desiredYaw = rel.eulerAngles.y;
                        }
                    }
                    else
                    {
                        // not snapped → free rotation unless easing tween is active
                        if (!easing)
                        {
                            if (Input.GetKey(KeyCode.A)) desiredYaw -= ghostRotateSpeed * Time.deltaTime;
                            if (Input.GetKey(KeyCode.D)) desiredYaw += ghostRotateSpeed * Time.deltaTime;

                            Quaternion initRot = ghost.GetComponent<ModuleController>()?.GetInitRotation() ?? Quaternion.identity;
                            ghost.transform.rotation = Quaternion.Euler(0, desiredYaw, 0) * initRot;
                        }
                    }
                }
                else
                {
                    // fallback follow mode → always free rotation (no snapping)
                    if (!easing)
                    {
                        if (Input.GetKey(KeyCode.A)) desiredYaw -= ghostRotateSpeed * Time.deltaTime;
                        if (Input.GetKey(KeyCode.D)) desiredYaw += ghostRotateSpeed * Time.deltaTime;

                        Quaternion initRot = ghost.GetComponent<ModuleController>()?.GetInitRotation() ?? Quaternion.identity;
                        ghost.transform.rotation = Quaternion.Euler(0, desiredYaw, 0) * initRot;
                    }
                }

                // ===============================
                // ✅ Scaling always works
                // ===============================
                HandleGhostScalingInput();

                // ===============================
                // ✅ Press R → eased rotate (always works)
                // ===============================
                if (BaseTouchInput.GetKeyWentDown(KeyCode.R))
                {
                    StartEasedRotate45(ghost, affectsGhostYaw: true);

                    // Prevent snap from overwriting during ease
                    _skipSnapRotationFrames = Mathf.CeilToInt(rotateEaseDuration / Time.deltaTime) + 2;
                }

                // ===============================
                // ✅ Only allow placement on valid surface
                // ===============================
                if (!isFallbackFollow && isTap && !overUI)
                {
                    if (lastPaint > Time.time - delayBetweenPaint) return;
                    lastPaint = Time.time;

                    PlaceRealObjectFromGhost(ghost);
                    ClearOutline();
                }
            }
        }


        // ============================================================
        // ✅ Selected object rotate / scale
        // ============================================================

        private void HandleSelectedObjectTransformInputs(GameObject go)
        {
            if (go == null) return;

            bool up = BaseTouchInput.GetKeyWentDown(KeyCode.W);
            bool down = BaseTouchInput.GetKeyWentDown(KeyCode.S);

            if (up || down)
            {
                float mul = up ? SCALE_STEP_UP : SCALE_STEP_DOWN;
                ScaleObject(go, mul);
                CommitSelectedTransform(go);
            }

            // ✅ PATCH: Eased rotation for selected object too
            if (BaseTouchInput.GetKeyWentDown(KeyCode.R))
            {
                StartEasedRotate45(go, affectsGhostYaw: false);
                _pendingCommitAfterEase = go;
            }
        }

        private void ScaleObject(GameObject go, float mul)
        {
            Vector3 s = go.transform.localScale * mul;

            s.x = Mathf.Max(MIN_SCALE, s.x);
            s.y = Mathf.Max(MIN_SCALE, s.y);
            s.z = Mathf.Max(MIN_SCALE, s.z);

            go.transform.localScale = s;
        }

        private void CommitSelectedTransform(GameObject go)
        {
            ModuleId mid = go.GetComponent<ModuleId>();
            if (mid != null)
            {
                registry.UpdateTransform(mid.Id, go.transform);
            }

            OnChangeAnything.Invoke();
        }

        // ============================================================
        // ✅ Outline highlight
        // ============================================================

        // The outline is the selection highlight: every select / cancel path goes through here,
        // while selectedObject itself is often left set after a cancel
        private void AddObjectOutline(GameObject go)
        {
            if (lastOutlinedObject == go) return;

            if (lastOutlinedObject != null)
            {
                OutlineHandler old = lastOutlinedObject.GetComponent<OutlineHandler>();
                if (old != null) old.ShowOutline(false);
            }

            if (go != null)
            {
                OutlineHandler b = go.GetComponent<OutlineHandler>();
                if (b == null) b = go.AddComponent<OutlineHandler>();
                b.ShowOutline(true, 0);
            }

            lastOutlinedObject = go;

            if (go == null)
                SetMovingState(null);
            A2AppController.A2Instance?.ToggleSelectingObject?.Invoke(go != null, go != null ? go.GetComponent<ModuleController>() : null);
        }

        private void SetMovingState(GameObject go)
        {
            if (movingObject == go) return;
            GameObject prev = movingObject;
            movingObject = go;
            GameObject target = go != null ? go : prev;
            A2AppController.A2Instance?.ToggleToMovingStateObject?.Invoke(go != null, target != null ? target.GetComponent<ModuleController>() : null);
        }

        public void ClearOutline()
        {
            AddObjectOutline(null);
        }

        // ============================================================
        // ✅ Ghost / Place / Scale
        // ============================================================

        private void EnsureGhostExists(Vector3 targetPos)
        {
            if (ghostController.GhostObject != null)
                return;

            if (currentPrefab == null || currentPrefabOptions == null)
                return;

            Quaternion initRot = currentPrefabOptions.GetInitRotation();
            Quaternion rot = Quaternion.Euler(0, desiredYaw, 0) * initRot;

            Vector3 scale = Vector3.one * scaleMultiplier * ghostScale;

            GameObject ghost = ghostController.CreateCloneGhost(currentPrefab, targetPos, rot, scale);
            SetMovingState(ghost);
        }

        private void HandleGhostScalingInput()
        {
            GameObject ghost = ghostController.GhostObject;
            if (ghost == null) return;

            bool up = BaseTouchInput.GetKeyWentDown(KeyCode.W);
            bool down = BaseTouchInput.GetKeyWentDown(KeyCode.S);

            if (!up && !down) return;

            float mul = up ? SCALE_STEP_UP : SCALE_STEP_DOWN;

            ghostScale *= mul;
            ghostScale = Mathf.Max(MIN_SCALE, ghostScale);

            ghost.transform.localScale *= mul;
        }

        private void PlaceRealObjectFromGhost(GameObject ghost)
        {
            if (!ghostController.IsCloneGhost)
            {
                CommitMovedObject(ghost);
                // Placed for good: ExitPlacementMode must not revert it
                moveRevertObject = null;

                // No outline: both callers clear it right after placing, which ends the selection
                selectedObject = ghost;

                ExitPlacementMode(); // ✅ single-shot after move too

                OnChangeAnything.Invoke();
                return;
            }

            SceneObject so = new SceneObject();
            so.prefabName = currentPrefab.name;
            so.position = ghost.transform.localPosition;
            so.rotation = ghost.transform.rotation.eulerAngles;
            so.scale = ghost.transform.localScale;

            GameObject real = Instantiate(currentPrefab, modulesContainer);
            real.name = currentPrefab.name;
            real.transform.localPosition = so.position;

            ModuleController mc = real.GetComponent<ModuleController>();
            Quaternion initRot = mc != null ? mc.GetInitRotation() : Quaternion.identity;
            real.transform.rotation = Quaternion.Euler(so.rotation) * initRot;
            Vector3 finalScale = so.scale;
            real.transform.localScale = finalScale;

            // ✅ Spawn pop animation (scale from 0.3 → 1 in 0.5s)
            StartCoroutine(SpawnPopEffect(real.transform, finalScale));

            ModuleId mid = real.GetComponent<ModuleId>();
            if (mid == null) mid = real.AddComponent<ModuleId>();
            mid.EnsureId();

            registry.Register(mid.Id, so, real);

            selectedObject = real;

            // The ghost clone dies with ExitPlacementMode: hand the moving-off event the real item instead
            movingObject = real;
            ExitPlacementMode(); // ✅ stop placing after first create

            OnChangeAnything.Invoke();
        }

        private void CommitMovedObject(GameObject go)
        {
            ModuleId mid = go.GetComponent<ModuleId>();
            if (mid == null)
            {
                mid = go.AddComponent<ModuleId>();
                mid.EnsureId();
            }

            if (!registry.Contains(mid.Id))
            {
                SceneObject so = new SceneObject();
                so.prefabName = go.name;
                so.position = go.transform.localPosition;
                so.rotation = go.transform.rotation.eulerAngles;
                so.scale = go.transform.localScale;

                registry.Register(mid.Id, so, go);
            }
            else
            {
                registry.UpdateTransform(mid.Id, go.transform);
            }
        }

        // ============================================================
        // ✅ Selection / Delete / Move
        // ============================================================

        private void HandleSelection(GameObject hitGO, bool altPressed)
        {
            GameObject module = FindParentObjectWithTag(hitGO, Tags.Module);
            if (module != null)
            {
                selectedObject = module;
                AddObjectOutline(selectedObject);

                if (altPressed)
                {
                    ConfirmDeleteSelectedObject();
                    return;
                }

                ShowModulePopup(module);
                return;
            }

            GameObject surface = TrySelectSurface(hitGO);
            if (surface != null)
            {
                selectedObject = surface;
                AddObjectOutline(selectedObject);
            }
            else
            {
                ClearOutline();
                selectedObject = null;
            }
        }

        // Every player-facing delete goes through here; DeleteSelectedObject runs only on Yes
        public void ConfirmDeleteSelectedObject()
        {
            if (selectedObject == null) return;

            GameObject target = selectedObject;
            string itemName = LocalizeManager.GetLocalizedText(target.name.ToLower() + "_name");

            UIMan.Instance.ShowPopup(LocalizeManager.GetLocalizedText("alert"),
                string.Format(LocalizeManager.GetLocalizedText("msg_remove_room_item"), itemName),
                LocalizeManager.GetLocalizedText("yes"), LocalizeManager.GetLocalizedText("no"),
                (args) =>
                {
                    // Destroyed or reselected while the popup was open
                    if (target == null) return;
                    selectedObject = target;
                    DeleteSelectedObject();
                });
        }

        public void DeleteSelectedObject()
        {
            if (selectedObject == null) return;

            ClearOutline();

            ModuleId mid = selectedObject.GetComponent<ModuleId>();
            if (mid != null)
            {
                registry.Remove(mid.Id);
            }

            Destroy(selectedObject);
            selectedObject = null;

            UIRoom.HideSelectedMenu();
            MaterialPopup.Instance.Hide();

            OnChangeAnything.Invoke();
        }
        

        public void OnClickMove()
        {
            if (selectedObject == null) return;

            // ✅ Cache before anything
            GameObject movingObj = selectedObject;

            moveRevertObject = movingObj;
            moveRevertPosition = movingObj.transform.localPosition;
            moveRevertRotation = movingObj.transform.localRotation;
            moveRevertScale = movingObj.transform.localScale;

            // ✅ Select prefab but DON'T clear selection
            SelectPrefab(movingObj.name, clearSelection: false);

            // ✅ Turn selected object into ghost
            ghostController.UseExistingAsGhost(movingObj);

            desiredYaw = movingObj.transform.eulerAngles.y;
            ghostScale = movingObj.transform.localScale.x;

            AddObjectOutline(movingObj);
            SetMovingState(movingObj);
        }


        // ============================================================
        // ✅ Tween Rotation Helpers (PATCHED)
        // ============================================================

        private float EaseInOut(float t)
        {
            return t * t * (3f - 2f * t);
        }

        private void StartEasedRotate45(GameObject go, bool affectsGhostYaw)
        {
            if (go == null) return;

            ModuleController mc = go.GetComponent<ModuleController>();
            Quaternion initRot = mc != null ? mc.GetInitRotation() : Quaternion.identity;

            Quaternion relative = Quaternion.Inverse(initRot) * go.transform.rotation;
            float currentYaw = relative.eulerAngles.y;
            currentYaw = (currentYaw % 360f + 360f) % 360f;

            const float step = 45f;
            float snappedYaw = Mathf.Round(currentYaw / step) * step;
            float nextYaw = snappedYaw + step;
            nextYaw = (nextYaw % 360f + 360f) % 360f;

            int key = go.GetInstanceID();

            rotationTweens[key] = new RotationTween
            {
                go = go,
                startTime = Time.time,
                duration = rotateEaseDuration,
                startYaw = snappedYaw,
                targetYaw = nextYaw,
                initRot = initRot,
                affectsGhostYaw = affectsGhostYaw
            };

            // ✅ PATCH: while easing ghost, stop snap sync from overwriting desiredYaw
            if (affectsGhostYaw)
                _skipSnapRotationFrames = Mathf.CeilToInt(rotateEaseDuration / Time.deltaTime) + 2;
        }

        private void StartEasedRotateMinus45(GameObject go, bool affectsGhostYaw)
        {
            if (go == null) return;

            ModuleController mc = go.GetComponent<ModuleController>();
            Quaternion initRot = mc != null ? mc.GetInitRotation() : Quaternion.identity;

            Quaternion relative = Quaternion.Inverse(initRot) * go.transform.rotation;
            float currentYaw = relative.eulerAngles.y;
            currentYaw = (currentYaw % 360f + 360f) % 360f;

            const float step = 45f;

            float snappedYaw = Mathf.Round(currentYaw / step) * step;
            float nextYaw = snappedYaw - step;

            nextYaw = (nextYaw % 360f + 360f) % 360f;

            int key = go.GetInstanceID();

            rotationTweens[key] = new RotationTween
            {
                go = go,
                startTime = Time.time,
                duration = rotateEaseDuration,
                startYaw = snappedYaw,
                targetYaw = nextYaw,
                initRot = initRot,
                affectsGhostYaw = affectsGhostYaw
            };

            if (affectsGhostYaw)
                _skipSnapRotationFrames = Mathf.CeilToInt(rotateEaseDuration / Time.deltaTime) + 2;
        }

        private bool IsEasingRotation(GameObject go)
        {
            if (go == null) return false;
            return rotationTweens.ContainsKey(go.GetInstanceID());
        }

        private void UpdateRotationTweens()
        {
            if (rotationTweens.Count == 0) return;

            var keys = new List<int>(rotationTweens.Keys);

            for (int i = 0; i < keys.Count; i++)
            {
                int key = keys[i];
                RotationTween tw = rotationTweens[key];

                if (tw.go == null)
                {
                    rotationTweens.Remove(key);
                    continue;
                }

                float rawT = (Time.time - tw.startTime) / tw.duration;
                float t = Mathf.Clamp01(rawT);
                float eased = EaseInOut(t);

                float yaw = Mathf.LerpAngle(tw.startYaw, tw.targetYaw, eased);
                tw.go.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * tw.initRot;

                if (rawT >= 1f)
                {
                    rotationTweens.Remove(key);

                    // ✅ PATCH: THIS IS THE MAIN FIX — sync desiredYaw to final yaw so it doesn't snap back
                    if (tw.affectsGhostYaw)
                    {
                        desiredYaw = tw.targetYaw;
                    }

                    if (_pendingCommitAfterEase == tw.go)
                    {
                        CommitSelectedTransform(tw.go);
                        _pendingCommitAfterEase = null;
                    }
                }
            }
        }

        // ============================================================
        // ✅ Utilities
        // ============================================================

        public static GameObject FindParentObjectWithTag(GameObject go, string tag)
        {
            if (go == null) return null;

            while (go != null && (go.tag != tag || go.name == "Collider"))
            {
                if (go.transform.parent == null) break;
                go = go.transform.parent.gameObject;
            }

            return go != null && go.tag == tag ? go : null;
        }

        private void ClearSelectionUI()
        {
            UIRoom.HideSelectedMenu();
            MaterialPopup.Instance.Hide();
        }

        private void ShowModulePopup(GameObject module)
        {
            ModuleDataModels.Module p = AppController.Instance.GetModuleByPrefab(module.name);
            UIRoom.ShowSelectedMenu(module.transform);
            //InfoPopup.Instance.Show(module.transform, p, true, false);
            MaterialPopup.Instance.Hide();
        }

        public void ShowInfo()
        {
            var id = selectedObject.name.ToLower();
            FurniturePreviewControl.Instance.SpawnPreviewObj(selectedObject);
            UIMan.Instance.ShowDialog<UIFurnitureInfoDialog>(id);
        }

        private GameObject TrySelectSurface(GameObject hitGO)
        {
            GameObject m;

            m = FindParentObjectWithTag(hitGO, Tags.Wall);
            if (m != null)
            {
                MaterialPopup.Instance.ShowMode(MaterialPopupUI.Mode.InteriorWall, m);
                UIRoom.HideSelectedMenu();
                return m;
            }

            m = FindParentObjectWithTag(hitGO, Tags.ExteriorWall);
            if (m != null)
            {
                MaterialPopup.Instance.ShowMode(MaterialPopupUI.Mode.ExteriorWall, m);
                UIRoom.HideSelectedMenu();
                return m;
            }

            m = FindParentObjectWithTag(hitGO, Tags.Floor);
            if (m != null)
            {
                MaterialPopup.Instance.ShowMode(MaterialPopupUI.Mode.Floor, m);
                UIRoom.HideSelectedMenu();
                return m;
            }

            m = FindParentObjectWithTag(hitGO, Tags.Roof);
            if (m != null)
            {
                MaterialPopup.Instance.ShowMode(MaterialPopupUI.Mode.Roof, m);
                UIRoom.HideSelectedMenu();
                return m;
            }

            m = FindParentObjectWithTag(hitGO, Tags.Outside);
            if (m != null)
            {
                MaterialPopup.Instance.ShowMode(MaterialPopupUI.Mode.Outside, m);
                UIRoom.HideSelectedMenu();
                return m;
            }

            return null;
        }

        // ============================================================
        // ✅ PUBLIC SAVE/LOAD API
        // ============================================================

        public GameObject LoadSceneObject(SceneObject so, Transform parentOverride = null)
        {
            if (so.prefabName == null)
            {
                Debug.LogError("[InteriorDesigner] LoadSceneObject failed: prefabName is null");
                return null;
            }

            GameObject prefab = TabMenu.FindModuleByName(so.prefabName);
            if (prefab == null)
            {
                Debug.LogError("[InteriorDesigner] LoadSceneObject failed: prefab not found: " + so.prefabName);
                return null;
            }

            Transform parent = parentOverride != null ? parentOverride : modulesContainer;
            if (parent == null)
            {
                Debug.LogError("[InteriorDesigner] LoadSceneObject failed: modulesContainer is null.");
                return null;
            }

            GameObject real = Instantiate(prefab, parent);
            real.name = prefab.name;
            real.transform.localPosition = so.position;

            ModuleController mc = real.GetComponent<ModuleController>();
            Quaternion initRot = mc != null ? mc.GetInitRotation() : Quaternion.identity;
            real.transform.rotation = Quaternion.Euler(so.rotation) * initRot;

            if (so.scale != Vector3.zero)
                real.transform.localScale = so.scale;

            ModuleId mid = real.GetComponent<ModuleId>();
            if (mid == null) mid = real.AddComponent<ModuleId>();
            mid.EnsureId();

            registry.Register(mid.Id, so, real);
            return real;
        }

        public void ClearGhost()
        {
            if (ghostController != null)
                ghostController.DestroyGhost();
        }

        // A move that ends without placing (B, Escape, Alt, picking another item) puts the item back
        private void RevertMovingObject()
        {
            if (moveRevertObject == null) return;
            GameObject go = moveRevertObject;
            moveRevertObject = null;
            if (go != ghostController.GhostObject) return;

            // A running 45° ease would turn it again after the revert
            rotationTweens.Remove(go.GetInstanceID());
            if (_pendingCommitAfterEase == go) _pendingCommitAfterEase = null;

            go.transform.localPosition = moveRevertPosition;
            go.transform.localRotation = moveRevertRotation;
            go.transform.localScale = moveRevertScale;
        }

        public void ExitPlacementMode()
        {
            RevertMovingObject();
            ClearGhost();
            currentPrefab = null;
            currentPrefabOptions = null;
            SetMovingState(null);
        }

        private System.Collections.IEnumerator SpawnPopEffect(Transform t, Vector3 finalScale)
        {
            if (t == null) yield break;

            float duration = spawnPopDuration;
            float startMul = spawnPopStartScale;

            Vector3 startScale = finalScale;
            startScale.y *= startMul;
            startScale.x *= 1.2f;
            startScale.z *= 1.2f;
            t.localScale = startScale;

            float startTime = Time.time;

            while (true)
            {
                float elapsed = Time.time - startTime;
                float rawT = elapsed / duration;

                if (rawT >= 1f)
                    break;
                float easeT = MyEase.easeTween(spawnPopStartTweenType, rawT, 0, 1, 1);
                t.localScale = Vector3.Lerp(startScale, finalScale, easeT);
                yield return null;
            }

            t.localScale = finalScale;
        }

        private Vector3 GetMouseFollowPosition(Ray ray)
        {
            // Fixed distance in front of camera along mouse ray
            return ray.origin + ray.direction.normalized * ghostFollowDistance;
        }


        //Controller
        public GameObject GetGhostObject()
        {
            if (ghostController == null) return null;
            return ghostController.GhostObject;
        }

        public void PlaceItemFromController()
        {
            GameObject ghost = GetGhostObject();
            if (ghost == null)
                return;

            if (!IsGhostOnValidSurface(ghost))
                return;

            PlaceRealObjectFromGhost(ghost);
        }

        private bool IsGhostOnValidSurface(GameObject ghost)
        {
            Vector3 pos = ghost.transform.position;

            if (Physics.Raycast(pos + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 2f, wallFloorMask.value))
            {
                return true;
            }

            return false;
        }

        public void RotateGhostFromController(float dir)
        {
            GameObject ghost = GetGhostObject();
            if (ghost == null) return;

            if (dir > 0)
                StartEasedRotate45(ghost, true);
            else
                StartEasedRotateMinus45(ghost, true); 
        }

        public void ScaleGhostFromController(float dir)
        {
            GameObject ghost = GetGhostObject();
            if (ghost == null) return;

            float mul = dir > 0 ? SCALE_STEP_UP : SCALE_STEP_DOWN;

            ghostScale *= mul;
            ghostScale = Mathf.Max(MIN_SCALE, ghostScale);

            ghost.transform.localScale *= mul;
        }

        public GameObject PickModuleFromScreen(Vector2 screenPos)
        {
            Ray ray = Camera.main.ScreenPointToRay(screenPos);

            if (Physics.Raycast(ray, out RaycastHit hit, 200f))
            {
                GameObject module = FindParentObjectWithTag(hit.collider.gameObject, Tags.Module);

                if (module != null)
                {
                    selectedObject = module;
                    AddObjectOutline(module);

                    ghostController.UseExistingAsGhost(module);

                    desiredYaw = module.transform.eulerAngles.y;
                    ghostScale = module.transform.localScale.x;
                    // Shows the A / X / Y glyphs for Info / Move / Delete
                    ShowModulePopup(module);
                    return module;
                }

                // Walls and floors open their material popup, as a mouse click does
                GameObject surface = TrySelectSurface(hit.collider.gameObject);
                if (surface != null)
                {
                    selectedObject = surface;
                    AddObjectOutline(surface);
                }
            }

            return null;
        }

        // Same as a right click: drops the selection and closes its popups
        public void ClearSelection()
        {
            ClearSelectionUI();
            ClearOutline();
            selectedObject = null;
        }
    }
}
