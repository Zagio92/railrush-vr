using RailRush.Cars;
using RailRush.Track;
using UnityEngine;
using static RailRush.Util.Loc;

namespace RailRush.Race
{
    public enum Medal
    {
        Ninguna = 0,
        Bronce = 1,
        Plata = 2,
        Oro = 3,
    }

    /// <summary>Tiempos de vuelta que dan cada medalla en un circuito.</summary>
    public struct MedalTimes
    {
        public float ideal;
        public float gold, silver, bronze;

        public Medal For(float lapTime)
        {
            if (lapTime <= 0f) return Medal.Ninguna;
            if (lapTime <= gold) return Medal.Oro;
            if (lapTime <= silver) return Medal.Plata;
            if (lapTime <= bronze) return Medal.Bronce;
            return Medal.Ninguna;
        }

        public float TimeFor(Medal m) => m switch
        {
            Medal.Oro => gold,
            Medal.Plata => silver,
            Medal.Bronce => bronze,
            _ => -1f,
        };
    }

    /// <summary>
    /// Medallas de la contrarreloj. Los tiempos se calculan a partir de la "vuelta ideal": la que daría
    /// un piloto perfecto con la misma física del coche (a fondo en las rectas, frenando justo a tiempo
    /// y pasando cada curva en el límite exacto del agarre). Así cualquier circuito nuevo tiene sus
    /// medallas sin ajustarlas a mano, y si se cambia la física del coche, las medallas la siguen.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class Medals
    {
        /// <summary>Margen sobre la vuelta ideal para cada medalla (1,08 = un 8 % más lenta).</summary>
        public static float GoldFactor = 1.08f, SilverFactor = 1.18f, BronzeFactor = 1.32f;

        public static MedalTimes For(TrackPath path, CarSpec spec)
        {
            float ideal = float.MaxValue;
            // El carril más rápido (sin cambiar de carril) marca la referencia.
            for (int lane = 0; lane < path.Layout.LaneCount; lane++)
                ideal = Mathf.Min(ideal, IdealLap(path, spec, path.Layout.LaneOffset(lane)));
            return new MedalTimes
            {
                ideal = ideal,
                gold = ideal * GoldFactor,
                silver = ideal * SilverFactor,
                bronze = ideal * BronzeFactor,
            };
        }

        /// <summary>
        /// Tiempo de una vuelta lanzada perfecta por un carril (segundos). Perfil de velocidad clásico:
        /// límite de cada punto por agarre, pasada hacia delante acelerando a fondo y pasada hacia atrás
        /// frenando con el freno motor, dando dos vueltas para que el final enlace con el principio.
        /// </summary>
        public static float IdealLap(TrackPath path, CarSpec spec, float laneOffset, float step = 0.01f)
        {
            int n = Mathf.Max(8, Mathf.CeilToInt(path.Length / step));
            float ds = path.Length / n;
            var limit = new float[n];
            var dl = new float[n];
            var slope = new float[n];
            for (int i = 0; i < n; i++)
            {
                var smp = path.Evaluate(i * ds);
                float k = path.LaneK(smp, laneOffset);
                limit[i] = Mathf.Min(spec.maxSpeed, SlotCarPhysics.CornerSpeedLimit(k, spec, smp.bankDeg, Tires.PieceGrip(path.Pieces[smp.pieceIndex].piece, spec)));
                // Metros recorridos por el carril en este tramo de línea central.
                dl[i] = ds * Mathf.Max(0.05f, 1f + path.LaneLateral(smp, laneOffset) * smp.curvature);
                slope[i] = SlotCarPhysics.SlopeAccel(smp.forward);
            }

            var v = new float[n];
            for (int i = 0; i < n; i++) v[i] = limit[i];

            // Hacia atrás: hay que llegar a cada punto ya frenado (freno motor: a = −brakeRate·v − drag·v²).
            for (int pass = 0; pass < 2; pass++)
                for (int i = n - 1; i >= 0; i--)
                {
                    float next = v[(i + 1) % n];
                    float allowed = next + (spec.BrakeRateEff + spec.drag * next) * dl[i];
                    v[i] = Mathf.Min(v[i], allowed);
                }

            // Hacia delante: a fondo desde cada punto (a = accelRate·(vmax − v) − drag·v²).
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < n; i++)
                {
                    float cur = Mathf.Max(0.05f, v[i]);
                    // Con la gravedad: las subidas (rizos, puentes) frenan y las bajadas empujan.
                    float a = Mathf.Max(0f, SlotCarPhysics.LongitudinalAccel(cur, 1f, spec)) + slope[i];
                    float reach = Mathf.Max(0.05f, cur + a * dl[i] / cur);
                    int j = (i + 1) % n;
                    v[j] = Mathf.Min(v[j], reach);
                }

            float time = 0f;
            for (int i = 0; i < n; i++)
            {
                float avg = 0.5f * (v[i] + v[(i + 1) % n]);
                time += dl[i] / Mathf.Max(0.05f, avg);
            }
            return time;
        }

        static string Key(string trackId) => "railrush_medalla_" + trackId;

        public static Medal Earned(string trackId) => (Medal)PlayerPrefs.GetInt(Key(trackId), 0);

        /// <summary>Guarda la medalla si mejora la que ya había. Devuelve true si es nueva.</summary>
        public static bool Award(string trackId, Medal m)
        {
            if (m <= Earned(trackId)) return false;
            PlayerPrefs.SetInt(Key(trackId), (int)m);
            PlayerPrefs.Save();
            return true;
        }

        public static string Name(Medal m) => m switch
        {
            Medal.Oro => T("oro"),
            Medal.Plata => T("plata"),
            Medal.Bronce => T("bronce"),
            _ => T("ninguna"),
        };

        public static Color ColorOf(Medal m) => m switch
        {
            Medal.Oro => new Color(1f, 0.78f, 0.15f),
            Medal.Plata => new Color(0.82f, 0.85f, 0.9f),
            Medal.Bronce => new Color(0.85f, 0.5f, 0.25f),
            _ => new Color(0.45f, 0.48f, 0.55f),
        };
    }
}
