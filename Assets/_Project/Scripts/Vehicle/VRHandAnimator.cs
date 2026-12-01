using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;

namespace ArtemisRover
{
    /// <summary>
    /// Управляет анимацией пальцев (Trigger / Grip в Animator).
    /// В VR (при наличии OpenXR/XR-контроллеров) не вмешивается в позицию/поворот рук — TrackedPoseDriver свободно
    /// двигает кисти в 6DOF. На ПК без VR-шлема правая рука следует за курсором мыши, а левая реагирует на руление.
    /// Zero-GC в Update: хэши параметров и InputAction кэшируются заранее.
    /// </summary>
    public class VRHandAnimator : MonoBehaviour
    {
        public Animator animator;
        public Transform controllerTransform;
        public RoverInput roverInput;
        public bool isRightHand;
        public float animSmooth = 14f;

        [Header("Десктоп-режим (только когда нет VR-шлема/контроллеров)")]
        public Vector3 desktopHandPos = new Vector3(0.21f, -0.16f, 0.42f);
        public Vector3 desktopHandEuler = new Vector3(10f, -16f, 0f);
        public float desktopFollowSmooth = 10f;

        private InputAction _triggerAction;
        private InputAction _gripAction;
        private TrackedPoseDriver _poseDriver;
        private GameObject _lineVisual;
        private float _triggerVal;
        private float _gripVal;

        private static readonly int TriggerHash = Animator.StringToHash("Trigger");
        private static readonly int GripHash = Animator.StringToHash("Grip");

        private void Awake()
        {
            if (animator == null) animator = GetComponent<Animator>();

            if (controllerTransform != null)
            {
                _poseDriver = controllerTransform.GetComponent<TrackedPoseDriver>();
                Transform lv = controllerTransform.Find("Near-Far Interactor/LineVisual");
                if (lv != null) _lineVisual = lv.gameObject;
            }

            foreach (SkinnedMeshRenderer smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                smr.updateWhenOffscreen = true;

            string handTag = isRightHand ? "{RightHand}" : "{LeftHand}";
            _triggerAction = new InputAction("HandTrigger", InputActionType.Value, expectedControlType: "Axis");
            _triggerAction.AddBinding($"<XRController>{handTag}/trigger");
            _triggerAction.AddBinding($"<XRController>{handTag}/{{Trigger}}");

            _gripAction = new InputAction("HandGrip", InputActionType.Value, expectedControlType: "Axis");
            _gripAction.AddBinding($"<XRController>{handTag}/grip");
            _gripAction.AddBinding($"<XRController>{handTag}/{{Grip}}");
        }

        private void OnEnable()
        {
            _triggerAction?.Enable();
            _gripAction?.Enable();
        }

        private void OnDisable()
        {
            _triggerAction?.Disable();
            _gripAction?.Disable();
        }

        private void OnDestroy()
        {
            _triggerAction?.Dispose();
            _gripAction?.Dispose();
        }

        private void Update()
        {
            bool vrActive = DesktopCameraLook.HasXrTracking;

            if (_poseDriver != null && _poseDriver.enabled != vrActive)
                _poseDriver.enabled = vrActive;

            if (_lineVisual != null && _lineVisual.activeSelf != vrActive)
                _lineVisual.SetActive(vrActive);

            float dt = Time.unscaledDeltaTime;
            float targetTrigger;
            float targetGrip;

            if (vrActive)
            {
                // В VR руки свободно управляются TrackedPoseDriver (6DOF); мы анимируем только пальцы.
                targetTrigger = _triggerAction != null ? Mathf.Clamp01(_triggerAction.ReadValue<float>()) : 0f;
                targetGrip = _gripAction != null ? Mathf.Clamp01(_gripAction.ReadValue<float>()) : 0f;
            }
            else
            {
                UpdateDesktopHandMotion(dt);

                if (roverInput != null)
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
            }

            if (animator == null) return;
            _triggerVal = _triggerVal.Damp(targetTrigger, animSmooth, dt);
            _gripVal = _gripVal.Damp(targetGrip, animSmooth, dt);
            animator.SetFloat(TriggerHash, _triggerVal);
            animator.SetFloat(GripHash, _gripVal);
        }

        private void UpdateDesktopHandMotion(float dt)
        {
            if (controllerTransform == null) return;

            Vector3 targetPos = desktopHandPos;
            Vector3 targetEuler = desktopHandEuler;

            if (isRightHand)
            {
                targetPos.x = Mathf.Abs(targetPos.x);
                // Правая рука на ПК свободно следует за курсором мыши в пределах кокпита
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

            controllerTransform.localPosition = controllerTransform.localPosition.Damp(targetPos, desktopFollowSmooth, dt);
            controllerTransform.localRotation = Quaternion.Slerp(
                controllerTransform.localRotation,
                Quaternion.Euler(targetEuler),
                1f - Mathf.Exp(-desktopFollowSmooth * dt));
        }
    }
}
