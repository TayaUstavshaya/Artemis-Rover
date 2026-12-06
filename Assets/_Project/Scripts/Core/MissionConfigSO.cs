using UnityEngine;

namespace ArtemisRover
{
    /// <summary>Параметры миссии «Artemis Rover».</summary>
    [CreateAssetMenu(fileName = "MissionConfig", menuName = "Artemis Rover/Mission Config", order = 1)]
    public class MissionConfigSO : ScriptableObject
    {
        [Header("Цель")]
        public int sampleCount = 4;
        [Tooltip("Общий лимит времени миссии, с")]
        public float missionTimeLimit = 600f;
        [Tooltip("Лимит финального спринта к посадочному модулю, с")]
        public float extractionTimeLimit = 90f;
        public float landerRadius = 9f;
        [Tooltip("Через сколько секунд после итогов автоматически возвращаемся в главное меню")]
        public float autoReturnSeconds = 25f;

        [Header("Энергия")]
        public float batteryDrainIdle = 0.0015f;      // доля/с
        public float batteryDrainDrive = 0.0045f;     // доля/с при полном газе
        public float batteryDrainBoost = 0.022f;
        public float batteryDrainDrill = 0.012f;
        public float batteryDrainLights = 0.0015f;
        public float solarCharge = 0.012f;            // доля/с на свету
        public float shadowDrainMultiplier = 2.4f;
        public float criticalBattery = 0.15f;
        [Tooltip("Доля мощности при полностью разряженной батарее (режим аварийного хода)")]
        public float limpModePower = 0.22f;

        [Header("Перегрев")]
        public float heatPerBoost = 0.16f;            // в секунду
        public float heatPerDrill = 0.08f;
        public float heatCooling = 0.07f;
        public float overheatThreshold = 0.9f;
        public float boostRecoverThreshold = 0.55f;
        public float alertInterval = 1.6f;

        [Header("Инструменты")]
        public float sonarRange = 55f;
        public float sonarCooldown = 3.5f;
        public float sonarDuration = 1.6f;
        public float drillRange = 7.5f;
        public float drillMaxSpeed = 2.5f;
        public float drillTickInterval = 0.12f;

        [Header("Окружение")]
        public float sunElevation = 28f;
        public float sunAzimuth = 130f;
        public float shadowFadeSpeed = 2.5f;

        [Header("Сейсмический шторм")]
        public Vector2 stormIntervalRange = new Vector2(55f, 85f);
        public float stormWarning = 2.0f;
        public float stormDuration = 9f;

        [Header("Метеориты")]
        public Vector2 meteorIntervalRange = new Vector2(1.0f, 2.0f);
        public float meteorImpactRadius = 20f;

        [Header("Прочность корпуса (HP)")]
        public float meteorDamage = 0.022f;
        public float geyserDamage = 0.09f;
        public float collisionDamage = 0.12f;
        public float criticalHealth = 0.25f;
    }
}
