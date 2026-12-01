using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ArtemisRover
{
    /// <summary>
    /// Ввод ровера: VR-контроллеры (XR Input System) + дублирование на клавиатуру.
    /// Триггеры — газ/тормоз, левый стик — поворот, A — буст, X — сонар, B — бур, Y / F — вкл/выкл привода,
    /// C/Q или 1..4 — переключение передачи (R / N / D1 / D2), Menu — пауза.
    /// Клавиатура: WASD, Shift, E, Space, F, C, Q, 1-4, Esc, T (тест капсулы), R (центрировать VR-вид).
    /// </summary>
    public class RoverInput : MonoBehaviour
    {
        public float Throttle { get; private set; }
        public float Brake { get; private set; }
        public float Steer { get; private set; }
        public bool BoostHeld { get; private set; }
        public bool DrillHeld { get; private set; }

        public event Action OnScanPressed;
        public event Action OnPausePressed;
        public event Action OnCalibrationPressed;
        public event Action OnRecenterPressed;
        public event Action OnToggleDrivePressed;
        public event Action OnShiftUpPressed;
        public event Action OnShiftDownPressed;
        public event Action<DriveGear> OnSelectGearPressed;
        public event Action OnRestartPressed;
        public event Action OnRecoverPressed;

        private InputAction _throttle, _brake, _steer, _boost, _scan, _drill, _pause, _calibrate, _recenter;
        private InputAction _toggleDrive, _shiftUp, _shiftDown, _gearR, _gearN, _gearD1, _gearD2;
        private InputAction _restart, _recover;

        private void Awake()
        {
            _throttle = new InputAction("Throttle", InputActionType.Value, expectedControlType: "Axis");
            _throttle.AddBinding("<XRController>{RightHand}/trigger");
            _throttle.AddBinding("<XRController>{RightHand}/{Trigger}");
            _throttle.AddBinding("<Keyboard>/w");
            _throttle.AddBinding("<Keyboard>/upArrow");

            _brake = new InputAction("Brake", InputActionType.Value, expectedControlType: "Axis");
            _brake.AddBinding("<XRController>{LeftHand}/trigger");
            _brake.AddBinding("<XRController>{LeftHand}/{Trigger}");
            _brake.AddBinding("<Keyboard>/s");
            _brake.AddBinding("<Keyboard>/downArrow");

            _steer = new InputAction("Steer", InputActionType.Value, expectedControlType: "Axis");
            _steer.AddBinding("<XRController>{LeftHand}/primary2DAxis/x");
            _steer.AddBinding("<XRController>{LeftHand}/{Primary2DAxis}/x");
            _steer.AddCompositeBinding("1DAxis")
                .With("Negative", "<Keyboard>/a")
                .With("Positive", "<Keyboard>/d");
            _steer.AddCompositeBinding("1DAxis")
                .With("Negative", "<Keyboard>/leftArrow")
                .With("Positive", "<Keyboard>/rightArrow");

            _boost = new InputAction("Boost", InputActionType.Button);
            _boost.AddBinding("<XRController>{RightHand}/primaryButton");     // A
            _boost.AddBinding("<XRController>{RightHand}/{PrimaryButton}");
            _boost.AddBinding("<Keyboard>/leftShift");

            _scan = new InputAction("Scan", InputActionType.Button);
            _scan.AddBinding("<XRController>{LeftHand}/primaryButton");       // X
            _scan.AddBinding("<XRController>{LeftHand}/{PrimaryButton}");
            _scan.AddBinding("<Keyboard>/e");

            _drill = new InputAction("Drill", InputActionType.Button);
            _drill.AddBinding("<XRController>{RightHand}/secondaryButton");   // B
            _drill.AddBinding("<XRController>{RightHand}/{SecondaryButton}");
            _drill.AddBinding("<Keyboard>/space");

            _pause = new InputAction("Pause", InputActionType.Button);
            _pause.AddBinding("<XRController>{LeftHand}/menuButton");
            _pause.AddBinding("<XRController>{LeftHand}/{Menu}");
            _pause.AddBinding("<Keyboard>/escape");

            _calibrate = new InputAction("Calibrate", InputActionType.Button);
            _calibrate.AddBinding("<Keyboard>/t");

            _recenter = new InputAction("Recenter", InputActionType.Button);
            _recenter.AddBinding("<Keyboard>/r");
            _recenter.AddBinding("<XRController>{RightHand}/primary2DAxisClick");

            _toggleDrive = new InputAction("ToggleDrive", InputActionType.Button);
            _toggleDrive.AddBinding("<XRController>{LeftHand}/secondaryButton"); // Y
            _toggleDrive.AddBinding("<XRController>{LeftHand}/{SecondaryButton}");
            _toggleDrive.AddBinding("<Keyboard>/f");

            _shiftUp = new InputAction("ShiftUp", InputActionType.Button);
            _shiftUp.AddBinding("<Keyboard>/c");

            _shiftDown = new InputAction("ShiftDown", InputActionType.Button);
            _shiftDown.AddBinding("<Keyboard>/q");

            _gearR = new InputAction("GearR", InputActionType.Button);
            _gearR.AddBinding("<Keyboard>/1");
            _gearN = new InputAction("GearN", InputActionType.Button);
            _gearN.AddBinding("<Keyboard>/2");
            _gearD1 = new InputAction("GearD1", InputActionType.Button);
            _gearD1.AddBinding("<Keyboard>/3");
            _gearD2 = new InputAction("GearD2", InputActionType.Button);
            _gearD2.AddBinding("<Keyboard>/4");

            _restart = new InputAction("Restart", InputActionType.Button);
            _restart.AddBinding("<Keyboard>/backspace");
            _restart.AddBinding("<Keyboard>/f5");

            _recover = new InputAction("Recover", InputActionType.Button);
            _recover.AddBinding("<Keyboard>/u");

            _scan.performed += OnScanPerformed;
            _pause.performed += OnPausePerformed;
            _calibrate.performed += OnCalibratePerformed;
            _recenter.performed += OnRecenterPerformed;
            _toggleDrive.performed += OnToggleDrivePerformed;
            _shiftUp.performed += OnShiftUpPerformed;
            _shiftDown.performed += OnShiftDownPerformed;
            _gearR.performed += OnGearRPerformed;
            _gearN.performed += OnGearNPerformed;
            _gearD1.performed += OnGearD1Performed;
            _gearD2.performed += OnGearD2Performed;
            _restart.performed += OnRestartPerformed;
            _recover.performed += OnRecoverPerformed;
        }

        private void OnEnable()
        {
            _throttle.Enable(); _brake.Enable(); _steer.Enable(); _boost.Enable();
            _scan.Enable(); _drill.Enable(); _pause.Enable(); _calibrate.Enable(); _recenter.Enable();
            _toggleDrive.Enable(); _shiftUp.Enable(); _shiftDown.Enable();
            _gearR.Enable(); _gearN.Enable(); _gearD1.Enable(); _gearD2.Enable();
            _restart.Enable(); _recover.Enable();
        }

        private void OnDisable()
        {
            _throttle.Disable(); _brake.Disable(); _steer.Disable(); _boost.Disable();
            _scan.Disable(); _drill.Disable(); _pause.Disable(); _calibrate.Disable(); _recenter.Disable();
            _toggleDrive.Disable(); _shiftUp.Disable(); _shiftDown.Disable();
            _gearR.Disable(); _gearN.Disable(); _gearD1.Disable(); _gearD2.Disable();
            _restart.Disable(); _recover.Disable();
        }

        private void OnDestroy()
        {
            _scan.performed -= OnScanPerformed;
            _pause.performed -= OnPausePerformed;
            _calibrate.performed -= OnCalibratePerformed;
            _recenter.performed -= OnRecenterPerformed;
            _toggleDrive.performed -= OnToggleDrivePerformed;
            _shiftUp.performed -= OnShiftUpPerformed;
            _shiftDown.performed -= OnShiftDownPerformed;
            _gearR.performed -= OnGearRPerformed;
            _gearN.performed -= OnGearNPerformed;
            _gearD1.performed -= OnGearD1Performed;
            _gearD2.performed -= OnGearD2Performed;
            _restart.performed -= OnRestartPerformed;
            _recover.performed -= OnRecoverPerformed;

            _throttle.Dispose(); _brake.Dispose(); _steer.Dispose(); _boost.Dispose();
            _scan.Dispose(); _drill.Dispose(); _pause.Dispose(); _calibrate.Dispose(); _recenter.Dispose();
            _toggleDrive.Dispose(); _shiftUp.Dispose(); _shiftDown.Dispose();
            _gearR.Dispose(); _gearN.Dispose(); _gearD1.Dispose(); _gearD2.Dispose();
            _restart.Dispose(); _recover.Dispose();
        }

        private void Update()
        {
            Throttle = Mathf.Clamp01(_throttle.ReadValue<float>());
            Brake = Mathf.Clamp01(_brake.ReadValue<float>());
            Steer = Mathf.Clamp(_steer.ReadValue<float>(), -1f, 1f);
            BoostHeld = _boost.IsPressed();
            DrillHeld = _drill.IsPressed();
        }

        /// <summary>Сбрасывает накопленный ввод (например, при паузе).</summary>
        public void ClearInput()
        {
            Throttle = Brake = Steer = 0f;
            BoostHeld = DrillHeld = false;
        }

        private void OnScanPerformed(InputAction.CallbackContext _) { OnScanPressed?.Invoke(); }
        private void OnPausePerformed(InputAction.CallbackContext _) { OnPausePressed?.Invoke(); }
        private void OnCalibratePerformed(InputAction.CallbackContext _) { OnCalibrationPressed?.Invoke(); }
        private void OnRecenterPerformed(InputAction.CallbackContext _) { OnRecenterPressed?.Invoke(); }
        private void OnToggleDrivePerformed(InputAction.CallbackContext _) { OnToggleDrivePressed?.Invoke(); }
        private void OnShiftUpPerformed(InputAction.CallbackContext _) { OnShiftUpPressed?.Invoke(); }
        private void OnShiftDownPerformed(InputAction.CallbackContext _) { OnShiftDownPressed?.Invoke(); }
        private void OnGearRPerformed(InputAction.CallbackContext _) { OnSelectGearPressed?.Invoke(DriveGear.Reverse); }
        private void OnGearNPerformed(InputAction.CallbackContext _) { OnSelectGearPressed?.Invoke(DriveGear.Neutral); }
        private void OnGearD1Performed(InputAction.CallbackContext _) { OnSelectGearPressed?.Invoke(DriveGear.DriveLow); }
        private void OnGearD2Performed(InputAction.CallbackContext _) { OnSelectGearPressed?.Invoke(DriveGear.DriveHigh); }
        private void OnRestartPerformed(InputAction.CallbackContext _) { OnRestartPressed?.Invoke(); }
        private void OnRecoverPerformed(InputAction.CallbackContext _) { OnRecoverPressed?.Invoke(); }
    }
}
