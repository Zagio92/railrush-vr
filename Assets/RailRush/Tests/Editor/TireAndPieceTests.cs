using NUnit.Framework;
using RailRush.Cars;
using RailRush.Track;
using UnityEngine;

namespace RailRush.Tests
{
    /// <summary>Neumáticos por superficie, tramos superdeslizantes, peralte y el Circuito del Ocho (cruce + rizo).</summary>
    public class TireAndPieceTests
    {
        [Test]
        public void CadaSuperficieTieneSuNeumatico()
        {
            Assert.AreEqual(TireCompound.Blando, Tires.Best(TrackSurface.Asfalto));
            Assert.AreEqual(TireCompound.Tacos, Tires.Best(TrackSurface.Tierra));
            Assert.AreEqual(TireCompound.Clavos, Tires.Best(TrackSurface.Nieve));
            // La diferencia se tiene que notar: el mejor y el peor de cada superficie, al menos un 40 % de agarre.
            foreach (var s in new[] { TrackSurface.Asfalto, TrackSurface.Tierra, TrackSurface.Nieve })
            {
                float min = float.MaxValue, max = 0f;
                foreach (var c in Tires.All) { min = Mathf.Min(min, Tires.SurfaceFactor(c, s)); max = Mathf.Max(max, Tires.SurfaceFactor(c, s)); }
                Assert.Greater(max / min, 1.4f, s.ToString());
            }
        }

        [Test]
        public void ApplyMultiplicaElAgarre()
        {
            var spec = new CarSpec();
            float baseGrip = spec.tireGrip;
            Tires.Apply(spec, TireCompound.Clavos, TrackSurface.Nieve);
            Assert.AreEqual(TireCompound.Clavos, spec.tires);
            Assert.That(spec.tireGrip, Is.EqualTo(baseGrip * 1.48f).Within(1e-4f));
        }

        [Test]
        public void SuperdeslizanteYPeralte_CambianLaVelocidadDePaso()
        {
            var spec = new CarSpec();
            const float k = 1f / 0.5f;
            float normal = SlotCarPhysics.CornerSpeedLimit(k, spec, 0f, 1f);
            float slick = SlotCarPhysics.CornerSpeedLimit(k, spec, 0f, Tires.SlickFactor(TireCompound.Estandar));
            float banked = SlotCarPhysics.CornerSpeedLimit(k, spec, 15f, 1f);
            Assert.Less(slick, normal);
            Assert.Greater(banked, normal);
            // En el superdeslizante, la goma blanda agarra más que los clavos.
            Assert.Greater(Tires.SlickFactor(TireCompound.Blando), Tires.SlickFactor(TireCompound.Clavos));
        }

        [Test]
        public void CircuitoDelOcho_CierraYSeCruzaEnElCentro()
        {
            var p = new TrackPath(TrackLibrary.CircuitoDelOcho());
            Assert.Less(p.ClosureError, 0.002f, "Hueco de cierre (metros)");
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(0f, p.ClosureHeadingDeg)), 0.1f, "Ángulo de cierre (grados)");
            Assert.Less(Mathf.Max(p.LocalBounds.size.x, p.LocalBounds.size.z), 2.8f, "Cabe en la mesa");

            // Las dos piezas de cruce comparten el centro y se cortan en ángulo recto.
            var crossings = new System.Collections.Generic.List<TrackPath.PieceSpan>();
            bool slick = false, banked = false, loop = false;
            foreach (var span in p.Pieces)
            {
                if (span.piece.type == PieceType.Crossing) crossings.Add(span);
                slick |= span.piece.slippery;
                banked |= Mathf.Abs(span.piece.bankDeg) > 1f;
                loop |= span.piece.type == PieceType.Loop;
            }
            Assert.AreEqual(2, crossings.Count);
            Assert.IsTrue(slick && banked && loop, "Tiene superdeslizante, peralte y rizo");
            var a = p.Evaluate((crossings[0].start + crossings[0].end) * 0.5f);
            var b = p.Evaluate((crossings[1].start + crossings[1].end) * 0.5f);
            Assert.Less(Vector3.Distance(a.position, b.position), 0.005f);
            Assert.Less(Mathf.Abs(Vector3.Dot(a.forward, b.forward)), 0.01f);

            var mesh = TrackMeshBuilder.Build(p);
            Assert.Greater(mesh.vertexCount, 0);
            Object.DestroyImmediate(mesh);
        }
    }
}
