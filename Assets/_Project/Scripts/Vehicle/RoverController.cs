using System;
using UnityEngine;

namespace ArtemisRover
{
    /// <summary>
    /// Кастомная физика лунного ровера на 4 рейкаст-подвесках (пружина + демпфер) при лунной гравитации.
    /// Поставщик телеметрии (ITelemetryProvider) для контроллера капсулы Futurift.
    /// Zero-GC: все буферы и делегаты кэшируются, в Update/FixedUpdate нет аллокаций.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(Rigidbody))]
    public class RoverController : MonoBehaviour, ITelemetryProvider
    {
        [Header("Ссылки")]
        public RoverInput input;
        public RoverSystems systems;

        [Header("Подвеска (FL, FR, RL, RR)")]
        public Transform[] wheelAnchors = new Transform[4];
        public Transform[] wheelVisuals = new Transform[4];
        public float suspensionRest = 0.6f;
        public float wheelRadius = 0.5f;
        [Tooltip("Доля статического сжатия под весом ровера (0.2..0.6)")]
        [Range(0.15f, 0.7f)] public float staticCompression = 0.38f;
        [Range(0.2f, 1.2f)] public float dampingRatio = 0.65f;
        public LayerMask groundMask = ~0;

        [Header("Динамика и передачи")]
        public DriveGear defaultGear = DriveGear.DriveHigh;
        public float driveLowMaxSpeed = 10f;
        public float driveLowAccel = 6.5f;
        public float maxSpeed = 17f;
        public float boostMaxSpeed = 29f;
        public float driveAccel = 5.5f;
        public float boostAccel = 10f;
        public float brakeDecel = 9f;
        public float reverseMaxSpeed = 7f;
        public float coastDecel = 0.8f;
        public float maxSteerDeg = 30f;
        public float highSpeedSteerDeg = 8f;
        [Range(0f, 1f)] public float lateralGrip = 0.85f;
        public float maxLateralAccel = 11f;
        public float centerOfMassY = -0.25f;

        // ---- публичное состояние ----
        public bool ControlEnabled { get; set; }
        public DriveGear CurrentGear { get; private set; } = DriveGear.DriveHigh;
        public bool DriveEngaged => CurrentGear != DriveGear.Neutral;
        public bool BoostActive { get; private set; }
        public bool IsGrounded { get; private set; }
        public float ThrottleLevel { get; private set; }
        public float ForwardSpeed { get; private set; }
        public float SpeedMetersPerSecond => _rb != null ? _rb.linearVelocity.magnitude : 0f;
        public float SteerAngle { get; private set; }
        public TelemetryFrame Current { get; private set; }
        public Rigidbody Body => _rb;
        public event Action<TelemetryFrame> OnFrameUpdated;

        private Rigidbody _rb;
        private readonly float[] _suspLength = new float[4];
        private readonly bool[] _wheelGrounded = new bool[4];
        private float _spin;
        private float _airTime;
        private float _prevVy;
        private Vector3 _prevVelocity;
        private Vector3 _accSmooth;
        private float _roughness;
        private float _flipTimer;
        private float _collisionCooldown;
        private float _springK;
        private float _damper;
        private DriveGear _lastDriveGear = DriveGear.DriveHigh;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _rb.centerOfMass = new Vector3(0f, centerOfMassY, 0f);
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            _rb.linearDamping = 0.02f;
            _rb.angularDamping = 1.2f;
            RecalculateSpring();
            for (int i = 0; i < _suspLength.Length; i++) _suspLength[i] = suspensionRest;
            CurrentGear = defaultGear;
            _lastDriveGear = defaultGear == DriveGear.Neutral ? DriveGear.DriveHigh : defaultGear;
        }

        private void OnEnable()
        {
            if (input != null)
            {
                input.OnToggleDrivePressed += HandleToggleDrive;
                input.OnShiftUpPressed += HandleShiftUp;
                input.OnShiftDownPressed += HandleShiftDown;
                input.OnSelectGearPressed += HandleSelectGear;
            }
        }

        private void OnDisable()
        {
            if (input != null)
            {
                input.OnToggleDrivePressed -= HandleToggleDrive;
                input.OnShiftUpPressed -= HandleShiftUp;
                input.OnShiftDownPressed -= HandleShiftDown;
                input.OnSelectGearPressed -= HandleSelectGear;
            }
        }

        private void HandleToggleDrive() { if (ControlEnabled) ToggleDriveEnabled(); }
        private void HandleShiftUp() { if (ControlEnabled) ShiftGearUp(); }
        private void HandleShiftDown() { if (ControlEnabled) ShiftGearDown(); }
        private void HandleSelectGear(DriveGear g) { if (ControlEnabled) SetGear(g); }

        public void SetGear(DriveGear gear)
        {
            if (gear != DriveGear.Neutral) _lastDriveGear = gear;
            if (CurrentGear == gear) return;
            CurrentGear = gear;
            RoverEvents.RaiseGearChanged(gear);
        }

        public void ToggleDriveEnabled()
        {
            SetGear(CurrentGear == DriveGear.Neutral ? _lastDriveGear : DriveGear.Neutral);
        }

        public void ShiftGearUp()
        {
            int next = Mathf.Min((int)DriveGear.DriveHigh, (int)CurrentGear + 1);
            SetGear((DriveGear)next);
        }

        public void ShiftGearDown()
        {
            int prev = Mathf.Max((int)DriveGear.Reverse, (int)CurrentGear - 1);
            SetGear((DriveGear)prev);
        }

        public void CycleGear()
        {
            switch (CurrentGear)
            {
                case DriveGear.Neutral: SetGear(DriveGear.DriveLow); break;
                case DriveGear.DriveLow: SetGear(DriveGear.DriveHigh); break;
                case DriveGear.DriveHigh: SetGear(DriveGear.Reverse); break;
                default: SetGear(DriveGear.Neutral); break;
            }
        }

        private void RecalculateSpring()
        {
            // k подбирается так, чтобы в покое подвеска сжималась на staticCompression*rest.
            float g = Mathf.Max(0.5f, -Physics.gravity.y);
            float load = _rb.mass * g / 4f;
            _springK = load / Mathf.Max(0.01f, staticCompression * suspensionRest);
            _damper = 2f * dampingRatio * Mathf.Sqrt(_springK * _rb.mass / 4f);
        }

        private void Start()
        {
            RecalculateSpring();
            RoverEvents.RaiseGearChanged(CurrentGear);
        }

        private void Update()
        {
            bool forwardGear = CurrentGear == DriveGear.DriveLow || CurrentGear == DriveGear.DriveHigh;
            bool want = ControlEnabled && forwardGear && input != null && input.BoostHeld && (systems == null || systems.BoostAllowed);
            if (want != BoostActive)
            {
                BoostActive = want;
                RoverEvents.RaiseBoosterStateChanged(BoostActive);
            }
        }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            Vector3 up = transform.up;
            Vector3 fwd = transform.forward;
            Vector3 vel = _rb.linearVelocity;

            float throttleIn = 0f, brakeIn = 0f, steerIn = 0f;
            if (ControlEnabled && input != null)
            {
                throttleIn = input.Throttle;
                brakeIn = input.Brake;
                steerIn = input.Steer;
            }
            ThrottleLevel = Mathf.Max(throttleIn, BoostActive ? 1f : 0f);

            float speedFwd = Vector3.Dot(vel, fwd);
            ForwardSpeed = speedFwd;
            float speedAbs = vel.magnitude;

            // --- руление ---
            float steerLimit = Mathf.Lerp(maxSteerDeg, highSpeedSteerDeg, Mathf.Clamp01(Mathf.Abs(speedFwd) / maxSpeed));
            float targetSteer = steerIn * steerLimit;
            SteerAngle = SteerAngle.Damp(targetSteer, 9f, dt);

            // --- продольное ускорение (м/с²) с учётом выбранной передачи R / N / D1 / D2 ---
            float power = systems != null ? systems.PowerFactor : 1f;
            float accel = 0f;
            if (!ControlEnabled || CurrentGear == DriveGear.Neutral)
            {
                // Привод отключён (меню, пауза или нейтраль N): удерживаем ровер на месте.
                ThrottleLevel = 0f;
                accel = -Mathf.Clamp(speedFwd * 4f, -brakeDecel, brakeDecel);
            }
            else if (CurrentGear == DriveGear.Reverse)
            {
                float revLimit = reverseMaxSpeed * Mathf.Lerp(1f, 0.6f, 1f - power);
                if (throttleIn > 0.01f)
                {
                    float room = Mathf.Clamp01(1f + speedFwd / Mathf.Max(0.5f, revLimit));
                    accel -= throttleIn * driveAccel * 0.7f * room * power;
                    if (speedFwd < -revLimit) accel += 2f;
                }
                if (brakeIn > 0.01f)
                {
                    if (speedFwd < -0.05f) accel += Mathf.Min(brakeIn * brakeDecel, -speedFwd / dt);
                    else if (speedFwd > 0.05f) accel -= Mathf.Min(brakeIn * brakeDecel, speedFwd / dt);
                }
                if (throttleIn < 0.01f && brakeIn < 0.01f && Mathf.Abs(speedFwd) > 0.1f)
                    accel -= Mathf.Sign(speedFwd) * coastDecel;
            }
            else // DriveLow (D1) или DriveHigh (D2): газ строго вперёд (+Z), тормоз только тормозит
            {
                float gearMax = CurrentGear == DriveGear.DriveLow ? driveLowMaxSpeed : maxSpeed;
                float gearAccel = CurrentGear == DriveGear.DriveLow ? driveLowAccel : driveAccel;
                float limit = (BoostActive ? boostMaxSpeed : gearMax) * Mathf.Lerp(1f, 0.6f, 1f - power);

                if (throttleIn > 0.01f)
                {
                    float room = Mathf.Clamp01(1f - speedFwd / Mathf.Max(0.5f, limit));
                    accel += throttleIn * gearAccel * room * power;
                    if (speedFwd > limit) accel -= 2f;
                }
                if (BoostActive)
                {
                    float room = Mathf.Clamp01(1f - speedFwd / boostMaxSpeed);
                    accel += boostAccel * room;
                }
                if (brakeIn > 0.01f)
                {
                    if (speedFwd > 0.05f) accel -= Mathf.Min(brakeIn * brakeDecel, speedFwd / dt);
                    else if (speedFwd < -0.05f) accel += Mathf.Min(brakeIn * brakeDecel, -speedFwd / dt);
                }
                if (throttleIn < 0.01f && brakeIn < 0.01f && !BoostActive && Mathf.Abs(speedFwd) > 0.1f)
                    accel -= Mathf.Sign(speedFwd) * coastDecel;
            }

            // --- подвеска, привод, боковое сцепление ---
            int grounded = 0;
            float totalReach = suspensionRest + wheelRadius;
            float mass = _rb.mass;
            for (int i = 0; i < 4; i++)
            {
                Transform anchor = wheelAnchors[i];
                _wheelGrounded[i] = false;
                if (anchor == null) continue;

                Vector3 origin = anchor.position;
                if (Physics.Raycast(origin, -up, out RaycastHit hit, totalReach, groundMask, QueryTriggerInteraction.Ignore))
                {
                    grounded++;
                    _wheelGrounded[i] = true;
                    float compression = Mathf.Max(0f, totalReach - hit.distance);
                    _suspLength[i] = Mathf.Clamp(hit.distance - wheelRadius, 0f, suspensionRest);

                    Vector3 pointVel = _rb.GetPointVelocity(hit.point);
                    float vUp = Vector3.Dot(pointVel, up);
                    float spring = Mathf.Max(0f, _springK * compression - _damper * vUp);
                    _rb.AddForceAtPosition(up * spring, hit.point, ForceMode.Force);

                    // направление качения колеса (передние поворачиваются)
                    Vector3 wheelFwd = fwd;
                    if (i < 2) wheelFwd = Quaternion.AngleAxis(SteerAngle, up) * fwd;
                    wheelFwd = Vector3.ProjectOnPlane(wheelFwd, hit.normal).normalized;
                    Vector3 wheelRight = Vector3.Cross(hit.normal, wheelFwd);

                    float traction = Mathf.Clamp01((hit.normal.y - 0.3f) / 0.45f);

                    // боковое сцепление (гасим боковую скорость в точке колеса)
                    float vLat = Vector3.Dot(pointVel, wheelRight);
                    float latForce = -vLat * (mass * 0.25f) * lateralGrip / dt;
                    float latMax = mass * 0.25f * maxLateralAccel * traction;
                    latForce = Mathf.Clamp(latForce, -latMax, latMax);
                    _rb.AddForceAtPosition(wheelRight * latForce, hit.point, ForceMode.Force);

                    // привод/тормоз на все колёса
                    float driveForce = mass * accel * 0.25f * traction;
                    _rb.AddForceAtPosition(wheelFwd * driveForce, hit.point, ForceMode.Force);
                }
                else
                {
                    _suspLength[i] = Mathf.MoveTowards(_suspLength[i], suspensionRest, 3f * dt);
                }
            }

            bool nowGrounded = grounded >= 2;
            if (nowGrounded)
            {
                if (!IsGrounded && _airTime > 0.3f)
                {
                    float impact = Mathf.Clamp01((-_prevVy - 0.8f) / 6.5f);
                    if (impact > 0.08f) RoverEvents.RaiseLanding(impact);
                }
                _airTime = 0f;
            }
            else
            {
                _airTime += dt;
                _prevVy = vel.y;
                // в воздухе гасим закрутку, чтобы ровер приземлялся на колёса
                _rb.angularVelocity = _rb.angularVelocity.Damp(Vector3.zero, 1.2f, dt);
            }
            IsGrounded = nowGrounded;

            CheckRecovery(dt);
            if (_collisionCooldown > 0f) _collisionCooldown -= dt;

            // --- телеметрия ---
            Vector3 v = _rb.linearVelocity;
            Vector3 accWorld = (v - _prevVelocity) / Mathf.Max(dt, 1e-4f);
            _prevVelocity = v;
            Vector3 accLocal = transform.InverseTransformDirection(accWorld);
            accLocal.x = Mathf.Clamp(accLocal.x, -14f, 14f);
            accLocal.y = Mathf.Clamp(accLocal.y, -14f, 14f);
            accLocal.z = Mathf.Clamp(accLocal.z, -14f, 14f);
            Vector3 smoothed = _accSmooth.Damp(accLocal, 7f, dt);
            float hf = Mathf.Abs(accLocal.y - smoothed.y) + _rb.angularVelocity.magnitude * 0.6f;
            _accSmooth = smoothed;

            float speed01 = Mathf.Clamp01(speedAbs / maxSpeed);
            float rough = nowGrounded ? Mathf.Clamp01(hf / 3.5f) : 0f;
            _roughness = _roughness.Damp(rough, 4f, dt);
            float vibration = nowGrounded ? Mathf.Clamp01(speed01 * 0.3f + _roughness * 0.9f) * Mathf.Clamp01(speedAbs / 1.5f) : 0f;

            transform.rotation.GetPitchRoll(out float pitch, out float roll);
            Current = new TelemetryFrame(pitch, roll, _accSmooth.z, _accSmooth.x, _accSmooth.y, vibration);
            OnFrameUpdated?.Invoke(Current);
        }

        private void LateUpdate()
        {
            // визуал колёс: ход подвески, руление, вращение
            _spin += ForwardSpeed * Time.deltaTime / Mathf.Max(0.1f, wheelRadius) * Mathf.Rad2Deg;
            _spin %= 360f;
            Quaternion spin = Quaternion.Euler(_spin, 0f, 0f);
            Quaternion steer = Quaternion.Euler(0f, SteerAngle, 0f);
            for (int i = 0; i < 4; i++)
            {
                Transform vis = wheelVisuals[i];
                Transform anchor = wheelAnchors[i];
                if (vis == null || anchor == null) continue;
                Vector3 lp = anchor.localPosition;
                lp.y -= _suspLength[i];
                vis.localPosition = lp;
                vis.localRotation = (i < 2 ? steer : Quaternion.identity) * spin;
            }
        }

        private void CheckRecovery(float dt)
        {
            if (transform.up.y < 0.3f)
            {
                _flipTimer += dt;
                if (_flipTimer > 1.8f) RecoverUpright();
            }
            else _flipTimer = 0f;

            if (transform.position.y < -80f) RecoverUpright();
        }

        /// <summary>Возвращает ровер на колёса (перевернулся или упал за карту).</summary>
        public void RecoverUpright()
        {
            Vector3 p = transform.position;
            if (p.y < -80f) p = new Vector3(0f, 60f, 0f);
            Quaternion yaw = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            TeleportTo(p + Vector3.up * 2f, yaw);
        }

        public void TeleportTo(Vector3 position, Quaternion rotation)
        {
            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
            _rb.position = position;
            _rb.rotation = rotation;
            transform.SetPositionAndRotation(position, rotation);
            _prevVelocity = Vector3.zero;
            _accSmooth = Vector3.zero;
            _airTime = 0f;
            _flipTimer = 0f;
            Physics.SyncTransforms();
        }

        public void AddImpulse(Vector3 impulse)
        {
            _rb.AddForce(impulse, ForceMode.Impulse);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (_collisionCooldown > 0f) return;
            if (collision.collider is TerrainCollider) return;
            float rel = collision.relativeVelocity.magnitude;
            if (rel < 1.6f) return;

            _collisionCooldown = 0.25f;
            ContactPoint contact = collision.GetContact(0);
            Vector3 local = transform.InverseTransformPoint(contact.point);
            local.y = 0f;
            Vector3 dir = local.sqrMagnitude > 1e-4f ? local.normalized : Vector3.forward;

            ImpactSide side;
            if (Mathf.Abs(dir.x) > Mathf.Abs(dir.z)) side = dir.x > 0f ? ImpactSide.Right : ImpactSide.Left;
            else side = dir.z > 0f ? ImpactSide.Front : ImpactSide.Back;

            float intensity = Mathf.Clamp01(rel / 11f);
            RoverEvents.RaiseCollisionImpact(new CollisionImpactData { Intensity = intensity, Side = side, LocalDirection = dir });
            RoverEvents.RaiseDamageDirection(new DamageInfo { Side = side, Intensity = intensity });
        }
    }
}
