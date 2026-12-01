using UnityEngine;

namespace ArtemisRover
{
    /// <summary>
    /// Энергосистема ровера: батарея (солнечная подзарядка, тень), перегрев, фары, критические оповещения.
    /// </summary>
    public class RoverStatus : MonoBehaviour
    {
        public MissionConfigSO config;
        public RoverController rover;
        public Light sun;
        public Light[] headlights;
        public LayerMask occlusionMask = ~0;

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
        public bool DrillActive { get; set; }
        public AlertType CurrentAlert { get; private set; }

        private float _shadowCheckTimer;
        private float _alertTimer;
        private bool _shadowForced;

        private void Start()
        {
            ApplyHeadlights(false);
        }

        public void ResetStatus()
        {
            Battery01 = 1f;
            Heat01 = 0f;
            Overheated = false;
            CurrentAlert = AlertType.None;
            _alertTimer = 0f;
            _shadowCheckTimer = 0f;
            SetShadow(false);
        }

        private void Update()
        {
            if (config == null || rover == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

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

        private void UpdateAlerts(float dt)
        {
            AlertType now = AlertType.None;
            if (Battery01 <= config.criticalBattery) now = AlertType.BatteryCritical;
            if (Heat01 >= config.overheatThreshold) now = AlertType.Overheat;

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
            bool shadow = ShadowZone.IsInAnyZone(p);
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
