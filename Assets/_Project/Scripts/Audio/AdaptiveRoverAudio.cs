using UnityEngine;

namespace ArtemisRover
{
    /// <summary>
    /// Адаптивная аудиосистема ровера: процедурный синтез звуков (ноль внешних зависимостей),
    /// модуляция электромоторов от скорости/тяги, скрип подвески от Heave, кроссфейд саундтрека
    /// (спокойный космический эмбиент &lt;-&gt; напряжённая ритмичная тема при опасности/эвакуации) и сигналы кокпита.
    /// </summary>
    public class AdaptiveRoverAudio : MonoBehaviour
    {
        [Header("Ссылки")]
        public RoverController rover;
        public RoverStatus status;
        public RoverTools tools;

        private AudioSource _motorSource;
        private AudioSource _boosterSource;
        private AudioSource _drillSource;
        private AudioSource _ambientSource;
        private AudioSource _tensionSource;
        private AudioSource _sfxSource;

        private AudioClip _sfxCreak;
        private AudioClip _sfxImpact;
        private AudioClip _sfxSonar;
        private AudioClip _sfxGeyser;
        private AudioClip _sfxMeteor;
        private AudioClip _sfxBeep;
        private AudioClip _sfxScanHit;
        private AudioClip _sfxClick;
        private AudioClip _sfxSample;
        private AudioClip _sfxComplete;

        private float _prevHeave;
        private float _creakCooldown;
        private float _tensionMix;
        private float _masterVol = 0.8f;
        private bool _inMeteorZone;
        private bool _inStorm;
        private bool _paused;
        private SessionState _state = SessionState.MainMenu;

        private const int SampleRate = 22050;

        private void Awake()
        {
            _masterVol = GameSettings.MasterVolume;

            _motorSource = CreateSource("MotorLoop", true, 0.35f);
            _boosterSource = CreateSource("BoosterLoop", true, 0f);
            _drillSource = CreateSource("DrillLoop", true, 0f);
            _ambientSource = CreateSource("AmbientMusic", true, 0.25f);
            _tensionSource = CreateSource("TensionMusic", true, 0f);
            _sfxSource = CreateSource("SfxOneShot", false, 0.7f);

            _ambientSource.ignoreListenerPause = false;
            _sfxSource.ignoreListenerPause = true;

            _motorSource.clip = MakeMotorLoop();
            _boosterSource.clip = MakeBoosterLoop();
            _drillSource.clip = MakeDrillLoop();
            _ambientSource.clip = MakeAmbientLoop();
            _tensionSource.clip = MakeTensionLoop();

            _sfxCreak = MakeCreakClip();
            _sfxImpact = MakeImpactClip();
            _sfxSonar = MakeSonarClip();
            _sfxGeyser = MakeGeyserClip();
            _sfxMeteor = MakeMeteorClip();
            _sfxBeep = MakeAlertBeepClip();
            _sfxScanHit = MakeScanHitClip();
            _sfxClick = MakeClickClip();
            _sfxSample = MakeSampleChimeClip();
            _sfxComplete = MakeCompleteClip();

            _motorSource.Play();
            _boosterSource.Play();
            _drillSource.Play();
            _ambientSource.Play();
            _tensionSource.Play();
        }

        private void OnEnable()
        {
            RoverEvents.OnCollisionImpact += HandleImpact;
            RoverEvents.OnLanding += HandleLanding;
            RoverEvents.OnSonarPulse += HandleSonar;
            RoverEvents.OnGeyserEruption += HandleGeyser;
            RoverEvents.OnMeteorImpact += HandleMeteor;
            RoverEvents.OnMeteorZoneChanged += HandleMeteorZone;
            RoverEvents.OnSeismicStormChanged += HandleStorm;
            RoverEvents.OnCriticalAlert += HandleAlert;
            RoverEvents.OnTargetScanned += HandleScanned;
            RoverEvents.OnSampleCollected += HandleSampleCollected;
            RoverEvents.OnSessionStateChanged += HandleSessionState;
            RoverEvents.OnPauseChanged += HandlePause;
            RoverEvents.OnGearChanged += HandleGearChanged;
            RoverEvents.OnUiClick += HandleUiClick;
            GameSettings.OnChanged += HandleSettings;
        }

        private void OnDisable()
        {
            RoverEvents.OnCollisionImpact -= HandleImpact;
            RoverEvents.OnLanding -= HandleLanding;
            RoverEvents.OnSonarPulse -= HandleSonar;
            RoverEvents.OnGeyserEruption -= HandleGeyser;
            RoverEvents.OnMeteorImpact -= HandleMeteor;
            RoverEvents.OnMeteorZoneChanged -= HandleMeteorZone;
            RoverEvents.OnSeismicStormChanged -= HandleStorm;
            RoverEvents.OnCriticalAlert -= HandleAlert;
            RoverEvents.OnTargetScanned -= HandleScanned;
            RoverEvents.OnSampleCollected -= HandleSampleCollected;
            RoverEvents.OnSessionStateChanged -= HandleSessionState;
            RoverEvents.OnPauseChanged -= HandlePause;
            RoverEvents.OnGearChanged -= HandleGearChanged;
            RoverEvents.OnUiClick -= HandleUiClick;
            GameSettings.OnChanged -= HandleSettings;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float vol = _masterVol;
            bool playing = !_paused && (_state == SessionState.Playing || _state == SessionState.Extraction);

            // Мотор
            if (rover != null && playing)
            {
                float speed01 = Mathf.Clamp01(rover.SpeedMetersPerSecond / Mathf.Max(1f, rover.maxSpeed));
                float load = Mathf.Max(speed01, rover.ThrottleLevel * 0.65f);
                _motorSource.pitch = Mathf.Lerp(0.65f, 1.85f, load);
                _motorSource.volume = Mathf.Lerp(0.06f, 0.34f, load) * vol;

                // Скрип подвески при резком изменении Heave
                if (_creakCooldown > 0f) _creakCooldown -= Time.deltaTime;
                float heave = rover.Current.Heave;
                if (Mathf.Abs(heave - _prevHeave) > 3.6f && _creakCooldown <= 0f)
                {
                    _creakCooldown = 0.45f;
                    PlaySfx(_sfxCreak, 0.35f);
                }
                _prevHeave = heave;

                float boostTarget = rover.BoostActive ? 0.38f * vol : 0f;
                _boosterSource.volume = _boosterSource.volume.Damp(boostTarget, 8f, dt);
            }
            else
            {
                _motorSource.volume = _motorSource.volume.Damp(0f, 8f, dt);
                _boosterSource.volume = _boosterSource.volume.Damp(0f, 10f, dt);
            }

            // Плазменный бур
            float drillTarget = (playing && tools != null && tools.DrillActive) ? 0.32f * vol : 0f;
            _drillSource.volume = _drillSource.volume.Damp(drillTarget, 10f, dt);

            // Адаптивный саундтрек: спокойный эмбиент <-> напряжённая тема
            bool danger = _state == SessionState.Extraction
                          || _inMeteorZone
                          || _inStorm
                          || (status != null && status.CurrentAlert != AlertType.None);
            _tensionMix = _tensionMix.Damp(danger && playing ? 1f : 0f, 1.2f, dt);

            float musicGain = (_paused ? 0.12f : 0.28f) * vol;
            _ambientSource.volume = (1f - _tensionMix * 0.8f) * musicGain;
            _tensionSource.volume = _tensionMix * musicGain * 1.15f;
        }

        private AudioSource CreateSource(string childName, bool loop, float volume)
        {
            GameObject go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            AudioSource src = go.AddComponent<AudioSource>();
            src.loop = loop;
            src.playOnAwake = false;
            src.spatialBlend = 0f; // 2D внутри кокпита без фазовых искажений при повороте головы
            src.volume = volume * _masterVol;
            return src;
        }

        private void PlaySfx(AudioClip clip, float scale)
        {
            if (_sfxSource != null && clip != null && _masterVol > 0.01f)
                _sfxSource.PlayOneShot(clip, Mathf.Clamp01(scale) * _masterVol);
        }

        // ---- Обработчики событий ----
        private void HandleSettings() { _masterVol = GameSettings.MasterVolume; }
        private void HandleImpact(CollisionImpactData d) { PlaySfx(_sfxImpact, Mathf.Max(0.3f, d.Intensity)); }
        private void HandleLanding(float i) { PlaySfx(_sfxCreak, Mathf.Max(0.35f, i * 0.85f)); }
        private void HandleSonar(float r) { PlaySfx(_sfxSonar, 0.7f); }
        private void HandleGeyser(float i) { PlaySfx(_sfxGeyser, Mathf.Max(0.5f, i)); }
        private void HandleMeteor(float i) { PlaySfx(_sfxMeteor, Mathf.Max(0.45f, i * 0.8f)); }
        private void HandleMeteorZone(bool inside) { _inMeteorZone = inside; }
        private void HandleStorm(bool on) { _inStorm = on; }
        private void HandleAlert(AlertType t) { if (t != AlertType.None) PlaySfx(_sfxBeep, 0.55f); }
        private void HandleScanned(IScannable s) { PlaySfx(_sfxScanHit, 0.65f); }
        private void HandleSampleCollected(int c, int t) { if (c > 0) PlaySfx(_sfxSample, 0.75f); }
        private void HandlePause(bool p) { _paused = p; }
        private void HandleGearChanged(DriveGear _) { PlaySfx(_sfxClick, 0.7f); }
        private void HandleUiClick() { PlaySfx(_sfxClick, 0.6f); }

        private void HandleSessionState(SessionState state)
        {
            _state = state;
            if (state == SessionState.SessionFinished)
                PlaySfx(_sfxComplete, 0.75f);
        }

        // ---- Процедурный синтез AudioClip (один раз при старте) ----

        private static AudioClip MakeClip(string name, float seconds, System.Func<float, float, float> gen)
        {
            int len = Mathf.Max(64, Mathf.RoundToInt(seconds * SampleRate));
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                data[i] = Mathf.Clamp(gen(t, seconds), -1f, 1f);
            }
            AudioClip clip = AudioClip.Create(name, len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip MakeMotorLoop()
        {
            return MakeClip("MotorHum", 2f, (t, d) =>
            {
                float w = Mathf.PI * 2f;
                return Mathf.Sin(w * 68f * t) * 0.4f + Mathf.Sin(w * 136f * t) * 0.25f + Mathf.Sin(w * 204f * t) * 0.1f;
            });
        }

        private static AudioClip MakeBoosterLoop()
        {
            return MakeClip("BoosterRoar", 1.5f, (t, d) =>
            {
                float n = (Mathf.PerlinNoise(t * 280f, 1.3f) - 0.5f) * 2f;
                float sub = Mathf.Sin(Mathf.PI * 2f * 55f * t) * 0.45f;
                return n * 0.5f + sub;
            });
        }

        private static AudioClip MakeDrillLoop()
        {
            return MakeClip("PlasmaDrill", 1f, (t, d) =>
            {
                float mod = 1f + 0.15f * Mathf.Sin(Mathf.PI * 2f * 18f * t);
                return Mathf.Sin(Mathf.PI * 2f * 190f * mod * t) * 0.35f + (Mathf.PerlinNoise(t * 420f, 3.1f) - 0.5f) * 0.35f;
            });
        }

        private static AudioClip MakeAmbientLoop()
        {
            return MakeClip("SpaceAmbient", 8f, (t, d) =>
            {
                float w = Mathf.PI * 2f;
                float env = 0.75f + 0.25f * Mathf.Sin(w * t / d);
                float c = Mathf.Sin(w * 110f * t) * 0.3f + Mathf.Sin(w * 165f * t) * 0.22f + Mathf.Sin(w * 220f * t) * 0.14f;
                return c * env * 0.65f;
            });
        }

        private static AudioClip MakeTensionLoop()
        {
            return MakeClip("TensionPulse", 4f, (t, d) =>
            {
                float w = Mathf.PI * 2f;
                float beat = Mathf.Repeat(t * 2.5f, 1f);
                float pulse = Mathf.Exp(-beat * 6f);
                float bass = Mathf.Sin(w * 73.4f * t) * pulse * 0.55f;
                float high = Mathf.Sin(w * 293.7f * t) * 0.12f * (0.5f + 0.5f * Mathf.Sin(w * 1.25f * t));
                return bass + high;
            });
        }

        private static AudioClip MakeCreakClip()
        {
            return MakeClip("SuspCreak", 0.32f, (t, d) =>
            {
                float env = (1f - t / d);
                float f = Mathf.Lerp(150f, 85f, t / d);
                return Mathf.Sin(Mathf.PI * 2f * f * t) * env * env * 0.6f;
            });
        }

        private static AudioClip MakeImpactClip()
        {
            return MakeClip("RockImpact", 0.35f, (t, d) =>
            {
                float env = Mathf.Exp(-t * 14f);
                float thud = Mathf.Sin(Mathf.PI * 2f * Mathf.Lerp(110f, 40f, t / d) * t);
                float grit = (Mathf.PerlinNoise(t * 600f, 9f) - 0.5f) * 2f;
                return (thud * 0.65f + grit * 0.45f) * env;
            });
        }

        private static AudioClip MakeSonarClip()
        {
            return MakeClip("SonarPing", 0.8f, (t, d) =>
            {
                float env = Mathf.Exp(-t * 4.5f);
                float f = Mathf.Lerp(980f, 620f, t / d);
                return Mathf.Sin(Mathf.PI * 2f * f * t) * env * 0.6f;
            });
        }

        private static AudioClip MakeGeyserClip()
        {
            return MakeClip("GeyserBlast", 0.9f, (t, d) =>
            {
                float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / d));
                float n = (Mathf.PerlinNoise(t * 500f, 4.2f) - 0.5f) * 2f;
                return (n * 0.7f + Mathf.Sin(Mathf.PI * 2f * 70f * t) * 0.35f) * env;
            });
        }

        private static AudioClip MakeMeteorClip()
        {
            return MakeClip("MeteorHit", 0.25f, (t, d) =>
            {
                float env = Mathf.Exp(-t * 18f);
                return Mathf.Sin(Mathf.PI * 2f * Mathf.Lerp(420f, 110f, t / d) * t) * env * 0.75f;
            });
        }

        private static AudioClip MakeAlertBeepClip()
        {
            return MakeClip("AlertBeep", 0.35f, (t, d) =>
            {
                bool on = t < 0.11f || (t > 0.16f && t < 0.28f);
                return on ? Mathf.Sin(Mathf.PI * 2f * 880f * t) * 0.45f : 0f;
            });
        }

        private static AudioClip MakeScanHitClip()
        {
            return MakeClip("ScanHit", 0.35f, (t, d) =>
            {
                float env = Mathf.Exp(-t * 7f);
                float f = t < 0.14f ? 660f : 990f;
                return Mathf.Sin(Mathf.PI * 2f * f * t) * env * 0.5f;
            });
        }

        private static AudioClip MakeClickClip()
        {
            return MakeClip("UiClick", 0.06f, (t, d) =>
                Mathf.Sin(Mathf.PI * 2f * 1200f * t) * Mathf.Exp(-t * 55f) * 0.5f);
        }

        private static AudioClip MakeSampleChimeClip()
        {
            return MakeClip("SampleChime", 0.65f, (t, d) =>
            {
                float f = t < 0.2f ? 523.25f : (t < 0.4f ? 659.25f : 783.99f);
                return Mathf.Sin(Mathf.PI * 2f * f * t) * Mathf.Exp(-t * 3.5f) * 0.55f;
            });
        }

        private static AudioClip MakeCompleteClip()
        {
            return MakeClip("MissionComplete", 1.1f, (t, d) =>
            {
                float f = t < 0.25f ? 523.25f : (t < 0.5f ? 659.25f : (t < 0.75f ? 783.99f : 1046.5f));
                return Mathf.Sin(Mathf.PI * 2f * f * t) * Mathf.Exp(-(t % 0.25f) * 5f) * 0.55f;
            });
        }
    }
}
