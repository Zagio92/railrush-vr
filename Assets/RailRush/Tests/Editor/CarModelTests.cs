using NUnit.Framework;
using RailRush.Cars;
using UnityEngine;

namespace RailRush.Tests
{
    /// <summary>Modelos de coche importados: que carguen, con sus ruedas, luces y medidas a escala.</summary>
    public class CarModelTests
    {
        [Test]
        public void TodosLosCoches_TienenModeloYRuedas()
        {
            foreach (var choice in CarCatalog.All)
            {
                var spec = new CarSpec();
                CarCatalog.Apply(spec, choice);
                var body = CarModelLibrary.Load(spec.model + "_body");
                Assert.IsNotNull(body, "Falta el modelo de " + CarCatalog.Name(choice));
                Assert.AreEqual(4, body.data.wheels.Length, CarCatalog.Name(choice) + ": cuatro ruedas");
                foreach (var w in body.data.wheels)
                    Assert.IsNotNull(CarModelLibrary.Load(w.mesh), w.mesh);
                Assert.That(body.mesh.bounds.size.x, Is.InRange(0.040f, 0.066f), CarCatalog.Name(choice) + ": ancho a escala 1:32");
            }
        }

        [Test]
        public void Chispa_RuedasTraserasMasGrandesYLuces()
        {
            var body = CarModelLibrary.Load("kart_body");
            Assert.IsNotNull(body);
            float front = 0f, rear = 0f;
            foreach (var w in body.data.wheels)
            {
                Assert.Greater(w.radius, 0f, "Cada rueda lleva su radio");
                if (w.z > 0f) front = Mathf.Max(front, w.radius); else rear = Mathf.Max(rear, w.radius);
            }
            Assert.Greater(rear, front * 1.15f, "Las traseras son más grandes");
            Assert.Contains("lightFront", body.materialNames);
            Assert.Contains("lightRear", body.materialNames);
            Assert.IsFalse(string.IsNullOrEmpty(body.data.metallicMap));
            Assert.IsNotNull(Resources.Load<Texture2D>("RailRush/Cars/" + body.data.metallicMap), "Mapa de metal");
            Assert.That(body.data.guideZ, Is.GreaterThan(0f), "La guía va por delante del eje delantero");
        }

        [Test]
        public void Filigrana_TexturaConMetalNormalesYLuces()
        {
            var body = CarModelLibrary.Load("filigrana_body");
            Assert.IsNotNull(body);
            Assert.AreEqual(4, body.data.wheels.Length);
            Assert.Contains("lightFront", body.materialNames);
            Assert.Contains("lightRear", body.materialNames);
            Assert.IsNotNull(Resources.Load<Texture2D>("RailRush/Cars/" + body.data.normalMap), "Mapa de normales");
            Assert.IsNotNull(CarModelLibrary.TexturedMaterial(body.data.texture, body.data.metallicMap, body.data.normalMap));
            Assert.Less(body.mesh.triangles.Length / 3, 60000, "Polígonos razonables para Quest");
            Assert.AreEqual(CarCategory.GT, CarCatalog.Category(CarModelChoice.Filigrana));
        }
    }
}
