using UnityEngine;

namespace ArtemisRover
{
    /// <summary>Профиль движения капсулы Futurift V2: все коэффициенты смешивания и аппаратные лимиты.</summary>
    [CreateAssetMenu(fileName = "MotionProfile", menuName = "Artemis Rover/Motion Profile", order = 0)]
    public class MotionProfileSO : ScriptableObject
    {
        [Header("Жёсткие аппаратные лимиты Futurift V2 (градусы)")]
        public float pitchMin = -15f;
        public float pitchMax = 21f;
        public float rollMin = -18f;
        public float rollMax = 18f;

        [Header("1. Рельеф поверхности")]
        [Tooltip("Доля тангажа/крена ровера, передаваемая на капсулу (запас хода под ускорения)")]
        public float terrainFactor = 0.6f;

        [Header("2. Продольное ускорение (Surge -> Pitch)")]
        [Tooltip("Максимальный наклон назад при разгоне/бустере, °")]
        public float surgeBackMaxDeg = 10f;
        [Tooltip("Максимальное «клевание носом» при торможении, °")]
        public float brakeForwardMaxDeg = 8f;
        [Tooltip("Продольное ускорение (м/с²), при котором достигается максимум")]
        public float surgeForMax = 5f;

        [Header("3. Центробежная сила (Sway -> Roll)")]
        public float swayRollMaxDeg = 11f;
        public float swayForMax = 5f;

        [Header("4. Неровности и вибрация")]
        public float vibrationPitchAmp = 1.6f;
        public float vibrationRollAmp = 2.0f;
        [Tooltip("Частота микро-осцилляции, Гц (меньше половины частоты отправки на платформу)")]
        public float vibrationFrequency = 3.4f;
        public float drillVibration = 0.55f;
        public float stormVibration = 1.0f;
        public float boosterVibration = 0.35f;

        [Header("5. Импульсы (удары, приземления, гейзеры)")]
        public float collisionKickDeg = 7f;
        public float landingKickDeg = 9f;
        public float geyserKickDeg = 12f;
        public float meteorKickDeg = 3.5f;
        public float impulseStiffness = 55f;
        public float impulseDamping = 6.5f;

        [Header("Сглаживание и безопасность")]
        [Tooltip("Скорость экспоненциального сглаживания (1/с)")]
        public float smoothing = 7f;
        [Tooltip("Максимальная угловая скорость платформы, °/с")]
        public float maxSlewRate = 38f;
        [Tooltip("Скорость плавной парковки в (0,0), °/с")]
        public float parkRate = 14f;
        [Tooltip("Интервал отправки пакетов на капсулу, мс")]
        public double sendIntervalMs = 50.0;
    }
}
