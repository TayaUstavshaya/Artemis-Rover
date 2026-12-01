using System.Collections.Generic;
using UnityEngine;

namespace ArtemisRover
{
    /// <summary>
    /// Зона микрометеоритного дождя: при въезде ровера включает напряжённый саундтрек,
    /// частицы падающих микрометеоритов и периодические удары (шлем + верх жилета).
    /// </summary>
    public class MeteorZone : MonoBehaviour, IScannable
    {
        private static readonly List<MeteorZone> Zones = new List<MeteorZone>(8);

        public AnomalyDataSO data;
        public MissionConfigSO config;
        public RoverController rover;
        public ParticleSystem meteorParticles;

        public AnomalyDataSO Data => data;
        public Vector3 WorldPosition => transform.position;
        public bool IsDetected { get; private set; }
        public bool IsDepleted => false;
        public bool CanBeDrilled => false;
        public float DrillProgress => 0f;
        public bool RoverInside { get; private set; }

        private float _meteorTimer;

        public static void ClearAll() { Zones.Clear(); }

        private void OnEnable()
        {
            if (!Zones.Contains(this)) Zones.Add(this);
            AnomalyRegistry.Register(this);
            ResetZone();
        }

        private void OnDisable()
        {
            Zones.Remove(this);
            AnomalyRegistry.Unregister(this);
            if (RoverInside)
            {
                RoverInside = false;
                UpdateGlobalZoneFlag();
            }
        }

        public void ResetZone()
        {
            if (RoverInside)
            {
                RoverInside = false;
                UpdateGlobalZoneFlag();
            }
            IsDetected = data != null && data.visibleOnRadarBeforeScan;
            _meteorTimer = 1.0f;
            if (meteorParticles != null) meteorParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        public void OnScanned(float strength01) { IsDetected = true; }
        public bool ApplyDrill(float amount01) { return false; }

        private void Update()
        {
            if (rover == null || data == null) return;

            float r = data.zoneRadius;
            bool inside = rover.ControlEnabled && rover.transform.position.FlatDistanceSqr(transform.position) <= r * r;

            if (inside != RoverInside)
            {
                RoverInside = inside;
                UpdateGlobalZoneFlag();
                if (meteorParticles != null)
                {
                    if (inside) meteorParticles.Play();
                    else meteorParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
            }

            if (!RoverInside) return;

            if (meteorParticles != null)
                meteorParticles.transform.position = rover.transform.position + Vector3.up * 18f;

            _meteorTimer -= Time.deltaTime;
            if (_meteorTimer <= 0f)
            {
                Vector2 range = config != null ? config.meteorIntervalRange : new Vector2(0.5f, 1.3f);
                _meteorTimer = Random.Range(range.x, range.y);
                float intensity = Random.Range(0.55f, 1f);
                RoverEvents.RaiseMeteorImpact(intensity);
            }
        }

        private static void UpdateGlobalZoneFlag()
        {
            bool any = false;
            for (int i = 0; i < Zones.Count; i++)
            {
                if (Zones[i].RoverInside) { any = true; break; }
            }
            RoverEvents.RaiseMeteorZoneChanged(any);
        }

        private void OnDrawGizmos()
        {
            if (data == null) return;
            Gizmos.color = new Color(1f, 0.4f, 0.1f, 0.5f);
            Gizmos.DrawWireSphere(transform.position, data.zoneRadius);
        }
    }
}
