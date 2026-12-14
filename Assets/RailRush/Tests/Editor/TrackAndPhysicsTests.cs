using NUnit.Framework;
using RailRush.Cars;
using RailRush.Track;
using UnityEngine;

namespace RailRush.Tests
{
    /// <summary>
    /// Pruebas de editor (Window > General > Test Runner > EditMode > Run All).
    /// Comprueban que el circuito cierra y que la física se comporta como dice el diseño.
    /// </summary>
    public class TrackAndPhysicsTests
    {
        TrackPath path;

        [SetUp]
        public void SetUp() => path = new TrackPath(TrackLibrary.CircuitoDelSur());

        [Test]
        public void CircuitoDelSur_Cierra()
        {
            Assert.Less(path.ClosureError, 0.005f, "El final de la pista no coincide con la salida (metros)");
            Assert.Less(Mathf.Abs(path.ClosureHeadingDeg), 0.1f, "El rumbo final no coincide con el de salida (grados)");
        }

        [Test]
        public void CircuitoDelSur_LongitudYTamano()
        {
            Assert.That(path.Length, Is.EqualTo(16.37f).Within(0.1f));
            Assert.Less(path.LocalBounds.size.x, 4.0f);
            Assert.Less(path.LocalBounds.size.z, 4.0f);
        }

        [Test]
        public void Muestras_SonContinuas()
        {
            for (int i = 1; i < path.Samples.Count; i++)
            {
                float d = Vector3.Distance(path.Samples[i - 1].position, path.Samples[i].position);
                Assert.Less(d, 0.02f, $"Salto en la muestra {i}");
            }
            // Y la última coincide con la primera.
            Assert.Less(Vector3.Distance(path.Samples[0].position, path.Samples[path.Samples.Count - 1].position), 0.005f);
        }

        [Test]
        public void Curva_IzquierdaTieneCurvaturaPositiva()
        {
            var layout = ScriptableObject.CreateInstance<TrackLayout>();
            layout.pieces.Add(TrackPiece.Curve(2, 90f));
            var p = new TrackPath(layout);
            var mid = p.Evaluate(p.Length * 0.5f);
            Assert.Greater(mid.curvature, 0f);
            // Girar a la izquierda desde +Z termina mirando hacia -X.
            var end = p.Samples[p.Samples.Count - 1];
            Assert.That(end.forward.x, Is.EqualTo(-1f).Within(0.01f));
        }

        [Test]
        public void CarrilExterior_TieneMenosCurvatura()
        {
            float k = 1f / 0.33f; // curva a la izquierda radio 2
            float inner = TrackPath.LaneCurvature(k, -0.039f);
            float outer = TrackPath.LaneCurvature(k, 0.039f);
            Assert.Greater(inner, outer);
        }

        [Test]
        public void Gatillo_AFondoAcelera_YSoltarFrena()
        {
            var spec = new CarSpec();
            Assert.Greater(SlotCarPhysics.LongitudinalAccel(0f, 1f, spec), 0f);
            Assert.Less(SlotCarPhysics.LongitudinalAccel(2f, 0f, spec), 0f);
        }

        [Test]
        public void CurvaRadio1_AFondo_SeSale()
        {
            var spec = new CarSpec();
            float k = 1f / 0.2f;
            float ratio = SlotCarPhysics.GripRatio(spec.maxSpeed, k, spec, 0f);
            Assert.Greater(ratio, 1f + spec.slideMargin, "A velocidad máxima la curva 1 debería sacar el coche");
            float limit = SlotCarPhysics.CornerSpeedLimit(k, spec, 0f);
            Assert.That(SlotCarPhysics.GripRatio(limit, k, spec, 0f), Is.EqualTo(1f).Within(0.001f));
        }

        [Test]
        public void Peralte_SumaAgarre()
        {
            var spec = new CarSpec();
            Assert.Greater(SlotCarPhysics.LateralLimit(spec, 12f), SlotCarPhysics.LateralLimit(spec, 0f));
        }

        /// <summary>
        /// Simula una vuelta con un piloto "perfecto" que respeta el límite de cada curva:
        /// debe completar la vuelta sin salirse y en un tiempo razonable para una mesa.
        /// </summary>
        [Test]
        public void VueltaPrudente_SinSalidas()
        {
            var spec = new CarSpec();
            float offset = path.Layout.LaneOffset(1);
            float s = 0f, v = 0f, t = 0f, dist = 0f;
            const float dt = 1f / 72f;
            while (dist < path.Length && t < 30f)
            {
                // Mismo criterio que la IA, con un 10 % de margen.
                float allowed = spec.maxSpeed;
                for (float d = 0f; d <= 1.2f; d += 0.05f)
                {
                    var a = path.Evaluate(s + d);
                    float kl = TrackPath.LaneCurvature(a.curvature, offset);
                    float vc = SlotCarPhysics.CornerSpeedLimit(kl, spec, a.bankDeg) * 0.9f;
                    if (!float.IsInfinity(vc)) allowed = Mathf.Min(allowed, vc + spec.BrakeRateEff * d);
                }
                float throttle = v > allowed ? 0f : Mathf.Clamp01(allowed / spec.maxSpeed);

                var smp = path.Evaluate(s);
                float k = TrackPath.LaneCurvature(smp.curvature, offset);
                v = Mathf.Max(0f, v + SlotCarPhysics.LongitudinalAccel(v, throttle, spec) * dt);
                Assert.LessOrEqual(SlotCarPhysics.GripRatio(v, k, spec, smp.bankDeg), 1f + spec.slideMargin, $"Se salió en s={s:0.00}");
                float ds = TrackPath.CenterDistanceFromLane(v * dt, smp.curvature, offset);
                s = path.Wrap(s + ds);
                dist += ds;
                t += dt;
            }
            Assert.GreaterOrEqual(dist, path.Length, "No completó la vuelta en 30 s");
            Assert.That(t, Is.InRange(5f, 16f), "Tiempo por vuelta fuera de lo esperado");
        }

        /// <summary>Ángulo de la carrocería tras recorrer una curva de radio r a velocidad constante.</summary>
        static float SettledYaw(CarSpec spec, float radius, float gripRatio, bool right)
        {
            float k = (right ? -1f : 1f) / radius;
            float v = Mathf.Sqrt(gripRatio * SlotCarPhysics.LateralLimit(spec, 0f) * radius);
            float psi = 0f, yawRate = 0f;
            for (int i = 0; i < 72 * 2; i++)
                SlotCarPhysics.StepBodyYaw(ref psi, ref yawRate, v, 0f, k, 0f, spec, 1f / 72f);
            return psi;
        }

        [Test]
        public void Derrape_LaColaSaleHaciaFuera()
        {
            var spec = new CarSpec();
            // Curva a derechas: la cola sale a la izquierda, el morro apunta a la derecha (ángulo negativo).
            float right = SettledYaw(spec, 0.3f, 0.97f, true);
            Assert.Less(right, -5f, "En curva a derechas la cola debe salir hacia fuera");
            float left = SettledYaw(spec, 0.3f, 0.97f, false);
            Assert.Greater(left, 5f, "En curva a izquierdas la cola debe salir hacia fuera");
            // Más velocidad, más cola fuera; despacio casi recto.
            Assert.Greater(Mathf.Abs(right), Mathf.Abs(SettledYaw(spec, 0.3f, 0.6f, true)));
            Assert.Less(Mathf.Abs(SettledYaw(spec, 0.3f, 0.2f, true)), 4f);
            // Pasado el límite derrapa claramente.
            Assert.Less(SettledYaw(spec, 0.3f, 1.08f, true), -20f);
        }

        [Test]
        public void Derrape_ParadoNoGiraSolo()
        {
            var spec = new CarSpec();
            float k = -1f / 0.21f;
            // Parado en curva con la carrocería cruzada: no debe girar ni crecer el ángulo.
            float psi = 20f, yawRate = 0f;
            for (int i = 0; i < 72 * 5; i++)
                SlotCarPhysics.StepBodyYaw(ref psi, ref yawRate, 0f, 0f, k, 0f, spec, 1f / 72f);
            Assert.That(psi, Is.InRange(0f, 20.01f), "Parado, la carrocería no debe girar sola");

            // Muy despacio: se endereza y nunca se dispara.
            foreach (float v in new[] { 0.02f, 0.1f, 0.25f, 0.35f, 0.6f })
            {
                psi = 20f; yawRate = 0f;
                float maxAbs = 0f;
                for (int i = 0; i < 72 * 5; i++)
                {
                    SlotCarPhysics.StepBodyYaw(ref psi, ref yawRate, v, 0f, k, 0f, spec, 1f / 72f);
                    Assert.IsFalse(float.IsNaN(psi));
                    maxAbs = Mathf.Max(maxAbs, Mathf.Abs(psi));
                }
                Assert.Less(maxAbs, 25f, $"A {v} m/s la carrocería se ha descontrolado");
                if (v >= 0.25f) Assert.Less(Mathf.Abs(psi), 6f, $"A {v} m/s no se ha enderezado");
            }
        }

        [Test]
        public void CircuitoDelValle_CierraYTienePuente()
        {
            foreach (int lanes in new[] { 2, 4 })
            {
                var p = new TrackPath(TrackLibrary.CircuitoDelValle(lanes));
                Assert.Less(p.ClosureError, 0.01f, $"{lanes} carriles: hueco de cierre");
                Assert.Less(Mathf.Abs(p.ClosureHeadingDeg), 0.5f, $"{lanes} carriles: ángulo de cierre");
                Assert.AreEqual(lanes, p.Layout.LaneCount);
                Assert.Less(Mathf.Abs(p.HeightAtS(0f)), 0.001f, "La salida está a ras de mesa");

                // Donde el trazado se cruza consigo mismo, un paso va al menos 8 cm por encima del otro.
                float minGap = float.MaxValue;
                var samples = p.Samples;
                for (int i = 0; i < samples.Count; i += 2)
                for (int j = i + 1; j < samples.Count; j += 2)
                {
                    float ds = Mathf.Abs(samples[i].s - samples[j].s);
                    if (Mathf.Min(ds, p.Length - ds) < 1f) continue;
                    var d = samples[i].position - samples[j].position;
                    if (new Vector2(d.x, d.z).magnitude > p.Layout.trackWidth) continue;
                    minGap = Mathf.Min(minGap, Mathf.Abs(d.y));
                }
                Assert.Greater(minGap, 0.08f, $"{lanes} carriles: el puente no deja hueco suficiente");
            }
        }
    
        [Test]
        public void CircuitoDelPinar_CierraYCabeEnLaMesa()
        {
            var p = new TrackPath(TrackLibrary.CircuitoDelPinar());
            Assert.Less(p.ClosureError, 0.002f, "Hueco de cierre (metros)");
            Assert.Less(Mathf.Abs(p.ClosureHeadingDeg), 0.1f, "Ángulo de cierre (grados)");
            // v2: recta de meta y recta de atrás 70 cm más largas para los boxes.
            Assert.That(p.Length, Is.EqualTo(7.78f).Within(0.05f));
            Assert.Less(Mathf.Max(p.LocalBounds.size.x, p.LocalBounds.size.z), 3.7f);
            Assert.Less(Mathf.Min(p.LocalBounds.size.x, p.LocalBounds.size.z), 1.2f);
            int changes = 0;
            foreach (var span in p.Pieces) if (span.piece.type == PieceType.LaneChange) changes++;
            Assert.AreEqual(2, changes, "Dos cambios de carril");
        }
    }

}
