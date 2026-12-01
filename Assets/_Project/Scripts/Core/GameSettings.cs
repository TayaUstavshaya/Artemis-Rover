using System;
using UnityEngine;

namespace ArtemisRover
{
    /// <summary>Пользовательские настройки (PlayerPrefs). Доступны из UI главного меню в билде.</summary>
    public static class GameSettings
    {
        public const string KeyIp = "Futurift.Ip";
        public const string KeyPort = "Futurift.Port";
        public const string KeyVolume = "Artemis.Volume";
        public const string KeyHaptics = "Artemis.HapticIntensity";
        public const string KeyMotion = "Artemis.MotionIntensity";

        public const string DefaultIp = "127.0.0.1";
        public const int DefaultPort = 6065;

        public static event Action OnChanged;

        public static string FuturiftIp
        {
            get => PlayerPrefs.GetString(KeyIp, DefaultIp);
            set { PlayerPrefs.SetString(KeyIp, value); PlayerPrefs.Save(); OnChanged?.Invoke(); }
        }

        public static int FuturiftPort
        {
            get => PlayerPrefs.GetInt(KeyPort, DefaultPort);
            set { PlayerPrefs.SetInt(KeyPort, value); PlayerPrefs.Save(); OnChanged?.Invoke(); }
        }

        public static float MasterVolume
        {
            get => PlayerPrefs.GetFloat(KeyVolume, 0.8f);
            set { PlayerPrefs.SetFloat(KeyVolume, Mathf.Clamp01(value)); OnChanged?.Invoke(); }
        }

        public static float HapticIntensity
        {
            get => PlayerPrefs.GetFloat(KeyHaptics, 0.8f);
            set { PlayerPrefs.SetFloat(KeyHaptics, Mathf.Clamp01(value)); OnChanged?.Invoke(); }
        }

        public static float MotionIntensity
        {
            get => PlayerPrefs.GetFloat(KeyMotion, 1f);
            set { PlayerPrefs.SetFloat(KeyMotion, Mathf.Clamp(value, 0f, 1f)); OnChanged?.Invoke(); }
        }

        public static void Save() { PlayerPrefs.Save(); }

        /// <summary>Лунная гравитация. Вызывается при старте проекта.</summary>
        public static readonly Vector3 LunarGravity = new Vector3(0f, -1.62f, 0f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ApplyLunarGravity()
        {
            Physics.gravity = LunarGravity;
        }
    }
}
