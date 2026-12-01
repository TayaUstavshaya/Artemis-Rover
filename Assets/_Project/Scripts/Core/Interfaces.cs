using System;
using UnityEngine;

namespace ArtemisRover
{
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
}
