using UnityEngine;

namespace ArtemisRover
{
    /// <summary>Тип лунной аномалии: образец керна, крио-гейзер, метеоритная зона.</summary>
    [CreateAssetMenu(fileName = "Anomaly", menuName = "Artemis Rover/Anomaly Data", order = 2)]
    public class AnomalyDataSO : ScriptableObject
    {
        public AnomalyType type;
        public string displayName = "Аномалия";
        [TextArea] public string description;
        public Color radarColor = Color.yellow;
        [Tooltip("Размер отметки на радаре, px")]
        public float blipSize = 12f;
        [Tooltip("Показывать на радаре без сканирования")]
        public bool visibleOnRadarBeforeScan = true;

        [Header("Образец керна")]
        [Tooltip("Время бурения до завершения, с")]
        public float drillSeconds = 4.5f;

        [Header("Крио-гейзер")]
        public float hazardRadius = 6f;
        public float eruptionInterval = 11f;
        public float warningTime = 2.2f;
        public float eruptionDuration = 2.5f;
        public float launchImpulse = 2400f;

        [Header("Метеоритная зона")]
        public float zoneRadius = 55f;
    }
}
