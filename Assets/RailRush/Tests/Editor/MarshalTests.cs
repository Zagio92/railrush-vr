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
        public void Dron_ModeloConCuatroRotores()
        {
            var body = CarModelLibrary.Load("drone_body", "RailRush/Drone/");
            Assert.IsNotNull(body, "Falta Resources/RailRush/Drone/drone_body.json");
            Assert.AreEqual(4, body.data.wheels.Length, "Cuatro rotores");
            Assert.Contains("eye", body.materialNames, "Barra de luces que cambia de color");
            Assert.IsNotNull(CarModelLibrary.TexturedMaterial(body.data.texture, null, null, "RailRush/Drone/"), "Textura del dron");
            foreach (var w in body.data.wheels)
                Assert.IsNotNull(CarModelLibrary.Load(w.mesh, "RailRush/Drone/"), w.mesh);
            var size = body.mesh.bounds.size;
            Assert.That(size.x, Is.EqualTo(0.165f).Within(0.03f), "Unos 16,5 cm de ancho (dron de Sloyd)");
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

        [Test]
        public void Decorado_TieneColisionesFueraDeLaPista()
        {
            foreach (var layout in new[] { TrackLibrary.CircuitoDelSur(), TrackLibrary.CircuitoDelPinar() })
            {
                var path = new TrackPath(layout);
                var b = path.LocalBounds;
                var area = new Rect(b.min.x - 0.4f, b.min.z - 0.4f, b.size.x + 0.8f, b.size.z + 0.8f);
                var root = new GameObject("PruebaDecorado").transform;
                try
                {
                    TrackScenery.Build(root, path, area);
                    var cols = root.GetComponentsInChildren<Collider>();
                    Assert.Greater(cols.Length, 20, "Árboles, vallas, guardarraíles, tribuna y boxes chocan");
                    bool trees = false, boxes = false;
                    foreach (var c in cols)
                    {
                        trees |= c is CapsuleCollider;
                        boxes |= c is BoxCollider;
                        var p = c.transform.localPosition;
                        float best = float.MaxValue;
                        foreach (var smp in path.Samples)
                            best = Mathf.Min(best, new Vector2(smp.position.x - p.x, smp.position.z - p.z).magnitude);
                        Assert.Greater(best, layout.trackWidth * 0.5f, "Ninguna colisión de decorado encima de la pista");
                    }
                    Assert.IsTrue(trees && boxes);
                }
                finally { Object.DestroyImmediate(root.gameObject); }
            }
        }
    }
}
