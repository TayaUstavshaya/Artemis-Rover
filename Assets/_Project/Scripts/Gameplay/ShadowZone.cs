using System.Collections.Generic;
using UnityEngine;

namespace ArtemisRover
{
    /// <summary>
    /// Зона глубокой тени (кратер): внутри неё ровер не получает солнечной энергии, быстрее садится батарея,
    /// включаются фары. Проверка точки без триггер-коллбэков — работает и после телепортации ровера.
    /// </summary>
    public class ShadowZone : MonoBehaviour
    {
        private static readonly List<ShadowZone> Zones = new List<ShadowZone>(16);

        [Min(1f)] public float radius = 28f;
        [Tooltip("Высота цилиндра зоны над её центром, м")]
        public float height = 12f;

        public static void ClearAll() { Zones.Clear(); }

        private void OnEnable() { if (!Zones.Contains(this)) Zones.Add(this); }
        private void OnDisable() { Zones.Remove(this); }

        public static bool IsInAnyZone(Vector3 p)
        {
            for (int i = 0; i < Zones.Count; i++)
            {
                ShadowZone z = Zones[i];
                Vector3 c = z.transform.position;
                if (p.y > c.y + z.height || p.y < c.y - z.height) continue;
                if (p.FlatDistanceSqr(c) <= z.radius * z.radius) return true;
            }
            return false;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.1f, 0.1f, 0.4f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, radius);
        }
    }
}
