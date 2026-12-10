using System.Collections.Generic;
using UnityEngine;

namespace RailRush.Track
{
    /// <summary>
    /// Un circuito: lista ordenada de piezas más las medidas comunes de la pista.
    /// Se puede crear como asset (Create > RailRush > Circuito) o desde código
    /// (ver <see cref="TrackLibrary"/>). El futuro editor de pistas producirá uno de estos.
    /// </summary>
    [CreateAssetMenu(menuName = "RailRush/Circuito", fileName = "NuevoCircuito")]
    public class TrackLayout : ScriptableObject
    {
        public string trackId = "nuevo";
        public string displayName = "Nuevo circuito";

        [Tooltip("Ancho total de la pista en metros (2 carriles, escala ~1:32).")]
        public float trackWidth = 0.156f;

        [Tooltip("Distancia entre los dos carriles (ranuras) en metros.")]
        public float laneSpacing = 0.078f;

        [Tooltip("Radios de la línea central para las curvas 1 a 4, en metros.")]
        public float[] curveRadii = { 0.20f, 0.33f, 0.46f, 0.59f };

        public List<TrackPiece> pieces = new List<TrackPiece>();

        public int LaneCount => 2;

        /// <summary>Desplazamiento lateral (positivo = derecha) del carril indicado.</summary>
        public float LaneOffset(int lane) => (lane == 0 ? -0.5f : 0.5f) * laneSpacing;

        /// <summary>Radio de la línea central de una curva: el libre si lo tiene, si no el estándar 1-4.</summary>
        public float RadiusOf(TrackPiece piece) => piece.radius > 0f ? piece.radius : Radius(piece.radiusIndex);

        public float Radius(int radiusIndex)
        {
            int i = Mathf.Clamp(radiusIndex, 1, curveRadii.Length) - 1;
            return curveRadii[i];
        }
    }
}
