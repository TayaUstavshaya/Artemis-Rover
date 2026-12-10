using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace ArtemisRover
{
    /// <summary>
    /// Пространственное меню (World Space Canvas + TrackedDeviceGraphicRaycaster):
    /// Главное меню, Пауза, Финальная катсцена, Итоги сессии и Настройки Futurift V2 (IP/Port/Тест прямо в билде).
    /// </summary>
    public class MenuUIController : MonoBehaviour
    {
        [Header("Системы")]
        public ExpeditionSessionManager session;
        public FuturiftMotionController motion;
        public LunarHapticManager haptics;
        public RoverSystems systems;

        [Header("Панели")]
        public GameObject canvasRoot;
        public GameObject headerObject;
        public Image backdropImage;
        public GameObject mainMenuPanel;
        public GameObject pauseMenuPanel;
        public GameObject cutscenePanel;
        public GameObject finishedPanel;
        public GameObject settingsGroup;

        [Header("Катсцена")]
        public Text cutsceneHeaderText;
        public Text cutsceneSubtitleText;
        public Image cutsceneAccentBar;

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
        private Canvas _fallbackCanvas;
        private TrackedDeviceGraphicRaycaster _fallbackRaycaster;
        private DesktopGraphicRaycaster _desktopRaycaster;

        private void Awake()
        {
            _fallbackCanvas = GetComponent<Canvas>();
            _fallbackRaycaster = GetComponent<TrackedDeviceGraphicRaycaster>();
            _desktopRaycaster = GetComponent<DesktopGraphicRaycaster>();
            if (_desktopRaycaster == null) _desktopRaycaster = gameObject.AddComponent<DesktopGraphicRaycaster>();
            RoverEvents.OnSessionStateChanged += HandleSessionState;
            RoverEvents.OnPauseChanged += HandlePause;
        }

        private void Start()
        {
            if (session != null)
                session.OnCutsceneTextChanged += RefreshCutsceneText;
            SyncControlsFromSettings();
            RefreshVisibility();
        }

        private void OnDestroy()
        {
            RoverEvents.OnSessionStateChanged -= HandleSessionState;
            RoverEvents.OnPauseChanged -= HandlePause;
            if (session != null)
                session.OnCutsceneTextChanged -= RefreshCutsceneText;
        }

        private void Update()
        {
            if (canvasRoot != null && !canvasRoot.activeInHierarchy) return;
            if (canvasRoot == gameObject && _fallbackCanvas != null && !_fallbackCanvas.enabled) return;

            if (Keyboard.current != null && session != null)
            {
                if (session.State == SessionState.MainMenu &&
                    (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame))
                {
                    if (EventSystem.current == null || EventSystem.current.currentSelectedGameObject == null ||
                        EventSystem.current.currentSelectedGameObject.GetComponent<InputField>() == null)
                    {
                        OnClickStart();
                    }
                }
                else if (session.State == SessionState.EndingCutscene &&
                    (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame))
                {
                    OnClickSkipCutscene();
                }
            }

            _statusTimer -= Time.unscaledDeltaTime;
            if (_statusTimer <= 0f)
            {
                _statusTimer = 0.25f;
                if (futuriftStatusText != null && motion != null)
                {
                    string hb = haptics != null ? haptics.StatusLabel.ToLowerInvariant() : "симуляция";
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
            bool showCutscene = st == SessionState.EndingCutscene;
            bool showFinish = st == SessionState.SessionFinished;
            bool showAny = showMain || showPause || showCutscene || showFinish;

            if (canvasRoot != null && canvasRoot != gameObject)
            {
                canvasRoot.SetActive(showAny);
            }
            else
            {
                if (_fallbackCanvas != null) _fallbackCanvas.enabled = showAny;
                if (_fallbackRaycaster != null) _fallbackRaycaster.enabled = showAny;
                if (_desktopRaycaster != null) _desktopRaycaster.enabled = showAny;
            }

            if (backdropImage != null) backdropImage.enabled = showMain || showPause || showFinish;
            if (headerObject != null) headerObject.SetActive(!showCutscene);
            if (mainMenuPanel != null) mainMenuPanel.SetActive(showMain);
            if (pauseMenuPanel != null) pauseMenuPanel.SetActive(showPause);
            if (cutscenePanel != null) cutscenePanel.SetActive(showCutscene);
            if (finishedPanel != null) finishedPanel.SetActive(showFinish);
            if (settingsGroup != null) settingsGroup.SetActive(showMain || showPause);

            if (showCutscene)
                RefreshCutsceneText();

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
                    int bat = systems != null ? Mathf.RoundToInt(systems.Battery01 * 100f) : 100;
                    int hp = systems != null ? Mathf.RoundToInt(systems.Health01 * 100f) : 100;
                    string epilogue = session.Victory
                        ? "Экспедиция «Артемида» успешно завершена! Подъёмная ступень доставила образцы лунного льда на орбиту."
                        : $"{session.EndReason}. Данные телеметрии сохранены — повторите заезд для завершения миссии.";
                    finishedDetailsText.text =
                        $"{epilogue}\n\n" +
                        $"Керны: {session.SamplesCollected}/{session.TotalSamples}  •  Время: {sec / 60:00}:{sec % 60:00}  •  Корпус: {hp}%  •  Заряд: {bat}%";
                }
            }
        }

        private void RefreshCutsceneText()
        {
            if (session == null) return;
            if (cutsceneHeaderText != null)
                cutsceneHeaderText.text = session.CutsceneHeader;
            if (cutsceneSubtitleText != null)
                cutsceneSubtitleText.text = session.CutsceneSubtitle;
            if (cutsceneAccentBar != null)
            {
                cutsceneAccentBar.color = session.CutsceneIsVictory
                    ? new Color(0.2f, 0.95f, 0.72f, 1f)
                    : new Color(1f, 0.4f, 0.2f, 1f);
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

        public void OnClickSkipCutscene()
        {
            RoverEvents.RaiseUiClick();
            session?.SkipEndingCutscene();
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
