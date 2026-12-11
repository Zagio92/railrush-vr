using NUnit.Framework;
using RailRush.Cars;
using RailRush.Progress;
using UnityEngine;

namespace RailRush.Tests
{
    /// <summary>Peso de la carrocería: chasis común de 55 g y carrocerías de 20 a 35 g con comportamiento distinto.</summary>
    public class CarWeightTests
    {
        static CarSpec Spec(CarModelChoice c)
        {
            var s = new CarSpec();
            CarCatalog.Apply(s, c);
            return s;
        }

        [Test]
        public void CadaCoche_PesoRealista()
        {
            foreach (var c in CarCatalog.All)
            {
                var s = Spec(c);
                Assert.That(s.bodyGrams, Is.InRange(20f, 35f), CarCatalog.Name(c) + ": carrocería");
                Assert.That(s.TotalGrams, Is.InRange(75f, 90f), CarCatalog.Name(c) + ": total");
                Assert.AreEqual(s.TotalGrams / 1000f, s.Mass, 1e-6f);
            }
            Assert.AreNotEqual(Spec(CarModelChoice.Saeta).bodyGrams, Spec(CarModelChoice.BestiaV8).bodyGrams);
        }

        [Test]
        public void Ligero_AceleraFrenaYAgarraMas_Pesado_ReaccionaMasLento()
        {
            var light = Spec(CarModelChoice.Saeta);
            var heavy = Spec(CarModelChoice.BestiaV8);
            // Misma física de base para comparar solo el peso.
            heavy.size = light.size;
            Assert.Greater(SlotCarPhysics.LongitudinalAccel(0.5f, 1f, light), SlotCarPhysics.LongitudinalAccel(0.5f, 1f, heavy));
            Assert.Less(SlotCarPhysics.LongitudinalAccel(3f, 0f, light), SlotCarPhysics.LongitudinalAccel(3f, 0f, heavy), "Frena más");
            Assert.Greater(SlotCarPhysics.LateralLimit(light, 0f), SlotCarPhysics.LateralLimit(heavy, 0f));

            // Al entrar en una curva, la carrocería pesada (más inercia) tarda más en seguir a la guía.
            float pL = 0f, rL = 0f, pH = 0f, rH = 0f;
            SlotCarPhysics.StepBodyYaw(ref pL, ref rL, 2.5f, 0f, 4f, 0f, light, 0.02f);
            SlotCarPhysics.StepBodyYaw(ref pH, ref rH, 2.5f, 0f, 4f, 0f, heavy, 0.02f);
            Assert.Greater(Mathf.Abs(pH), Mathf.Abs(pL));
        }

        [Test]
        public void Diferencias_NotablesPeroNoDesmedidas()
        {
            float ratio = Spec(CarModelChoice.Saeta).LightnessFactor / Spec(CarModelChoice.BestiaV8).LightnessFactor;
            Assert.That(ratio, Is.InRange(1.08f, 1.25f));
        }

        [Test]
        public void MejoraDePeso_AligeraLaCarroceria()
        {
            var s = Spec(CarModelChoice.BestiaV8);
            float before = s.bodyGrams;
            Progression.ApplyUpgrades(s, new CarUpgrades { weight = 3 });
            Assert.AreEqual(before - 3 * Progression.WeightPerLevelGrams, s.bodyGrams, 1e-4f);
            Assert.GreaterOrEqual(s.bodyGrams, CarSpec.MinBodyGrams);
        }
    }
}
