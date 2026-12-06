using System;
using System.Collections;
using Bhaptics.SDK2;
using UnityEngine;

namespace ArtemisRover
{
    /// <summary>
    /// Сервис тактильной обратной связи bHaptics SDK2 (9 событий: 6 через Play + 3 процедурных через PlayMotors).
    /// Все вызовы SDK обёрнуты в try/catch и проверку готовности, чтобы проект работал и без жилета/плеера.
    /// Zero-GC в игровом цикле: буферы моторов и WaitForSeconds кэшированы заранее.
    /// </summary>
    public class LunarHapticManager : MonoBehaviour, IHapticFeedback
    {
        [Header("Ссылки")]
        public RoverController rover;

        [Header("Настройки пульсации")]
        public float enginePulseInterval = 0.24f;
        public float boosterPulseInterval = 0.22f;

        public bool IsAvailable { get; private set; }
        public HapticEvent LastEvent { get; private set; }

        // Кэшированные буферы для PlayMotors (размеры соответствуют BhapticsLibrary.PlaySingleMotor)
        private readonly int[] _vestBuf = new int[32];
        private readonly int[] _headBuf = new int[4];
        private readonly WaitForSeconds _heartbeatGap = new WaitForSeconds(0.18f);

        private float _engineTimer;
        private float _boosterTimer;
        private float _availCheckTimer;
        private bool _boostHeld;
        private bool _isPaused;
        private SessionState _sessionState = SessionState.MainMenu;
        private Coroutine _heartbeatCoroutine;

        private void OnEnable()
        {
            RoverEvents.OnCollisionImpact += HandleCollision;
            RoverEvents.OnDrillTick += HandleDrillTick;
            RoverEvents.OnBoosterStateChanged += HandleBooster;
            RoverEvents.OnLanding += HandleLanding;
            RoverEvents.OnSonarPulse += HandleSonar;
            RoverEvents.OnGeyserEruption += HandleGeyser;
            RoverEvents.OnMeteorImpact += HandleMeteor;
            RoverEvents.OnCriticalAlert += HandleCriticalAlert;
            RoverEvents.OnSessionStateChanged += HandleSessionState;
            RoverEvents.OnPauseChanged += HandlePause;
            RefreshAvailability();
        }

        private void OnDisable()
        {
            RoverEvents.OnCollisionImpact -= HandleCollision;
            RoverEvents.OnDrillTick -= HandleDrillTick;
            RoverEvents.OnBoosterStateChanged -= HandleBooster;
            RoverEvents.OnLanding -= HandleLanding;
            RoverEvents.OnSonarPulse -= HandleSonar;
            RoverEvents.OnGeyserEruption -= HandleGeyser;
            RoverEvents.OnMeteorImpact -= HandleMeteor;
            RoverEvents.OnCriticalAlert -= HandleCriticalAlert;
            RoverEvents.OnSessionStateChanged -= HandleSessionState;
            RoverEvents.OnPauseChanged -= HandlePause;
            StopAll();
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _availCheckTimer -= dt;
            if (_availCheckTimer <= 0f)
            {
                _availCheckTimer = 2f;
                RefreshAvailability();
            }

            if (_isPaused || (_sessionState != SessionState.Playing && _sessionState != SessionState.Extraction))
                return;

            if (rover != null && rover.IsGrounded && rover.SpeedMetersPerSecond > 0.8f)
            {
                _engineTimer -= Time.deltaTime;
                if (_engineTimer <= 0f)
                {
                    _engineTimer = enginePulseInterval;
                    float speed01 = Mathf.Clamp01(rover.SpeedMetersPerSecond / Mathf.Max(1f, rover.maxSpeed));
                    float intensity = Mathf.Lerp(0.2f, 0.75f, Mathf.Max(speed01, rover.ThrottleLevel * 0.7f));
                    Trigger(HapticEvent.EnginePulse, intensity);
                }
            }

            if (_boostHeld)
            {
                _boosterTimer -= Time.deltaTime;
                if (_boosterTimer <= 0f)
                {
                    _boosterTimer = boosterPulseInterval;
                    Trigger(HapticEvent.BoosterThrust, 0.9f);
                }
            }
        }

        private void RefreshAvailability()
        {
            try
            {
                BhapticsSettings settings = BhapticsSettings.Instance;
                if (settings != null && !string.IsNullOrEmpty(settings.AppId))
                    BhapticsLibrary.Initialize(settings.AppId, settings.ApiKey, settings.DefaultDeploy, false);

                bool available = BhapticsLibrary.IsBhapticsAvailableForce(false);
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                if (available)
                {
                    bool running = bhaptics_library.isPlayerRunning();
                    bool connected = bhaptics_library.wsIsConnected();
                    if (running && !connected && settings != null && !string.IsNullOrEmpty(settings.AppId))
                    {
                        bhaptics_library.registryAndInit(settings.ApiKey, settings.AppId, settings.DefaultDeploy);
                        connected = bhaptics_library.wsIsConnected();
                    }
                    available = connected || running;
                }
#endif
                IsAvailable = available;
            }
            catch
            {
                IsAvailable = false;
            }
        }

        public void Trigger(HapticEvent hapticEvent, float intensity = 1f)
        {
            float scaled = Mathf.Clamp01(intensity) * GameSettings.HapticIntensity;
            LastEvent = hapticEvent;
            RoverEvents.RaiseHapticPlayed(hapticEvent);

            if (scaled <= 0.01f) return;

            switch (hapticEvent)
            {
                case HapticEvent.EnginePulse:
                    PlaySafe(BhapticsEvent.ENGINE_PULSE, scaled);
                    break;
                case HapticEvent.BoosterThrust:
                    PlaySafe(BhapticsEvent.BOOSTER_THRUST, scaled);
                    break;
                case HapticEvent.SuspensionBump:
                    PlaySafe(BhapticsEvent.SUSPENSION_BUMP, scaled);
                    break;
                case HapticEvent.LaserDrill:
                    PlaySafe(BhapticsEvent.LASER_DRILL, scaled);
                    break;
                case HapticEvent.SonarWave:
                    PlaySafe(BhapticsEvent.SONAR_WAVE, scaled);
                    break;
                case HapticEvent.GeyserEruption:
                    PlaySafe(BhapticsEvent.GEYSER_ERUPTION, scaled);
                    break;
                case HapticEvent.DirectionalCollision:
                    PlayDirectionalVest(ImpactSide.Front, scaled);
                    break;
                case HapticEvent.MeteorImpact:
                    PlayMeteorMotors(scaled);
                    break;
                case HapticEvent.CriticalAlertPulse:
                    StartHeartbeat(scaled);
                    break;
            }
        }

        public void StopAll()
        {
            _boostHeld = false;
            if (_heartbeatCoroutine != null)
            {
                StopCoroutine(_heartbeatCoroutine);
                _heartbeatCoroutine = null;
            }
            if (!IsAvailable) return;
            try
            {
                BhapticsLibrary.StopAll();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[bHaptics] StopAll: " + e.Message);
            }
        }

        // ---- Обработчики событий ----

        private void HandleCollision(CollisionImpactData data)
        {
            LastEvent = HapticEvent.DirectionalCollision;
            RoverEvents.RaiseHapticPlayed(HapticEvent.DirectionalCollision);
            float scaled = Mathf.Clamp01(data.Intensity) * GameSettings.HapticIntensity;
            if (scaled > 0.01f) PlayDirectionalVest(data.Side, scaled);
        }

        private void HandleDrillTick(float progress)
        {
            Trigger(HapticEvent.LaserDrill, 0.75f + 0.25f * progress);
        }

        private void HandleBooster(bool on)
        {
            _boostHeld = on;
            if (on)
            {
                _boosterTimer = boosterPulseInterval;
                Trigger(HapticEvent.BoosterThrust, 1f);
            }
        }

        private void HandleLanding(float intensity)
        {
            Trigger(HapticEvent.SuspensionBump, Mathf.Max(0.35f, intensity));
        }

        private void HandleSonar(float radius)
        {
            Trigger(HapticEvent.SonarWave, 0.9f);
        }

        private void HandleGeyser(float intensity)
        {
            Trigger(HapticEvent.GeyserEruption, Mathf.Max(0.6f, intensity));
        }

        private void HandleMeteor(float intensity)
        {
            Trigger(HapticEvent.MeteorImpact, Mathf.Max(0.5f, intensity));
        }

        private void HandleCriticalAlert(AlertType alertType)
        {
            if (alertType == AlertType.None) return;
            Trigger(HapticEvent.CriticalAlertPulse, 0.95f);
        }

        private void HandleSessionState(SessionState state)
        {
            _sessionState = state;
            if (state == SessionState.MainMenu || state == SessionState.EndingCutscene || state == SessionState.SessionFinished)
                StopAll();
        }

        private void HandlePause(bool paused)
        {
            _isPaused = paused;
            if (paused) StopAll();
        }

        // ---- Вызовы bHaptics SDK2 ----

        private void PlaySafe(string eventId, float intensity)
        {
            if (!IsAvailable) return;
            try
            {
                BhapticsLibrary.Play(eventId, 0, intensity, 1f, 0f, 0f, -1);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[bHaptics] Play({eventId}): {e.Message}");
            }
        }

        private void PlayMotorsSafe(PositionType position, int[] motors, int durationMs)
        {
            if (!IsAvailable) return;
            try
            {
                BhapticsLibrary.PlayMotors((int)position, motors, durationMs);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[bHaptics] PlayMotors({position}): {e.Message}");
            }
        }

        /// <summary>7. Направленный удар по жилету (4x4 перед 0..15, 4x4 спина 16..31).</summary>
        private void PlayDirectionalVest(ImpactSide side, float scaledIntensity)
        {
            Array.Clear(_vestBuf, 0, _vestBuf.Length);
            int power = Mathf.Clamp(Mathf.RoundToInt(scaledIntensity * 100f), 1, 100);

            switch (side)
            {
                case ImpactSide.Front:
                    for (int i = 0; i < 16; i++) _vestBuf[i] = power;
                    break;
                case ImpactSide.Back:
                    for (int i = 16; i < 32; i++) _vestBuf[i] = power;
                    break;
                case ImpactSide.Left:
                    for (int r = 0; r < 4; r++)
                    {
                        _vestBuf[r * 4] = power;
                        _vestBuf[r * 4 + 1] = power / 2;
                        _vestBuf[16 + r * 4] = power;
                        _vestBuf[16 + r * 4 + 1] = power / 2;
                    }
                    break;
                case ImpactSide.Right:
                    for (int r = 0; r < 4; r++)
                    {
                        _vestBuf[r * 4 + 3] = power;
                        _vestBuf[r * 4 + 2] = power / 2;
                        _vestBuf[16 + r * 4 + 3] = power;
                        _vestBuf[16 + r * 4 + 2] = power / 2;
                    }
                    break;
            }
            PlayMotorsSafe(PositionType.Vest, _vestBuf, 220);
        }

        /// <summary>8. Точечный удар микрометеорита по шлему (Head) и верхним моторам жилета.</summary>
        private void PlayMeteorMotors(float scaledIntensity)
        {
            Array.Clear(_headBuf, 0, _headBuf.Length);
            int headPower = Mathf.Clamp(Mathf.RoundToInt(scaledIntensity * 95f), 1, 100);
            int idx = UnityEngine.Random.Range(0, _headBuf.Length);
            _headBuf[idx] = headPower;
            _headBuf[(idx + 1) % _headBuf.Length] = headPower / 2;
            PlayMotorsSafe(PositionType.Head, _headBuf, 140);

            Array.Clear(_vestBuf, 0, _vestBuf.Length);
            int shoulderPower = Mathf.Clamp(Mathf.RoundToInt(scaledIntensity * 80f), 1, 100);
            for (int i = 0; i < 4; i++)
            {
                _vestBuf[i] = shoulderPower;
                _vestBuf[16 + i] = shoulderPower;
            }
            PlayMotorsSafe(PositionType.Vest, _vestBuf, 140);
        }

        /// <summary>9. Двойное «сердцебиение» в центре груди при критическом разряде/перегреве.</summary>
        private void StartHeartbeat(float scaledIntensity)
        {
            if (_heartbeatCoroutine != null) StopCoroutine(_heartbeatCoroutine);
            _heartbeatCoroutine = StartCoroutine(HeartbeatRoutine(scaledIntensity));
        }

        private IEnumerator HeartbeatRoutine(float scaledIntensity)
        {
            int p1 = Mathf.Clamp(Mathf.RoundToInt(scaledIntensity * 90f), 1, 100);
            int p2 = Mathf.Clamp(Mathf.RoundToInt(scaledIntensity * 65f), 1, 100);

            SetChestHeartbeat(p1);
            PlayMotorsSafe(PositionType.Vest, _vestBuf, 110);

            yield return _heartbeatGap;

            SetChestHeartbeat(p2);
            PlayMotorsSafe(PositionType.Vest, _vestBuf, 130);

            _heartbeatCoroutine = null;
        }

        private void SetChestHeartbeat(int power)
        {
            Array.Clear(_vestBuf, 0, _vestBuf.Length);
            _vestBuf[5] = power;
            _vestBuf[6] = power;
            _vestBuf[9] = power;
            _vestBuf[10] = power;
        }
    }
}
