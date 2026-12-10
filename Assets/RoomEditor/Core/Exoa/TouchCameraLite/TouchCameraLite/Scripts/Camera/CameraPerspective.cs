using Exoa.Designer;
using Exoa.Events;
using Exoa.Touch;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Exoa.Cameras
{
    public class CameraPerspective : CameraPerspBase, ITouchPerspCamera
    {
        /// <summary>
        /// Init some camera parameters
        /// </summary>
        override protected void Init()
        {
            base.Init();

            // Calculating the initial parameters based on camera's transform
            initialRotation = transform.rotation.eulerAngles;
            GetInitialRotation();
            initDistance = CalculateDistance(transform.position, transform.rotation);
            initOffset = CalculateOffset(transform.position, transform.rotation, initDistance, groundHeight + cameraFocusHeight);

            currentPitch = initialRotation.x;
            currentYaw = initialRotation.y;

            finalOffset = initOffset;
            finalDistance = CalculateClampedDistance(initDistance, minMaxDistance);
            finalRotation = GetRotationFromPitchYaw();
            finalPosition = CalculatePosition(finalOffset, finalRotation, finalDistance);


        }

        public override void FocusCameraOnGameObject(GameObject go, bool allowYOffsetFromGround = false)
        {
            //base.FocusCameraOnGameObject(go, allowYOffsetFromGround);
            ResetCamPosition();
        }

        /// <summary>
        /// Gives the initial rotation of the camera to be able to reset it later
        /// </summary>
        /// <returns></returns>
        override protected Quaternion GetInitialRotation()
        {
            initRotation = Quaternion.Euler(initialRotation.x, initialRotation.y, 0);
            return initRotation;
        }

        /// <summary>
        /// Set the initial values for the reset function
        /// </summary>
        /// <param name="offset"></param>
        /// <param name="rotation"></param>
        /// <param name="distanceOrSize"></param>
        override public void SetResetValues(Vector3 offset, Quaternion rotation, float distance)
        {
            initOffset = offset;
            initDistance = distance;
            initialRotation = rotation.eulerAngles;
            GetInitialRotation();
            //Log("SetResetValues initOffset:" + initOffset);
        }

        /// <summary>
        /// Reset the camera to initial values
        /// </summary>
        override public void ResetCamera()
        {
            StopFocus();
            //FocusCamera(initOffset, initDistance, initRotation.eulerAngles);
            ResetCamPosition();
        }


        #region EVENTS
        /// <summary>
        /// Called just before the perspective switch happens
        /// </summary>
        /// <param name="orthoMode"></param>
        override protected void OnBeforeSwitchPerspective(bool orthoMode)
        {
            if (!orthoMode)
            {
                currentPitch = initialRotation.x;
                currentYaw = initialRotation.y;
                //finalRotation = GetRotationFromPitchYaw();
                //finalPosition = CalculatePosition(finalOffset, finalRotation, finalDistance);
                ResetCamPosition();
            }
        }
        [System.Serializable]
        public struct CameraState
        {
            public Vector3 focusPoint;
            public float distance;
            public float pitch;
            public float yaw;
            public float fov;
        }

        public CameraState TestCameraState;
#if UNITY_EDITOR
        [MenuItem("RoomEditor/SetCamPosition")]
#endif
        public static void ResetCamPosition()
        {
            var TestCameraState = FindAnyObjectByType<CameraPerspective>().TestCameraState;
            var cam = FindAnyObjectByType<CameraPerspective>();
            cam.SetInitialPosition(
                TestCameraState.focusPoint,
                TestCameraState.distance,
                TestCameraState.pitch,
                TestCameraState.yaw,
                TestCameraState.fov
            );
        }
#if UNITY_EDITOR
        [MenuItem("RoomEditor/LogCamInfo")]
#endif
        public static void LogCamInfo()
        {
            var cam = FindAnyObjectByType<CameraPerspective>();
            Debug.Log($"{cam.finalOffset}, {cam.finalDistance}, {cam.currentPitch}, {cam.currentYaw}, {cam.fov}");
        }
        public void SetInitialPosition(Vector3 focusPoint, float distance, float pitch, float yaw, float toFov)
        {
            finalOffset = ClampInCameraBoundaries(focusPoint);

            currentPitch = pitch;
            currentYaw = yaw;

            finalRotation = Quaternion.Euler(pitch, yaw, 0);
            finalDistance = Mathf.Clamp(distance, minMaxDistance.x, minMaxDistance.y);

            FinalPosition = CalculatePosition(finalOffset, finalRotation, finalDistance);
            fov = toFov;
            ApplyToCamera();
        }
        #endregion




    }
}