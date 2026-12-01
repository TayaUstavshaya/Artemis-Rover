using System.Collections.Generic;
using UnityEngine;

namespace ArtemisRover
{
    /// <summary>Реестр обнаруживаемых объектов (для радара, сонара, бура, аудио). Без аллокаций при обходе.</summary>
    public static class AnomalyRegistry
    {
        private static readonly List<IScannable> Items = new List<IScannable>(64);

        public static int Count => Items.Count;
        public static IScannable Get(int index) { return Items[index]; }

        public static void Register(IScannable s)
        {
            if (s != null && !Items.Contains(s)) Items.Add(s);
        }

        public static void Unregister(IScannable s) { Items.Remove(s); }
        public static void Clear() { Items.Clear(); }
    }
}
