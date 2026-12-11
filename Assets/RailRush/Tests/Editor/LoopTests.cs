using NUnit.Framework;
using RailRush.Cars;
using RailRush.Track;
using UnityEngine;

namespace RailRush.Tests
{
    /// <summary>Rizo vertical: geometría de la pieza y física (velocidad e imán deciden si el coche da la vuelta).</summary>
    public class LoopTests
    {
        static TrackPath.PieceSpan LoopSpan(TrackPath p)
        {
            foreach (var span in p.Pieces)
                if (span.piece.type == PieceType.Loop) return span;
            Assert.Fail("El circuito no tiene rizo");
            return default;
        }

        [Test]
        public void CircuitoDelRizo_CierraYCabeEnLaMesa()
        {
            var p = new TrackPath(TrackLibrary.CircuitoDelRizo());
            Assert.Less(p.ClosureError, 0.002f, "Hueco de cierre (metros)");
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(0f, p.ClosureHeadingDeg)), 0.1f, "Ángulo de cierre (grados)");
            Assert.That(p.Length, Is.EqualTo(6.63f).Within(0.05f));
            Assert.Less(Mathf.Max(p.LocalBounds.size.x, p.LocalBounds.size.z), 2.8f);
            Assert.Less(Mathf.Min(p.LocalBounds.size.x, p.LocalBounds.size.z), 1.2f);
        }

        [Test]
        public void Rizo_DaLaVueltaBocaAbajoYSaleDesplazado()
        {
            var p = new TrackPath(TrackLibrary.CircuitoDelRizo());
            var span = LoopSpan(p);
            var entry = p.Evaluate(span.start + 0.001f);
            var top = p.Evaluate(span.start + span.Length * 0.5f);
            var exit = p.Evaluate(span.end - 0.001f);

            Assert.That(top.position.y - entry.position.y, Is.EqualTo(2f * span.piece.radius).Within(0.01f), "Altura del rizo");
            Assert.Less(top.up.y, -0.95f, "Arriba del rizo el coche va boca abajo");
            Assert.Less(Vector3.Dot(top.forward, entry.forward), -0.9f, "Arriba va en sentido contrario");
            Assert.Greater(Vector3.Dot(exit.forward, entry.forward), 0.99f, "Sale en la misma dirección");
            float lateral = Vector3.Dot(exit.position - entry.position, entry.right);
            Assert.That(lateral, Is.EqualTo(span.piece.shift).Within(0.01f), "Sale desplazado de lado");
            Assert.Greater(span.piece.shift, p.Layout.trackWidth + 0.07f, "El desplazamiento deja paso a la pista de entrada, con hueco para un coche que derrapa o se cae");
            Assert.Greater(top.verticalCurvature, 0f);

            // El marco (derecha, arriba, delante) se mantiene ortonormal en todo el rizo.
            for (float s = span.start; s < span.end; s += 0.02f)
            {
                var smp = p.Evaluate(s);
                Assert.Less(Mathf.Abs(Vector3.Dot(smp.up, smp.forward)), 0.05f);
                Assert.Less(Mathf.Abs(Vector3.Dot(smp.right, smp.forward)), 0.05f);
            }
        }

        [Test]
        public void Rizo_ArribaLoSujetanLaVelocidadYElImán()
        {
            var spec = new CarSpec();
            const float r = 0.13f;
            // Arriba (arriba.y = −1): despacio se cae, rápido lo sujeta la fuerza centrífuga.
            Assert.Less(SlotCarPhysics.NormalLoad(0.5f, 1f / r, -1f, spec), 0f);
            Assert.Greater(SlotCarPhysics.NormalLoad(1.5f, 1f / r, -1f, spec), 0f);
            // Más imán sujeta a menos velocidad.
            var magnet = new CarSpec();
            magnet.magnetGrip = spec.magnetGrip * 1.5f;
            Assert.Less(SlotCarPhysics.MinLoopEntrySpeed(r, magnet), SlotCarPhysics.MinLoopEntrySpeed(r, spec));
            Assert.That(SlotCarPhysics.MinLoopEntrySpeed(r, spec), Is.InRange(2.0f, 2.8f));
            // En llano nunca se cae.
            Assert.Greater(SlotCarPhysics.NormalLoad(0f, 0f, 1f, spec), 0f);
        }

        /// <summary>Recorre el rizo con la misma física que SlotCar. Devuelve true si llega a la salida.</summary>
        static bool RunLoop(TrackPath p, CarSpec spec, float v0, float throttle)
        {
            var span = LoopSpan(p);
            float s = span.start, v = v0;
            const float dt = 1f / 90f;
            for (int i = 0; i < 2000 && s < span.end; i++)
            {
                var smp = p.Evaluate(s);
                v = Mathf.Max(0f, v + SlotCarPhysics.LongitudinalAccel(v, throttle, spec) * dt);
                v = Mathf.Max(0f, v + SlotCarPhysics.SlopeAccel(smp.forward) * dt);
                if (SlotCarPhysics.NormalLoad(v, smp.verticalCurvature, smp.up.y, spec) < 0f) return false;
                if (v < 0.12f && smp.forward.y > 0.35f) return false;
                s += v * dt;
            }
            return s >= span.end;
        }

        [Test]
        public void Rizo_AFondoLoCompletaYDespacioSeCae()
        {
            var p = new TrackPath(TrackLibrary.CircuitoDelRizo());
            var spec = new CarSpec();
            Assert.IsTrue(RunLoop(p, spec, 2.6f, 1f), "A fondo y lanzado da la vuelta");
            Assert.IsFalse(RunLoop(p, spec, 1.5f, 0.5f), "Despacio y a medio gas se cae");
            Assert.IsFalse(RunLoop(p, spec, 0.6f, 0f), "Sin gas se para en la subida");
        }

        [Test]
        public void Rizo_ElIdealDeVueltaEsFinito()
        {
            var p = new TrackPath(TrackLibrary.CircuitoDelRizo());
            var spec = new CarSpec();
            float t = RailRush.Race.Medals.IdealLap(p, spec, p.Layout.LaneOffset(0));
            Assert.That(t, Is.InRange(1.5f, 6f));
        }

        [Test]
        public void Colision_TapaLaPistaTambienEnElRizo()
        {
            foreach (var layout in new[] { TrackLibrary.CircuitoDelRizo(), TrackLibrary.CircuitoDelValle(2) })
            {
                var p = new TrackPath(layout);
                var mesh = TrackMeshBuilder.BuildCollider(p);
                Assert.Greater(mesh.triangles.Length / 3, 100);
                // Cada punto de la superficie tiene colisión justo debajo de las ruedas (dentro del ancho de la pista).
                var verts = mesh.vertices;
                for (float s = 0f; s < p.Length; s += 0.5f)
                {
                    var smp = p.Evaluate(s);
                    float best = float.MaxValue;
                    foreach (var v in verts) best = Mathf.Min(best, (v - smp.position).sqrMagnitude);
                    Assert.Less(Mathf.Sqrt(best), p.Layout.trackWidth * 0.5f + 0.02f, layout.trackId + " s=" + s);
                }
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void Rizo_ElComisarioDejaElCocheConCarrerillaSuficiente()
        {
            var p = new TrackPath(TrackLibrary.CircuitoDelRizo());
            var spec = new CarSpec();
            var loop = LoopSpan(p);
            foreach (int lane in new[] { 0, 1 })
            {
                float off = p.Layout.LaneOffset(lane);
                // Se cae en el rizo o en la recta de antes: la pieza anterior al rizo empieza solo 0,5 m antes.
                float s = RailRush.Cars.SlotCar.RecoverBeforeLoop(p, spec, off, loop.start - 0.5f);
                float runUp = p.Wrap(loop.start - s);
                Assert.Greater(runUp, 0.5f, "Hay que dejarlo más atrás que el principio de la recta");
                Assert.IsTrue(RailRush.Cars.SlotCar.CompletesLoop(p, spec, off, loop.start - runUp, loop.end, 1f),
                    "Desde ahí, a fondo, da la vuelta (carril " + lane + ")");
                Assert.IsFalse(RailRush.Cars.SlotCar.CompletesLoop(p, spec, off, loop.start - 0.5f, loop.end, 1f),
                    "Desde el principio de la recta no le daría tiempo");
            }
            // Lejos del rizo no cambia nada.
            Assert.AreEqual(0.2f, RailRush.Cars.SlotCar.RecoverBeforeLoop(p, spec, 0f, 0.2f), 1e-4f);
        }
    }
}
