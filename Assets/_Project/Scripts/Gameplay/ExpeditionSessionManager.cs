using System.Collections;
using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;

namespace ArtemisRover
{
    /// <summary>
    /// Управляет жизненным циклом экспедиции:
    /// MainMenu -&gt; Playing -&gt; Extraction -&gt; SessionFinished -&gt; автовозврат в MainMenu без перезапуска .exe.
    /// </summary>
    public class ExpeditionSessionManager : MonoBehaviour
    {
        [Header("Конфигурация")]
        public MissionConfigSO config;

        [Header("Системы ровера и стенда")]
        public RoverController rover;
        public RoverInput input;
        public RoverStatus status;
        public RoverTools tools;
        public FuturiftMotionController motion;
        public LunarHapticManager haptics;
        public SeismicStormController storm;
        public LandingPadZone landingPad;

        [Header("Точки и объекты мира")]
        public Transform spawnPoint;
        public Transform xrOrigin;
        public Transform seatAnchor;
        public CoreSampleAnomaly[] samples;
        public CryoGeyser[] geysers;
        public MeteorZone[] meteorZones;

        public SessionState State { get; private set; } = SessionState.MainMenu;
        public bool IsPaused { get; private set; }
        public int SamplesCollected { get; private set; }
        public int TotalSamples => samples != null && samples.Length > 0 ? samples.Length : (config != null ? config.sampleCount : 4);
        public float MissionTimeRemaining { get; private set; }
        public float ExtractionTimeRemaining { get; private set; }
        public float ElapsedMissionTime { get; private set; }
        public float AutoReturnRemaining { get; private set; }
        public bool Victory { get; private set; }
        public string EndReason { get; private set; } = string.Empty;

        private readonly List<CoreSampleAnomaly> _collectedList = new List<CoreSampleAnomaly>(8);
        private Vector3 _initialSpawnPos;
        private Quaternion _initialSpawnRot;

        private void Awake()
        {
            Physics.gravity = GameSettings.LunarGravity;
            if (spawnPoint != null)
            {
                _initialSpawnPos = spawnPoint.position;
                _initialSpawnRot = spawnPoint.rotation;
            }
            else if (rover != null)
            {
                _initialSpawnPos = rover.transform.position;
                _initialSpawnRot = rover.transform.rotation;
            }

            if (samples != null)
            {
                for (int i = 0; i < samples.Length; i++)
                    if (samples[i] != null) samples[i].BindSession(this);
            }
        }

        private void OnEnable()
        {
            if (input != null)
            {
                input.OnPausePressed += TogglePause;
                if (motion != null) input.OnCalibrationPressed += motion.RunCalibrationTest;
                input.OnRecenterPressed += RecenterVROrigin;
            }
        }

        private void OnDisable()
        {
            if (input != null)
            {
                input.OnPausePressed -= TogglePause;
                if (motion != null) input.OnCalibrationPressed -= motion.RunCalibrationTest;
                input.OnRecenterPressed -= RecenterVROrigin;
            }
            Time.timeScale = 1f;
        }

        private void Start()
        {
            EnterMainMenu();
            StartCoroutine(AutoRecenterOnStart());
        }

        private IEnumerator AutoRecenterOnStart()
        {
            float elapsed = 0f;
            while (elapsed < 0.25f)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            if (DesktopCameraLook.HasXrTracking)
                RecenterVROrigin();
        }

        private void Update()
        {
            if (IsPaused) return;
            float dt = Time.deltaTime;

            if (State == SessionState.Playing)
            {
                ElapsedMissionTime += dt;
                MissionTimeRemaining -= dt;
                if (MissionTimeRemaining <= 0f)
                {
                    MissionTimeRemaining = 0f;
                    FinishSession(false, "Время экспедиции истекло");
                }
            }
            else if (State == SessionState.Extraction)
            {
                ElapsedMissionTime += dt;
                ExtractionTimeRemaining -= dt;
                if (ExtractionTimeRemaining <= 0f)
                {
                    ExtractionTimeRemaining = 0f;
                    FinishSession(false, "Окно запуска посадочного модуля закрылось");
                }
            }
            else if (State == SessionState.SessionFinished)
            {
                AutoReturnRemaining -= Time.unscaledDeltaTime;
                if (AutoReturnRemaining <= 0f)
                    ReturnToMainMenu();
            }
        }

        // ---- Переходы состояний ----

        public void StartExpedition()
        {
            ResetWorld();
            SetPaused(false);
            State = SessionState.Playing;
            MissionTimeRemaining = config != null ? config.missionTimeLimit : 600f;
            ExtractionTimeRemaining = config != null ? config.extractionTimeLimit : 90f;
            ElapsedMissionTime = 0f;
            Victory = false;
            EndReason = string.Empty;

            ApplyGameplayActive(true);
            RecenterVROrigin();
            RoverEvents.RaiseSessionStateChanged(State);
            RoverEvents.RaiseSampleCollected(0, TotalSamples);
        }

        public void RestartSession()
        {
            StartExpedition();
        }

        public void ReturnToMainMenu()
        {
            SetPaused(false);
            ResetWorld();
            EnterMainMenu();
        }

        private void EnterMainMenu()
        {
            State = SessionState.MainMenu;
            SetPaused(false);
            ApplyGameplayActive(false);
            RoverEvents.RaiseSessionStateChanged(State);
        }

        public void TogglePause()
        {
            if (State != SessionState.Playing && State != SessionState.Extraction) return;
            SetPaused(!IsPaused);
        }

        public void SetPaused(bool paused)
        {
            if (IsPaused == paused) return;
            IsPaused = paused;
            Time.timeScale = paused ? 0f : 1f;

            bool activePlay = !paused && (State == SessionState.Playing || State == SessionState.Extraction);
            ApplyGameplayActive(activePlay);
            if (paused && input != null) input.ClearInput();
            RoverEvents.RaisePauseChanged(paused);
        }

        public void QuitApplication()
        {
            if (motion != null) motion.SetMotionActive(false);
            if (haptics != null) haptics.StopAll();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public void NotifySampleCollected(CoreSampleAnomaly sample)
        {
            if (State != SessionState.Playing || sample == null || _collectedList.Contains(sample)) return;
            _collectedList.Add(sample);
            SamplesCollected = _collectedList.Count;
            RoverEvents.RaiseSampleCollected(SamplesCollected, TotalSamples);

            if (SamplesCollected >= TotalSamples)
            {
                State = SessionState.Extraction;
                ExtractionTimeRemaining = config != null ? config.extractionTimeLimit : 90f;
                if (landingPad != null) landingPad.SetExtractionActive(true);
                RoverEvents.RaiseSessionStateChanged(State);
            }
        }

        public void CompleteExtraction()
        {
            if (State != SessionState.Extraction) return;
            FinishSession(true, "Все лунные образцы доставлены на посадочный модуль!");
        }

        private void FinishSession(bool victory, string reason)
        {
            State = SessionState.SessionFinished;
            Victory = victory;
            EndReason = reason;
            AutoReturnRemaining = config != null ? config.autoReturnSeconds : 25f;
            SetPaused(false);
            ApplyGameplayActive(false);
            if (landingPad != null) landingPad.SetExtractionActive(false);
            RoverEvents.RaiseSessionStateChanged(State);
        }

        private void ApplyGameplayActive(bool active)
        {
            if (rover != null) rover.ControlEnabled = active;
            if (status != null) status.IsActive = active;
            if (tools != null) tools.ToolsEnabled = active;
            if (storm != null) storm.Active = active;
            if (motion != null) motion.SetMotionActive(active);
        }

        private void ResetWorld()
        {
            _collectedList.Clear();
            SamplesCollected = 0;

            if (rover != null)
            {
                Vector3 pos = spawnPoint != null ? spawnPoint.position : _initialSpawnPos;
                Quaternion rot = spawnPoint != null ? spawnPoint.rotation : _initialSpawnRot;
                rover.TeleportTo(pos, rot);
                rover.SetGear(rover.defaultGear);
            }
            if (input != null) input.ClearInput();
            if (status != null) status.ResetStatus();
            if (tools != null) tools.ResetTools();
            if (storm != null) storm.ResetStorms();
            if (landingPad != null) landingPad.SetExtractionActive(false);

            if (samples != null)
            {
                for (int i = 0; i < samples.Length; i++)
                    if (samples[i] != null) samples[i].ResetAnomaly();
            }
            if (geysers != null)
            {
                for (int i = 0; i < geysers.Length; i++)
                    if (geysers[i] != null) geysers[i].ResetAnomaly();
            }
            if (meteorZones != null)
            {
                for (int i = 0; i < meteorZones.Length; i++)
                    if (meteorZones[i] != null) meteorZones[i].ResetZone();
            }
        }

        public void RecenterVROrigin()
        {
            if (xrOrigin == null || seatAnchor == null) return;
            xrOrigin.position = seatAnchor.position;
            xrOrigin.rotation = seatAnchor.rotation;

            XROrigin origin = xrOrigin.GetComponent<XROrigin>();
            if (origin != null && origin.Camera != null)
            {
                origin.MatchOriginUpCameraForward(seatAnchor.up, seatAnchor.forward);
                Vector3 targetEye = seatAnchor.TransformPoint(new Vector3(0f, 1.0f, 0f));
                origin.MoveCameraToWorldLocation(targetEye);
            }
        }
    }
}
