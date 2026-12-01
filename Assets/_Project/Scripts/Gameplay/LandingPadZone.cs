using UnityEngine;

namespace ArtemisRover
{
    /// <summary>Зона эвакуации у посадочного модуля: активирует маяк при сборе всех образцов и запускает подъёмную ступень в финалe.</summary>
    public class LandingPadZone : MonoBehaviour
    {
        public MissionConfigSO config;
        public RoverController rover;
        public ExpeditionSessionManager session;
        public Light beaconLight;
        public GameObject extractionBeam;

        [Header("Финальный старт (катсцена)")]
        public Transform launchRocketVisual;
        public ParticleSystem launchExhaust;
        public Light launchLight;

        private bool _extractionActive;
        private bool _launching;
        private float _launchTime;
        private Vector3 _rocketInitialLocalPos;
        private bool _cachedInitialPos;

        private void Awake()
        {
            if (launchRocketVisual != null)
            {
                _rocketInitialLocalPos = launchRocketVisual.localPosition;
                _cachedInitialPos = true;
            }
        }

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

        public void StartLaunchSequence(bool victory)
        {
            if (extractionBeam != null) extractionBeam.SetActive(false);
            _extractionActive = false;
            _launching = true;
            _launchTime = 0f;

            if (launchRocketVisual != null && !_cachedInitialPos)
            {
                _rocketInitialLocalPos = launchRocketVisual.localPosition;
                _cachedInitialPos = true;
            }

            if (launchExhaust != null)
                launchExhaust.Play();

            if (launchLight != null)
            {
                launchLight.enabled = true;
                launchLight.color = victory ? new Color(1f, 0.72f, 0.3f) : new Color(1f, 0.35f, 0.15f);
                launchLight.intensity = 12f;
            }
        }

        public void ResetPad()
        {
            _launching = false;
            _launchTime = 0f;
            SetExtractionActive(false);

            if (launchRocketVisual != null && _cachedInitialPos)
                launchRocketVisual.localPosition = _rocketInitialLocalPos;

            if (launchExhaust != null)
                launchExhaust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            if (launchLight != null)
                launchLight.enabled = false;
        }

        private void Update()
        {
            if (_launching)
            {
                _launchTime += Time.unscaledDeltaTime;
                if (launchRocketVisual != null)
                {
                    float lift = Mathf.Min(120f, 0.85f * _launchTime * _launchTime + 1.2f * _launchTime);
                    launchRocketVisual.localPosition = _rocketInitialLocalPos + Vector3.up * lift;
                }
                if (_launchTime > 8f && launchExhaust != null && launchExhaust.isPlaying)
                {
                    launchExhaust.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
                if (launchLight != null)
                    launchLight.intensity = 10f + Mathf.Sin(_launchTime * 28f) * 3f;
                return;
            }

            if (!_extractionActive || rover == null || session == null || config == null) return;

            if (beaconLight != null)
                beaconLight.intensity = 5f + Mathf.Sin(Time.time * 5f) * 2.5f;

            float r = config.landerRadius;
            if (rover.transform.position.FlatDistanceSqr(transform.position) <= r * r)
                session.CompleteExtraction();
        }
    }
}
