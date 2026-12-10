using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Bhaptics.SDK2;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ArtemisRover
{
    /// <summary>
    /// Сервис тактильной обратной связи bHaptics для TactSuit Air / X16 / X40 / Pro (9 игровых событий).
    /// На Windows подключается напрямую по локальному WebSocket bHaptics Player (ws://127.0.0.1:15881/v2/feedbacks),
    /// без зависимости от облачного портала и нативной DLL; при отсутствии WebSocket-связи используется резервный SDK2.
    /// </summary>
    public class LunarHapticManager : MonoBehaviour, IHapticFeedback
    {
        [Header("Ссылки")]
        public RoverController rover;

        [Header("Настройки пульсации")]
        [Range(0f, 1f)] public float strength = 1f;
        public float enginePulseInterval = 0.24f;
        public float boosterPulseInterval = 0.22f;

        public bool IsAvailable { get; private set; }
        public bool PlayerRunning { get; private set; }
        public bool PlayerConnected { get; private set; }
        public bool VestConnected { get; private set; }
        public int DeviceCount { get; private set; }
        public string StatusLabel { get; private set; } = "ПРОВЕРКА...";
        public HapticEvent LastEvent { get; private set; }

        // Кэшированные буферы для резервного SDK2 PlayMotors и корутин
        private readonly int[] _vestBuf = new int[32];
        private readonly int[] _headBuf = new int[4];
        private readonly WaitForSeconds _heartbeatGap = new WaitForSeconds(0.18f);
        private readonly WaitForSecondsRealtime _selfTestGap = new WaitForSecondsRealtime(1.1f);

        private BhapticsWebSocketVest _wsVest;
        private float _engineTimer;
        private float _boosterTimer;
        private float _availCheckTimer;
        private bool _boostHeld;
        private bool _isPaused;
        private SessionState _sessionState = SessionState.MainMenu;
        private Coroutine _heartbeatCoroutine;
        private Coroutine _selfTest;
        private bool _sdkErrLogged;
        private bool _sdkAvailable;
        private bool _sdkVestConnected;
        private int _sdkDevices;

        private bool UseWebSocket => _wsVest != null && _wsVest.SocketOpen;

        private void OnEnable()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            string appId = string.IsNullOrEmpty(Application.identifier) ? "com.artemis.rover" : Application.identifier;
            string appName = string.IsNullOrEmpty(Application.productName) ? "Artemis Rover" : Application.productName;
            _wsVest = new BhapticsWebSocketVest(appId, appName);
#endif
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
            _wsVest?.Dispose();
            _wsVest = null;
        }

        private void Update()
        {
            _wsVest?.Tick(Time.realtimeSinceStartup);

            float dt = Time.unscaledDeltaTime;
            _availCheckTimer -= dt;
            if (_availCheckTimer <= 0f)
            {
                _availCheckTimer = 1.0f;
                RefreshAvailability();
            }

            Keyboard kb = Keyboard.current;
            if (kb != null && kb.hKey.wasPressedThisFrame)
            {
                if (_selfTest != null) StopAll();
                else _selfTest = StartCoroutine(SelfTestRoutine());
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
                    float intensity = Mathf.Lerp(0.25f, 0.78f, Mathf.Max(speed01, rover.ThrottleLevel * 0.7f));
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
            bool wsOpen = _wsVest != null && _wsVest.SocketOpen;
            bool wsVest = _wsVest != null && _wsVest.VestConnected;
            int wsDevices = _wsVest != null ? _wsVest.DeviceCount : 0;

            if (!wsOpen)
                RefreshSdkFallback();

            PlayerRunning = wsOpen || _sdkAvailable;
            PlayerConnected = wsOpen || _sdkAvailable;
            VestConnected = wsVest || (!wsOpen && _sdkVestConnected);
            DeviceCount = wsOpen ? wsDevices : _sdkDevices;
            IsAvailable = wsOpen || _sdkAvailable;

            string label = wsVest ? "ЖИЛЕТ ОК"
                         : wsOpen ? "ПЛЕЕР ОК (ПОДКЛ. ЖИЛЕТ)"
                         : _sdkVestConnected ? "ЖИЛЕТ ОК (SDK)"
                         : _sdkAvailable ? "ПЛЕЕР ОК (SDK)"
                         : "НЕТ СВЯЗИ С PLAYER";

            if (label != StatusLabel)
            {
                StatusLabel = label;
                Debug.Log($"[TactSuit] {label} (wsOpen={wsOpen}, wsVest={wsVest}, devices={DeviceCount})");
            }
        }

        private void RefreshSdkFallback()
        {
            try
            {
                BhapticsSettings settings = BhapticsSettings.Instance;
                if (settings != null && !string.IsNullOrEmpty(settings.AppId))
                    BhapticsLibrary.Initialize(settings.AppId, settings.ApiKey, settings.DefaultDeploy, false);

                bool avail = BhapticsLibrary.IsBhapticsAvailableForce(false);
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                avail = avail && (bhaptics_library.wsIsConnected() || bhaptics_library.isPlayerRunning());
#endif
                _sdkAvailable = avail;
                if (avail)
                {
                    _sdkVestConnected = BhapticsLibrary.IsConnect(PositionType.Vest);
                    _sdkDevices = BhapticsLibrary.GetDevices().Count;
                }
                else
                {
                    _sdkVestConnected = false;
                    _sdkDevices = 0;
                }
            }
            catch (Exception e)
            {
                _sdkAvailable = false;
                _sdkVestConnected = false;
                _sdkDevices = 0;
                if (!_sdkErrLogged)
                {
                    _sdkErrLogged = true;
                    Debug.LogWarning("[TactSuit] SDK fallback недоступен: " + e.Message);
                }
            }
        }

        /// <summary>Быстрая проверка жилета из Инспектора или кнопки UI в Play Mode.</summary>
        [ContextMenu("Проверить жилет")]
        public void TestVest()
        {
            if (!Application.isPlaying) return;
            float scaled = Mathf.Clamp01(strength * GameSettings.HapticIntensity * 0.8f);
            bool queued = UseWebSocket && _wsVest.PlayPulse(scaled, 0.35f, VestSide.Both, true);
            if (!queued && _sdkAvailable)
            {
                PlayDirectionalVestSdk(ImpactSide.Front, scaled);
                queued = true;
            }
            Debug.Log(queued
                ? "[TactSuit] Пробный импульс отправлен на жилет."
                : "[TactSuit] " + (_wsVest != null ? _wsVest.Status : StatusLabel));
        }

        /// <summary>Самотест на защите: клавиша H сначала даёт пробный импульс, затем проигрывает все 9 событий.</summary>
        private IEnumerator SelfTestRoutine()
        {
            TestVest();
            yield return _selfTestGap;

            HapticEvent[] seq =
            {
                HapticEvent.EnginePulse, HapticEvent.BoosterThrust, HapticEvent.SuspensionBump,
                HapticEvent.LaserDrill, HapticEvent.SonarWave, HapticEvent.GeyserEruption,
                HapticEvent.DirectionalCollision, HapticEvent.MeteorImpact, HapticEvent.CriticalAlertPulse
            };
            for (int i = 0; i < seq.Length; i++)
            {
                Debug.Log($"[TactSuit] Тест {i + 1}/{seq.Length}: {seq[i]}");
                Trigger(seq[i], 1f);
                yield return _selfTestGap;
            }
            Debug.Log("[TactSuit] Самотест всех 9 событий завершён.");
            _selfTest = null;
        }

        public void Trigger(HapticEvent hapticEvent, float intensity = 1f)
        {
            float scaled = Mathf.Clamp01(intensity) * GameSettings.HapticIntensity * strength;
            LastEvent = hapticEvent;
            RoverEvents.RaiseHapticPlayed(hapticEvent);

            if (scaled <= 0.01f) return;

            switch (hapticEvent)
            {
                case HapticEvent.EnginePulse:
                    if (UseWebSocket)
                    {
                        _wsVest.PlayFrame("engine", "VestBack", 200,
                            new BhapticsWebSocketVest.PathPoint { x = 0.5f, y = 0.80f, intensity = ToPower(scaled * 0.55f), motorCount = 2 });
                        _wsVest.PlayFrame("engine", "VestFront", 200,
                            new BhapticsWebSocketVest.PathPoint { x = 0.5f, y = 0.84f, intensity = ToPower(scaled * 0.30f), motorCount = 2 });
                    }
                    else PlaySdkSafe(BhapticsEvent.ENGINE_PULSE, scaled);
                    break;

                case HapticEvent.BoosterThrust:
                    if (UseWebSocket)
                    {
                        _wsVest.PlayFrame("boost", "VestBack", 260,
                            new BhapticsWebSocketVest.PathPoint { x = 0.5f, y = 0.72f, intensity = ToPower(scaled * 0.95f), motorCount = 3 },
                            new BhapticsWebSocketVest.PathPoint { x = 0.5f, y = 0.28f, intensity = ToPower(scaled * 0.85f), motorCount = 3 });
                        _wsVest.PlayFrame("boost", "VestFront", 260,
                            new BhapticsWebSocketVest.PathPoint { x = 0.5f, y = 0.50f, intensity = ToPower(scaled * 0.45f), motorCount = 2 });
                    }
                    else PlaySdkSafe(BhapticsEvent.BOOSTER_THRUST, scaled);
                    break;

                case HapticEvent.SuspensionBump:
                    if (UseWebSocket)
                    {
                        _wsVest.PlayFrame("bump", "VestFront", 260,
                            new BhapticsWebSocketVest.PathPoint { x = 0.5f, y = 0.82f, intensity = ToPower(scaled * 0.95f), motorCount = 4 });
                        _wsVest.PlayFrame("bump", "VestBack", 260,
                            new BhapticsWebSocketVest.PathPoint { x = 0.5f, y = 0.82f, intensity = ToPower(scaled * 0.85f), motorCount = 4 });
                    }
                    else PlaySdkSafe(BhapticsEvent.SUSPENSION_BUMP, scaled);
                    break;

                case HapticEvent.LaserDrill:
                    if (UseWebSocket)
                    {
                        _wsVest.PlayFrame("drill", "VestFront", 180,
                            new BhapticsWebSocketVest.PathPoint { x = 0.34f, y = 0.36f, intensity = ToPower(scaled * 0.85f), motorCount = 2 },
                            new BhapticsWebSocketVest.PathPoint { x = 0.66f, y = 0.36f, intensity = ToPower(scaled * 0.85f), motorCount = 2 });
                    }
                    else PlaySdkSafe(BhapticsEvent.LASER_DRILL, scaled);
                    break;

                case HapticEvent.SonarWave:
                    if (UseWebSocket)
                    {
                        _wsVest.PlayFrame("sonar", "VestFront", 380,
                            new BhapticsWebSocketVest.PathPoint { x = 0.50f, y = 0.50f, intensity = ToPower(scaled * 0.85f), motorCount = 4 },
                            new BhapticsWebSocketVest.PathPoint { x = 0.24f, y = 0.30f, intensity = ToPower(scaled * 0.60f), motorCount = 2 },
                            new BhapticsWebSocketVest.PathPoint { x = 0.76f, y = 0.30f, intensity = ToPower(scaled * 0.60f), motorCount = 2 });
                        _wsVest.PlayFrame("sonar", "VestBack", 380,
                            new BhapticsWebSocketVest.PathPoint { x = 0.50f, y = 0.50f, intensity = ToPower(scaled * 0.60f), motorCount = 3 });
                    }
                    else PlaySdkSafe(BhapticsEvent.SONAR_WAVE, scaled);
                    break;

                case HapticEvent.GeyserEruption:
                    if (UseWebSocket)
                    {
                        _wsVest.PlayFrame("geyser", "VestFront", 420,
                            new BhapticsWebSocketVest.PathPoint { x = 0.50f, y = 0.82f, intensity = ToPower(scaled), motorCount = 4 },
                            new BhapticsWebSocketVest.PathPoint { x = 0.50f, y = 0.22f, intensity = ToPower(scaled * 0.95f), motorCount = 4 });
                        _wsVest.PlayFrame("geyser", "VestBack", 420,
                            new BhapticsWebSocketVest.PathPoint { x = 0.50f, y = 0.82f, intensity = ToPower(scaled * 0.95f), motorCount = 4 },
                            new BhapticsWebSocketVest.PathPoint { x = 0.50f, y = 0.22f, intensity = ToPower(scaled * 0.90f), motorCount = 4 });
                    }
                    else PlaySdkSafe(BhapticsEvent.GEYSER_ERUPTION, scaled);
                    break;

                case HapticEvent.DirectionalCollision:
                    PlayDirectionalImpact(ImpactSide.Front, scaled);
                    break;

                case HapticEvent.MeteorImpact:
                    PlayMeteorImpact(scaled);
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
            if (_selfTest != null)
            {
                StopCoroutine(_selfTest);
                _selfTest = null;
            }

            _wsVest?.StopGameplay();

            if (!_sdkAvailable) return;
            try
            {
                BhapticsLibrary.StopAll();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[TactSuit] StopAll: " + e.Message);
            }
        }

        // ---- Обработчики игровых событий ----

        private void HandleCollision(CollisionImpactData data)
        {
            LastEvent = HapticEvent.DirectionalCollision;
            RoverEvents.RaiseHapticPlayed(HapticEvent.DirectionalCollision);
            float scaled = Mathf.Clamp01(data.Intensity) * GameSettings.HapticIntensity * strength;
            if (scaled > 0.01f) PlayDirectionalImpact(data.Side, scaled);
        }

        private void HandleDrillTick(float progress) => Trigger(HapticEvent.LaserDrill, 0.75f + 0.25f * progress);

        private void HandleBooster(bool on)
        {
            _boostHeld = on;
            if (on)
            {
                _boosterTimer = boosterPulseInterval;
                Trigger(HapticEvent.BoosterThrust, 1f);
            }
        }

        private void HandleLanding(float intensity) => Trigger(HapticEvent.SuspensionBump, Mathf.Max(0.35f, intensity));
        private void HandleSonar(float radius) => Trigger(HapticEvent.SonarWave, 0.9f);
        private void HandleGeyser(float intensity) => Trigger(HapticEvent.GeyserEruption, Mathf.Max(0.6f, intensity));
        private void HandleMeteor(float intensity) => Trigger(HapticEvent.MeteorImpact, Mathf.Max(0.5f, intensity));

        private void HandleCriticalAlert(AlertType alertType)
        {
            if (alertType != AlertType.None)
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

        // ---- Направленные удары, метеориты и сердцебиение ----

        private void PlayDirectionalImpact(ImpactSide side, float scaledIntensity)
        {
            if (UseWebSocket)
            {
                VestSide vs = side == ImpactSide.Front ? VestSide.Front
                            : side == ImpactSide.Back ? VestSide.Back
                            : side == ImpactSide.Left ? VestSide.Left
                            : VestSide.Right;
                _wsVest.PlayPulse(scaledIntensity, 0.28f, vs, false);
                return;
            }
            PlayDirectionalVestSdk(side, scaledIntensity);
        }

        private void PlayMeteorImpact(float scaledIntensity)
        {
            if (UseWebSocket)
            {
                float x = UnityEngine.Random.value < 0.5f ? 0.24f : 0.76f;
                int power = ToPower(scaledIntensity * 0.90f);
                _wsVest.PlayFrame("meteor", "VestFront", 160,
                    new BhapticsWebSocketVest.PathPoint { x = x, y = 0.16f, intensity = power, motorCount = 2 });
                _wsVest.PlayFrame("meteor", "VestBack", 160,
                    new BhapticsWebSocketVest.PathPoint { x = 1f - x, y = 0.16f, intensity = power, motorCount = 2 });
                if (_wsVest.HeadConnected)
                {
                    _wsVest.PlayFrame("meteor", "Head", 150,
                        new BhapticsWebSocketVest.PathPoint { x = x, y = 0.5f, intensity = power, motorCount = 2 });
                }
                return;
            }
            PlayMeteorMotorsSdk(scaledIntensity);
        }

        private void StartHeartbeat(float scaledIntensity)
        {
            if (_heartbeatCoroutine != null) StopCoroutine(_heartbeatCoroutine);
            _heartbeatCoroutine = StartCoroutine(HeartbeatRoutine(scaledIntensity));
        }

        private IEnumerator HeartbeatRoutine(float scaledIntensity)
        {
            if (UseWebSocket)
            {
                _wsVest.PlayFrame("alert", "VestFront", 110,
                    new BhapticsWebSocketVest.PathPoint { x = 0.5f, y = 0.42f, intensity = ToPower(scaledIntensity * 0.95f), motorCount = 3 });
                yield return _heartbeatGap;
                _wsVest.PlayFrame("alert", "VestFront", 130,
                    new BhapticsWebSocketVest.PathPoint { x = 0.5f, y = 0.42f, intensity = ToPower(scaledIntensity * 0.65f), motorCount = 3 });
            }
            else
            {
                int p1 = Mathf.Clamp(Mathf.RoundToInt(scaledIntensity * 90f), 1, 100);
                int p2 = Mathf.Clamp(Mathf.RoundToInt(scaledIntensity * 65f), 1, 100);
                SetChestHeartbeat(p1);
                PlayMotorsSdkSafe(PositionType.Vest, _vestBuf, 110);
                yield return _heartbeatGap;
                SetChestHeartbeat(p2);
                PlayMotorsSdkSafe(PositionType.Vest, _vestBuf, 130);
            }
            _heartbeatCoroutine = null;
        }

        private static int ToPower(float scaled01) => Mathf.Clamp(Mathf.RoundToInt(75f * Mathf.Clamp01(scaled01)), 1, 100);

        // ---- Резервные вызовы bHaptics SDK2 (для платформ без локального Windows Player) ----

        private void PlaySdkSafe(string eventId, float intensity)
        {
            if (!_sdkAvailable) return;
            try
            {
                BhapticsLibrary.Play(eventId, 0, intensity, 1f, 0f, 0f, -1);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[TactSuit] SDK Play({eventId}): {e.Message}");
            }
        }

        private void PlayMotorsSdkSafe(PositionType position, int[] motors, int durationMs)
        {
            if (!_sdkAvailable) return;
            try
            {
                BhapticsLibrary.PlayMotors((int)position, motors, durationMs);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[TactSuit] SDK PlayMotors({position}): {e.Message}");
            }
        }

        private void PlayDirectionalVestSdk(ImpactSide side, float scaledIntensity)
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
                        _vestBuf[r * 4] = power; _vestBuf[r * 4 + 1] = power / 2;
                        _vestBuf[16 + r * 4] = power; _vestBuf[16 + r * 4 + 1] = power / 2;
                    }
                    break;
                case ImpactSide.Right:
                    for (int r = 0; r < 4; r++)
                    {
                        _vestBuf[r * 4 + 3] = power; _vestBuf[r * 4 + 2] = power / 2;
                        _vestBuf[16 + r * 4 + 3] = power; _vestBuf[16 + r * 4 + 2] = power / 2;
                    }
                    break;
            }
            PlayMotorsSdkSafe(PositionType.Vest, _vestBuf, 220);
        }

        private void PlayMeteorMotorsSdk(float scaledIntensity)
        {
            Array.Clear(_headBuf, 0, _headBuf.Length);
            int headPower = Mathf.Clamp(Mathf.RoundToInt(scaledIntensity * 95f), 1, 100);
            int idx = UnityEngine.Random.Range(0, _headBuf.Length);
            _headBuf[idx] = headPower;
            _headBuf[(idx + 1) % _headBuf.Length] = headPower / 2;
            PlayMotorsSdkSafe(PositionType.Head, _headBuf, 140);

            Array.Clear(_vestBuf, 0, _vestBuf.Length);
            int shoulderPower = Mathf.Clamp(Mathf.RoundToInt(scaledIntensity * 80f), 1, 100);
            for (int i = 0; i < 4; i++) { _vestBuf[i] = shoulderPower; _vestBuf[16 + i] = shoulderPower; }
            PlayMotorsSdkSafe(PositionType.Vest, _vestBuf, 140);
        }

        private void SetChestHeartbeat(int power)
        {
            Array.Clear(_vestBuf, 0, _vestBuf.Length);
            _vestBuf[5] = power; _vestBuf[6] = power;
            _vestBuf[9] = power; _vestBuf[10] = power;
        }

        private enum VestSide { Both, Front, Back, Left, Right }

        /// <summary>
        /// Прямое локальное WebSocket-подключение к bHaptics Player (ws://127.0.0.1:15881/v2/feedbacks).
        /// Проверенный формат pathPoints для TactSuit Air / X16 / X40 / Pro без зависимости от портала и DLL.
        /// </summary>
        private sealed class BhapticsWebSocketVest : IDisposable
        {
            private const string Front = "VestFront";
            private const string Back = "VestBack";
            private const string GameplayPrefix = "Unity.Game.";
            private const int MaxQueued = 24;

            private readonly Uri _playerUri;
            private readonly List<Command> _pending = new List<Command>(MaxQueued);
            private readonly HashSet<string> _gameplayKeys = new HashSet<string>();
            private readonly StringBuilder _jsonBuf = new StringBuilder(1024);

            private ClientWebSocket _socket;
            private CancellationTokenSource _connection;
            private Task _connect;
            private Task _send;
            private Task<string> _receive;
            private float _retryAt;
            private bool _vestPresent;
            private bool _headPresent;
            private int _deviceCount;

            public bool SocketOpen => _socket?.State == WebSocketState.Open;
            public bool VestConnected => SocketOpen && _vestPresent;
            public bool HeadConnected => SocketOpen && _headPresent;
            public int DeviceCount => SocketOpen ? _deviceCount : 0;

            public string Status => VestConnected ? "Жилет подключён к игре."
                : SocketOpen ? "Player отвечает. Подключите жилет в разделе Devices."
                : "Нет связи с bHaptics Player. Откройте Player на этом ПК.";

            public BhapticsWebSocketVest(string appId, string appName)
            {
                _playerUri = new Uri("ws://127.0.0.1:15881/v2/feedbacks?app_id=" +
                    Uri.EscapeDataString(appId) + "&app_name=" + Uri.EscapeDataString(appName));
            }

            public void Tick(float now)
            {
                if (_socket == null)
                {
                    if (now < _retryAt) return;
                    _retryAt = now + 2f;
                    _socket = new ClientWebSocket();
                    _connection = new CancellationTokenSource(1500);
                    _connect = _socket.ConnectAsync(_playerUri, _connection.Token);
                    return;
                }

                if (_connect != null)
                {
                    if (!_connect.IsCompleted) return;
                    if (Failed(_connect)) { Dispose(); return; }
                    _connect = null;
                    _connection.Dispose();
                    _connection = new CancellationTokenSource();
                    Debug.Log("[TactSuit] WebSocket подключён к bHaptics Player (127.0.0.1:15881).");
                }

                if (_socket.State != WebSocketState.Open || Failed(_send) || Failed(_receive))
                {
                    Dispose();
                    return;
                }

                if (_receive?.IsCompleted == true)
                {
                    string message = _receive.Result;
                    if (message == null) { Dispose(); return; }
                    PlayerStatus status = JsonUtility.FromJson<PlayerStatus>(message);
                    if (status?.ConnectedPositions != null)
                    {
                        _deviceCount = status.ConnectedPositions.Length;
                        bool present = Array.Exists(status.ConnectedPositions, IsVestPosition);
                        _headPresent = Array.Exists(status.ConnectedPositions,
                            v => !string.IsNullOrEmpty(v) && v.IndexOf("Head", StringComparison.OrdinalIgnoreCase) >= 0);
                        if (present != _vestPresent)
                        {
                            Debug.Log(present
                                ? "[TactSuit] Жилет подключён (" + string.Join(", ", status.ConnectedPositions) + ")"
                                : "[TactSuit] Жилет отключён.");
                        }
                        _vestPresent = present;
                    }
                    _receive = null;
                }
                _receive ??= ReceiveStatus(_socket, _connection.Token);

                if (_pending.Count == 0 || _send?.IsCompleted == false) return;
                if (SocketOpen)
                {
                    string json = BuildRequest();
                    _send = _socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(json)),
                        WebSocketMessageType.Text, true, _connection.Token);
                }
                _pending.Clear();
            }

            public bool PlayPulse(float strength01, float seconds, VestSide side, bool test)
            {
                int intensity = Mathf.RoundToInt(65f * Mathf.Clamp01(strength01));
                if (!SocketOpen || intensity < 1 || seconds <= 0f || _pending.Count > MaxQueued - 2)
                    return false;

                int duration = Mathf.Clamp(Mathf.RoundToInt(seconds * 1000f), 100, 450);
                string prefix = test ? "Unity.Test." : GameplayPrefix;
                float x = side == VestSide.Left ? 0.18f : side == VestSide.Right ? 0.82f : 0.5f;

                if (side != VestSide.Back)
                    AddFrame(prefix + Front, Front, duration, !test, new PathPoint { x = x, y = 0.5f, intensity = intensity, motorCount = 3 });
                if (side != VestSide.Front)
                    AddFrame(prefix + Back, Back, duration, !test, new PathPoint { x = 1f - x, y = 0.5f, intensity = intensity, motorCount = 3 });
                return true;
            }

            public bool PlayFrame(string eventTag, string position, int durationMs, params PathPoint[] points)
            {
                if (!SocketOpen || points == null || points.Length == 0 || _pending.Count >= MaxQueued)
                    return false;

                int duration = Mathf.Clamp(durationMs, 100, 500);
                AddFrame(GameplayPrefix + eventTag + "." + position, position, duration, true, points);
                return true;
            }

            private void AddFrame(string key, string position, int durationMs, bool gameplay, params PathPoint[] points)
            {
                _pending.Add(new Command
                {
                    type = "frame",
                    key = key,
                    Frame = new Frame
                    {
                        position = position,
                        durationMillis = durationMs,
                        pathPoints = points
                    }
                });
                if (gameplay) _gameplayKeys.Add(key);
            }

            public void StopGameplay()
            {
                _pending.RemoveAll(c => c.key.StartsWith(GameplayPrefix, StringComparison.Ordinal));
                if (SocketOpen)
                {
                    foreach (string key in _gameplayKeys)
                        _pending.Add(new Command { type = "turnOff", key = key });
                }
                _gameplayKeys.Clear();
            }

            public void Dispose()
            {
                _connection?.Cancel();
                _socket?.Dispose();
                _connection?.Dispose();
                _connection = null;
                _socket = null;
                _connect = null;
                _send = null;
                _receive = null;
                _vestPresent = false;
                _headPresent = false;
                _deviceCount = 0;
                _pending.Clear();
                _gameplayKeys.Clear();
            }

            private string BuildRequest()
            {
                _jsonBuf.Clear();
                _jsonBuf.Append("{\"Register\":[],\"Submit\":[");
                for (int i = 0; i < _pending.Count; i++)
                {
                    if (i > 0) _jsonBuf.Append(',');
                    Command cmd = _pending[i];
                    _jsonBuf.Append(cmd.Frame == null
                        ? JsonUtility.ToJson(new StopCommand { type = cmd.type, key = cmd.key })
                        : JsonUtility.ToJson(cmd));
                }
                return _jsonBuf.Append("]}").ToString();
            }

            private static bool IsVestPosition(string value)
            {
                return !string.IsNullOrEmpty(value) && (
                    value == "Vest" || value == Front || value == Back ||
                    value.IndexOf("Vest", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    value.IndexOf("TactSuit", StringComparison.OrdinalIgnoreCase) >= 0);
            }

            private static bool Failed(Task task)
            {
                if (task?.IsFaulted == true) { _ = task.Exception; return true; }
                return task?.IsCanceled == true;
            }

            private static async Task<string> ReceiveStatus(ClientWebSocket socket, CancellationToken token)
            {
                var chunk = new byte[2048];
                using var message = new MemoryStream();
                WebSocketReceiveResult result;
                do
                {
                    result = await socket.ReceiveAsync(new ArraySegment<byte>(chunk), token).ConfigureAwait(false);
                    if (result.MessageType != WebSocketMessageType.Text || message.Length + result.Count > 65536)
                        return null;
                    message.Write(chunk, 0, result.Count);
                } while (!result.EndOfMessage);
                return Encoding.UTF8.GetString(message.GetBuffer(), 0, (int)message.Length);
            }

            [Serializable] private sealed class PlayerStatus { public string[] ConnectedPositions = null; }
            [Serializable] private struct StopCommand { public string type, key; }
            [Serializable] private sealed class Command { public string type, key; public Frame Frame; }
            [Serializable] private sealed class Frame
            {
                public string position;
                public int durationMillis;
                public PathPoint[] pathPoints;
                public int[] dotPoints = Array.Empty<int>();
            }
            [Serializable] public struct PathPoint { public float x, y; public int intensity, motorCount; }
        }
    }
}
