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
            // Donde se separan, el carril exterior recorre más que el interior.
            var p = new TrackPath(TrackLibrary.RallyDeLaSierra(TrackSurface.Asfalto));
            float half = p.Layout.laneSpacing * 0.5f;
            float a = 0f, b = 0f;
            Vector3? pa = null, pb = null;
            for (float s = 0f; s < p.Length; s += 0.005f)
            {
                var smp = p.Evaluate(s);
                var qa = smp.position + smp.right * p.LaneLateral(smp, -half);
                var qb = smp.position + smp.right * p.LaneLateral(smp, half);
                if (pa.HasValue) { a += Vector3.Distance(pa.Value, qa); b += Vector3.Distance(pb.Value, qb); }
                pa = qa; pb = qb;
            }
            Assert.Greater(Mathf.Abs(a - b), 0.05f, "Los dos carriles no miden lo mismo");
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
        public void Desbloqueo_RallyDeAsfaltoConTresRetos()
        {
            string folder = Path.Combine(Path.GetTempPath(), "railrush_rally_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            Progression.Folder = folder;
            Progression.Reset();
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
                Progression.Folder = null;
                Progression.Load();
                Directory.Delete(folder, true);
            }
        }
    }
}
