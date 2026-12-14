using System.Collections.Generic;
using UnityEngine;
using static RailRush.Util.Loc;

namespace RailRush.Race
{
    /// <summary>
    /// Clasificación de la carrera, la misma para el tablón, la Race TV y las monedas:
    /// más vueltas delante; con las mismas vueltas, el que ya terminó y antes, y si no, el que más ha avanzado.
    /// Así funciona también en las carreras por tiempo, donde cada coche termina al cruzar la meta tras el final.
    /// </summary>
    public static class RaceStandings
    {
        public static int Compare(Racer a, Racer b)
        {
            int byLaps = b.LapsCompleted.CompareTo(a.LapsCompleted);
            if (byLaps != 0) return byLaps;
            if (a.Finished != b.Finished) return a.Finished ? -1 : 1;
            if (a.Finished) return a.TotalTime.CompareTo(b.TotalTime);
            int byProgress = b.Progress.CompareTo(a.Progress);
            if (byProgress != 0) return byProgress;
            return a.GridPosition.CompareTo(b.GridPosition);
        }

        /// <summary>Rellena "order" con los pilotos ordenados (no toca la lista original).</summary>
        public static void Sort(IReadOnlyList<Racer> racers, List<Racer> order)
        {
            order.Clear();
            if (racers == null) return;
            order.AddRange(racers);
            // Inserción estable: con la carrera parada (parrilla), se respeta el orden de salida.
            for (int i = 1; i < order.Count; i++)
            {
                var r = order[i];
                int j = i - 1;
                while (j >= 0 && Compare(order[j], r) > 0)
                {
                    order[j + 1] = order[j];
                    j--;
                }
                order[j + 1] = r;
            }
        }

        /// <summary>Puesto (1 = primero) de un piloto.</summary>
        public static int PositionOf(IReadOnlyList<Racer> racers, Racer r)
        {
            int pos = 1;
            foreach (var o in racers)
                if (o != r && Compare(o, r) < 0) pos++;
            return pos;
        }

        /// <summary>
        /// Diferencia con el líder para las pantallas: "+1,234" (segundos al pasar por meta en la misma vuelta)
        /// o "+2 V" si va doblado. Vacío para el líder o si aún no hay referencia.
        /// </summary>
        public static string Gap(Racer leader, Racer r)
        {
            if (leader == null || r == leader) return "";
            float lapLength = r.Car != null && r.Car.Path != null ? r.Car.Path.Length : 0f;
            // Doblado: el líder le saca una vuelta entera o más.
            if (lapLength > 0f && leader.Progress - r.Progress >= lapLength)
                return F("+{0} V", Mathf.FloorToInt((leader.Progress - r.Progress) / lapLength));
            // Si no, segundos entre los dos al cruzar la meta en la última vuelta que han hecho ambos.
            int lap = Mathf.Min(r.LapsCompleted, leader.LapsCompleted);
            if (lap <= 0) return "";
            float a = leader.LapStamp(lap), b = r.LapStamp(lap);
            if (a < 0f || b < 0f) return "";
            return "+" + Mathf.Max(0f, b - a).ToString("0.000");
        }
    }
}
