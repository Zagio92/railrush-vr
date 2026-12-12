using System.IO;
using NUnit.Framework;
using RailRush.Cars;
using RailRush.Progress;
using RailRush.Race;
using RailRush.Track;
using UnityEngine;

namespace RailRush.Tests
{
    /// <summary>Rally de la Sierra: trazado de montaña con carriles que se separan, superficies y desbloqueo.</summary>
    public class RallyTests
    {
        [Test]
        public void Rally_CierraYCabeEnLaSala()
        {
            foreach (var s in new[] { TrackSurface.Asfalto, TrackSurface.Tierra, TrackSurface.Nieve })
            {
                var p = new TrackPath(TrackLibrary.RallyDeLaSierra(s));
                Assert.Less(p.ClosureError, 0.005f, $"{s}: hueco de cierre (metros)");
                Assert.Less(Mathf.Abs(p.ClosureHeadingDeg), 0.2f, $"{s}: ángulo de cierre");
                Assert.IsTrue(p.Layout.rally);
                Assert.AreEqual(s, p.Layout.surface);
                Assert.Greater(p.MaxLaneSplit, 0.05f, "Los carriles se separan");
                Assert.Less(Mathf.Max(p.LocalBounds.size.x, p.LocalBounds.size.z), 4.5f);
            }
        }

        [Test]
        public void Rally_TieneDesnivelYVuelveAlMismoNivel()
        {
            var p = new TrackPath(TrackLibrary.RallyDeLaSierra(TrackSurface.Asfalto));
            float min = float.MaxValue, max = float.MinValue;
            foreach (var smp in p.Samples) { min = Mathf.Min(min, smp.position.y); max = Mathf.Max(max, smp.position.y); }
            Assert.Greater(max - min, 0.08f, "Subida de montaña");
            Assert.Less(Mathf.Abs(p.Evaluate(p.Length - 0.001f).position.y - p.Evaluate(0f).position.y), 0.005f);
        }

        [Test]
        public void Rally_CarrilesConTrazadasDistintas()
        {
            // Donde los carriles se separan (horquillas), cada uno lleva su trazada: el de fuera recorre bastante más que
            // el de dentro en ese tramo. En la vuelta entera se compensa (hay horquillas a los dos lados), así que se
            // mide tramo a tramo y no la vuelta completa.
            var p = new TrackPath(TrackLibrary.RallyDeLaSierra(TrackSurface.Asfalto));
            Assert.Greater(p.MaxLaneSplit, 0.03f, "Los carriles se separan en algún tramo");
            float half = p.Layout.laneSpacing * 0.5f;
            float a = 0f, b = 0f, maxDiff = 0f;
            Vector3? pa = null, pb = null;
            for (float s = 0f; s < p.Length; s += 0.005f)
            {
                var smp = p.Evaluate(s);
                var qa = smp.position + smp.right * p.LaneLateral(smp, -half);
                var qb = smp.position + smp.right * p.LaneLateral(smp, half);
                if (smp.laneSplit > 0f)
                {
                    if (pa.HasValue) { a += Vector3.Distance(pa.Value, qa); b += Vector3.Distance(pb.Value, qb); }
                    pa = qa; pb = qb;
                }
                else if (pa.HasValue)
                {
                    maxDiff = Mathf.Max(maxDiff, Mathf.Abs(a - b));
                    a = b = 0f;
                    pa = pb = null;
                }
            }
            maxDiff = Mathf.Max(maxDiff, Mathf.Abs(a - b));
            Assert.Greater(maxDiff, 0.05f, "En los tramos separados los dos carriles no miden lo mismo");
        }

        [Test]
        public void Superficies_TierraYNieveAgarranMenos()
        {
            var asfalto = new CarSpec();
            var tierra = new CarSpec(); SurfaceGrip.Apply(tierra, TrackSurface.Tierra);
            var nieve = new CarSpec(); SurfaceGrip.Apply(nieve, TrackSurface.Nieve);
            Assert.Less(tierra.tireGrip, asfalto.tireGrip);
            Assert.Less(nieve.tireGrip, tierra.tireGrip);
        }

        [Test]
        public void Polvo_MasEnElExteriorDeLasCurvas()
        {
            // Curva a izquierdas de radio 0,40 (curvatura +2,5): el exterior es el lateral positivo.
            float hw = 0.078f;
            float fuera = SurfacePowder.InitialAmount(2.5f, 0.07f, hw, 1f, 0.5f);
            float dentro = SurfacePowder.InitialAmount(2.5f, -0.07f, hw, 1f, 0.5f);
            float recta = SurfacePowder.InitialAmount(0f, 0.07f, hw, 1f, 0.5f);
            Assert.Greater(fuera, dentro * 1.5f, "Se acumula fuera de la curva");
            Assert.Greater(fuera, recta, "Más que en una recta");
        }

        [Test]
        public void Diorama_ElTerrenoNoTapaLaPista()
        {
            foreach (var surface in new[] { TrackSurface.Asfalto, TrackSurface.Tierra, TrackSurface.Nieve })
            {
                var path = new TrackPath(TrackLibrary.RallyDeLaSierra(surface));
                var b = path.LocalBounds;
                var area = new Rect(b.min.x - 0.45f, b.min.z - 0.45f, b.size.x + 0.9f, b.size.z + 0.9f);
                var root = new GameObject("prueba").transform;
                try
                {
                    var go = TrackScenery.Build(root, path, area);
                    var terrain = go.transform.Find("Terreno");
                    Assert.IsNotNull(terrain, "El rally tiene terreno de diorama");
                    Assert.IsNotNull(terrain.GetComponent<MeshCollider>(), "Los coches que se salen caen sobre el monte");
                    var pines = go.GetComponentInChildren<TreeField>();
                    Assert.IsNotNull(pines, "Bosque de pinos instanciado");
                    Assert.Greater(pines.Count, 50);
                    var grass = go.GetComponentInChildren<GrassField>();
                    if (surface == TrackSurface.Nieve) Assert.IsNull(grass, "En la nieve no hay hierba");
                    else { Assert.IsNotNull(grass); Assert.Greater(grass.Count, 500); }
                    var verts = terrain.GetComponent<MeshFilter>().sharedMesh.vertices;
                    // Bajo el tablero de la pista (también en el puente y por debajo de él) el terreno queda por debajo.
                    for (float s = 0f; s < path.Length; s += 0.05f)
                    {
                        var smp = path.Evaluate(s);
                        float hw = path.HalfWidth(smp);
                        foreach (var v in verts)
                        {
                            float dx = v.x - smp.position.x, dz = v.z - smp.position.z;
                            if (dx * dx + dz * dz > hw * hw) continue;
                            Assert.LessOrEqual(v.y, smp.position.y - 0.002f, $"{surface}: terreno por encima de la pista en s={s:0.00}");
                        }
                    }
                }
                finally { Object.DestroyImmediate(root.gameObject); }
            }
        }

        [Test]
        public void Desbloqueo_RallyDeAsfaltoConTresRetos()
        {
            string folder = Path.Combine(Path.GetTempPath(), "railrush_rally_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            Progression.Folder = folder;
            Progression.Reset();
            bool dev = DevFlags.UnlockAll;
            DevFlags.UnlockAll = false;
            try
            {
                Assert.IsFalse(Unlocks.IsUnlocked(TrackChoice.RallyAsfalto));
                Assert.IsTrue(Unlocks.IsUnlocked(TrackChoice.Pinar));
                Progression.CompleteChallenge("pinar", Challenge.CincoLimpias);
                Progression.CompleteChallenge("sur", Challenge.CincoLimpias);
                Assert.IsFalse(Unlocks.IsUnlocked(TrackChoice.RallyAsfalto));
                Progression.CompleteChallenge("valle", Challenge.CincoLimpias);
                Assert.IsTrue(Unlocks.IsUnlocked(TrackChoice.RallyAsfalto));
                Assert.IsTrue(TrackLibrary.IsRally(TrackChoice.RallyNieve));
                Assert.AreEqual(3, Progression.ChallengesFor(TrackChoice.RallyTierra).Length);
            }
            finally
            {
                DevFlags.UnlockAll = dev;
                Progression.Folder = null;
                Progression.Load();
                Directory.Delete(folder, true);
            }
        }
    }
}
