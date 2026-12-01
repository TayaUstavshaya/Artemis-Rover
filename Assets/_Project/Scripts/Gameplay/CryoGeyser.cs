using UnityEngine;

namespace ArtemisRover
{
    /// <summary>
    /// Крио-гейзер: периодически предупреждает паром, затем выбрасывает столб льда,
    /// подбрасывает ровер при попадании в радиус и генерирует событие OnGeyserEruption.
    /// </summary>
    public class CryoGeyser : MonoBehaviour, IScannable
    {
        public AnomalyDataSO data;
        public RoverController rover;
        public ParticleSystem warningSteam;
        public ParticleSystem eruptionPlume;
        public Light ventLight;

        public AnomalyDataSO Data => data;
        public Vector3 WorldPosition => transform.position;
        public bool IsDetected { get; private set; }
        public bool IsDepleted => false;
        public bool CanBeDrilled => false;
        public float DrillProgress => 0f;

        private enum Phase { Idle, Warning, Erupting }
        private Phase _phase;
        private float _timer;
        private bool _kickedThisCycle;

        private void OnEnable()
        {
            AnomalyRegistry.Register(this);
            ResetAnomaly(Random.Range(1f, 7f));
        }

        private void OnDisable()
        {
            AnomalyRegistry.Unregister(this);
        }

        public void ResetAnomaly(float initialDelay = -1f)
        {
            _phase = Phase.Idle;
            float interval = data != null ? data.eruptionInterval : 11f;
            _timer = initialDelay >= 0f ? initialDelay : Random.Range(2f, interval);
            _kickedThisCycle = false;
            IsDetected = data != null && data.visibleOnRadarBeforeScan;
            SetEffects(false, false);
        }

        public void OnScanned(float strength01) { IsDetected = true; }
        public bool ApplyDrill(float amount01) { return false; }

        private void Update()
        {
            if (data == null) return;
            _timer -= Time.deltaTime;

            switch (_phase)
            {
                case Phase.Idle:
                    if (_timer <= 0f)
                    {
                        _phase = Phase.Warning;
                        _timer = data.warningTime;
                        SetEffects(true, false);
                    }
                    break;

                case Phase.Warning:
                    if (_timer <= 0f)
                    {
                        _phase = Phase.Erupting;
                        _timer = data.eruptionDuration;
                        _kickedThisCycle = false;
                        SetEffects(false, true);
                    }
                    break;

                case Phase.Erupting:
                    CheckHazard();
                    if (_timer <= 0f)
                    {
                        _phase = Phase.Idle;
                        _timer = data.eruptionInterval;
                        SetEffects(false, false);
                    }
                    break;
            }
        }

        private void CheckHazard()
        {
            if (_kickedThisCycle || rover == null || data == null) return;
            float r = data.hazardRadius;
            float d2 = rover.transform.position.FlatDistanceSqr(transform.position);
            if (d2 > r * r) return;

            _kickedThisCycle = true;
            float dist01 = 1f - Mathf.Clamp01(Mathf.Sqrt(d2) / Mathf.Max(0.5f, r));
            float intensity = Mathf.Lerp(0.45f, 1f, dist01);

            Vector3 away = rover.transform.position - transform.position;
            away.y = 0f;
            away = away.sqrMagnitude > 0.01f ? away.normalized : rover.transform.forward;

            Vector3 impulse = (Vector3.up * 0.85f + away * 0.45f) * (data.launchImpulse * intensity);
            rover.AddImpulse(impulse);
            RoverEvents.RaiseGeyserEruption(intensity);
        }

        private void SetEffects(bool warning, bool erupting)
        {
            if (warningSteam != null)
            {
                if (warning && !warningSteam.isPlaying) warningSteam.Play();
                else if (!warning && warningSteam.isPlaying) warningSteam.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
            if (eruptionPlume != null)
            {
                if (erupting && !eruptionPlume.isPlaying) eruptionPlume.Play();
                else if (!erupting && eruptionPlume.isPlaying) eruptionPlume.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
            if (ventLight != null)
            {
                ventLight.enabled = warning || erupting;
                ventLight.color = erupting ? new Color(0.45f, 0.85f, 1f) : new Color(0.75f, 0.9f, 1f);
                ventLight.intensity = erupting ? 6f : 2.2f;
            }
        }
    }
}
