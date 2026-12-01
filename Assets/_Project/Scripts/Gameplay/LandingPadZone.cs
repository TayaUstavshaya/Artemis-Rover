using UnityEngine;

namespace ArtemisRover
{
    /// <summary>Зона эвакуации у посадочного модуля: активирует маяк при сборе всех образцов.</summary>
    public class LandingPadZone : MonoBehaviour
    {
        public MissionConfigSO config;
        public RoverController rover;
        public ExpeditionSessionManager session;
        public Light beaconLight;
        public GameObject extractionBeam;

        private bool _extractionActive;

        public void SetExtractionActive(bool active)
        {
            _extractionActive = active;
            if (extractionBeam != null) extractionBeam.SetActive(active);
            if (beaconLight != null)
            {
                beaconLight.color = active ? new Color(0.2f, 1f, 0.35f) : new Color(1f, 0.6f, 0.2f);
                beaconLight.intensity = active ? 7f : 2.5f;
            }
        }

        private void Update()
        {
            if (!_extractionActive || rover == null || session == null || config == null) return;

            if (beaconLight != null)
                beaconLight.intensity = 5f + Mathf.Sin(Time.time * 5f) * 2.5f;

            float r = config.landerRadius;
            if (rover.transform.position.FlatDistanceSqr(transform.position) <= r * r)
                session.CompleteExtraction();
        }
    }
}
