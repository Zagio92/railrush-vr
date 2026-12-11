using NUnit.Framework;
using RailRush.Cars;
using RailRush.Track;
using UnityEngine;

namespace RailRush.Tests
{
    /// <summary>Comisario de pista: modelo del dron y sitio del helipuerto.</summary>
    public class MarshalTests
    {
        [Test]
        public void Dron_ModeloConTresRotores()
        {
            var body = CarModelLibrary.Load("drone_body", "RailRush/Drone/");
            Assert.IsNotNull(body, "Falta Resources/RailRush/Drone/drone_body.json");
            Assert.AreEqual(3, body.data.wheels.Length, "Tres rotores");
            foreach (var w in body.data.wheels)
                Assert.IsNotNull(CarModelLibrary.Load(w.mesh, "RailRush/Drone/"), w.mesh);
            var size = body.mesh.bounds.size;
            Assert.That(size.x, Is.EqualTo(0.20f).Within(0.03f), "Unos 20 cm de ancho");
        }

        [Test]
        public void Helipuerto_FueraDeLaPista()
        {
            foreach (var layout in new[] { TrackLibrary.CircuitoDelSur(), TrackLibrary.CircuitoDelValle(2), TrackLibrary.CircuitoDelPinar() })
            {
                var path = new TrackPath(layout);
                var b = path.LocalBounds;
                var area = new Rect(b.min.x - 0.4f, b.min.z - 0.4f, b.size.x + 0.8f, b.size.z + 0.8f);
                var pad = TrackScenery.FindHelipad(path, area);
                Assert.IsTrue(pad.HasValue, layout.displayName + ": sin sitio para el helipuerto");
                float minDist = float.MaxValue;
                foreach (var smp in path.Samples)
                    minDist = Mathf.Min(minDist, Vector2.Distance(pad.Value, new Vector2(smp.position.x, smp.position.z)));
                Assert.Greater(minDist, layout.trackWidth * 0.5f + TrackScenery.HelipadRadius, layout.displayName + ": el helipuerto pisa la pista");
            }
        }
    }
}
