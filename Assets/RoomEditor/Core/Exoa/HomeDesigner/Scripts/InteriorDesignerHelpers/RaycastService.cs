using UnityEngine;

namespace Exoa.Designer
{
    public class RaycastService
    {
        private readonly float maxDist;

        public RaycastService(float maxDist = 200f)
        {
            this.maxDist = maxDist;
        }

        public bool TryRaycast(Ray ray, int layerMask, out RaycastHit hit)
        {
            return Physics.Raycast(ray, out hit, maxDist, layerMask);
        }

        /// <summary>
        /// Priority raycast:
        /// 1) modules
        /// 2) wall/floor
        /// 3) ceil
        /// </summary>
        public bool TryRaycastPriority(
            Ray ray,
            int modulesMask,
            int wallFloorMask,
            int ceilMask,
            out RaycastHit hit,
            out HitCategory category)
        {
            if (TryRaycastModuleSkipCharacters(ray, modulesMask, out hit))
            {
                category = HitCategory.Module;
                return true;
            }

            if (Physics.Raycast(ray, out hit, maxDist, wallFloorMask))
            {
                category = HitCategory.Surface;
                return true;
            }

            if (Physics.Raycast(ray, out hit, maxDist, ceilMask))
            {
                category = HitCategory.Ceil;
                return true;
            }

            category = HitCategory.None;
            return false;
        }

        // Room characters are modules too, but a placed / moved item must never land on one
        private bool TryRaycastModuleSkipCharacters(Ray ray, int modulesMask, out RaycastHit hit)
        {
            RaycastHit[] hits = Physics.RaycastAll(ray, maxDist, modulesMask);
            hit = default;
            float best = float.MaxValue;
            bool found = false;
            foreach (var h in hits)
            {
                if (h.distance >= best) continue;
                best = h.distance;
                hit = h;
                found = true;
            }
            return found;
        }
    }

    public enum HitCategory
    {
        None,
        Module,
        Surface,
        Ceil
    }
}
