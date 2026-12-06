using System;
using System.Collections;
using System.Net;
using System.Threading;
using Futurift;
using Futurift.DataSenders;
using Futurift.Options;
using UnityEngine;

namespace ArtemisRover
{
    /// <summary>
    /// Собственный контроллер капсулы Futurift V2 (вместо SimpleController).
    /// Смешивает рельеф, продольное ускорение, центробежную силу, вибрацию и импульсы в Pitch/Roll,
    /// жёстко ограничивает углы аппаратными лимитами, плавно паркует капсулу в (0, 0).
    /// IP/порт хранятся в PlayerPrefs и меняются из UI без пересборки.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class FuturiftMotionController : MonoBehaviour, IMotionPlatform
    {
        // Жёсткие лимиты Futurift V2 (используются, если профиль не назначен).
        public const float HwPitchMin = -15f;
        public const float HwPitchMax = 21f;
        public const float HwRollMin = -18f;
        public const float HwRollMax = 18f;

        [Header("Источник телеметрии (ITelemetryProvider)")]
        public MonoBehaviour telemetrySource;
        public MotionProfileSO profile;

        [Header("Подключение (по умолчанию; фактически берётся из PlayerPrefs)")]
        public string defaultIp = GameSettings.DefaultIp;
        public int defaultPort = GameSettings.DefaultPort;

        // ---- IMotionPlatform ----
        public bool IsRunning { get; private set; }
        public bool IsParked => !_motionActive && Mathf.Abs(_pitchOut) < 0.35f && Mathf.Abs(_rollOut) < 0.35f && !_testActive;
        public string Endpoint { get; private set; } = "—";
        public string ConnectionStatus { get; private set; } = "Не запущено";
        public float OutputPitch => _pitchOut;
        public float OutputRoll => _rollOut;
        public bool TestActive => _testActive;
        public int PacketsSent => _sender != null ? _sender.PacketsSent : 0;
        public int SendErrors => _sender != null ? _sender.ErrorCount : 0;

        private ITelemetryProvider _telemetry;
        private FutuRiftController _controller;
        private SafeDataSender _sender;
        private string _ip;
        private int _port;

        private bool _motionActive;
        private bool _testActive;
        private float _testPitch, _testRoll;
        private Coroutine _testRoutine;

        // Состояние смешивания
        private float _pitchBase, _rollBase;       // сглаженная «медленная» часть
        private float _pitchOut, _rollOut;         // итог, отправляется на капсулу
        private float _impP, _impPv, _impR, _impRv; // затухающие импульсные осцилляторы
        private float _noiseT;
        private float _drillTimer;
        private bool _storm, _boost;
        private float _meteorSign = 1f;
        private float _intensity = 1f;

        private void Awake()
        {
            _telemetry = telemetrySource as ITelemetryProvider;
            if (_telemetry == null && telemetrySource != null)
                Debug.LogError("[Futurift] telemetrySource не реализует ITelemetryProvider", this);
            _ip = PlayerPrefs.GetString(GameSettings.KeyIp, defaultIp);
            _port = PlayerPrefs.GetInt(GameSettings.KeyPort, defaultPort);
            _intensity = GameSettings.MotionIntensity;
        }

        private void OnEnable()
        {
            RoverEvents.OnCollisionImpact += HandleCollision;
            RoverEvents.OnLanding += HandleLanding;
            RoverEvents.OnGeyserEruption += HandleGeyser;
            RoverEvents.OnMeteorImpact += HandleMeteor;
            RoverEvents.OnDrillTick += HandleDrillTick;
            RoverEvents.OnSeismicStormChanged += HandleStorm;
            RoverEvents.OnBoosterStateChanged += HandleBoost;
            GameSettings.OnChanged += HandleSettingsChanged;
            StartController(_ip, _port);
        }

        private void OnDisable()
        {
            RoverEvents.OnCollisionImpact -= HandleCollision;
            RoverEvents.OnLanding -= HandleLanding;
            RoverEvents.OnGeyserEruption -= HandleGeyser;
            RoverEvents.OnMeteorImpact -= HandleMeteor;
            RoverEvents.OnDrillTick -= HandleDrillTick;
            RoverEvents.OnSeismicStormChanged -= HandleStorm;
            RoverEvents.OnBoosterStateChanged -= HandleBoost;
            GameSettings.OnChanged -= HandleSettingsChanged;

            if (_testRoutine != null) { StopCoroutine(_testRoutine); _testRoutine = null; }
            _testActive = false;
            // Плавная парковка в (0, 0) ПЕРЕД остановкой контроллера.
            ParkBlocking(_controller, 2.2f);
            StopController();
        }

        private void HandleSettingsChanged() { _intensity = GameSettings.MotionIntensity; }

        // ------------------------------------------------------------------ подключение

        /// <summary>Переподключение к капсуле/эмулятору (сохраняет IP и порт в PlayerPrefs).</summary>
        public void Reconnect(string ip, int port)
        {
            ip = (ip ?? string.Empty).Trim();
            if (!IPAddress.TryParse(ip, out _))
            {
                ConnectionStatus = "Некорректный IP-адрес";
                return;
            }
            if (port < 1 || port > 65535)
            {
                ConnectionStatus = "Порт должен быть 1..65535";
                return;
            }

            _ip = ip;
            _port = port;
            GameSettings.FuturiftIp = ip;
            GameSettings.FuturiftPort = port;

            // Старую платформу плавно паркуем, затем переключаемся на новую.
            ParkBlocking(_controller, 1.2f);
            StopController();
            StartController(ip, port);
        }

        /// <summary>Переподключение с сохранёнными значениями.</summary>
        public void Reconnect() { Reconnect(_ip, _port); }

        public string CurrentIp => _ip;
        public int CurrentPort => _port;

        private void StartController(string ip, int port)
        {
            StopController();
            try
            {
                var udp = new UdpOptions { ip = ip, port = port };
                _sender = new SafeDataSender(new UdpPortSender(udp));
                var options = new FutuRiftOptions { interval = profile != null ? profile.sendIntervalMs : 50.0 };
                _controller = new FutuRiftController(_sender, options);
                _controller.Pitch = _pitchOut;
                _controller.Roll = _rollOut;
                _controller.Start();
                IsRunning = true;
                Endpoint = ip + ":" + port;
                ConnectionStatus = "Передача на " + Endpoint + " (UDP)";
            }
            catch (Exception e)
            {
                IsRunning = false;
                _controller = null;
                _sender = null;
                Endpoint = ip + ":" + port;
                ConnectionStatus = "Ошибка: " + e.GetType().Name;
                Debug.LogWarning("[Futurift] Не удалось запустить контроллер: " + e.Message);
            }
        }

        private void StopController()
        {
            if (_controller != null)
            {
                try { _controller.Stop(); } catch (Exception e) { Debug.LogWarning("[Futurift] Stop: " + e.Message); }
            }
            _controller = null;
            _sender = null;
            IsRunning = false;
        }

        /// <summary>Блокирующая плавная парковка (для OnDisable / смены адреса): шаг 50 мс.</summary>
        private void ParkBlocking(FutuRiftController controller, float maxSeconds)
        {
            if (controller == null) return;
            try
            {
                float rate = (profile != null ? profile.parkRate : 14f) * 1.6f;
                const int stepMs = 50;
                float dt = stepMs / 1000f;
                int steps = Mathf.CeilToInt(maxSeconds / dt);
                for (int i = 0; i < steps; i++)
                {
                    _pitchOut = Mathf.MoveTowards(_pitchOut, 0f, rate * dt);
                    _rollOut = Mathf.MoveTowards(_rollOut, 0f, rate * dt);
                    controller.Pitch = _pitchOut;
                    controller.Roll = _rollOut;
                    if (Mathf.Abs(_pitchOut) < 0.05f && Mathf.Abs(_rollOut) < 0.05f) break;
                    Thread.Sleep(stepMs);
                }
                _pitchOut = 0f; _rollOut = 0f;
                controller.Pitch = 0f;
                controller.Roll = 0f;
                Thread.Sleep(stepMs * 2); // дать таймеру отправить финальный пакет (0, 0)
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Futurift] Park: " + e.Message);
            }
        }

        // ------------------------------------------------------------------ управление

        public void SetMotionActive(bool active) { _motionActive = active; }

        /// <summary>Тест связи в лаборатории: плавно наклоняет кресло по Pitch и Roll.</summary>
        public void RunCalibrationTest()
        {
            if (_testRoutine != null) StopCoroutine(_testRoutine);
            _testRoutine = StartCoroutine(CalibrationRoutine());
        }

        private IEnumerator CalibrationRoutine()
        {
            _testActive = true;
            float t = 0f;
            const float total = 21f;
            while (t < total)
            {
                t += Time.unscaledDeltaTime;
                EvaluateTest(t, out _testPitch, out _testRoll);
                yield return null;
            }
            _testPitch = 0f; _testRoll = 0f;
            // дождаться возврата в ноль
            float guard = 0f;
            while ((Mathf.Abs(_pitchOut) > 0.3f || Mathf.Abs(_rollOut) > 0.3f) && guard < 4f)
            {
                guard += Time.unscaledDeltaTime;
                yield return null;
            }
            _testActive = false;
            _testRoutine = null;
        }

        private static void EvaluateTest(float t, out float pitch, out float roll)
        {
            pitch = 0f; roll = 0f;
            // 0-2: pitch 0 -> +15 ; 2-3: удержание ; 3-5.5: -> -12 ; 5.5-6.5: удержание ; 6.5-8: -> 0
            if (t < 8f)
            {
                if (t < 2f) pitch = Mathf.SmoothStep(0f, 15f, t / 2f);
                else if (t < 3f) pitch = 15f;
                else if (t < 5.5f) pitch = Mathf.SmoothStep(15f, -12f, (t - 3f) / 2.5f);
                else if (t < 6.5f) pitch = -12f;
                else pitch = Mathf.SmoothStep(-12f, 0f, (t - 6.5f) / 1.5f);
            }
            // 8-10: roll 0 -> +15 ; 10-13: -> -15 ; 13-14.5: -> 0
            else if (t < 14.5f)
            {
                if (t < 10f) roll = Mathf.SmoothStep(0f, 15f, (t - 8f) / 2f);
                else if (t < 13f) roll = Mathf.SmoothStep(15f, -15f, (t - 10f) / 3f);
                else roll = Mathf.SmoothStep(-15f, 0f, (t - 13f) / 1.5f);
            }
            // 14.5-20: круговое покачивание, затем возврат
            else if (t < 20f)
            {
                float k = (t - 14.5f);
                float env = Mathf.Min(1f, k / 1.2f) * Mathf.Min(1f, (20f - t) / 1.2f);
                pitch = 8f * Mathf.Sin(k * 1.6f) * env;
                roll = 11f * Mathf.Cos(k * 1.6f) * env;
            }
        }

        // ------------------------------------------------------------------ события

        private void HandleCollision(CollisionImpactData d)
        {
            if (profile == null) return;
            float k = profile.collisionKickDeg * d.Intensity;
            switch (d.Side)
            {
                case ImpactSide.Front: Kick(ref _impPv, -k); Kick(ref _impRv, k * 0.2f); break;
                case ImpactSide.Back: Kick(ref _impPv, k); Kick(ref _impRv, -k * 0.2f); break;
                case ImpactSide.Left: Kick(ref _impRv, -k); break;
                default: Kick(ref _impRv, k); break;
            }
        }

        private void HandleLanding(float intensity)
        {
            if (profile == null) return;
            float k = profile.landingKickDeg * intensity;
            Kick(ref _impPv, -k);
            Kick(ref _impRv, k * 0.35f * _meteorSign);
            _meteorSign = -_meteorSign;
        }

        private void HandleGeyser(float intensity)
        {
            if (profile == null) return;
            Kick(ref _impPv, profile.geyserKickDeg * intensity);
            Kick(ref _impRv, profile.geyserKickDeg * 0.4f * intensity * _meteorSign);
            _meteorSign = -_meteorSign;
        }

        private void HandleMeteor(float intensity)
        {
            if (profile == null) return;
            float k = profile.meteorKickDeg * intensity;
            Kick(ref _impPv, k * 0.6f * _meteorSign);
            Kick(ref _impRv, k * _meteorSign);
            _meteorSign = -_meteorSign;
        }

        private void HandleDrillTick(float progress) { _drillTimer = 0.35f; }
        private void HandleStorm(bool on) { _storm = on; }
        private void HandleBoost(bool on) { _boost = on; }

        private void Kick(ref float velocity, float peakDegrees)
        {
            float stiffness = profile != null ? profile.impulseStiffness : 55f;
            velocity += peakDegrees * Mathf.Sqrt(stiffness);
        }

        // ------------------------------------------------------------------ основной цикл

        private void FixedUpdate()
        {
            Step(Time.fixedDeltaTime);
        }

        private void Update()
        {
            // На паузе (timeScale = 0) FixedUpdate не вызывается — паркуем капсулу по нескалированному времени.
            if (Time.timeScale <= 0f) Step(Time.unscaledDeltaTime);
        }

        private void Step(float dt)
        {
            if (dt <= 0f) return;
            MotionProfileSO p = profile;
            float pitchMin = p != null ? p.pitchMin : HwPitchMin;
            float pitchMax = p != null ? p.pitchMax : HwPitchMax;
            float rollMin = p != null ? p.rollMin : HwRollMin;
            float rollMax = p != null ? p.rollMax : HwRollMax;
            float maxSlew = p != null ? p.maxSlewRate : 38f;
            float parkRate = p != null ? p.parkRate : 14f;

            float targetPitch, targetRoll;
            float rate;

            if (_testActive)
            {
                targetPitch = _testPitch;
                targetRoll = _testRoll;
                rate = maxSlew * 0.6f;
            }
            else if (_motionActive && _telemetry != null && p != null)
            {
                MixMotion(dt, p, out targetPitch, out targetRoll);
                rate = maxSlew;
            }
            else
            {
                // Парковка: затухание всего и плавный возврат в (0,0).
                targetPitch = 0f;
                targetRoll = 0f;
                _pitchBase = _pitchBase.Damp(0f, 3f, dt);
                _rollBase = _rollBase.Damp(0f, 3f, dt);
                _impP = _impP.Damp(0f, 4f, dt); _impR = _impR.Damp(0f, 4f, dt);
                _impPv = 0f; _impRv = 0f;
                rate = parkRate;
            }

            targetPitch = Mathf.Clamp(targetPitch, pitchMin, pitchMax);
            targetRoll = Mathf.Clamp(targetRoll, rollMin, rollMax);

            _pitchOut = _pitchOut.MoveTowardsRate(targetPitch, rate, dt);
            _rollOut = _rollOut.MoveTowardsRate(targetRoll, rate, dt);
            _pitchOut = Mathf.Clamp(_pitchOut, pitchMin, pitchMax);
            _rollOut = Mathf.Clamp(_rollOut, rollMin, rollMax);

            if (_controller != null)
            {
                _controller.Pitch = _pitchOut;
                _controller.Roll = _rollOut;
            }
        }

        private void MixMotion(float dt, MotionProfileSO p, out float pitch, out float roll)
        {
            TelemetryFrame f = _telemetry.Current;

            // 1. Рельеф поверхности (с запасом хода под ускорения)
            float terrainPitch = f.Pitch * p.terrainFactor;
            float terrainRoll = f.Roll * p.terrainFactor;

            // 2. Продольное ускорение: разгон/бустер — назад (+), торможение — вперёд (−)
            float s = f.Surge / Mathf.Max(0.1f, p.surgeForMax);
            float surgePitch = s >= 0f
                ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(s)) * p.surgeBackMaxDeg
                : -Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(-s)) * p.brakeForwardMaxDeg;

            // 3. Центробежная сила: крен в сторону, противоположную повороту
            float sw = Mathf.Clamp(f.Sway / Mathf.Max(0.1f, p.swayForMax), -1f, 1f);
            float swayRoll = Mathf.Sign(sw) * Mathf.SmoothStep(0f, 1f, Mathf.Abs(sw)) * p.swayRollMaxDeg;

            // медленная часть сглаживается демпфером
            _pitchBase = _pitchBase.Damp(terrainPitch + surgePitch, p.smoothing, dt);
            _rollBase = _rollBase.Damp(terrainRoll + swayRoll, p.smoothing, dt);

            // 4. Неровности и вибрация (Perlin + синус), зависят от скорости, бура, шторма, бустера
            if (_drillTimer > 0f) _drillTimer -= dt;
            float vib = f.Vibration;
            if (_drillTimer > 0f) vib += p.drillVibration;
            if (_storm) vib += p.stormVibration;
            if (_boost) vib += p.boosterVibration;
            vib = Mathf.Clamp(vib, 0f, 1.7f);

            _noiseT += dt * p.vibrationFrequency;
            float nP = (Mathf.PerlinNoise(_noiseT, 11.3f) - 0.5f) * 2f;
            float nR = (Mathf.PerlinNoise(_noiseT + 37.1f, 5.7f) - 0.5f) * 2f;
            float w = _noiseT * (Mathf.PI * 2f) * 0.55f;
            float vibPitch = (nP * 0.7f + Mathf.Sin(w) * 0.3f) * vib * p.vibrationPitchAmp;
            float vibRoll = (nR * 0.7f + Mathf.Cos(w * 1.3f) * 0.3f) * vib * p.vibrationRollAmp;

            // 5. Импульсы: затухающие осцилляторы (удары, приземления, гейзеры, метеориты)
            float k = p.impulseStiffness, c = p.impulseDamping;
            _impPv += (-k * _impP - c * _impPv) * dt;
            _impP += _impPv * dt;
            _impRv += (-k * _impR - c * _impRv) * dt;
            _impR += _impRv * dt;

            float scale = _intensity;
            pitch = (_pitchBase + vibPitch + _impP) * scale;
            roll = (_rollBase + vibRoll + _impR) * scale;
        }
    }

    /// <summary>
    /// Безопасная обёртка над IDataSender: исключения сокета не выходят в поток таймера
    /// (иначе игра могла бы падать при недоступной сети в лаборатории). Считает отправленные пакеты.
    /// </summary>
    public class SafeDataSender : IDataSender
    {
        private readonly IDataSender _inner;
        private int _packets;
        private int _errors;

        public SafeDataSender(IDataSender inner) { _inner = inner; }

        public bool IsConnected => _inner != null && _inner.IsConnected;
        public int PacketsSent => Volatile.Read(ref _packets);
        public int ErrorCount => Volatile.Read(ref _errors);
        public string LastError { get; private set; }

        public void SendData(byte[] data)
        {
            try
            {
                _inner.SendData(data);
                Interlocked.Increment(ref _packets);
            }
            catch (Exception e)
            {
                Interlocked.Increment(ref _errors);
                LastError = e.GetType().Name;
            }
        }

        public void Start()
        {
            try { _inner.Start(); } catch (Exception e) { LastError = e.GetType().Name; }
        }

        public void Stop()
        {
            try { _inner.Stop(); } catch (Exception e) { LastError = e.GetType().Name; }
        }
    }
}
