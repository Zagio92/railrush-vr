using System.Collections.Generic;
using UnityEngine;

namespace RailRush.Modes
{
    public enum GameMode
    {
        Inmersivo,
        RealidadMixta,
    }

    /// <summary>Un sitio desde donde mirar la pista (un lado de la mesa).</summary>
    public struct ViewSpot
    {
        public Vector3 floorPosition;
        public float yaw; // mirando hacia el centro de la mesa
    }

    /// <summary>
    /// Dónde vive la pista: una superficie (mesa o suelo) con su pose y tamaño, y los puntos de vista
    /// alrededor. El modo inmersivo la construye en una sala virtual; el de realidad mixta la sacará
    /// de la mesa real detectada con MR Utility Kit. El resto del juego no distingue entre ambos.
    /// </summary>
    public interface IPlayArea
    {
        GameMode Mode { get; }
        /// <summary>Transform sobre cuya cara superior se apoya la pista (Y arriba).</summary>
        Transform Surface { get; }
        /// <summary>Tamaño útil de la superficie en metros (X = ancho, Y = fondo).</summary>
        Vector2 SurfaceSize { get; }
        IReadOnlyList<ViewSpot> ViewSpots { get; }
        /// <summary>Sube o baja la superficie (para jugar sentado o de pie). Puede no hacer nada.</summary>
        void AdjustHeight(float delta);
    }
}
