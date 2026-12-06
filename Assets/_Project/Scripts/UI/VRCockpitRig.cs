using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs;

namespace ArtemisRover
{
    /// <summary>
    /// Управляет камерой и руками пилота в кокпите (находится на Camera Offset):
    /// - В VR (OpenXR / XR-контроллеры): уступает управление TrackedPoseDriver (6DOF) и анимирует пальцы по Trigger/Grip.
    /// - На ПК без VR-шлема: обзор правой кнопкой мыши, следование правой руки за курсором и анимация кистей от ввода ровера.
    /// Zero-GC в Update: хэши параметров Animator и InputAction кэшируются в Awake.
    /// </summary>
    public class VRCockpitRig : MonoBehaviour
    {
        [Header("Десктоп-камера")]
        public float sensitivity = 0.18f;
        public float desktopEyeHeight = 0f;

        [Header("VR-руки")]
        public RoverInput roverInput;
        public Animator leftHandAnimator;
        public Animator rightHandAnimator;
        public float animSmooth = 14f;
        public Vector3 desktopHandPos = new Vector3(0.21f, -0.16f, 0.42f);
        public Vector3 desktopHandEuler = new Vector3(10f, -16f, 0f);
        public float desktopFollowSmooth = 10f;

        private float _yaw;
        private float _pitch;
        private Vector3 _baseLocalPos;
        private bool _appliedDesktopHeight;

        private TrackedPoseDriver _camPoseDriver;
        private Transform _camTransform;
        private XRInputModalityManager _modalityManager;

        private Transform _leftCtrlTr;
        private Transform _rightCtrlTr;
        private TrackedPoseDriver _leftPoseDriver;
        private TrackedPoseDriver _rightPoseDriver;
        private GameObject _leftLineVisual;
        private GameObject _rightLineVisual;

        private InputAction _leftTriggerAction, _leftGripAction;
        private InputAction _rightTriggerAction, _rightGripAction;
        private float _leftTriggerVal, _leftGripVal;
        private float _rightTriggerVal, _rightGripVal;

        private static readonly int TriggerHash = Animator.StringToHash("Trigger");
        private static readonly int GripHash = Animator.StringToHash("Grip");

        public static bool HasXrTracking =>
            XRSettings.isDeviceActive || InputSystem.GetDevice<UnityEngine.InputSystem.XR.XRController>() != null;

        private void Awake()
        {
            _baseLocalPos = transform.localPosition;
            _modalityManager = GetComponentInParent<XRInputModalityManager>();

            Transform camTr = transform.Find("Main Camera");
            if (camTr != null)
            {
                _camTransform = camTr;
                _camPoseDriver = camTr.GetComponent<TrackedPoseDriver>();
            }
            if (_camPoseDriver == null)
            {
                _camPoseDriver = GetComponentInChildren<TrackedPoseDriver>(true);
                if (_camPoseDriver != null) _camTransform = _camPoseDriver.transform;
            }

            _leftCtrlTr = transform.Find("Left Controller");
            if (_leftCtrlTr != null)
            {
                _leftPoseDriver = _leftCtrlTr.GetComponent<TrackedPoseDriver>();
                Transform lv = _leftCtrlTr.Find("Near-Far Interactor/LineVisual");
                if (lv != null) _leftLineVisual = lv.gameObject;
            }

            _rightCtrlTr = transform.Find("Right Controller");
            if (_rightCtrlTr != null)
            {
                _rightPoseDriver = _rightCtrlTr.GetComponent<TrackedPoseDriver>();
                Transform rv = _rightCtrlTr.Find("Near-Far Interactor/LineVisual");
                if (rv != null) _rightLineVisual = rv.gameObject;
            }

            _leftTriggerAction = CreateHandAxisAction("LeftHandTrigger", "{LeftHand}", "trigger", "{Trigger}");
            _leftGripAction = CreateHandAxisAction("LeftHandGrip", "{LeftHand}", "grip", "{Grip}");
            _rightTriggerAction = CreateHandAxisAction("RightHandTrigger", "{RightHand}", "trigger", "{Trigger}");
            _rightGripAction = CreateHandAxisAction("RightHandGrip", "{RightHand}", "grip", "{Grip}");

            SyncTrackingMode(HasXrTracking);
        }

        private static InputAction CreateHandAxisAction(string name, string handTag, string control, string usage)
        {
            var act = new InputAction(name, InputActionType.Value, expectedControlType: "Axis");
            act.AddBinding($"<XRController>{handTag}/{control}");
            act.AddBinding($"<XRController>{handTag}/{usage}");
            return act;
        }

        private void OnEnable()
        {
            _leftTriggerAction?.Enable();
            _leftGripAction?.Enable();
            _rightTriggerAction?.Enable();
            _rightGripAction?.Enable();
        }

        private void Start()
        {
            SyncTrackingMode(HasXrTracking);
        }

        private void OnDisable()
        {
            _leftTriggerAction?.Disable();
            _leftGripAction?.Disable();
            _rightTriggerAction?.Disable();
            _rightGripAction?.Disable();
        }

        private void OnDestroy()
        {
            _leftTriggerAction?.Dispose();
            _leftGripAction?.Dispose();
            _rightTriggerAction?.Dispose();
            _rightGripAction?.Dispose();
        }

        private void Update()
        {
            bool vrActive = HasXrTracking;
            SyncTrackingMode(vrActive);

            float dt = Time.unscaledDeltaTime;

            if (vrActive)
            {
                if (_appliedDesktopHeight)
                {
                    _appliedDesktopHeight = false;
                    transform.localPosition = _baseLocalPos;
                    transform.localRotation = Quaternion.identity;
                }
            }
            else
            {
                if (_camTransform != null)
                    _camTransform.localRotation = Quaternion.identity;

                if (!_appliedDesktopHeight)
                {
                    _appliedDesktopHeight = true;
                    transform.localPosition = _baseLocalPos + Vector3.up * desktopEyeHeight;
                }

                Mouse mouse = Mouse.current;
                if (mouse != null && mouse.rightButton.isPressed)
                {
                    Vector2 delta = mouse.delta.ReadValue();
                    _yaw = Mathf.Clamp(_yaw + delta.x * sensitivity, -85f, 85f);
                    _pitch = Mathf.Clamp(_pitch - delta.y * sensitivity, -45f, 45f);
                    transform.localRotation = Quaternion.Euler(_pitch, _yaw, 0f);
                }
            }

            UpdateHands(vrActive, dt);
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
            if (_camPoseDriver != null && _camPoseDriver.enabled != vrActive)
                _camPoseDriver.enabled = vrActive;

            if (_modalityManager != null && _modalityManager.enabled != vrActive)
                _modalityManager.enabled = vrActive;

            if (_leftCtrlTr != null && !_leftCtrlTr.gameObject.activeSelf)
                _leftCtrlTr.gameObject.SetActive(true);
            if (_rightCtrlTr != null && !_rightCtrlTr.gameObject.activeSelf)
                _rightCtrlTr.gameObject.SetActive(true);

            if (_leftPoseDriver != null && _leftPoseDriver.enabled != vrActive)
                _leftPoseDriver.enabled = vrActive;
            if (_rightPoseDriver != null && _rightPoseDriver.enabled != vrActive)
                _rightPoseDriver.enabled = vrActive;

            if (_leftLineVisual != null && _leftLineVisual.activeSelf != vrActive)
                _leftLineVisual.SetActive(vrActive);
            if (_rightLineVisual != null && _rightLineVisual.activeSelf != vrActive)
                _rightLineVisual.SetActive(vrActive);
        }

        private void UpdateHands(bool vrActive, float dt)
        {
            if (!vrActive)
            {
                UpdateDesktopHandMotion(_leftCtrlTr, false, dt);
                UpdateDesktopHandMotion(_rightCtrlTr, true, dt);
            }

            AnimateHand(leftHandAnimator, false, vrActive, _leftTriggerAction, _leftGripAction, ref _leftTriggerVal, ref _leftGripVal, dt);
            AnimateHand(rightHandAnimator, true, vrActive, _rightTriggerAction, _rightGripAction, ref _rightTriggerVal, ref _rightGripVal, dt);
        }

        private void AnimateHand(
            Animator anim,
            bool isRightHand,
            bool vrActive,
            InputAction triggerAction,
            InputAction gripAction,
            ref float triggerVal,
            ref float gripVal,
            float dt)
        {
            if (anim == null) return;

            float targetTrigger;
            float targetGrip;
            if (vrActive)
            {
                targetTrigger = triggerAction != null ? Mathf.Clamp01(triggerAction.ReadValue<float>()) : 0f;
                targetGrip = gripAction != null ? Mathf.Clamp01(gripAction.ReadValue<float>()) : 0f;
            }
            else if (roverInput != null)
            {
                targetTrigger = isRightHand ? roverInput.Throttle : roverInput.Brake;
                targetGrip = isRightHand
                    ? (roverInput.DrillHeld || roverInput.BoostHeld ? 0.85f : 0.15f)
                    : (Mathf.Abs(roverInput.Steer) > 0.1f ? 0.65f : 0.15f);
            }
            else
            {
                targetTrigger = 0f;
                targetGrip = 0.15f;
            }

            triggerVal = triggerVal.Damp(targetTrigger, animSmooth, dt);
            gripVal = gripVal.Damp(targetGrip, animSmooth, dt);
            anim.SetFloat(TriggerHash, triggerVal);
            anim.SetFloat(GripHash, gripVal);
        }

        private void UpdateDesktopHandMotion(Transform ctrlTr, bool isRightHand, float dt)
        {
            if (ctrlTr == null) return;

            Vector3 targetPos = desktopHandPos;
            Vector3 targetEuler = desktopHandEuler;

            if (isRightHand)
            {
                targetPos.x = Mathf.Abs(targetPos.x);
                Mouse mouse = Mouse.current;
                if (mouse != null && Screen.width > 0 && Screen.height > 0)
                {
                    Vector2 mp = mouse.position.ReadValue();
                    float nx = Mathf.Clamp(mp.x / Screen.width * 2f - 1f, -1f, 1f);
                    float ny = Mathf.Clamp(mp.y / Screen.height * 2f - 1f, -1f, 1f);
                    targetPos.x = Mathf.Lerp(0.08f, 0.36f, (nx + 1f) * 0.5f);
                    targetPos.y = Mathf.Lerp(-0.22f, -0.02f, (ny + 1f) * 0.5f);
                    targetPos.z = Mathf.Lerp(0.36f, 0.48f, (ny + 1f) * 0.5f);
                    targetEuler.y = -12f + nx * 18f;
                    targetEuler.x = 8f - ny * 16f;
                }
            }
            else
            {
                targetPos.x = -Mathf.Abs(targetPos.x);
                targetEuler.y = -targetEuler.y;
                if (roverInput != null)
                {
                    targetPos.x += roverInput.Steer * 0.06f;
                    targetEuler.z = -roverInput.Steer * 18f;
                }
            }

            ctrlTr.localPosition = ctrlTr.localPosition.Damp(targetPos, desktopFollowSmooth, dt);
            ctrlTr.localRotation = Quaternion.Slerp(
                ctrlTr.localRotation,
                Quaternion.Euler(targetEuler),
                1f - Mathf.Exp(-desktopFollowSmooth * dt));
        }
    }
}
