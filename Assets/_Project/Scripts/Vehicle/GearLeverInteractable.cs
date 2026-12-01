using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace ArtemisRover
{
    /// <summary>
    /// Интерактивный 3D-рычаг переключения скоростей в кокпите (R / N / D1 / D2).
    /// Работает и от VR-контроллера (XRSimpleInteractable), и от клика мышью на ПК.
    /// Плавно поворачивает рукоятку и подсвечивает набалдашник цветом текущей передачи.
    /// </summary>
    public class GearLeverInteractable : MonoBehaviour
    {
        public RoverController rover;
        public Transform pivotTransform;
        public Renderer knobRenderer;
        public Collider hitCollider;

        [Header("Углы рычага (локальный X, градусы)")]
        public float angleReverse = -28f;
        public float angleNeutral = 0f;
        public float angleDriveLow = 18f;
        public float angleDriveHigh = 32f;
        public float animSpeed = 12f;

        private XRSimpleInteractable _xrInteractable;
        private MaterialPropertyBlock _mpb;
        private float _targetAngle;
        private float _currentAngle;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            if (hitCollider == null) hitCollider = GetComponent<Collider>();
            _xrInteractable = GetComponent<XRSimpleInteractable>();
        }

        private void OnEnable()
        {
            RoverEvents.OnGearChanged += HandleGearChanged;
            if (_xrInteractable != null)
                _xrInteractable.selectEntered.AddListener(HandleXrSelect);

            if (rover != null) ApplyGearVisual(rover.CurrentGear, true);
        }

        private void OnDisable()
        {
            RoverEvents.OnGearChanged -= HandleGearChanged;
            if (_xrInteractable != null)
                _xrInteractable.selectEntered.RemoveListener(HandleXrSelect);
        }

        private void HandleXrSelect(SelectEnterEventArgs _)
        {
            CycleLever();
        }

        private void HandleGearChanged(DriveGear gear)
        {
            ApplyGearVisual(gear, false);
        }

        public void CycleLever()
        {
            if (rover == null || !rover.ControlEnabled) return;
            RoverEvents.RaiseUiClick();
            rover.CycleGear();
        }

        private void ApplyGearVisual(DriveGear gear, bool instant)
        {
            Color c;
            switch (gear)
            {
                case DriveGear.Reverse:
                    _targetAngle = angleReverse;
                    c = new Color(1f, 0.25f, 0.2f);
                    break;
                case DriveGear.Neutral:
                    _targetAngle = angleNeutral;
                    c = new Color(1f, 0.72f, 0.15f);
                    break;
                case DriveGear.DriveLow:
                    _targetAngle = angleDriveLow;
                    c = new Color(0.2f, 0.95f, 0.45f);
                    break;
                default:
                    _targetAngle = angleDriveHigh;
                    c = new Color(0.15f, 0.92f, 1f);
                    break;
            }

            if (instant) _currentAngle = _targetAngle;
            if (knobRenderer != null && _mpb != null)
            {
                knobRenderer.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, c);
                _mpb.SetColor(EmissionColorId, c * 1.8f);
                knobRenderer.SetPropertyBlock(_mpb);
            }
        }

        private void Update()
        {
            if (pivotTransform != null)
            {
                _currentAngle = _currentAngle.Damp(_targetAngle, animSpeed, Time.unscaledDeltaTime);
                pivotTransform.localRotation = Quaternion.Euler(_currentAngle, 0f, 0f);
            }

            // Клик мышью по 3D-рычагу в десктоп-режиме (New Input System)
            if (!XRSettings.isDeviceActive && rover != null && rover.ControlEnabled
                && hitCollider != null && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            {
                if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                    return;

                Camera cam = Camera.main;
                if (cam != null)
                {
                    Ray ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
                    if (hitCollider.Raycast(ray, out _, 4f))
                        CycleLever();
                }
            }
        }
    }
}
