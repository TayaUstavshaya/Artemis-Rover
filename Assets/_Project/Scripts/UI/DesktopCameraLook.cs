using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs;

namespace ArtemisRover
{
    /// <summary>
    /// Обзор мышью в кокпите (удерживайте ПКМ) при тестировании на ПК без VR-шлема.
    /// Как только обнаружен VR-шлем или XR-контроллеры, полностью уступает управление OpenXR / TrackedPoseDriver.
    /// </summary>
    public class DesktopCameraLook : MonoBehaviour
    {
        public float sensitivity = 0.18f;
        public float desktopEyeHeight = 0f;

        private float _yaw;
        private float _pitch;
        private Vector3 _baseLocalPos;
        private bool _appliedDesktopHeight;
        private TrackedPoseDriver _poseDriver;
        private Transform _camTransform;
        private XRInputModalityManager _modalityManager;
        private GameObject _leftController;
        private GameObject _rightController;

        public static bool HasXrTracking =>
            XRSettings.isDeviceActive || InputSystem.GetDevice<UnityEngine.InputSystem.XR.XRController>() != null;

        private void Awake()
        {
            _baseLocalPos = transform.localPosition;
            _poseDriver = GetComponentInChildren<TrackedPoseDriver>(true);
            if (_poseDriver != null) _camTransform = _poseDriver.transform;

            _modalityManager = GetComponentInParent<XRInputModalityManager>();
            Transform lc = transform.Find("Left Controller");
            if (lc != null) _leftController = lc.gameObject;
            Transform rc = transform.Find("Right Controller");
            if (rc != null) _rightController = rc.gameObject;

            SyncTrackingMode(HasXrTracking);
        }

        private void Start()
        {
            SyncTrackingMode(HasXrTracking);
        }

        private void Update()
        {
            bool vrActive = HasXrTracking;
            SyncTrackingMode(vrActive);

            if (vrActive)
            {
                if (_appliedDesktopHeight)
                {
                    _appliedDesktopHeight = false;
                    transform.localPosition = _baseLocalPos;
                    transform.localRotation = Quaternion.identity;
                }
                return;
            }

            if (_camTransform != null)
                _camTransform.localRotation = Quaternion.identity;

            if (!_appliedDesktopHeight)
            {
                _appliedDesktopHeight = true;
                transform.localPosition = _baseLocalPos + Vector3.up * desktopEyeHeight;
            }

            Mouse mouse = Mouse.current;
            if (mouse == null) return;

            if (mouse.rightButton.isPressed)
            {
                Vector2 delta = mouse.delta.ReadValue();
                _yaw = Mathf.Clamp(_yaw + delta.x * sensitivity, -85f, 85f);
                _pitch = Mathf.Clamp(_pitch - delta.y * sensitivity, -45f, 45f);
                transform.localRotation = Quaternion.Euler(_pitch, _yaw, 0f);
            }
        }

        public void ResetView()
        {
            _yaw = 0f;
            _pitch = 0f;
            if (!HasXrTracking)
                transform.localRotation = Quaternion.identity;
        }

        private void SyncTrackingMode(bool vrActive)
        {
            if (_poseDriver != null && _poseDriver.enabled != vrActive)
                _poseDriver.enabled = vrActive;

            if (_modalityManager != null && _modalityManager.enabled != vrActive)
                _modalityManager.enabled = vrActive;

            if (_leftController != null && !_leftController.activeSelf)
                _leftController.SetActive(true);
            if (_rightController != null && !_rightController.activeSelf)
                _rightController.SetActive(true);
        }
    }
}
