using System.Collections.Generic;
using UnityEngine;

namespace Exoa.Designer
{
    public class GhostController
    {
        public GameObject GhostObject { get; private set; }
        public bool IsCloneGhost { get; private set; }

        private readonly Material ghostFxMaterial; // optional: used only if ModuleController.Ghost requires it
        private readonly float alpha;
        private readonly Transform modulesContainer;

        // Cache original state for move-mode
        private int originalLayer;
        private bool cachedOriginalState;

        // Optional: use property blocks to change alpha without changing materials
        private readonly MaterialPropertyBlock mpb = new MaterialPropertyBlock();
        private bool useAlphaPropertyBlock = true;

        public GhostController(Material ghostFxMaterial, float alpha, Transform modulesContainer, bool useAlphaPropertyBlock = true)
        {
            this.ghostFxMaterial = ghostFxMaterial;
            this.alpha = alpha;
            this.modulesContainer = modulesContainer;
            this.useAlphaPropertyBlock = useAlphaPropertyBlock;
        }

        public void DestroyGhost()
        {
            if (GhostObject == null) return;

            if (IsCloneGhost)
            {
                // Destroy waits for the frame end; a save this frame must not see the ghost
                GhostObject.transform.SetParent(null);
                Object.Destroy(GhostObject);
            }
            else
            {
                RestoreOriginalState(GhostObject);
            }

            GhostObject = null;
            IsCloneGhost = false;
            cachedOriginalState = false;
        }

        public GameObject CreateCloneGhost(GameObject prefab, Vector3 pos, Quaternion rot, Vector3 scale)
        {
            DestroyGhost();

            GameObject go = Object.Instantiate(prefab);
            go.name = prefab.name;
            go.transform.SetParent(modulesContainer, false);
            go.transform.position = pos;
            go.transform.rotation = rot;
            go.transform.localScale = scale;

            SetupGhost(go);

            GhostObject = go;
            IsCloneGhost = true;
            return go;
        }

        public void UseExistingAsGhost(GameObject existing)
        {
            DestroyGhost();

            GhostObject = existing;
            IsCloneGhost = false;

            CacheOriginalState(existing);
            SetupGhost(existing);
        }

        private void CacheOriginalState(GameObject go)
        {
            if (go == null) return;
            originalLayer = go.layer;
            cachedOriginalState = true;
        }

        private void RestoreOriginalState(GameObject go)
        {
            if (go == null) return;

            // Restore layer recursively to original
            ApplyLayerRecursively(go, originalLayer);

            // Remove alpha override if used
            if (useAlphaPropertyBlock)
                ClearAlpha(go);

            ModuleController mc = go.GetComponent<ModuleController>();
            if (mc != null)
            {
                mc.isGhost = false;
                mc.Unghost();
            }
        }

        private void SetupGhost(GameObject go)
        {
            Debug.Log("Setting up ghost for " + go);
            // Set ghost layer (so raycast rules can ignore it while placing)
            go.ApplyLayerRecursively("Ghost");

            ModuleController mc = go.GetComponent<ModuleController>();
            if (mc != null)
            {
                mc.isGhost = true;

                // ✅ Optional: If you still want the Ghost() effect but not materials
                // If Ghost() changes materials internally and you don't want that, disable it.
                //mc.Ghost(ghostFxMaterial, alpha);
            }

            // ✅ Keep original materials. Only optionally alpha-fade through property block
            if (useAlphaPropertyBlock)
                ApplyAlpha(go, alpha);
        }

        // ==============================
        // Alpha using MaterialPropertyBlock (no material swap)
        // ==============================
        private void ApplyAlpha(GameObject go, float a)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);

            foreach (Renderer r in renderers)
            {
                // Read current property block
                r.GetPropertyBlock(mpb);

                // Try common shader color properties
                if (r.sharedMaterial != null)
                {
                    if (r.sharedMaterial.HasProperty("_BaseColor"))
                    {
                        Color c = r.sharedMaterial.GetColor("_BaseColor");
                        c.a = a;
                        mpb.SetColor("_BaseColor", c);
                        r.SetPropertyBlock(mpb);
                    }
                    else if (r.sharedMaterial.HasProperty("_Color"))
                    {
                        Color c = r.sharedMaterial.GetColor("_Color");
                        c.a = a;
                        mpb.SetColor("_Color", c);
                        r.SetPropertyBlock(mpb);
                    }
                }
            }
        }

        private void ClearAlpha(GameObject go)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            foreach (Renderer r in renderers)
            {
                r.SetPropertyBlock(null);
            }
        }

        private void ApplyLayerRecursively(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform t in go.transform)
                ApplyLayerRecursively(t.gameObject, layer);
        }
    }
}
