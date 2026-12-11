using RailRush.Race;
using RailRush.Track;
using static RailRush.Util.Loc;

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
            TrackChoice.RallyAsfalto => F("Cumple {0} retos ({1}/{0})", RetosParaRally, Progression.Data.challenges.Count),
            TrackChoice.RallyTierra => T("Consigue una medalla en el Rally (asfalto)"),
            TrackChoice.RallyNieve => T("Consigue una medalla en el Rally (tierra)"),
            _ => "",
        };
    }
}
