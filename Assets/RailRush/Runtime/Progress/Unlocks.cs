using RailRush.Race;
using RailRush.Track;

namespace RailRush.Progress
{
    /// <summary>
    /// Circuitos que se desbloquean jugando (juego base). El rally (decidido por Sergio: se desbloquea jugando):
    /// el de asfalto con 3 retos cumplidos en cualquier circuito; el de tierra con una medalla en el de asfalto;
    /// el de nieve con una medalla en el de tierra.
    /// </summary>
    public static class Unlocks
    {
        public const int RetosParaRally = 3;

        public static bool IsUnlocked(TrackChoice c) => DevFlags.UnlockAll || c switch
        {
            TrackChoice.RallyAsfalto => Progression.Data.challenges.Count >= RetosParaRally,
            TrackChoice.RallyTierra => Medals.Earned(TrackLibrary.Id(TrackChoice.RallyAsfalto)) != Medal.Ninguna,
            TrackChoice.RallyNieve => Medals.Earned(TrackLibrary.Id(TrackChoice.RallyTierra)) != Medal.Ninguna,
            _ => true,
        };

        /// <summary>Qué falta para desbloquearlo (texto para el menú).</summary>
        public static string Requirement(TrackChoice c) => c switch
        {
            TrackChoice.RallyAsfalto => $"Cumple {RetosParaRally} retos ({Progression.Data.challenges.Count}/{RetosParaRally})",
            TrackChoice.RallyTierra => "Consigue una medalla en el Rally (asfalto)",
            TrackChoice.RallyNieve => "Consigue una medalla en el Rally (tierra)",
            _ => "",
        };
    }
}
