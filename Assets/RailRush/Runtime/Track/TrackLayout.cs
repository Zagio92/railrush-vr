using System.Collections.Generic;
using UnityEngine;

namespace RailRush.Track
{
    /// <summary>
    /// Un circuito: lista ordenada de piezas más las medidas comunes de la pista.
    /// Se puede crear como asset (Create > RailRush > Circuito) o desde código
    /// (ver <see cref="TrackLibrary"/>). El futuro editor de pistas producirá uno de estos.
    /// </summary>
    /// <summary>Superficie de la pista. En tierra y nieve la pista está cubierta de polvo (Colacao o harina).</summary>
    public enum TrackSurface
    {
        Asfalto = 0,
        Tierra = 1,
        Nieve = 2,
    }

    [CreateAssetMenu(menuName = "RailRush/Circuito", fileName = "NuevoCircuito")]
    public class TrackLayout : ScriptableObject
    {
        public string trackId = "nuevo";
        public string displayName = "Nuevo circuito";

        [Tooltip("Ancho total de la pista en metros (0,156 por cada 2 carriles, escala ~1:32).")]
        public float trackWidth = 0.156f;

        [Tooltip("Número de carriles: 2 o 4. Con 4, los cambios de carril cruzan 1↔2 y 3↔4.")]
        public int laneCount = 2;

        [Tooltip("Distancia entre los dos carriles (ranuras) en metros.")]
        public float laneSpacing = 0.078f;

        [Tooltip("Radios de la línea central para las curvas 1 a 4, en metros.")]
        public float[] curveRadii = { 0.20f, 0.33f, 0.46f, 0.59f };

        [Tooltip("Superficie: asfalto, o tierra/nieve (polvo sobre la pista, menos agarre y surcos al pasar).")]
        public TrackSurface surface = TrackSurface.Asfalto;

        [Tooltip("Rally: se corre solo contra el crono (sin rivales de la IA).")]
        public bool rally;

        [Tooltip("Escenario modelado en el que va la pista (p. ej. \"Bosque\", ver ForestScenery). Vacío = tablero liso con la ambientación de siempre.")]
        public string sceneModel = "";

        /// <summary>
        /// Altura del suelo del escenario en (x, z) locales de la pista (null = tablero liso, y = 0). La usan los laterales
        /// de la pista y los pilares de los puentes, que bajan hasta el terreno.
        /// </summary>
        [System.NonSerialized] public System.Func<float, float, float> ground;

        /// <summary>Sitio fijo del helipuerto del comisario (x, z locales), para escenarios modelados con su claro preparado.</summary>
        [System.NonSerialized] public Vector2? helipad;

        public List<TrackPiece> pieces = new List<TrackPiece>();

        public int LaneCount => Mathf.Max(2, laneCount);

        /// <summary>Desplazamiento lateral (positivo = derecha) del carril indicado (0 = el de más a la izquierda).</summary>
        public float LaneOffset(int lane) => (Mathf.Clamp(lane, 0, LaneCount - 1) - (LaneCount - 1) * 0.5f) * laneSpacing;

        /// <summary>Carril al que lleva un cambio de carril: los carriles van por parejas (0↔1, 2↔3).</summary>
        public int CrossLane(int lane) => Mathf.Min(lane ^ 1, LaneCount - 1);

        /// <summary>Radio de la línea central de una curva: el libre si lo tiene, si no el estándar 1-4.</summary>
        public float RadiusOf(TrackPiece piece) => piece.radius > 0f ? piece.radius : Radius(piece.radiusIndex);

        public float Radius(int radiusIndex)
        {
            int i = Mathf.Clamp(radiusIndex, 1, curveRadii.Length) - 1;
            return curveRadii[i];
        }
    }
}
