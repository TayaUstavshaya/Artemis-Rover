using UnityEngine;

namespace ArtemisRover
{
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
}
