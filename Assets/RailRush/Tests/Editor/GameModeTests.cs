using NUnit.Framework;
using RailRush.Cars;
using RailRush.Input;
using RailRush.Race;
using RailRush.Track;
using UnityEngine;

namespace RailRush.Tests
{
    /// <summary>Contrarreloj (fantasma y medallas) e IA con perfiles.</summary>
    public class GameModeTests
    {
        [Test]
        public void Fantasma_InterpolaYTermina()
        {
            var lap = new GhostLap { trackId = "prueba" };
            lap.Add(0f, Vector3.zero, Quaternion.identity);
            lap.Add(1f, new Vector3(1f, 0f, 0f), Quaternion.Euler(0f, 90f, 0f));
            lap.Add(2f, new Vector3(1f, 0f, 1f), Quaternion.Euler(0f, 90f, 0f));

            Assert.IsTrue(lap.Sample(0.5f, out var p, out var r));
            Assert.That(p.x, Is.EqualTo(0.5f).Within(1e-4f));
            Assert.That(r.eulerAngles.y, Is.EqualTo(45f).Within(0.1f));
            Assert.IsTrue(lap.Sample(1.5f, out p, out _));
            Assert.That(p.z, Is.EqualTo(0.5f).Within(1e-4f));
            Assert.IsFalse(lap.Sample(2.1f, out _, out _), "Pasado el final de la vuelta, el fantasma desaparece");

            var copy = lap.Copy();
            Assert.AreEqual(3, copy.Count);
            Assert.AreEqual("prueba", copy.trackId);
        }

        [Test]
        public void Medallas_VueltaIdealRazonable()
        {
            var spec = new CarSpec();
            foreach (var layout in new[] { TrackLibrary.CircuitoDelSur(), TrackLibrary.CircuitoDelValle(2), TrackLibrary.CircuitoDelValle(4) })
            {
                var path = new TrackPath(layout);
                var m = Medals.For(path, spec);
                // Nunca más rápida que ir todo el rato a la velocidad punta por el carril más corto.
                float shortest = path.Length * 0.9f;
                Assert.Greater(m.ideal, shortest / spec.maxSpeed, layout.displayName);
                // Y, con curvas, claramente más lenta que eso, pero sin ser absurda (media > 0,8 m/s).
                Assert.Less(m.ideal, path.Length / 0.8f, layout.displayName);
                Assert.Less(m.gold, m.silver);
                Assert.Less(m.silver, m.bronze);
                Assert.AreEqual(Medal.Oro, m.For(m.gold - 0.01f));
                Assert.AreEqual(Medal.Plata, m.For(m.gold + 0.01f));
                Assert.AreEqual(Medal.Bronce, m.For(m.bronze - 0.01f));
                Assert.AreEqual(Medal.Ninguna, m.For(m.bronze + 0.01f));
            }
        }

        [Test]
        public void Medallas_CocheConMasAgarreEsMasRapido()
        {
            var path = new TrackPath(TrackLibrary.CircuitoDelSur());
            var normal = new CarSpec();
            var grippy = new CarSpec { magnetGrip = normal.magnetGrip + 0.5f };
            Assert.Less(Medals.For(path, grippy).ideal, Medals.For(path, normal).ideal);
        }

        [Test]
        public void IA_PerfilesYDificultad()
        {
            foreach (var d in AIProfiles.Levels)
            {
                var prudente = AIProfiles.Tuning(AIProfile.Prudente, d);
                var agresiva = AIProfiles.Tuning(AIProfile.Agresiva, d);
                var inconsistente = AIProfiles.Tuning(AIProfile.Inconsistente, d);
                Assert.Less(prudente.skill, agresiva.skill, "La agresiva apura más");
                Assert.Less(prudente.mistakeChance, agresiva.mistakeChance, "La prudente se sale menos");
                Assert.Greater(prudente.crossingGap, agresiva.crossingGap, "La prudente deja más hueco al cruzar");
                Assert.AreEqual(0f, prudente.blockChance, "La prudente no cierra");
                Assert.Greater(inconsistente.lapForm, agresiva.lapForm, "La inconsistente varía más entre vueltas");
                Assert.LessOrEqual(agresiva.skill, 1.02f);
            }
            for (int i = 1; i < AIProfiles.Levels.Length; i++)
            {
                var easier = AIProfiles.Tuning(AIProfile.Agresiva, AIProfiles.Levels[i - 1]);
                var harder = AIProfiles.Tuning(AIProfile.Agresiva, AIProfiles.Levels[i]);
                Assert.Less(easier.skill, harder.skill, "Más dificultad, más ritmo");
                Assert.Greater(easier.mistakeChance, harder.mistakeChance, "Más dificultad, menos errores");
            }
            Assert.AreEqual(AIProfile.Agresiva, AIProfiles.ProfileFor(RivalMix.Agresivos, 2, 3));
            Assert.AreEqual(AIProfile.Prudente, AIProfiles.ProfileFor(RivalMix.Variados, 0, 3));
            Assert.AreEqual(AIProfile.Inconsistente, AIProfiles.ProfileFor(RivalMix.Variados, 2, 3));
        }
    }
}
