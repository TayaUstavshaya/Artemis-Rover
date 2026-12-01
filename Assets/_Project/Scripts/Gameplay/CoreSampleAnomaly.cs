using UnityEngine;

namespace ArtemisRover
{
    /// <summary>
    /// Месторождение лунного керна (IScannable). Можно обнаружить сонаром (изначально видно слабо,
    /// после сканирования светится ярко) и пробурить плазменным буром.
    /// </summary>
    public class CoreSampleAnomaly : MonoBehaviour, IScannable
    {
        public AnomalyDataSO data;
        public Transform crystalVisual;
        public Light beaconLight;
        public ParticleSystem collectBurst;

        public AnomalyDataSO Data => data;
        public Vector3 WorldPosition => transform.position;
        public bool IsDetected { get; private set; }
        public bool IsDepleted { get; private set; }
        public bool CanBeDrilled => !IsDepleted;
        public float DrillProgress { get; private set; }

        private ExpeditionSessionManager _session;
        private Vector3 _crystalBaseLocalPos;
        private float _bobPhase;

        private void Awake()
        {
            if (crystalVisual != null)
                _crystalBaseLocalPos = crystalVisual.localPosition;
            _bobPhase = Random.Range(0f, Mathf.PI * 2f);
        }

        private void OnEnable()
        {
            AnomalyRegistry.Register(this);
        }

        private void OnDisable()
        {
            AnomalyRegistry.Unregister(this);
        }

        public void BindSession(ExpeditionSessionManager session)
        {
            _session = session;
        }

        public void ResetAnomaly()
        {
            IsDetected = false;
            IsDepleted = false;
            DrillProgress = 0f;
            if (crystalVisual != null) crystalVisual.gameObject.SetActive(true);
            if (beaconLight != null)
            {
                beaconLight.enabled = true;
                beaconLight.color = new Color(0.2f, 0.85f, 0.55f);
                beaconLight.intensity = 1.8f;
            }
        }

        private void Update()
        {
            if (IsDepleted || crystalVisual == null) return;
            _bobPhase += Time.deltaTime * 1.8f;
            crystalVisual.Rotate(0f, 38f * Time.deltaTime, 0f, Space.Self);
            Vector3 p = _crystalBaseLocalPos;
            p.y += Mathf.Sin(_bobPhase) * 0.08f;
            crystalVisual.localPosition = p;
        }

        public void OnScanned(float strength01)
        {
            if (IsDepleted) return;
            IsDetected = true;
            if (beaconLight != null)
            {
                beaconLight.enabled = true;
                beaconLight.color = new Color(0.15f, 1f, 0.9f);
                beaconLight.intensity = 4.5f;
            }
        }

        public bool ApplyDrill(float amount01)
        {
            if (IsDepleted) return false;
            DrillProgress = Mathf.Clamp01(DrillProgress + amount01);
            if (DrillProgress < 1f) return false;

            IsDepleted = true;
            DrillProgress = 1f;
            if (crystalVisual != null) crystalVisual.gameObject.SetActive(false);
            if (beaconLight != null) beaconLight.enabled = false;
            if (collectBurst != null) collectBurst.Play();

            if (_session != null) _session.NotifySampleCollected(this);
            return true;
        }
    }
}
