using System.IO;
using NUnit.Framework;
using RailRush.Cars;
using RailRush.Input;
using RailRush.Progress;
using UnityEngine;

namespace RailRush.Tests
{
    /// <summary>Bucle de progresión: monedas, mejoras del garaje y retos (en una carpeta temporal).</summary>
    public class ProgressionTests
    {
        string folder;
        bool devFlag;

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "railrush_prueba_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            Progression.Folder = folder;
            Progression.Reset();
            // Las pruebas miden el juego normal, sin el interruptor de desarrollo.
            devFlag = DevFlags.UnlockAll;
            DevFlags.UnlockAll = false;
        }

        [TearDown]
        public void TearDown()
        {
            DevFlags.UnlockAll = devFlag;
            Progression.Folder = null;
            Progression.Load();
            Directory.Delete(folder, true);
        }

        [Test]
        public void Premios_SoloAlGanar()
        {
            int first = Progression.RaceReward(1, 4, AIDifficulty.Normal, 5, 2);
            Assert.Greater(first, 0, "Ganar da monedas");
            Assert.AreEqual(0, Progression.RaceReward(2, 4, AIDifficulty.Normal, 5, 0), "Segundo no da monedas");
            Assert.AreEqual(0, Progression.RaceReward(4, 4, AIDifficulty.Experto, 10, 0), "Último no da monedas");
            Assert.Greater(Progression.RaceReward(1, 4, AIDifficulty.Experto, 5, 2), first, "Más dificultad, más premio");
            Assert.Greater(Progression.RaceReward(1, 4, AIDifficulty.Normal, 10, 2), first, "Más vueltas, más premio");
            Assert.AreEqual(first + 25, Progression.RaceReward(1, 4, AIDifficulty.Normal, 5, 0), "Bonificación por carrera limpia");
        }

        [Test]
        public void Garaje_ComprarYGuardar()
        {
            Assert.IsFalse(Progression.Buy(CarModelChoice.BestiaV8, Upgrade.Motor), "Sin monedas no se compra");
            Progression.AddCoins(1000);
            Assert.IsTrue(Progression.Buy(CarModelChoice.BestiaV8, Upgrade.Motor));
            Assert.AreEqual(1000 - Progression.Price(Upgrade.Motor, 0), Progression.Data.coins);
            Assert.AreEqual(1, Progression.Data.For(CarModelChoice.BestiaV8).motor);
            Assert.AreEqual(0, Progression.Data.For(CarModelChoice.Saeta).motor, "Las mejoras son de cada coche");

            Progression.Load(); // del archivo
            Assert.AreEqual(1, Progression.Data.For(CarModelChoice.BestiaV8).motor, "Se guarda en disco");
            Assert.AreEqual(1000, Progression.Data.totalCoins);
        }

        [Test]
        public void Garaje_MejorasHacenElCocheMasRapido()
        {
            var baseSpec = new CarSpec();
            var spec = new CarSpec();
            Progression.ApplyUpgrades(spec, new CarUpgrades { motor = 3, grip = 3, weight = 3 });
            Assert.Greater(spec.maxSpeed, baseSpec.maxSpeed);
            Assert.Greater(spec.AccelRateEff, baseSpec.AccelRateEff);
            Assert.Greater(spec.MagnetGripEff, baseSpec.MagnetGripEff);
            Assert.Greater(spec.BrakeRateEff, baseSpec.BrakeRateEff);
            Assert.Less(spec.Mass, baseSpec.Mass, "La mejora de peso aligera la carrocería");
            Assert.Less(spec.maxSpeed, baseSpec.maxSpeed * 1.2f, "Mejora notable pero no desmedida");
            Assert.AreEqual(-1, Progression.Price(Upgrade.Peso, Progression.MaxLevel));
        }

        [Test]
        public void Retos_SoloSePaganUnaVez()
        {
            int coins = Progression.CompleteChallenge("prueba", Challenge.GanarEnDificil);
            Assert.Greater(coins, 0);
            Assert.AreEqual(0, Progression.CompleteChallenge("prueba", Challenge.GanarEnDificil));
            Assert.IsTrue(Progression.Data.HasChallenge("prueba", Challenge.GanarEnDificil));
            Assert.IsFalse(Progression.Data.HasChallenge("otro", Challenge.GanarEnDificil));
            Assert.AreEqual(coins, Progression.Data.coins);
        }

        [Test]
        public void SeMontaCualquierFaseComprada()
        {
            var up = new CarUpgrades { motor = 2 };
            Assert.AreEqual(2, up.Equipped(Upgrade.Motor), "Partidas antiguas: montada la más alta");
            up.Equip(Upgrade.Motor, 0);
            Assert.AreEqual(0, up.Equipped(Upgrade.Motor));
            var stock = new CarSpec(); var tuned = new CarSpec();
            Progression.ApplyUpgrades(tuned, up);
            Assert.AreEqual(stock.maxSpeed, tuned.maxSpeed, 1e-5f, "Con la de serie montada no hay mejora");
            up.Equip(Upgrade.Motor, 3);
            Assert.AreEqual(2, up.Equipped(Upgrade.Motor), "No se monta una fase sin comprar");
        }
    }
}
