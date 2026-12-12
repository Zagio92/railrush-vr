using UnityEngine;

namespace RailRush.Modes
{
    /// <summary>Opción de realidad mixta de Ajustes: apagada (modo inmersivo), pista sobre la mesa real o sobre el suelo real.</summary>
    public enum MixedRealityChoice
    {
        Apagada = 0,
        Mesa = 1,
        Suelo = 2,
    }

    /// <summary>Lo que eligió el jugador en Ajustes (se guarda en PlayerPrefs).</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class MixedRealityPrefs
    {
        const string Pref = "railrush_realidad_mixta";

        public static MixedRealityChoice Current
        {
            get
            {
                int v = PlayerPrefs.GetInt(Pref, 0);
                return v >= 0 && v <= 2 ? (MixedRealityChoice)v : MixedRealityChoice.Apagada;
            }
            set
            {
                PlayerPrefs.SetInt(Pref, (int)value);
                PlayerPrefs.Save();
            }
        }

        public static bool Enabled => Current != MixedRealityChoice.Apagada;
    }
}
