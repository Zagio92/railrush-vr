using RailRush.Track;
using UnityEngine;
using static RailRush.Util.Loc;

namespace RailRush.Cars
{
    /// <summary>
    /// Compuestos de neumático (pedido de Sergio: que se note mucho la diferencia de agarre según la superficie).
    /// Los valores fijos: no reordenar (se guardan en PlayerPrefs).
    /// </summary>
    public enum TireCompound
    {
        /// <summary>De serie: equilibrado en todo.</summary>
        Estandar = 0,
        /// <summary>Goma blanda lisa: el rey del asfalto, un patín en polvo y nieve.</summary>
        Blando = 1,
        /// <summary>Tacos de rally: muerde el polvo, pierde en asfalto.</summary>
        Tacos = 2,
        /// <summary>Clavos: hechos para la nieve; en asfalto resbalan.</summary>
        Clavos = 3,
    }

    /// <summary>Agarre de cada compuesto según la superficie y en los tramos superdeslizantes.</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class Tires
    {
        public static readonly TireCompound[] All = { TireCompound.Estandar, TireCompound.Blando, TireCompound.Tacos, TireCompound.Clavos };

        /// <summary>Agarre del tramo superdeslizante respecto al normal, con neumático de serie.</summary>
        public const float SlickBaseGrip = 0.45f;

        public static string Name(TireCompound c) => c switch
        {
            TireCompound.Blando => T("Blando"),
            TireCompound.Tacos => T("Tacos"),
            TireCompound.Clavos => T("Clavos"),
            _ => T("Estándar"),
        };

        public static string Description(TireCompound c) => c switch
        {
            TireCompound.Blando => T("Goma blanda: el más rápido en asfalto y superdeslizante; en tierra y nieve, un patín."),
            TireCompound.Tacos => T("Tacos de rally: muerde el Colacao y aparta el polvo; en asfalto pierde agarre."),
            TireCompound.Clavos => T("Clavos: imbatible en la nieve; en asfalto resbala y avisa poco."),
            _ => T("De serie: equilibrado en todas las superficies."),
        };

        /// <summary>Multiplicador del agarre de los neumáticos según la superficie del circuito.</summary>
        public static float SurfaceFactor(TireCompound c, TrackSurface s)
        {
            switch (s)
            {
                case TrackSurface.Tierra:
                    return c switch { TireCompound.Blando => 0.78f, TireCompound.Tacos => 1.32f, TireCompound.Clavos => 1.08f, _ => 1f };
                case TrackSurface.Nieve:
                    return c switch { TireCompound.Blando => 0.72f, TireCompound.Tacos => 1.15f, TireCompound.Clavos => 1.48f, _ => 1f };
                default:
                    return c switch { TireCompound.Blando => 1.18f, TireCompound.Tacos => 0.86f, TireCompound.Clavos => 0.8f, _ => 1f };
            }
        }

        /// <summary>Agarre en un tramo superdeslizante (respecto al normal de esa superficie).</summary>
        public static float SlickFactor(TireCompound c) => SlickBaseGrip * c switch
        {
            TireCompound.Blando => 1.25f,
            TireCompound.Tacos => 0.85f,
            TireCompound.Clavos => 0.8f,
            _ => 1f,
        };

        /// <summary>Cuánto le afecta el polvo del rally (1 = todo; los tacos lo apartan y lo notan menos).</summary>
        public static float PowderSensitivity(TireCompound c) => c switch
        {
            TireCompound.Tacos => 0.45f,
            TireCompound.Clavos => 0.7f,
            TireCompound.Blando => 1.3f,
            _ => 1f,
        };

        /// <summary>Aplica el compuesto al coche para la superficie del circuito (después de SurfaceGrip.Apply).</summary>
        public static void Apply(CarSpec spec, TireCompound c, TrackSurface s)
        {
            spec.tires = c;
            float f = SurfaceFactor(c, s);
            spec.tireGrip *= f;
            // Fuera de su terreno, el neumático avisa menos: la zona de derrape se estrecha (y al revés).
            spec.slideMargin *= Mathf.Lerp(0.8f, 1.15f, Mathf.InverseLerp(0.75f, 1.3f, f));
            if (c == TireCompound.Blando && s == TrackSurface.Asfalto) spec.rearSlidingGrip = Mathf.Max(spec.rearSlidingGrip, 0.95f);
        }

        /// <summary>Multiplicador de agarre de los neumáticos en una pieza (1 salvo en los superdeslizantes).</summary>
        public static float PieceGrip(TrackPiece piece, CarSpec spec) => piece.slippery ? SlickFactor(spec.tires) : 1f;

        // ---- Elección del jugador, por coche ----

        static string Pref(CarModelChoice car) => "railrush_neumaticos_" + (int)car;

        public static TireCompound Chosen(CarModelChoice car)
        {
            int v = PlayerPrefs.GetInt(Pref(car), (int)TireCompound.Estandar);
            return System.Array.IndexOf(All, (TireCompound)v) >= 0 ? (TireCompound)v : TireCompound.Estandar;
        }

        public static void Choose(CarModelChoice car, TireCompound c)
        {
            PlayerPrefs.SetInt(Pref(car), (int)c);
            PlayerPrefs.Save();
        }

        /// <summary>Compuesto recomendado para una superficie (el de más agarre).</summary>
        public static TireCompound Best(TrackSurface s)
        {
            var best = TireCompound.Estandar;
            foreach (var c in All) if (SurfaceFactor(c, s) > SurfaceFactor(best, s)) best = c;
            return best;
        }
    }
}
