using System.IO;
using NUnit.Framework;
using RailRush.Track;
using UnityEngine;

namespace RailRush.Tests
{
    /// <summary>Circuito del Lago sobre el escenario del bosque (ver Tools/forest_scene).</summary>
    public class ForestTrackTests
    {
        [Test]
        public void CircuitoDelLago_Cierra()
        {
            var p = new TrackPath(TrackLibrary.CircuitoDelLago());
            Assert.Less(p.ClosureError, 0.005f);
            Assert.Less(Mathf.Abs(p.ClosureHeadingDeg), 0.1f);
            Assert.That(p.Length, Is.EqualTo(8.08f).Within(0.05f));
        }

        /// <summary>El terreno se esculpió con las piezas de lago_layout.json: si no coinciden, la pista no va por su plataforma.</summary>
        [Test]
        public void CircuitoDelLago_MismasPiezasQueElEscenario()
        {
            string json = Path.Combine(Application.dataPath, "..", "Tools", "forest_scene", "lago_layout.json");
            if (!File.Exists(json)) Assert.Ignore("No está Tools/forest_scene/lago_layout.json");
            var text = File.ReadAllText(json);
            var layout = TrackLibrary.CircuitoDelLago();
            int count = 0, i = 0;
            while ((i = text.IndexOf("\"t\":", i)) >= 0) { count++; i += 4; }
            Assert.AreEqual(count, layout.pieces.Count, "Número de piezas distinto del de lago_layout.json");
        }

        [Test]
        public void EscenarioDelBosque_ArchivosYSuelo()
        {
            Assert.IsNotNull(Resources.Load<TextAsset>(ForestScenery.Folder + "bosque_malla"), "Falta bosque_malla.bytes");
            Assert.IsNotNull(Resources.Load<TextAsset>(ForestScenery.Folder + "bosque_suelo"), "Falta bosque_suelo.bytes");
            Assert.IsNotNull(Resources.Load<Texture2D>(ForestScenery.Folder + "bosque_color"), "Falta bosque_color.png");
            // La plataforma bajo la pista está justo debajo de ella (2 mm), y el lago por debajo del puente.
            var p = new TrackPath(TrackLibrary.CircuitoDelLago());
            var start = p.Evaluate(0f).position;
            float g = ForestScenery.GroundHeight(start.x, start.z);
            Assert.That(start.y - TrackPath.SurfaceHeight - g, Is.EqualTo(0.002f).Within(0.006f));
            Assert.Less(ForestScenery.WaterLevel, 0f);
            Assert.Greater(ForestScenery.BaseDepth, 0.1f);
        }
    }
}
