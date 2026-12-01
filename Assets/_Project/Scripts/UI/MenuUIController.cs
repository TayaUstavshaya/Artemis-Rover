using UnityEngine;
using UnityEngine.UI;

namespace ArtemisRover
{
    /// <summary>
    /// Пространственное меню (World Space Canvas + TrackedDeviceGraphicRaycaster):
    /// Главное меню, Пауза, Итоги сессии и Настройки Futurift V2 (IP/Port/Тест прямо в билде).
    /// </summary>
    public class MenuUIController : MonoBehaviour
    {
        [Header("Системы")]
        public ExpeditionSessionManager session;
        public FuturiftMotionController motion;
        public LunarHapticManager haptics;

        [Header("Панели")]
        public GameObject canvasRoot;
        public GameObject mainMenuPanel;
        public GameObject pauseMenuPanel;
        public GameObject finishedPanel;
        public GameObject settingsGroup;

        [Header("Тексты итогов")]
        public Text finishedTitleText;
        public Text finishedDetailsText;
        public Text autoReturnText;

        [Header("Настройки и Futurift V2")]
        public InputField ipInput;
        public InputField portInput;
        public Text futuriftStatusText;
        public Slider volumeSlider;
        public Slider hapticSlider;
        public Slider motionSlider;

        private float _statusTimer;

        private void OnEnable()
        {
            RoverEvents.OnSessionStateChanged += HandleSessionState;
            RoverEvents.OnPauseChanged += HandlePause;
        }

        private void OnDisable()
        {
            RoverEvents.OnSessionStateChanged -= HandleSessionState;
            RoverEvents.OnPauseChanged -= HandlePause;
        }

        private void Start()
        {
            SyncControlsFromSettings();
            RefreshVisibility();
        }

        private void Update()
        {
            if (canvasRoot != null && !canvasRoot.activeInHierarchy) return;

            _statusTimer -= Time.unscaledDeltaTime;
            if (_statusTimer <= 0f)
            {
                _statusTimer = 0.25f;
                if (futuriftStatusText != null && motion != null)
                {
                    string hb = (haptics != null && haptics.IsAvailable) ? "подключён" : "симуляция";
                    futuriftStatusText.text =
                        $"Капсула: {motion.ConnectionStatus} (пакетов: {motion.PacketsSent})\n" +
                        $"Углы: P {motion.OutputPitch:+0.0;-0.0;0.0}° / R {motion.OutputRoll:+0.0;-0.0;0.0}°  •  bHaptics: {hb}";
                }

                if (finishedPanel != null && finishedPanel.activeSelf && session != null && autoReturnText != null)
                {
                    int sec = Mathf.Max(0, Mathf.CeilToInt(session.AutoReturnRemaining));
                    autoReturnText.text = $"Автоматический возврат в главное меню через {sec} с...";
                }
            }
        }

        private void SyncControlsFromSettings()
        {
            if (ipInput != null) ipInput.text = GameSettings.FuturiftIp;
            if (portInput != null) portInput.text = GameSettings.FuturiftPort.ToString();
            if (volumeSlider != null) volumeSlider.SetValueWithoutNotify(GameSettings.MasterVolume);
            if (hapticSlider != null) hapticSlider.SetValueWithoutNotify(GameSettings.HapticIntensity);
            if (motionSlider != null) motionSlider.SetValueWithoutNotify(GameSettings.MotionIntensity);
        }

        private void HandleSessionState(SessionState s) { RefreshVisibility(); }
        private void HandlePause(bool p) { RefreshVisibility(); }

        public void RefreshVisibility()
        {
            if (session == null) return;
            SessionState st = session.State;
            bool paused = session.IsPaused;

            bool showMain = st == SessionState.MainMenu;
            bool showPause = paused && (st == SessionState.Playing || st == SessionState.Extraction);
            bool showFinish = st == SessionState.SessionFinished;
            bool showAny = showMain || showPause || showFinish;

            if (canvasRoot != null) canvasRoot.SetActive(showAny);
            if (mainMenuPanel != null) mainMenuPanel.SetActive(showMain);
            if (pauseMenuPanel != null) pauseMenuPanel.SetActive(showPause);
            if (finishedPanel != null) finishedPanel.SetActive(showFinish);
            if (settingsGroup != null) settingsGroup.SetActive(showMain || showPause);

            if (showFinish)
            {
                if (finishedTitleText != null)
                {
                    finishedTitleText.text = session.Victory ? "МИССИЯ ВЫПОЛНЕНА" : "МИССИЯ ПРОВАЛЕНА";
                    finishedTitleText.color = session.Victory ? new Color(0.25f, 1f, 0.45f) : new Color(1f, 0.35f, 0.25f);
                }
                if (finishedDetailsText != null)
                {
                    int sec = Mathf.RoundToInt(session.ElapsedMissionTime);
                    finishedDetailsText.text =
                        $"{session.EndReason}\n" +
                        $"Собрано образцов: {session.SamplesCollected} / {session.TotalSamples}   •   Время: {sec / 60:00}:{sec % 60:00}";
                }
            }
        }

        // ---- Обработчики кнопок и слайдеров ----

        public void OnClickStart()
        {
            RoverEvents.RaiseUiClick();
            session?.StartExpedition();
        }

        public void OnClickResume()
        {
            RoverEvents.RaiseUiClick();
            session?.SetPaused(false);
        }

        public void OnClickRestart()
        {
            RoverEvents.RaiseUiClick();
            session?.RestartSession();
        }

        public void OnClickMainMenu()
        {
            RoverEvents.RaiseUiClick();
            session?.ReturnToMainMenu();
        }

        public void OnClickQuit()
        {
            RoverEvents.RaiseUiClick();
            session?.QuitApplication();
        }

        public void OnClickApplyFuturift()
        {
            RoverEvents.RaiseUiClick();
            if (motion == null) return;
            string ip = ipInput != null ? ipInput.text : GameSettings.DefaultIp;
            int port = GameSettings.DefaultPort;
            if (portInput != null && int.TryParse(portInput.text, out int parsed))
                port = parsed;
            motion.Reconnect(ip, port);
        }

        public void OnClickTestCapsule()
        {
            RoverEvents.RaiseUiClick();
            motion?.RunCalibrationTest();
        }

        public void OnVolumeChanged(float v) { GameSettings.MasterVolume = v; }
        public void OnHapticChanged(float v) { GameSettings.HapticIntensity = v; }
        public void OnMotionChanged(float v) { GameSettings.MotionIntensity = v; }
    }
}
