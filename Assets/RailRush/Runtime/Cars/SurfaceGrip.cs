using RailRush.Track;
using UnityEngine;
using static RailRush.Util.Loc;

namespace RailRush.Cars
{
    /// <summary>
    /// Agarre según la superficie del rally. Sobre tierra (Colacao) o nieve (harina) los neumáticos agarran menos y
    /// el coche derrapa más antes de salirse; el imán sigue igual (va bajo la pista), así que se nota sobre todo en
    /// las curvas y en la cola, que se abre antes.
    /// </summary>
    public static class SurfaceGrip
    {
        public static void Apply(CarSpec spec, TrackSurface surface)
        {
            switch (surface)
            {
                case TrackSurface.Tierra:
                    spec.tireGrip *= 0.85f; // el resto lo pone el polvo que pisa (SurfacePowder)
                    spec.slideMargin *= 1.6f;
                    spec.rearPeakSlip *= 1.35f;
                    spec.rearSlidingGrip = Mathf.Min(spec.rearSlidingGrip, 0.85f);
                    spec.slideDecel *= 0.8f;
                    break;
                case TrackSurface.Nieve:
                    spec.tireGrip *= 0.68f;
                    spec.slideMargin *= 1.9f;
                    spec.rearPeakSlip *= 1.6f;
                    spec.rearSlidingGrip = Mathf.Min(spec.rearSlidingGrip, 0.8f);
                    spec.slideDecel *= 0.7f;
                    spec.accelRate *= 0.85f; // patina al acelerar
                    break;
            }
        }

        public static string Name(TrackSurface s) => s switch
        {
            TrackSurface.Tierra => T("tierra"),
            TrackSurface.Nieve => T("nieve"),
            _ => T("asfalto"),
        };
    }
}
