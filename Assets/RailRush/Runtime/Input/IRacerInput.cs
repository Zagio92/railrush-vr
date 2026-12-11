namespace RailRush.Input
{
    /// <summary>
    /// Lo que un piloto (jugador o IA) le pide a su coche en cada frame.
    /// El coche no sabe quién lo conduce: así la IA, el jugador local y, en el futuro,
    /// un jugador en red usan el mismo coche.
    /// </summary>
    public interface IRacerInput
    {
        /// <summary>Gatillo de 0 (suelto) a 1 (a fondo), ya con la curva de respuesta aplicada.</summary>
        float Throttle { get; }

        /// <summary>Verdadero en el frame en que se pide preparar el cambio de carril (B / Y).</summary>
        bool LaneChangePressed { get; }

        /// <summary>Verdadero en el frame en que se pide recolocar el coche (A / X).</summary>
        bool ResetPressed { get; }

        /// <summary>Se llama una vez por frame antes de leer los valores.</summary>
        void Tick(float deltaTime);
    }
}
