using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ArtemisRover
{
    /// <summary>
    /// Диегетическая приборная панель внутри статичного кокпита:
    /// радар точек интереса, спидометр, авиагоризонт, батарея/тепло/свет,
    /// прогресс бурения, счётчик образцов, таймер и отладочный виджет Futurift + bHaptics.
    /// </summary>
    public class CockpitUIController : MonoBehaviour
    {
        [Header("Источники данных")]
        public RoverController rover;
        public RoverSystems systems;
        public FuturiftMotionController motion;
        public LunarHapticManager haptics;
        public ExpeditionSessionManager session;
        public Transform landerTransform;

        [Header("Радар")]
        public RectTransform radarContainer;
        public float radarRangeMeters = 190f;
        public float radarRadiusPixels = 68f;
        public RectTransform sonarSweepCircle;
        public Image blipPrefab;
        public RectTransform landerBlip;

        [Header("Приборы")]
        public Text speedText;
        public GameObject boostBadge;
        public RectTransform horizonLine;
        public Image healthFill;
        public Text healthText;
        public Image batteryFill;
        public Text batteryText;
        public Image heatFill;
        public Text solarStateText;
        public Image drillFill;
        public Text drillHintText;
        public Text samplesText;
        public Text timerText;
        public Text alertBannerText;

        [Header("Коробка передач (R / N / D1 / D2)")]
        public Text gearStatusText;
        public Image gearBtnR;
        public Image gearBtnN;
        public Image gearBtnD1;
        public Image gearBtnD2;

        [Header("Отладочный виджет (Futurift & bHaptics)")]
        public Text debugTelemetryText;
        public Text debugHapticText;

        private readonly List<Image> _blipPool = new List<Image>(16);
        private float _textRefreshTimer;
        private float _hapticFlashTimer;
        private HapticEvent _lastShownHaptic;

        private static readonly Color ColCoreUndetected = new Color(0.22f, 0.78f, 0.36f, 0.72f);
        private static readonly Color ColCoreDetected = new Color(0.20f, 1f, 0.42f, 1f);
        private static readonly Color ColGeyser = new Color(0.45f, 0.75f, 1f, 0.85f);
        private static readonly Color ColMeteor = new Color(1f, 0.34f, 0.12f, 0.92f);
        private static readonly Color ColLander = new Color(1f, 0.78f, 0.2f, 1f);

        private static readonly Color ColGearOff = new Color(0.10f, 0.16f, 0.22f, 1f);
        private static readonly Color ColGearR = new Color(0.85f, 0.22f, 0.2f, 1f);
        private static readonly Color ColGearN = new Color(0.9f, 0.62f, 0.12f, 1f);
        private static readonly Color ColGearD1 = new Color(0.18f, 0.78f, 0.42f, 1f);
        private static readonly Color ColGearD2 = new Color(0.14f, 0.72f, 0.92f, 1f);

        private void Awake()
        {
            if (blipPrefab != null) blipPrefab.gameObject.SetActive(false);
            if (GetComponent<DesktopGraphicRaycaster>() == null) gameObject.AddComponent<DesktopGraphicRaycaster>();
            EnsureRadarLegend();
        }

        private void EnsureRadarLegend()
        {
            if (radarContainer == null) return;
            Transform panel = radarContainer.parent;
            if (panel == null || panel.Find("RadarLegend") != null) return;

            // Чуть поднимаем диск радара, чтобы внизу панели аккуратно поместилась легенда 2×2.
            radarContainer.anchoredPosition = new Vector2(0f, 20f);
            radarContainer.sizeDelta = new Vector2(192f, 192f);
            radarRadiusPixels = 86f;

            Sprite sprite = blipPrefab != null ? blipPrefab.sprite : null;
            Font font = samplesText != null ? samplesText.font : (speedText != null ? speedText.font : null);

            GameObject boxGo = new GameObject("RadarLegend", typeof(RectTransform), typeof(Image));
            boxGo.transform.SetParent(panel, false);
            RectTransform boxRt = boxGo.GetComponent<RectTransform>();
            boxRt.anchoredPosition = new Vector2(0f, -124f);
            boxRt.sizeDelta = new Vector2(244f, 76f);
            Image bg = boxGo.GetComponent<Image>();
            bg.sprite = sprite;
            bg.color = new Color(0.01f, 0.06f, 0.10f, 0.88f);
            bg.raycastTarget = false;

            AddLegendItem(boxRt, "LegCore",   "Керн",      ColCoreDetected, new Vector2(-106f,  17f), sprite, font);
            AddLegendItem(boxRt, "LegLander", "Модуль",    ColLander,       new Vector2(  10f,  17f), sprite, font);
            AddLegendItem(boxRt, "LegGeyser", "Гейзер",    ColGeyser,       new Vector2(-106f, -17f), sprite, font);
            AddLegendItem(boxRt, "LegMeteor", "Метеориты", ColMeteor,       new Vector2(  10f, -17f), sprite, font);
        }

        private static void AddLegendItem(
            RectTransform parent, string name, string label, Color dotColor, Vector2 pos, Sprite sprite, Font font)
        {
            GameObject dotGo = new GameObject(name + "_Dot", typeof(RectTransform), typeof(Image));
            dotGo.transform.SetParent(parent, false);
            RectTransform dotRt = dotGo.GetComponent<RectTransform>();
            dotRt.anchoredPosition = pos;
            dotRt.sizeDelta = new Vector2(12f, 12f);
            Image dotImg = dotGo.GetComponent<Image>();
            dotImg.sprite = sprite;
            dotImg.color = dotColor;
            dotImg.raycastTarget = false;

            GameObject txtGo = new GameObject(name + "_Lbl", typeof(RectTransform), typeof(Text));
            txtGo.transform.SetParent(parent, false);
            RectTransform txtRt = txtGo.GetComponent<RectTransform>();
            txtRt.anchoredPosition = pos + new Vector2(56f, 0f);
            txtRt.sizeDelta = new Vector2(96f, 24f);
            Text t = txtGo.GetComponent<Text>();
            t.text = label;
            if (font != null) t.font = font;
            t.fontSize = 14;
            t.alignment = TextAnchor.MiddleLeft;
            t.color = new Color(0.88f, 0.94f, 1f, 0.95f);
            t.raycastTarget = false;
        }

        private void OnEnable()
        {
            RoverEvents.OnHapticPlayed += HandleHaptic;
            RoverEvents.OnGearChanged += HandleGearChanged;
            if (rover != null) RefreshGearVisuals(rover.CurrentGear);
        }

        private void OnDisable()
        {
            RoverEvents.OnHapticPlayed -= HandleHaptic;
            RoverEvents.OnGearChanged -= HandleGearChanged;
        }

        private void HandleHaptic(HapticEvent ev)
        {
            _lastShownHaptic = ev;
            _hapticFlashTimer = 0.7f;
        }

        private void HandleGearChanged(DriveGear gear)
        {
            RefreshGearVisuals(gear);
        }

        public void OnClickGearR() { SelectGearFromUi(DriveGear.Reverse); }
        public void OnClickGearN() { SelectGearFromUi(DriveGear.Neutral); }
        public void OnClickGearD1() { SelectGearFromUi(DriveGear.DriveLow); }
        public void OnClickGearD2() { SelectGearFromUi(DriveGear.DriveHigh); }

        public void OnClickPause() { RoverEvents.RaiseUiClick(); session?.TogglePause(); }
        public void OnClickRestart() { RoverEvents.RaiseUiClick(); session?.RestartSession(); }
        public void OnClickRecover()
        {
            RoverEvents.RaiseUiClick();
            if (rover != null && rover.ControlEnabled) rover.RecoverUpright();
        }

        private void SelectGearFromUi(DriveGear gear)
        {
            RoverEvents.RaiseUiClick();
            if (rover != null) rover.SetGear(gear);
        }

        private void RefreshGearVisuals(DriveGear gear)
        {
            if (gearBtnR != null) gearBtnR.color = gear == DriveGear.Reverse ? ColGearR : ColGearOff;
            if (gearBtnN != null) gearBtnN.color = gear == DriveGear.Neutral ? ColGearN : ColGearOff;
            if (gearBtnD1 != null) gearBtnD1.color = gear == DriveGear.DriveLow ? ColGearD1 : ColGearOff;
            if (gearBtnD2 != null) gearBtnD2.color = gear == DriveGear.DriveHigh ? ColGearD2 : ColGearOff;

            if (gearStatusText != null)
            {
                switch (gear)
                {
                    case DriveGear.Reverse:
                        gearStatusText.text = "ПРИВОД: R (НАЗАД)";
                        gearStatusText.color = new Color(1f, 0.45f, 0.4f);
                        break;
                    case DriveGear.Neutral:
                        gearStatusText.text = "ПРИВОД: ОТКЛ (N)";
                        gearStatusText.color = new Color(1f, 0.8f, 0.3f);
                        break;
                    case DriveGear.DriveLow:
                        gearStatusText.text = "ПРИВОД: D1 (ПОНИЖ.)";
                        gearStatusText.color = new Color(0.35f, 1f, 0.55f);
                        break;
                    default:
                        gearStatusText.text = "ПРИВОД: D2 (ВПЕРЁД)";
                        gearStatusText.color = new Color(0.35f, 0.92f, 1f);
                        break;
                }
            }
        }

        private void Update()
        {
            UpdateHorizonAndBars();
            UpdateRadar();

            if (_hapticFlashTimer > 0f) _hapticFlashTimer -= Time.unscaledDeltaTime;

            _textRefreshTimer -= Time.unscaledDeltaTime;
            if (_textRefreshTimer <= 0f)
            {
                _textRefreshTimer = 0.1f; // 10 Гц обновление строк для минимизации GC
                RefreshTexts();
            }
        }

        private void UpdateHorizonAndBars()
        {
            if (rover != null)
            {
                TelemetryFrame f = rover.Current;
                if (horizonLine != null)
                {
                    horizonLine.localRotation = Quaternion.Euler(0f, 0f, Mathf.Clamp(-f.Roll, -24f, 24f));
                    horizonLine.anchoredPosition = new Vector2(0f, Mathf.Clamp(-f.Pitch * 1.1f, -24f, 24f));
                }
                if (boostBadge != null) boostBadge.SetActive(rover.BoostActive);
            }

            if (systems != null)
            {
                if (healthFill != null)
                {
                    healthFill.fillAmount = systems.Health01;
                    healthFill.color = systems.Health01 <= 0.25f
                        ? new Color(1f, 0.2f, 0.18f)
                        : (systems.Health01 <= 0.55f ? new Color(1f, 0.72f, 0.18f) : new Color(0.25f, 0.95f, 0.50f));
                }
                if (batteryFill != null)
                {
                    batteryFill.fillAmount = systems.Battery01;
                    batteryFill.color = systems.Battery01 < 0.2f
                        ? new Color(1f, 0.25f, 0.2f)
                        : (systems.InShadow ? new Color(1f, 0.75f, 0.2f) : new Color(0.2f, 0.95f, 0.45f));
                }
                if (heatFill != null)
                {
                    heatFill.fillAmount = systems.Heat01;
                    heatFill.color = systems.Overheated
                        ? new Color(1f, 0.2f, 0.15f)
                        : Color.Lerp(new Color(0.25f, 0.8f, 1f), new Color(1f, 0.5f, 0.1f), systems.Heat01);
                }
                if (drillFill != null)
                    drillFill.fillAmount = systems.DrillProgress;
            }
        }

        private void UpdateRadar()
        {
            if (radarContainer == null || rover == null) return;

            Transform rt = rover.transform;
            Vector3 roverPos = rt.position;
            Vector3 fwd = rt.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            float yawRad = Mathf.Atan2(fwd.x, fwd.z);
            float cos = Mathf.Cos(yawRad);
            float sin = Mathf.Sin(yawRad);

            // Посадочный модуль на радаре
            if (landerBlip != null && landerTransform != null)
            {
                landerBlip.anchoredPosition = WorldToRadar(landerTransform.position - roverPos, cos, sin);
                Image li = landerBlip.GetComponent<Image>();
                if (li != null)
                {
                    bool ext = session != null && session.State == SessionState.Extraction;
                    li.color = ext
                        ? Color.Lerp(new Color(0.2f, 1f, 0.3f), Color.white, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7f))
                        : new Color(1f, 0.78f, 0.2f);
                }
            }

            // Анимация сонара на радаре
            if (sonarSweepCircle != null && systems != null)
            {
                sonarSweepCircle.gameObject.SetActive(systems.SonarActive);
                if (systems.SonarActive)
                {
                    float s = Mathf.Repeat(Time.time * 0.75f, 1f);
                    float px = s * (systems.config != null ? systems.config.sonarRange : 55f) / radarRangeMeters * radarRadiusPixels * 2f;
                    sonarSweepCircle.sizeDelta = new Vector2(px, px);
                }
            }

            // Объекты интереса
            int used = 0;
            if (blipPrefab != null)
            {
                for (int i = 0; i < AnomalyRegistry.Count; i++)
                {
                    IScannable sc = AnomalyRegistry.Get(i);
                    if (sc == null || sc.IsDepleted || sc.Data == null) continue;
                    if (!sc.IsDetected && !sc.Data.visibleOnRadarBeforeScan) continue;

                    Image img = GetPooledBlip(used++);
                    img.gameObject.SetActive(true);
                    img.rectTransform.anchoredPosition = WorldToRadar(sc.WorldPosition - roverPos, cos, sin);
                    float sz = sc.Data.blipSize;
                    img.rectTransform.sizeDelta = new Vector2(sz, sz);

                    switch (sc.Data.type)
                    {
                        case AnomalyType.CoreSample:
                            img.color = sc.IsDetected ? ColCoreDetected : ColCoreUndetected;
                            break;
                        case AnomalyType.CryoGeyser:
                            img.color = ColGeyser;
                            break;
                        default:
                            img.color = ColMeteor;
                            break;
                    }
                }
            }

            for (int i = used; i < _blipPool.Count; i++)
                _blipPool[i].gameObject.SetActive(false);
        }

        private Vector2 WorldToRadar(Vector3 delta, float cos, float sin)
        {
            float rx = delta.x * cos - delta.z * sin;
            float rz = delta.x * sin + delta.z * cos;
            Vector2 p = new Vector2(rx, rz) / Mathf.Max(10f, radarRangeMeters) * radarRadiusPixels;
            if (p.magnitude > radarRadiusPixels) p = p.normalized * radarRadiusPixels;
            return p;
        }

        private Image GetPooledBlip(int index)
        {
            while (_blipPool.Count <= index)
            {
                Image inst = Instantiate(blipPrefab, radarContainer);
                _blipPool.Add(inst);
            }
            return _blipPool[index];
        }

        private void RefreshTexts()
        {
            if (rover != null && speedText != null)
            {
                int kmh = Mathf.RoundToInt(rover.SpeedMetersPerSecond * 3.6f);
                speedText.text = $"{kmh} км/ч";
            }

            if (systems != null)
            {
                if (healthText != null)
                    healthText.text = $"КОРПУС (HP): {Mathf.RoundToInt(systems.Health01 * 100f)}%";
                if (batteryText != null)
                    batteryText.text = $"ЗАРЯД: {Mathf.RoundToInt(systems.Battery01 * 100f)}%";
                if (solarStateText != null)
                    solarStateText.text = systems.InShadow
                        ? "ТЕНЬ КРАТЕРА • ФАРЫ ВКЛ"
                        : "СОЛНЕЧНАЯ ЗАРЯДКА";

                if (drillHintText != null)
                {
                    if (rover != null && !rover.DriveEngaged && rover.input != null && rover.input.Throttle > 0.05f)
                        drillHintText.text = "ПРИВОД ОТКЛЮЧЁН — ВКЛЮЧИТЕ [D1/D2], РЫЧАГ ИЛИ [F]";
                    else if (systems.DrillActive)
                        drillHintText.text = $"БУРЕНИЕ КЕРНА: {Mathf.RoundToInt(systems.DrillProgress * 100f)}%";
                    else if (systems.CurrentDrillTarget != null && rover != null && rover.SpeedMetersPerSecond > 2.5f)
                        drillHintText.text = "ОСТАНОВИТЕСЬ ДЛЯ БУРЕНИЯ";
                    else if (systems.HasDrillTarget)
                        drillHintText.text = "УДЕРЖИВАЙТЕ [B / SPACE] — БУР";
                    else
                        drillHintText.text = "СОНАР: [X / E] • БУСТ: [A / SHIFT] • ПРИВОД: [F]";
                }
            }

            if (session != null)
            {
                if (samplesText != null)
                    samplesText.text = $"ОБРАЗЦЫ: {session.SamplesCollected} / {session.TotalSamples}";

                if (timerText != null)
                {
                    float t = session.State == SessionState.Extraction
                        ? session.ExtractionTimeRemaining
                        : session.MissionTimeRemaining;
                    int sec = Mathf.Max(0, Mathf.CeilToInt(t));
                    int m = sec / 60;
                    int s = sec % 60;
                    timerText.text = session.State == SessionState.Extraction
                        ? $"ЭВАКУАЦИЯ: {m:00}:{s:00}"
                        : $"МИССИЯ: {m:00}:{s:00}";
                }

                if (alertBannerText != null)
                {
                    if (session.State == SessionState.Extraction)
                    {
                        alertBannerText.text = "ВСЕ ОБРАЗЦЫ СОБРАНЫ! К ПОСАДОЧНОМУ МОДУЛЮ!";
                        alertBannerText.color = new Color(0.25f, 1f, 0.4f);
                    }
                    else if (systems != null && systems.CurrentAlert == AlertType.HullCritical)
                    {
                        alertBannerText.text = "КРИТИЧЕСКИЕ ПОВРЕЖДЕНИЯ КОРПУСА!";
                        alertBannerText.color = new Color(1f, 0.22f, 0.2f);
                    }
                    else if (systems != null && systems.CurrentAlert == AlertType.Overheat)
                    {
                        alertBannerText.text = "ПЕРЕГРЕВ СИЛОВОЙ УСТАНОВКИ!";
                        alertBannerText.color = new Color(1f, 0.35f, 0.2f);
                    }
                    else if (systems != null && systems.CurrentAlert == AlertType.BatteryCritical)
                    {
                        alertBannerText.text = "КРИТИЧЕСКИЙ РАЗРЯД БАТАРЕИ — НА СВЕТ!";
                        alertBannerText.color = new Color(1f, 0.7f, 0.2f);
                    }
                    else
                    {
                        alertBannerText.text = string.Empty;
                    }
                }
            }

            if (motion != null && debugTelemetryText != null)
            {
                string mode = motion.TestActive ? "ТЕСТ" : (motion.IsParked ? "ПАРКОВКА" : "АКТИВ");
                debugTelemetryText.text =
                    $"FUTURIFT [{mode}] {motion.Endpoint}\n" +
                    $"Pitch: {motion.OutputPitch:+0.0;-0.0;0.0}°  Roll: {motion.OutputRoll:+0.0;-0.0;0.0}°";
            }

            if (debugHapticText != null)
            {
                string hw = haptics != null ? haptics.StatusLabel : "SIM";
                debugHapticText.text = $"bHaptics [{hw}]: {_lastShownHaptic}";
                debugHapticText.color = _hapticFlashTimer > 0f
                    ? new Color(0.2f, 1f, 0.85f)
                    : new Color(0.75f, 0.85f, 0.95f);
            }
        }
    }
}
