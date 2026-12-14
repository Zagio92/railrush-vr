using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using RailRush.Cars;
using RailRush.Track;
using UnityEngine;

namespace RailRush.Tests
{
    /// <summary>Creador de pistas: cierre automático, guardado, salto y turbo, y decorados.</summary>
    public class TrackCreatorTests
    {
        string folder;

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "railrush_pistas_" + System.Guid.NewGuid().ToString("N"));
            CustomTracks.Folder = folder;
        }

        [TearDown]
        public void TearDown()
        {
            CustomTracks.Folder = null;
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        static CustomTrackData Data(params (KitPiece piece, int dir)[] pieces)
        {
            var d = new CustomTrackData();
            foreach (var p in pieces) d.pieces.Add(new KitEntry { piece = (int)p.piece, dir = p.dir });
            return d;
        }

        static void AssertCloses(CustomTrackData data, string what)
        {
            var layout = CustomTracks.BuildLayout(0, data, out var check);
            var path = new TrackPath(layout);
            Assert.Less(path.ClosureError, 0.005f, what + ": hueco al cerrar");
            Assert.Less(Mathf.Abs(path.ClosureHeadingDeg), 0.5f, what + ": ángulo al cerrar");
            Assert.Greater(check.length, 0.5f, what);
            Object.DestroyImmediate(layout);
        }

        [Test]
        public void PistaVacia_SeCierraSola() => AssertCloses(new CustomTrackData(), "vacía");

        [Test]
        public void Ovalo_CierraSinSolapes()
        {
            var k = KitPiece.CurvaNormal;
            var data = Data((k, 1), (k, 1), (k, 1), (k, 1), (KitPiece.Recta, 1), (k, 1), (k, 1), (k, 1), (k, 1));
            AssertCloses(data, "óvalo");
            var layout = CustomTracks.BuildLayout(0, data, out var check);
            Assert.IsTrue(check.Ok, "El óvalo no se pisa consigo mismo");
            Object.DestroyImmediate(layout);
        }

        [Test]
        public void TrazadosAlAzar_SiempreCierran()
        {
            var rnd = new System.Random(1234);
            var basic = new[] { KitPiece.Recta, KitPiece.MediaRecta, KitPiece.CurvaCerrada, KitPiece.CurvaNormal, KitPiece.CurvaAbierta, KitPiece.CurvaAmplia };
            for (int n = 0; n < 40; n++)
            {
                var data = new CustomTrackData { lanes = n % 3 == 0 ? 4 : 2 };
                int count = rnd.Next(1, 14);
                for (int i = 0; i < count; i++)
                    data.pieces.Add(new KitEntry { piece = (int)basic[rnd.Next(basic.Length)], dir = rnd.Next(2) == 0 ? 1 : -1 });
                AssertCloses(data, "trazado " + n);
            }
        }

        [Test]
        public void ConRampas_ElCierreBajaLoSubido()
        {
            var data = Data((KitPiece.RampaSubida, 1), (KitPiece.RampaSubida, 1), (KitPiece.CurvaNormal, 1), (KitPiece.CurvaNormal, 1));
            var layout = CustomTracks.BuildLayout(0, data, out var check);
            Assert.AreEqual(-2f * TrackKit.Rise, check.closingRise, 1e-4f);
            float total = 0f;
            foreach (var p in layout.pieces) total += p.rise;
            Assert.AreEqual(0f, total, 1e-4f, "Vuelve a la altura de la salida");
            Object.DestroyImmediate(layout);
        }

        [Test]
        public void GuardarYCargar_ConservaPiezasYDecorados()
        {
            var data = Data((KitPiece.Turbo, 1), (KitPiece.Salto, 1), (KitPiece.CurvaPeraltada, -1));
            data.lanes = 4;
            data.scenery = false;
            data.decor.Add(new DecorItem { kind = (int)DecorKind.Molino, x = 0.4f, z = -0.2f, yaw = 30f, variant = 2 });
            CustomTracks.Save(1, data);
            Assert.IsTrue(CustomTracks.HasTrack(1));
            Assert.IsFalse(CustomTracks.HasTrack(0));
            var back = CustomTracks.Load(1);
            Assert.AreEqual(3, back.pieces.Count);
            Assert.AreEqual(-1, back.pieces[2].dir);
            Assert.AreEqual(4, back.lanes);
            Assert.IsFalse(back.scenery);
            Assert.AreEqual(1, back.decor.Count);
            Assert.AreEqual(0.4f, back.decor[0].x, 1e-5f);
            CustomTracks.Delete(1);
            Assert.IsFalse(CustomTracks.HasTrack(1));
        }

        [Test]
        public void Identificador_CambiaConLasPiezasNoConLosDecorados()
        {
            var a = Data((KitPiece.Recta, 1));
            var b = Data((KitPiece.Recta, 1));
            b.decor.Add(new DecorItem { kind = (int)DecorKind.Cono });
            var c = Data((KitPiece.MediaRecta, 1));
            Assert.AreEqual(CustomTracks.Id(0, a), CustomTracks.Id(0, b));
            Assert.AreNotEqual(CustomTracks.Id(0, a), CustomTracks.Id(0, c));
            Assert.AreNotEqual(CustomTracks.Id(0, a), CustomTracks.Id(1, a), "Cada hueco tiene sus récords");
        }

        [Test]
        public void Salto_TieneHuecoYVentanaDeVelocidad()
        {
            var layout = CustomTracks.BuildLayout(0, Data((KitPiece.Recta, 1), (KitPiece.Salto, 1), (KitPiece.Recta, 1)), out _);
            var path = new TrackPath(layout);
            int jump = -1;
            for (int i = 0; i < path.Pieces.Count; i++) if (path.Pieces[i].piece.type == PieceType.Jump) jump = i;
            Assert.GreaterOrEqual(jump, 0, "Hay pieza de salto");
            Assert.IsTrue(path.TryGetJumpGap(jump, out float a, out float b));
            Assert.Greater(b, a);
            Assert.IsTrue(path.InJumpGap((a + b) * 0.5f));
            Assert.IsFalse(path.InJumpGap(a - 0.02f));
            Assert.IsTrue(JumpPhysics.Window(path, jump, out float min, out float ideal, out float max));
            Assert.Less(min, ideal);
            Assert.Less(ideal, max);
            var mesh = TrackMeshBuilder.Build(path);
            Assert.Greater(mesh.vertexCount, 0);
            Object.DestroyImmediate(mesh);
            Object.DestroyImmediate(layout);
        }

        [Test]
        public void PistaAbierta_DelTaller_GeneraMalla()
        {
            var data = Data((KitPiece.Turbo, 1), (KitPiece.Rizo, 1), (KitPiece.CambioCarril, 1));
            var layout = CustomTracks.NewLayout(data, "prueba", "prueba");
            CustomTracks.AppendPieces(layout, data);
            var open = new TrackPath(layout, 0.01f, closed: false);
            Assert.IsFalse(open.Closed);
            var mesh = TrackMeshBuilder.Build(open);
            Assert.Greater(mesh.vertexCount, 0);
            Object.DestroyImmediate(mesh);
            Object.DestroyImmediate(layout);
        }

        [Test]
        public void TodasLasPiezasDelKit_TienenNombreYDescripcion()
        {
            foreach (var k in TrackKit.All)
            {
                Assert.IsFalse(string.IsNullOrEmpty(TrackKit.Name(k)), k.ToString());
                Assert.IsFalse(string.IsNullOrEmpty(TrackKit.Description(k)), k.ToString());
                var list = new List<TrackPiece>();
                var layout = CustomTracks.NewLayout(new CustomTrackData(), "x", "x");
                TrackKit.Append(list, k, 1, layout);
                Assert.Greater(list.Count, 0, k + " añade piezas");
                Object.DestroyImmediate(layout);
            }
        }

        [Test]
        public void Decorados_CarganSusModelos()
        {
            foreach (var k in DecorCatalog.All)
            {
                string model = DecorCatalog.Model(k);
                if (model == null) continue;   // el árbol es el pino del juego
                var prop = PropLibrary.Get(model);
                Assert.IsNotNull(prop, "Falta el modelo " + model);
                Assert.Greater(prop.mesh.vertexCount, 0, model);
                Assert.That(prop.size.y, Is.InRange(0.005f, 0.5f), model + ": altura a escala de maqueta");
            }
            Assert.IsNotNull(PropLibrary.Get("molino_aspas"), "Aspas del molino");
        }

        [Test]
        public void Decorados_CarasHaciaFuera()
        {
            // Con el orden de los triángulos al revés, Unity ve las caras por dentro y el modelo parece transparente.
            foreach (var model in new[] { "cono", "semaforo", "casa", "molino", "molino_aspas", "focos", "cartel", "barriles", "neumaticos" })
            {
                var mesh = PropLibrary.Get(model).mesh;
                var v = mesh.vertices;
                var n = mesh.normals;
                int good = 0, total = 0;
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    var t = mesh.GetTriangles(sub);
                    for (int i = 0; i < t.Length; i += 3)
                    {
                        var face = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                        if (face.sqrMagnitude < 1e-14f) continue;
                        total++;
                        if (Vector3.Dot(face, n[t[i]] + n[t[i + 1]] + n[t[i + 2]]) > 0f) good++;
                    }
                }
                Assert.Greater(good, total * 0.95f, model + ": caras hacia fuera");
            }
        }
    }
}
