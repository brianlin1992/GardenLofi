using UnityEngine;

namespace Exoa.Designer
{
    public struct SnapResult
    {
        public bool snapped;
        public Vector3 position;
        public Quaternion rotation;
    }

    public class SnapService
    {
        private readonly LayerMask wallMask;
        private readonly LayerMask jointMask;
        private readonly float wallDetectionRadius;
        private readonly float jointDetectionRadius;
        private readonly float angleToAvoidWall;

        public SnapService(LayerMask wallMask, LayerMask jointMask,
            float wallDetectionRadius, float jointDetectionRadius, float angleToAvoidWall)
        {
            this.wallMask = wallMask;
            this.jointMask = jointMask;
            this.wallDetectionRadius = wallDetectionRadius;
            this.jointDetectionRadius = jointDetectionRadius;
            this.angleToAvoidWall = angleToAvoidWall;
        }

        public SnapResult Snap(Transform obj, Vector3 mousePos, bool enableSnap)
        {
            SnapResult r = new SnapResult
            {
                snapped = false,
                position = obj.position,
                rotation = obj.rotation
            };

            if (enableSnap)
            {
                bool snappedNow = false;

                snappedNow = Join.SnapToWalls(wallMask, obj, mousePos, wallDetectionRadius, angleToAvoidWall) || snappedNow;
                //snappedNow = Join.SnapToJointsLeftRight(jointMask, obj, mousePos, jointDetectionRadius) || snappedNow;
                snappedNow = Join.SnapToJointsFacing(jointMask, obj, mousePos, jointDetectionRadius) || snappedNow;

                r.snapped = snappedNow;
            }

            // Always keep inside
            Join.SnapInsideRoom(obj);

            // Return the final transform results
            r.position = obj.position;
            r.rotation = obj.rotation;

            return r;
        }

        public bool HasTargetsNearby(Vector3 pos)
        {
            if (Physics.OverlapSphere(pos, jointDetectionRadius, jointMask).Length > 0)
                return true;

            if (Physics.OverlapSphere(pos, wallDetectionRadius, wallMask).Length > 0)
                return true;

            return false;
        }
    }
}
