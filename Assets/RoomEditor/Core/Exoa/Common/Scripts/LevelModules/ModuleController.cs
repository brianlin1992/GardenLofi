
using Sirenix.OdinInspector;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Exoa.Designer
{
    /// <summary>
    /// The ModuleController class inherits from OutlineHandler and manages the behavior of modules in the scene.
    /// It includes properties for grid snapping, tile type, collider handling, and initial rotation.
    /// </summary>
    public class ModuleController : OutlineHandler
    {
        /// <summary>
        /// Indicates whether the module should snap to a grid.
        /// </summary>
        public bool snapOnGrid = true;

        /// <summary>
        /// Indicates if the module represents a ground tile.
        /// </summary>
        public bool isGroundTile;

        /// <summary>
        /// Indicates if the module represents a ceiling tile.
        /// </summary>
        public bool isCeilTile;

        /// <summary>
        /// If true, other module colliders will be ignored.
        /// </summary>
        public bool ignoreOtherModuleColliders;

        /// <summary>
        /// The initial rotation of the module in Euler angles.
        /// </summary>
        public Vector3 initRotation;

        /// <summary>
        /// Initializes the module by calling the base Start method and cleaning up
        /// children objects with the name "remove" under certain conditions.
        /// </summary>
        override protected void Start()
        {
            base.Start();
            if (SceneManager.GetActiveScene().name != "LevelEditor")
            {
                transform.DestroyChildrenByName("remove", true);
            }
        }

        /// <summary>
        /// Gets the initial rotation of the module as a Quaternion based on the initRotation property.
        /// </summary>
        /// <returns>A Quaternion representing the initial rotation of the module.</returns>
        public Quaternion GetInitRotation()
        {
            return Quaternion.Euler(initRotation);
        }
        #if UNITY_EDITOR
        [Button]
        public void SetupApplianceCollider()
        {
            ColliderBuilder.EnsureColliderChild(this.transform);
        }
        public static class ColliderBuilder
        {
            /// <summary>
            /// Ensures a child named "Collider" exists under root.
            /// If missing: clones a MeshRenderer object, unpacks prefab (Editor only),
            /// removes colliders, adds a BoxCollider fitted to MeshRenderer bounds,
            /// then removes MeshRenderer & MeshFilter on the clone.
            /// </summary>
            public static GameObject EnsureColliderChild(Transform root)
            {
                if (root == null) return null;

                // 1) If already has child named "Collider" -> done
                Transform existing = root.Find("Collider");
                if (existing != null) return existing.gameObject;

                // 2) Find a MeshRenderer in children (include inactive for safety)
                MeshRenderer sourceMr = root.GetComponentInChildren<MeshRenderer>(true);
                if (sourceMr == null)
                {
                    Debug.LogWarning($"[{root.name}] No MeshRenderer found in children. Cannot build Collider child.");
                    return null;
                }

                GameObject sourceGo = sourceMr.gameObject;

                // 3) Clone it under root
                GameObject clone = Object.Instantiate(sourceGo, root);
                clone.name = "Collider";

                // (Optional) Reset local transform so it matches the cloned hierarchy position cleanly.
                // If you want it to keep exact copied local transform, you can remove these 3 lines.
                // clone.transform.localPosition = sourceGo.transform.localPosition;
                // clone.transform.localRotation = sourceGo.transform.localRotation;
                // clone.transform.localScale    = sourceGo.transform.localScale;

                // 4) Unpack completely if clone is a prefab instance (Editor only)
                if (PrefabUtility.IsPartOfPrefabInstance(clone))
                {
                    PrefabUtility.UnpackPrefabInstance(
                        clone,
                        PrefabUnpackMode.Completely,
                        InteractionMode.AutomatedAction
                    );
                }

                // 5) Remove all Collider components in the clone (including children)
                var colliders = clone.GetComponentsInChildren<Collider>(true);
                foreach (var c in colliders)
                {
                    if (c != null) Object.DestroyImmediate(c);
                }

                // 6) Fit a new BoxCollider to the MeshRenderer bounds (world bounds -> convert to local)
                // Prefer the MeshRenderer on the clone (same relative setup)
                MeshRenderer cloneMr = clone.GetComponentInChildren<MeshRenderer>(true);
                if (cloneMr == null)
                {
                    Debug.LogWarning($"[{root.name}] Clone has no MeshRenderer to fit bounds. Leaving empty Collider object.");
                }
                else
                {
                    Bounds worldBounds = cloneMr.bounds;

                    BoxCollider box = clone.AddComponent<BoxCollider>();

                    // Convert world-space bounds center to clone local space
                    Vector3 localCenter = clone.transform.InverseTransformPoint(worldBounds.center);

                    // Convert world-space extents to local space (approx, works well for typical cases)
                    // We take 3 axis vectors in world space and convert them to local magnitudes.
                    Vector3 worldExtents = worldBounds.extents;

                    Vector3 localExtX = clone.transform.InverseTransformVector(new Vector3(worldExtents.x, 0f, 0f));
                    Vector3 localExtY = clone.transform.InverseTransformVector(new Vector3(0f, worldExtents.y, 0f));
                    Vector3 localExtZ = clone.transform.InverseTransformVector(new Vector3(0f, 0f, worldExtents.z));

                    Vector3 localExtents = new Vector3(
                        Mathf.Abs(localExtX.x) + Mathf.Abs(localExtY.x) + Mathf.Abs(localExtZ.x),
                        Mathf.Abs(localExtX.y) + Mathf.Abs(localExtY.y) + Mathf.Abs(localExtZ.y),
                        Mathf.Abs(localExtX.z) + Mathf.Abs(localExtY.z) + Mathf.Abs(localExtZ.z)
                    );

                    box.center = localCenter;
                    box.size = localExtents * 2f;
                }

                // 7) Remove MeshRenderer and MeshFilter to clean up
                // Remove all MeshRenderers in the clone hierarchy (optional: only root one)
                var meshRenderers = clone.GetComponentsInChildren<MeshRenderer>(true);
                foreach (var mr in meshRenderers)
                {
                    if (mr != null) Object.DestroyImmediate(mr);
                }

                var meshFilters = clone.GetComponentsInChildren<MeshFilter>(true);
                foreach (var mf in meshFilters)
                {
                    if (mf != null) Object.DestroyImmediate(mf);
                }
                int layer = LayerMask.NameToLayer("Module");
                if (layer == -1)
                {
                    Debug.LogError($"Layer '{"Module"}' does not exist.");
                }
                clone.layer = layer;
                return clone;
            }
        }
#endif
    }
}
