namespace RailRush.Progress
{
    /// <summary>
    /// Interruptores de desarrollo. QUITAR O PONER A false ANTES DE PUBLICAR (está anotado en Docs/CREDITOS.md,
    /// "Pendiente antes de publicar").
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class DevFlags
    {
        /// <summary>
        /// Todo desbloqueado para probar (pedido de Sergio, 2026-12-11): circuitos del rally abiertos y mejoras del
        /// garaje gratis. No toca el progreso guardado: al apagarlo todo vuelve a estar como lo dejó el jugador.
        /// </summary>
        public static bool UnlockAll = true;
    }
}
