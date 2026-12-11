using System.IO;
using NUnit.Framework;
using RailRush.Progress;

namespace RailRush.Tests
{
    /// <summary>Clasificación local: mejor vuelta por piloto y coche, ordenada por tiempo.</summary>
    public class LeaderboardTests
    {
        string folder;

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "railrush_lb_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            LocalLeaderboard.Folder = folder;
        }

        [TearDown]
        public void TearDown()
        {
            LocalLeaderboard.Folder = null;
            Directory.Delete(folder, true);
        }

        [Test]
        public void Local_GuardaLaMejorPorPilotoYCoche()
        {
            var lb = new LocalLeaderboard();
            Assert.IsTrue(lb.Record("pista", "Sergio", 9.5f, "Bestia V8"));
            Assert.IsFalse(lb.Record("pista", "Sergio", 9.9f, "Bestia V8"), "Una vuelta peor no cuenta");
            Assert.IsTrue(lb.Record("pista", "Sergio", 9.1f, "Bestia V8"));
            Assert.IsTrue(lb.Record("pista", "Sergio", 8.8f, "Saeta 57"));
            Assert.IsTrue(lb.Record("pista", "Ana", 9.0f, "Chispa"));
            Assert.IsTrue(lb.Record("otra", "Ana", 5f, "Chispa"));

            var top = new LocalLeaderboard().Top("pista", 10, "Sergio"); // relee del archivo
            Assert.AreEqual(3, top.Count);
            Assert.AreEqual("Saeta 57", top[0].car);
            Assert.AreEqual(1, top[0].rank);
            Assert.IsTrue(top[0].isMe);
            Assert.AreEqual("Ana", top[1].player);
            Assert.AreEqual(9.1f, top[2].seconds, 1e-3f);
        }

        [Test]
        public void NombreDeMeta_SinGuiones()
        {
            Assert.AreEqual("rr_circuito_del_sur_v3", Leaderboards.ApiName("circuito-del-sur-v3"));
        }
    }
}
