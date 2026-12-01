using UnityEngine;

namespace ArtemisRover
{
    /// <summary>Инструменты ровера: сейсмический сонар (X / E) и плазменный бур (B / Space).</summary>
    public class RoverTools : MonoBehaviour
    {
        [Header("Ссылки")]
        public MissionConfigSO config;
        public RoverInput input;
        public RoverController rover;
        public RoverStatus status;

        [Header("Бур")]
        public Transform drillTip;
        public Transform drillBit;
        public LineRenderer drillBeam;
        public ParticleSystem drillSparks;
        public float drillSpinSpeed = 900f;

        [Header("Сонар")]
        public LineRenderer sonarRing;

        public bool ToolsEnabled { get; set; }
        public bool DrillActive { get; private set; }
        public float DrillProgress { get; private set; }
        public bool HasDrillTarget { get; private set; }
        public float SonarCooldown01 => config != null && config.sonarCooldown > 0f ? Mathf.Clamp01(_cooldown / config.sonarCooldown) : 0f;
        public bool SonarActive => _sonarActive;
        public IScannable CurrentDrillTarget { get; private set; }

        private float _cooldown;
        private bool _sonarActive;
        private float _sonarTime;
        private Vector3 _sonarOrigin;
        private float _drillTickTimer;
        private const int RingPoints = 72;

        private void Awake()
        {
            if (sonarRing != null)
            {
                sonarRing.useWorldSpace = false;
                sonarRing.loop = true;
                sonarRing.positionCount = RingPoints;
                for (int i = 0; i < RingPoints; i++)
                {
                    float a = i * Mathf.PI * 2f / RingPoints;
                    sonarRing.SetPosition(i, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)));
                }
                sonarRing.enabled = false;
            }
            if (drillBeam != null) { drillBeam.positionCount = 2; drillBeam.enabled = false; }
        }

        private void OnEnable()
        {
            if (input != null) input.OnScanPressed += HandleScan;
        }

        private void OnDisable()
        {
            if (input != null) input.OnScanPressed -= HandleScan;
        }

        private void HandleScan()
        {
            if (!ToolsEnabled || config == null || _cooldown > 0f) return;
            _cooldown = config.sonarCooldown;
            _sonarActive = true;
            _sonarTime = 0f;
            _sonarOrigin = rover.transform.position;
            if (sonarRing != null) sonarRing.enabled = true;
            RoverEvents.RaiseSonarPulse(config.sonarRange);
        }

        private void Update()
        {
            if (config == null) return;
            float dt = Time.deltaTime;
            if (_cooldown > 0f) _cooldown -= dt;
            UpdateSonar(dt);
            UpdateDrill(dt);
        }

        private void UpdateSonar(float dt)
        {
            if (!_sonarActive) return;
            _sonarTime += dt;
            float t = Mathf.Clamp01(_sonarTime / config.sonarDuration);
            float radius = Mathf.Lerp(1f, config.sonarRange, t);

            if (sonarRing != null)
            {
                Transform rt = sonarRing.transform;
                rt.position = _sonarOrigin + Vector3.up * 0.4f;
                rt.rotation = Quaternion.identity;
                rt.localScale = new Vector3(radius, 1f, radius);
                Color c = sonarRing.startColor; c.a = 1f - t * t;
                sonarRing.startColor = c; sonarRing.endColor = c;
            }

            float r2 = radius * radius;
            for (int i = 0; i < AnomalyRegistry.Count; i++)
            {
                IScannable s = AnomalyRegistry.Get(i);
                if (s == null || s.IsDepleted || s.IsDetected) continue;
                if (s.WorldPosition.FlatDistanceSqr(_sonarOrigin) <= r2)
                {
                    s.OnScanned(1f - t * 0.5f);
                    RoverEvents.RaiseTargetScanned(s);
                }
            }

            if (t >= 1f)
            {
                _sonarActive = false;
                if (sonarRing != null) sonarRing.enabled = false;
            }
        }

        private void UpdateDrill(float dt)
        {
            Vector3 tip = drillTip != null ? drillTip.position : transform.position;
            IScannable best = null;
            float bestD = config.drillRange * config.drillRange;
            for (int i = 0; i < AnomalyRegistry.Count; i++)
            {
                IScannable s = AnomalyRegistry.Get(i);
                if (s == null || s.IsDepleted || !s.IsDetected || !s.CanBeDrilled) continue;
                float d = (s.WorldPosition - tip).sqrMagnitude;
                if (d < bestD) { bestD = d; best = s; }
            }
            CurrentDrillTarget = best;
            bool slowEnough = rover != null && rover.SpeedMetersPerSecond <= config.drillMaxSpeed;
            HasDrillTarget = best != null && slowEnough;

            bool want = ToolsEnabled && input != null && input.DrillHeld && HasDrillTarget
                        && status != null && status.Battery01 > 0.01f && !status.Overheated;

            if (want)
            {
                if (!DrillActive) { DrillActive = true; _drillTickTimer = 0f; }
                float amount = dt / Mathf.Max(0.5f, best.Data != null ? best.Data.drillSeconds : 4f) * status.PowerFactor;
                bool done = best.ApplyDrill(amount);
                DrillProgress = best.DrillProgress;
                _drillTickTimer -= dt;
                if (_drillTickTimer <= 0f)
                {
                    _drillTickTimer = config.drillTickInterval;
                    RoverEvents.RaiseDrillTick(DrillProgress);
                }
                if (done) DrillProgress = 0f;
            }
            else if (DrillActive)
            {
                DrillActive = false;
            }
            else if (!HasDrillTarget)
            {
                DrillProgress = 0f;
            }

            if (status != null) status.DrillActive = DrillActive;
            UpdateDrillVisuals(dt, tip, best);
        }

        private void UpdateDrillVisuals(float dt, Vector3 tip, IScannable target)
        {
            if (drillBit != null && DrillActive)
                drillBit.Rotate(0f, drillSpinSpeed * dt, 0f, Space.Self);

            if (drillBeam != null)
            {
                if (DrillActive && target != null)
                {
                    drillBeam.enabled = true;
                    drillBeam.SetPosition(0, tip);
                    drillBeam.SetPosition(1, target.WorldPosition + Vector3.up * 0.15f);
                }
                else drillBeam.enabled = false;
            }

            if (drillSparks != null)
            {
                var emission = drillSparks.emission;
                emission.enabled = DrillActive;
                if (DrillActive && !drillSparks.isPlaying) drillSparks.Play();
                else if (!DrillActive && drillSparks.isPlaying) drillSparks.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        public void ResetTools()
        {
            _cooldown = 0f;
            _sonarActive = false;
            DrillActive = false;
            DrillProgress = 0f;
            if (sonarRing != null) sonarRing.enabled = false;
            if (drillBeam != null) drillBeam.enabled = false;
        }
    }
}
