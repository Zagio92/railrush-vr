using System.Collections.Generic;
using UnityEngine;

namespace RailRush.Race
{
    /// <summary>
    /// Parrilla de salida con varios coches por carril (como en el vídeo de Carrera Digital: 5 coches en 2 carriles).
    /// Los coches salen en filas, una plaza por carril y fila, separadas "spacing" metros. El jugador sale el último
    /// de su carril (a remontar); los rivales ocupan el resto de plazas desde la pole.
    /// </summary>
    public static class StartingGrid
    {
        public struct Slot
        {
            public int lane;
            /// <summary>Metros por detrás de la meta.</summary>
            public float back;
            /// <summary>Puesto de salida (1 = pole).</summary>
            public int position;
        }

        /// <summary>Plazas de salida: la primera es la del jugador y las demás, las de los rivales (en orden).</summary>
        public static List<Slot> Build(int cars, int lanes, int playerLane, float spacing)
        {
            var result = new List<Slot>();
            lanes = Mathf.Max(1, lanes);
            cars = Mathf.Max(1, cars);
            playerLane = Mathf.Clamp(playerLane, 0, lanes - 1);
            int rows = (cars + lanes - 1) / lanes;
            // Fila 0 sobre la línea; cada fila, "spacing" más atrás.
            var player = new Slot { lane = playerLane, back = (rows - 1) * spacing };
            result.Add(player);
            for (int row = 0; row < rows && result.Count < cars; row++)
            for (int lane = 0; lane < lanes && result.Count < cars; lane++)
            {
                if (row == rows - 1 && lane == playerLane) continue;
                result.Add(new Slot { lane = lane, back = row * spacing });
            }
            // Puestos de salida: por fila y, en la misma fila, por carril.
            var order = new List<int>();
            for (int i = 0; i < result.Count; i++) order.Add(i);
            order.Sort((a, b) =>
            {
                int byRow = result[a].back.CompareTo(result[b].back);
                return byRow != 0 ? byRow : result[a].lane.CompareTo(result[b].lane);
            });
            for (int p = 0; p < order.Count; p++)
            {
                var s = result[order[p]];
                s.position = p + 1;
                result[order[p]] = s;
            }
            return result;
        }

        /// <summary>Opciones de coches en pista para un circuito: de uno por carril hasta 6.</summary>
        public static int[] CarOptions(int lanes)
        {
            var list = new List<int>();
            for (int n = Mathf.Max(2, lanes); n <= Mathf.Max(6, lanes); n++) list.Add(n);
            return list.ToArray();
        }
    }
}
