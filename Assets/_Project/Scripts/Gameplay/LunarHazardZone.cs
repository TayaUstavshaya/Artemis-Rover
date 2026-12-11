using System.Collections.Generic;
using UnityEngine;

namespace ArtemisRover
{
    public enum HazardZoneKind { ShadowCrater, MeteorShower }

    /// <summary>
    /// Опасная зона на Луне:
    /// - ShadowCrater: зона глубокой тени в кратере (нет солнечной подзарядки, включаются фары).
    /// - MeteorShower: зона микрометеоритного дождя (напряжённый саундтрек, частицы, удары по шлему/жилету и капсуле).
    /// </summary>
    public class LunarHazardZone : MonoBehaviour, IScannable
    {
        private static readonly List<LunarHazardZone> ShadowZones = new List<LunarHazardZone>(16);
        private static readonly List<LunarHazardZone> MeteorZones = new List<LunarHazardZone>(8);

        public HazardZoneKind kind = HazardZoneKind.ShadowCrater;

        [Header("Тень кратера")]
        [Min(1f)] public float radius = 28f;
        [Tooltip("Высота цилиндра зоны над её центром, м")]
        public float height = 12f;

        [Header("Метеоритный дождь")]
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

        public static void ClearAll()
        {
            ShadowZones.Clear();
            MeteorZones.Clear();
        }

        private void OnEnable()
        {
            if (kind == HazardZoneKind.ShadowCrater)
            {
                if (!ShadowZones.Contains(this)) ShadowZones.Add(this);
            }
            else
            {
                if (!MeteorZones.Contains(this)) MeteorZones.Add(this);
                AnomalyRegistry.Register(this);
                ApplyMeteorVisualStyle();
                ResetZone();
            }
        }

        private void OnDisable()
        {
            ShadowZones.Remove(this);
            if (kind == HazardZoneKind.MeteorShower)
            {
                MeteorZones.Remove(this);
                AnomalyRegistry.Unregister(this);
                if (RoverInside)
                {
                    RoverInside = false;
                    UpdateGlobalMeteorFlag();
                }
            }
        }

        public static bool IsInAnyShadow(Vector3 p)
        {
            for (int i = 0; i < ShadowZones.Count; i++)
            {
                LunarHazardZone z = ShadowZones[i];
                Vector3 c = z.transform.position;
                if (p.y > c.y + z.height || p.y < c.y - z.height) continue;
                if (p.FlatDistanceSqr(c) <= z.radius * z.radius) return true;
            }
            return false;
        }

        public void ResetZone()
        {
            if (kind != HazardZoneKind.MeteorShower) return;
            if (RoverInside)
            {
                RoverInside = false;
                UpdateGlobalMeteorFlag();
            }
            IsDetected = data != null && data.visibleOnRadarBeforeScan;
            _meteorTimer = 1.0f;
            if (meteorParticles != null) meteorParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private void ApplyMeteorVisualStyle()
        {
            if (meteorParticles == null) return;
            var main = meteorParticles.main;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 0.42f, 0.08f, 0.95f),
                new Color(1f, 0.16f, 0.05f, 0.95f));

            var psr = meteorParticles.GetComponent<ParticleSystemRenderer>();
            if (psr != null && psr.sharedMaterial != null)
            {
                // Убираем бирюзово-зелёный оттенок старого материала искр, чтобы метеоры были огненно-оранжевыми.
                Material inst = psr.material;
                if (inst.HasProperty("_BaseColor")) inst.SetColor("_BaseColor", new Color(1f, 0.96f, 0.90f, 0.95f));
                if (inst.HasProperty("_Color")) inst.SetColor("_Color", new Color(1f, 0.96f, 0.90f, 0.95f));
            }
        }

        public void OnScanned(float strength01)
        {
            if (kind == HazardZoneKind.MeteorShower) IsDetected = true;
        }

        public bool ApplyDrill(float amount01) { return false; }

        private void Update()
        {
            if (kind != HazardZoneKind.MeteorShower || rover == null || data == null) return;

            float r = data.zoneRadius;
            bool inside = rover.ControlEnabled && rover.transform.position.FlatDistanceSqr(transform.position) <= r * r;

            if (inside != RoverInside)
            {
                RoverInside = inside;
                UpdateGlobalMeteorFlag();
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
                Vector2 range = config != null ? config.meteorIntervalRange : new Vector2(1.0f, 2.0f);
                _meteorTimer = Random.Range(range.x, range.y);
                float intensity = Random.Range(0.55f, 1f);
                RoverEvents.RaiseMeteorImpact(intensity);
            }
        }

        private static void UpdateGlobalMeteorFlag()
        {
            bool any = false;
            for (int i = 0; i < MeteorZones.Count; i++)
            {
                if (MeteorZones[i].RoverInside) { any = true; break; }
            }
            RoverEvents.RaiseMeteorZoneChanged(any);
        }

        private void OnDrawGizmos()
        {
            if (kind == HazardZoneKind.ShadowCrater)
            {
                Gizmos.color = new Color(0.1f, 0.1f, 0.4f, 0.6f);
                Gizmos.DrawWireSphere(transform.position, radius);
            }
            else if (data != null)
            {
                Gizmos.color = new Color(1f, 0.4f, 0.1f, 0.5f);
                Gizmos.DrawWireSphere(transform.position, data.zoneRadius);
            }
        }
    }
}
