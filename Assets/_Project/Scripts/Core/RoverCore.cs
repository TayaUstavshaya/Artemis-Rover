using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArtemisRover
{
    public enum SessionState { MainMenu, Playing, Extraction, EndingCutscene, SessionFinished }

    public enum DriveGear { Reverse = 0, Neutral = 1, DriveLow = 2, DriveHigh = 3 }

    public enum ImpactSide { Front, Back, Left, Right }

    public enum AlertType { None, BatteryCritical, Overheat, HullCritical }

    /// <summary>9 тактильных событий проекта: 6 через Play(eventId), 3 процедурных через PlayMotors.</summary>
    public enum HapticEvent
    {
        EnginePulse,
        BoosterThrust,
        SuspensionBump,
        LaserDrill,
        SonarWave,
        GeyserEruption,
        DirectionalCollision,
        MeteorImpact,
        CriticalAlertPulse
    }

    public enum AnomalyType { CoreSample, CryoGeyser, MeteorZone, Boulder }

    public struct CollisionImpactData
    {
        public float Intensity;      // 0..1
        public ImpactSide Side;
        public Vector3 LocalDirection;
    }

    public struct DamageInfo
    {
        public ImpactSide Side;
        public float Intensity;      // 0..1
    }

    /// <summary>
    /// Шина игровых событий на Action&lt;T&gt;: физика, звук, UI, капсула и тактильный отклик
    /// общаются без жёстких зависимостей друг от друга.
    /// </summary>
    public static class RoverEvents
    {
        public static event Action<CollisionImpactData> OnCollisionImpact;
        public static event Action<float> OnDrillTick;                 // прогресс бурения 0..1
        public static event Action<bool> OnBoosterStateChanged;
        public static event Action<DamageInfo> OnDamageDirection;
        public static event Action<float> OnLanding;                   // интенсивность 0..1
        public static event Action<float> OnSonarPulse;                // радиус, м
        public static event Action<float> OnGeyserEruption;            // интенсивность попадания 0..1
        public static event Action<float> OnMeteorImpact;              // интенсивность 0..1
        public static event Action<bool> OnMeteorZoneChanged;
        public static event Action<bool> OnSeismicStormChanged;
        public static event Action<AlertType> OnCriticalAlert;
        public static event Action<bool> OnShadowChanged;
        public static event Action<int, int> OnSampleCollected;        // собрано, всего
        public static event Action<IScannable> OnTargetScanned;
        public static event Action<SessionState> OnSessionStateChanged;
        public static event Action<bool> OnPauseChanged;
        public static event Action<HapticEvent> OnHapticPlayed;
        public static event Action<DriveGear> OnGearChanged;
        public static event Action OnUiClick;

        public static void RaiseCollisionImpact(CollisionImpactData d) { OnCollisionImpact?.Invoke(d); }
        public static void RaiseDrillTick(float p) { OnDrillTick?.Invoke(p); }
        public static void RaiseBoosterStateChanged(bool on) { OnBoosterStateChanged?.Invoke(on); }
        public static void RaiseDamageDirection(DamageInfo d) { OnDamageDirection?.Invoke(d); }
        public static void RaiseLanding(float i) { OnLanding?.Invoke(i); }
        public static void RaiseSonarPulse(float r) { OnSonarPulse?.Invoke(r); }
        public static void RaiseGeyserEruption(float i) { OnGeyserEruption?.Invoke(i); }
        public static void RaiseMeteorImpact(float i) { OnMeteorImpact?.Invoke(i); }
        public static void RaiseMeteorZoneChanged(bool inside) { OnMeteorZoneChanged?.Invoke(inside); }
        public static void RaiseSeismicStormChanged(bool on) { OnSeismicStormChanged?.Invoke(on); }
        public static void RaiseCriticalAlert(AlertType t) { OnCriticalAlert?.Invoke(t); }
        public static void RaiseShadowChanged(bool inShadow) { OnShadowChanged?.Invoke(inShadow); }
        public static void RaiseSampleCollected(int c, int t) { OnSampleCollected?.Invoke(c, t); }
        public static void RaiseTargetScanned(IScannable s) { OnTargetScanned?.Invoke(s); }
        public static void RaiseSessionStateChanged(SessionState s) { OnSessionStateChanged?.Invoke(s); }
        public static void RaisePauseChanged(bool p) { OnPauseChanged?.Invoke(p); }
        public static void RaiseHapticPlayed(HapticEvent e) { OnHapticPlayed?.Invoke(e); }
        public static void RaiseGearChanged(DriveGear g) { OnGearChanged?.Invoke(g); }
        public static void RaiseUiClick() { OnUiClick?.Invoke(); }

        // Защита от «залипших» подписчиков при отключённой перезагрузке домена (Enter Play Mode Options).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            OnCollisionImpact = null; OnDrillTick = null; OnBoosterStateChanged = null; OnDamageDirection = null;
            OnLanding = null; OnSonarPulse = null; OnGeyserEruption = null; OnMeteorImpact = null;
            OnMeteorZoneChanged = null; OnSeismicStormChanged = null; OnCriticalAlert = null;
            OnShadowChanged = null; OnSampleCollected = null; OnTargetScanned = null;
            OnSessionStateChanged = null; OnPauseChanged = null; OnHapticPlayed = null; OnGearChanged = null; OnUiClick = null;
            AnomalyRegistry.Clear();
            LunarHazardZone.ClearAll();
        }
    }

    /// <summary>Пользовательские настройки (PlayerPrefs). Доступны из UI главного меню в билде.</summary>
    public static class GameSettings
    {
        public const string KeyIp = "Futurift.Ip";
        public const string KeyPort = "Futurift.Port";
        public const string KeyVolume = "Artemis.Volume";
        public const string KeyHaptics = "Artemis.HapticIntensity";
        public const string KeyMotion = "Artemis.MotionIntensity";

        public const string DefaultIp = "127.0.0.1";
        public const int DefaultPort = 6065;

        public static event Action OnChanged;

        public static string FuturiftIp
        {
            get => PlayerPrefs.GetString(KeyIp, DefaultIp);
            set { PlayerPrefs.SetString(KeyIp, value); PlayerPrefs.Save(); OnChanged?.Invoke(); }
        }

        public static int FuturiftPort
        {
            get => PlayerPrefs.GetInt(KeyPort, DefaultPort);
            set { PlayerPrefs.SetInt(KeyPort, value); PlayerPrefs.Save(); OnChanged?.Invoke(); }
        }

        public static float MasterVolume
        {
            get => PlayerPrefs.GetFloat(KeyVolume, 0.8f);
            set { PlayerPrefs.SetFloat(KeyVolume, Mathf.Clamp01(value)); OnChanged?.Invoke(); }
        }

        public static float HapticIntensity
        {
            get => PlayerPrefs.GetFloat(KeyHaptics, 0.8f);
            set { PlayerPrefs.SetFloat(KeyHaptics, Mathf.Clamp01(value)); OnChanged?.Invoke(); }
        }

        public static float MotionIntensity
        {
            get => PlayerPrefs.GetFloat(KeyMotion, 1f);
            set { PlayerPrefs.SetFloat(KeyMotion, Mathf.Clamp(value, 0f, 1f)); OnChanged?.Invoke(); }
        }

        public static void Save() { PlayerPrefs.Save(); }

        /// <summary>Лунная гравитация. Вызывается при старте проекта.</summary>
        public static readonly Vector3 LunarGravity = new Vector3(0f, -1.62f, 0f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ApplyLunarGravity()
        {
            Physics.gravity = LunarGravity;
        }
    }

    /// <summary>
    /// Кадр телеметрии. Значимый тип (struct) — передаётся без аллокаций в куче.
    /// Pitch/Roll — градусы (Pitch &gt; 0: нос вверх), Surge/Sway/Heave — ускорения в м/с² в осях корпуса,
    /// Vibration — нормированная «шероховатость» 0..1.
    /// </summary>
    public readonly struct TelemetryFrame
    {
        public readonly float Pitch;
        public readonly float Roll;
        public readonly float Surge;
        public readonly float Sway;
        public readonly float Heave;
        public readonly float Vibration;

        public TelemetryFrame(float pitch, float roll, float surge, float sway, float heave, float vibration)
        {
            Pitch = pitch;
            Roll = roll;
            Surge = surge;
            Sway = sway;
            Heave = heave;
            Vibration = vibration;
        }

        public static readonly TelemetryFrame Zero = new TelemetryFrame(0f, 0f, 0f, 0f, 0f, 0f);

        public static TelemetryFrame Lerp(TelemetryFrame a, TelemetryFrame b, float t)
        {
            return new TelemetryFrame(
                Mathf.Lerp(a.Pitch, b.Pitch, t), Mathf.Lerp(a.Roll, b.Roll, t),
                Mathf.Lerp(a.Surge, b.Surge, t), Mathf.Lerp(a.Sway, b.Sway, t),
                Mathf.Lerp(a.Heave, b.Heave, t), Mathf.Lerp(a.Vibration, b.Vibration, t));
        }

        public static TelemetryFrame operator *(TelemetryFrame f, float k)
        {
            return new TelemetryFrame(f.Pitch * k, f.Roll * k, f.Surge * k, f.Sway * k, f.Heave * k, f.Vibration * k);
        }

        public static TelemetryFrame operator +(TelemetryFrame a, TelemetryFrame b)
        {
            return new TelemetryFrame(a.Pitch + b.Pitch, a.Roll + b.Roll, a.Surge + b.Surge,
                a.Sway + b.Sway, a.Heave + b.Heave, a.Vibration + b.Vibration);
        }

        public override string ToString()
        {
            return $"P{Pitch:0.0} R{Roll:0.0} Su{Surge:0.0} Sw{Sway:0.0} H{Heave:0.0} V{Vibration:0.00}";
        }
    }

    /// <summary>Поставщик телеметрии движения транспортного средства (физика ровера).</summary>
    public interface ITelemetryProvider
    {
        /// <summary>Последний рассчитанный кадр телеметрии.</summary>
        TelemetryFrame Current { get; }
        float SpeedMetersPerSecond { get; }
        bool IsGrounded { get; }
        /// <summary>Вызывается на каждом FixedUpdate после обновления кадра.</summary>
        event Action<TelemetryFrame> OnFrameUpdated;
    }

    /// <summary>Подвижная платформа (капсула Futurift V2).</summary>
    public interface IMotionPlatform
    {
        bool IsRunning { get; }
        bool IsParked { get; }
        string Endpoint { get; }
        string ConnectionStatus { get; }
        /// <summary>Фактические углы, отправляемые на платформу (после Clamp).</summary>
        float OutputPitch { get; }
        float OutputRoll { get; }
        void Reconnect(string ip, int port);
        void RunCalibrationTest();
        /// <summary>true — платформа отрабатывает игровое движение; false — плавная парковка в (0, 0).</summary>
        void SetMotionActive(bool active);
    }

    /// <summary>Тактильная обратная связь (жилет/шлем bHaptics).</summary>
    public interface IHapticFeedback
    {
        bool IsAvailable { get; }
        HapticEvent LastEvent { get; }
        void Trigger(HapticEvent hapticEvent, float intensity = 1f);
        void StopAll();
    }

    /// <summary>Объект, который можно обнаружить сейсмическим сонаром.</summary>
    public interface IScannable
    {
        AnomalyDataSO Data { get; }
        Vector3 WorldPosition { get; }
        /// <summary>Обнаружен сонаром (виден на радаре точно, можно бурить).</summary>
        bool IsDetected { get; }
        /// <summary>Объект исчерпан (керн собран) и не должен отображаться на радаре.</summary>
        bool IsDepleted { get; }
        bool CanBeDrilled { get; }
        float DrillProgress { get; }
        void OnScanned(float strength01);
        /// <summary>Добавляет прогресс бурения. Возвращает true, когда бурение завершено.</summary>
        bool ApplyDrill(float amount01);
    }

    /// <summary>Методы расширения для математики движения и сглаживания.</summary>
    public static class MathExtensions
    {
        /// <summary>Нормализует угол из [0..360] в [-180..180].</summary>
        public static float NormalizeAngle(this float angle)
        {
            angle %= 360f;
            if (angle > 180f) angle -= 360f;
            else if (angle < -180f) angle += 360f;
            return angle;
        }

        /// <summary>Нормализует все компоненты углов Эйлера из [0..360] в [-180..180].</summary>
        public static Vector3 NormalizeEuler(this Vector3 euler)
        {
            return new Vector3(euler.x.NormalizeAngle(), euler.y.NormalizeAngle(), euler.z.NormalizeAngle());
        }

        /// <summary>
        /// Кадро-независимое экспоненциальное сглаживание (демпфирующий интерполятор).
        /// lambda — скорость сходимости (1/с): чем больше, тем быстрее значение догоняет цель.
        /// </summary>
        public static float Damp(this float current, float target, float lambda, float deltaTime)
        {
            return Mathf.Lerp(current, target, 1f - Mathf.Exp(-lambda * deltaTime));
        }

        public static Vector3 Damp(this Vector3 current, Vector3 target, float lambda, float deltaTime)
        {
            return Vector3.Lerp(current, target, 1f - Mathf.Exp(-lambda * deltaTime));
        }

        /// <summary>Ограничивает скорость изменения значения (слью-рейт), градусы/сек.</summary>
        public static float MoveTowardsRate(this float current, float target, float maxRatePerSecond, float deltaTime)
        {
            return Mathf.MoveTowards(current, target, maxRatePerSecond * deltaTime);
        }

        /// <summary>Тангаж (нос вверх = «+») и крен (в осях Unity euler.z) в градусах [-180..180].</summary>
        public static void GetPitchRoll(this Quaternion rotation, out float pitch, out float roll)
        {
            Vector3 e = rotation.eulerAngles;
            pitch = -e.x.NormalizeAngle();
            roll = e.z.NormalizeAngle();
        }

        public static float Remap01(this float value, float from, float to)
        {
            if (Mathf.Approximately(from, to)) return 0f;
            return Mathf.Clamp01((value - from) / (to - from));
        }

        /// <summary>Плоское (XZ) расстояние между точками — без квадратного корня при sqr=true.</summary>
        public static float FlatDistanceSqr(this Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return dx * dx + dz * dz;
        }

        public static float Clamp(this float value, float min, float max)
        {
            return value < min ? min : (value > max ? max : value);
        }
    }

    /// <summary>Реестр обнаруживаемых объектов (для радара, сонара, бура, аудио). Без аллокаций при обходе.</summary>
    public static class AnomalyRegistry
    {
        private static readonly List<IScannable> Items = new List<IScannable>(64);

        public static int Count => Items.Count;
        public static IScannable Get(int index) { return Items[index]; }

        public static void Register(IScannable s)
        {
            if (s != null && !Items.Contains(s)) Items.Add(s);
        }

        public static void Unregister(IScannable s) { Items.Remove(s); }
        public static void Clear() { Items.Clear(); }
    }
}
