using NUnit.Framework;
using RailRush.Cars;
using RailRush.Player;
using UnityEngine;

namespace RailRush.Tests
{
    /// <summary>Cable del mando de slot: une la toma con el mando, cuelga con su peso y no atraviesa el suelo.</summary>
    public class HandsetTests
    {
        [Test]
        public void Cable_UneExtremosYCuelga()
        {
            var pts = new Vector3[41];
            Vector3 a = new Vector3(0f, 0.75f, 0f), b = new Vector3(0.1f, 1.0f, 0.5f);
            SlotHandset.CablePoints(a, Vector3.forward, b, Vector3.down, SlotHandset.CableLength, 0f, pts);
            Assert.Less(Vector3.Distance(pts[0], a), 1e-4f);
            Assert.Less(Vector3.Distance(pts[40], b), 1e-4f);
            float minY = float.MaxValue;
            foreach (var p in pts) minY = Mathf.Min(minY, p.y);
            Assert.Less(minY, a.y - 0.2f, "Un cable largo cuelga por debajo de la toma");
            Assert.GreaterOrEqual(minY, 0f, "Nunca por debajo del suelo");
        }

        [Test]
        public void Cable_TensoNoCuelga()
        {
            var pts = new Vector3[21];
            Vector3 a = Vector3.up, b = Vector3.up + Vector3.right * (SlotHandset.CableLength + 0.5f);
            SlotHandset.CablePoints(a, Vector3.right, b, Vector3.left, SlotHandset.CableLength, 0f, pts);
            foreach (var p in pts) Assert.AreEqual(1f, p.y, 1e-3f);
        }

        [Test]
        public void ModeloImportado_CargaLigeroParaQuest()
        {
            var body = CarModelLibrary.Load("mando_body", "RailRush/Controllers/");
            var trig = CarModelLibrary.Load("mando_trigger", "RailRush/Controllers/");
            Assert.IsNotNull(body, "Falta mando_body");
            Assert.IsNotNull(trig, "Falta mando_trigger");
            Assert.IsNotNull(Resources.Load<TextAsset>("RailRush/Controllers/mando_rig"), "Falta mando_rig");
            int tris = 0;
            for (int s = 0; s < body.mesh.subMeshCount; s++) tris += (int)body.mesh.GetIndexCount(s) / 3;
            tris += (int)trig.mesh.GetIndexCount(0) / 3;
            Assert.Less(tris, 40000, "El mando debe ser ligero para Quest");
            // Mide como un mando de verdad: unos 15 cm de alto.
            Assert.AreEqual(0.155f, body.mesh.bounds.size.z, 0.01f);
        }
    }
}
