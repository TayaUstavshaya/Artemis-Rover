using UnityEngine;

namespace ArtemisRover
{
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
}
