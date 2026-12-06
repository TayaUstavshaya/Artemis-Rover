using UnityEngine;

namespace ArtemisRover
{
    /// <summary>
    /// Бортовые системы ровера: энергия (солнечная подзарядка/тень, перегрев, фары, оповещения)
    /// и инструменты (сейсмический сонар X/E и плазменный бур B/Space).
    /// </summary>
    public class RoverSystems : MonoBehaviour
    {
        [Header("Ссылки")]
        public MissionConfigSO config;
        public RoverInput input;
        public RoverController rover;
        public Light sun;
        public Light[] headlights;
        public LayerMask occlusionMask = ~0;

        [Header("Бур")]
        public Transform drillTip;
        public Transform drillBit;
        public LineRenderer drillBeam;
        public ParticleSystem drillSparks;
        public float drillSpinSpeed = 900f;

        [Header("Сонар")]
        public LineRenderer sonarRing;

        // ---- Энергосистема и состояние ----
        public float Health01 { get; private set; } = 1f;
        public bool IsDestroyed => Health01 <= 0.001f;
        public float Battery01 { get; private set; } = 1f;
        public float Heat01 { get; private set; }
        public bool InShadow { get; private set; }
        public bool HeadlightsOn { get; private set; }
        public bool Overheated { get; private set; }
        public bool IsActive { get; set; }
        /// <summary>true — приводы в режиме аварийного хода (батарея на нуле).</summary>
        public bool LimpMode => Battery01 <= 0.001f;
        public float PowerFactor => LimpMode ? (config != null ? config.limpModePower : 0.25f) : 1f;
        public bool BoostAllowed => !Overheated && Battery01 > 0.04f;
        public AlertType CurrentAlert { get; private set; }

        // ---- Инструменты ----
        public bool ToolsEnabled { get; set; }
        public bool DrillActive { get; private set; }
        public float DrillProgress { get; private set; }
        public bool HasDrillTarget { get; private set; }
        public float SonarCooldown01 => config != null && config.sonarCooldown > 0f ? Mathf.Clamp01(_cooldown / config.sonarCooldown) : 0f;
        public bool SonarActive => _sonarActive;
        public IScannable CurrentDrillTarget { get; private set; }

        private float _shadowCheckTimer;
        private float _alertTimer;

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

        private void Start()
        {
            ApplyHeadlights(false);
        }

        private void OnEnable()
        {
            if (input != null) input.OnScanPressed += HandleScan;
            RoverEvents.OnMeteorImpact += HandleMeteorImpact;
            RoverEvents.OnGeyserEruption += HandleGeyserEruption;
            RoverEvents.OnCollisionImpact += HandleCollisionImpact;
        }

        private void OnDisable()
        {
            if (input != null) input.OnScanPressed -= HandleScan;
            RoverEvents.OnMeteorImpact -= HandleMeteorImpact;
            RoverEvents.OnGeyserEruption -= HandleGeyserEruption;
            RoverEvents.OnCollisionImpact -= HandleCollisionImpact;
        }

        public void ResetSystems()
        {
            Health01 = 1f;
            Battery01 = 1f;
            Heat01 = 0f;
            Overheated = false;
            CurrentAlert = AlertType.None;
            _alertTimer = 0f;
            _shadowCheckTimer = 0f;
            SetShadow(false);

            _cooldown = 0f;
            _sonarActive = false;
            DrillActive = false;
            DrillProgress = 0f;
            if (sonarRing != null) sonarRing.enabled = false;
            if (drillBeam != null) drillBeam.enabled = false;
        }

        private void HandleScan()
        {
            if (!ToolsEnabled || config == null || _cooldown > 0f || rover == null) return;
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
            if (dt <= 0f) return;

            if (_cooldown > 0f) _cooldown -= dt;
            UpdateSonar(dt);
            UpdateDrill(dt);

            if (rover == null) return;

            _shadowCheckTimer -= dt;
            if (_shadowCheckTimer <= 0f)
            {
                _shadowCheckTimer = 0.25f;
                UpdateShadow();
            }

            if (!IsActive)
            {
                ApplyHeadlights(InShadow);
                return;
            }

            // --- батарея ---
            float drain = config.batteryDrainIdle + config.batteryDrainDrive * rover.ThrottleLevel;
            if (rover.BoostActive) drain += config.batteryDrainBoost;
            if (DrillActive) drain += config.batteryDrainDrill;
            if (HeadlightsOn) drain += config.batteryDrainLights;
            if (InShadow) drain *= config.shadowDrainMultiplier;

            float charge = InShadow ? 0f : config.solarCharge;
            Battery01 = Mathf.Clamp01(Battery01 + (charge - drain) * dt);

            // --- перегрев ---
            float heatDelta = -config.heatCooling;
            if (rover.BoostActive) heatDelta += config.heatPerBoost + config.heatCooling;
            if (DrillActive) heatDelta += config.heatPerDrill + config.heatCooling * 0.5f;
            Heat01 = Mathf.Clamp01(Heat01 + heatDelta * dt);
            if (!Overheated && Heat01 >= config.overheatThreshold) Overheated = true;
            else if (Overheated && Heat01 <= config.boostRecoverThreshold) Overheated = false;

            ApplyHeadlights(InShadow);
            UpdateAlerts(dt);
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
                        && Battery01 > 0.01f && !Overheated;

            if (want)
            {
                if (!DrillActive) { DrillActive = true; _drillTickTimer = 0f; }
                float amount = dt / Mathf.Max(0.5f, best.Data != null ? best.Data.drillSeconds : 4f) * PowerFactor;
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

        private void HandleMeteorImpact(float intensity)
        {
            if (!IsActive || IsDestroyed) return;
            float dmg = (config != null ? config.meteorDamage : 0.022f) * Mathf.Clamp(intensity, 0.4f, 1.2f);
            ApplyDamage(dmg);
        }

        private void HandleGeyserEruption(float intensity)
        {
            if (!IsActive || IsDestroyed) return;
            float dmg = (config != null ? config.geyserDamage : 0.09f) * Mathf.Clamp(intensity, 0.5f, 1.2f);
            ApplyDamage(dmg);
        }

        private void HandleCollisionImpact(CollisionImpactData data)
        {
            if (!IsActive || IsDestroyed || data.Intensity <= 0.35f) return;
            float dmg = (data.Intensity - 0.35f) * (config != null ? config.collisionDamage : 0.12f);
            ApplyDamage(dmg);
        }

        public void ApplyDamage(float amount01)
        {
            Health01 = Mathf.Clamp01(Health01 - Mathf.Max(0f, amount01));
        }

        private void UpdateAlerts(float dt)
        {
            AlertType now = AlertType.None;
            if (Battery01 <= config.criticalBattery) now = AlertType.BatteryCritical;
            if (Heat01 >= config.overheatThreshold) now = AlertType.Overheat;
            if (Health01 <= config.criticalHealth) now = AlertType.HullCritical;

            if (now != CurrentAlert)
            {
                CurrentAlert = now;
                _alertTimer = 0f;
            }

            if (CurrentAlert == AlertType.None) return;
            _alertTimer -= dt;
            if (_alertTimer <= 0f)
            {
                _alertTimer = config.alertInterval;
                RoverEvents.RaiseCriticalAlert(CurrentAlert);
            }
        }

        private void UpdateShadow()
        {
            Vector3 p = rover.transform.position;
            bool shadow = LunarHazardZone.IsInAnyShadow(p);
            if (!shadow && sun != null)
            {
                Vector3 toSun = -sun.transform.forward;
                // Рельеф (кратер) физически закрывает солнце.
                if (Physics.Raycast(p + Vector3.up * 1.8f, toSun, 400f, occlusionMask, QueryTriggerInteraction.Ignore))
                    shadow = true;
            }
            SetShadow(shadow);
        }

        private void SetShadow(bool shadow)
        {
            if (InShadow == shadow) return;
            InShadow = shadow;
            RoverEvents.RaiseShadowChanged(shadow);
        }

        private void ApplyHeadlights(bool on)
        {
            if (HeadlightsOn == on && headlights != null && headlights.Length > 0 && headlights[0] != null
                && headlights[0].enabled == on) return;
            HeadlightsOn = on;
            if (headlights == null) return;
            for (int i = 0; i < headlights.Length; i++)
                if (headlights[i] != null) headlights[i].enabled = on;
        }

        public void AddEnergy(float amount) { Battery01 = Mathf.Clamp01(Battery01 + amount); }
    }
}
