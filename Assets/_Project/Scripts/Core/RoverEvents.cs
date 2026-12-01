using System;
using UnityEngine;

namespace ArtemisRover
{
    public enum SessionState { MainMenu, Playing, Extraction, EndingCutscene, SessionFinished }

    public enum DriveGear { Reverse = 0, Neutral = 1, DriveLow = 2, DriveHigh = 3 }

    public enum ImpactSide { Front, Back, Left, Right }

    public enum AlertType { None, BatteryCritical, Overheat }

    /// <summary>9 тактильных событий проекта: 6 через Play(eventId), 3 процедурных через PlayMotors.</summary>
    public enum HapticEvent
    {
        EnginePulse,
        BoosterThrust,
        SuspensionBump,
        LaserDrill,
        SonarWave,
        GeyserEruption,
        DirectionalCollision,
        MeteorImpact,
        CriticalAlertPulse
    }

    public enum AnomalyType { CoreSample, CryoGeyser, MeteorZone, Boulder }

    public struct CollisionImpactData
    {
        public float Intensity;      // 0..1
        public ImpactSide Side;
        public Vector3 LocalDirection;
    }

    public struct DamageInfo
    {
        public ImpactSide Side;
        public float Intensity;      // 0..1
    }

    /// <summary>
    /// Шина игровых событий на Action&lt;T&gt;: физика, звук, UI, капсула и тактильный отклик
    /// общаются без жёстких зависимостей друг от друга.
    /// </summary>
    public static class RoverEvents
    {
        public static event Action<CollisionImpactData> OnCollisionImpact;
        public static event Action<float> OnDrillTick;                 // прогресс бурения 0..1
        public static event Action<bool> OnBoosterStateChanged;
        public static event Action<DamageInfo> OnDamageDirection;
        public static event Action<float> OnLanding;                   // интенсивность 0..1
        public static event Action<float> OnSonarPulse;                // радиус, м
        public static event Action<float> OnGeyserEruption;            // интенсивность попадания 0..1
        public static event Action<float> OnMeteorImpact;              // интенсивность 0..1
        public static event Action<bool> OnMeteorZoneChanged;
        public static event Action<bool> OnSeismicStormChanged;
        public static event Action<AlertType> OnCriticalAlert;
        public static event Action<bool> OnShadowChanged;
        public static event Action<int, int> OnSampleCollected;        // собрано, всего
        public static event Action<IScannable> OnTargetScanned;
        public static event Action<SessionState> OnSessionStateChanged;
        public static event Action<bool> OnPauseChanged;
        public static event Action<HapticEvent> OnHapticPlayed;
        public static event Action<DriveGear> OnGearChanged;
        public static event Action OnUiClick;

        public static void RaiseCollisionImpact(CollisionImpactData d) { OnCollisionImpact?.Invoke(d); }
        public static void RaiseDrillTick(float p) { OnDrillTick?.Invoke(p); }
        public static void RaiseBoosterStateChanged(bool on) { OnBoosterStateChanged?.Invoke(on); }
        public static void RaiseDamageDirection(DamageInfo d) { OnDamageDirection?.Invoke(d); }
        public static void RaiseLanding(float i) { OnLanding?.Invoke(i); }
        public static void RaiseSonarPulse(float r) { OnSonarPulse?.Invoke(r); }
        public static void RaiseGeyserEruption(float i) { OnGeyserEruption?.Invoke(i); }
        public static void RaiseMeteorImpact(float i) { OnMeteorImpact?.Invoke(i); }
        public static void RaiseMeteorZoneChanged(bool inside) { OnMeteorZoneChanged?.Invoke(inside); }
        public static void RaiseSeismicStormChanged(bool on) { OnSeismicStormChanged?.Invoke(on); }
        public static void RaiseCriticalAlert(AlertType t) { OnCriticalAlert?.Invoke(t); }
        public static void RaiseShadowChanged(bool inShadow) { OnShadowChanged?.Invoke(inShadow); }
        public static void RaiseSampleCollected(int c, int t) { OnSampleCollected?.Invoke(c, t); }
        public static void RaiseTargetScanned(IScannable s) { OnTargetScanned?.Invoke(s); }
        public static void RaiseSessionStateChanged(SessionState s) { OnSessionStateChanged?.Invoke(s); }
        public static void RaisePauseChanged(bool p) { OnPauseChanged?.Invoke(p); }
        public static void RaiseHapticPlayed(HapticEvent e) { OnHapticPlayed?.Invoke(e); }
        public static void RaiseGearChanged(DriveGear g) { OnGearChanged?.Invoke(g); }
        public static void RaiseUiClick() { OnUiClick?.Invoke(); }

        // Защита от «залипших» подписчиков при отключённой перезагрузке домена (Enter Play Mode Options).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            OnCollisionImpact = null; OnDrillTick = null; OnBoosterStateChanged = null; OnDamageDirection = null;
            OnLanding = null; OnSonarPulse = null; OnGeyserEruption = null; OnMeteorImpact = null;
            OnMeteorZoneChanged = null; OnSeismicStormChanged = null; OnCriticalAlert = null;
            OnShadowChanged = null; OnSampleCollected = null; OnTargetScanned = null;
            OnSessionStateChanged = null; OnPauseChanged = null; OnHapticPlayed = null; OnGearChanged = null; OnUiClick = null;
            AnomalyRegistry.Clear();
            ShadowZone.ClearAll();
            MeteorZone.ClearAll();
        }
    }
}
