using System.Collections.Generic;
using NUnit.Framework;
using RailRush.Race;
using RailRush.Track;
using RailRush.UI;
using RailRush.Util;
using UnityEngine;

namespace RailRush.Tests
{
    /// <summary>Parrilla con varios coches por carril, resistencia con gasolina y textos de la Race TV.</summary>
    public class RaceFormatTests
    {
        [Test]
        public void Parrilla_CincoCochesEnDosCarriles()
        {
            var grid = StartingGrid.Build(5, 2, 1, 0.2f);
            Assert.AreEqual(5, grid.Count);
            // El jugador (primera plaza) sale el último de su carril.
            Assert.AreEqual(1, grid[0].lane);
            Assert.That(grid[0].back, Is.EqualTo(0.4f).Within(1e-5f));
            var used = new HashSet<string>();
            var positions = new HashSet<int>();
            foreach (var s in grid)
            {
                Assert.IsTrue(used.Add(s.lane + "/" + s.back), "Dos coches en la misma plaza");
                Assert.IsTrue(positions.Add(s.position));
                Assert.That(s.position, Is.InRange(1, 5));
            }
            Assert.AreEqual(5, grid[0].position, "Con 5 coches el jugador sale el quinto");
        }

        [Test]
        public void Parrilla_UnCochePorCarrilComoAntes()
        {
            var grid = StartingGrid.Build(4, 4, 2, 0.2f);
            Assert.AreEqual(4, grid.Count);
            foreach (var s in grid) Assert.AreEqual(0f, s.back, "Con un coche por carril todos salen en la línea");
            Assert.AreEqual(2, grid[0].lane);
        }

        [Test]
        public void CochesEnPista_Opciones()
        {
            CollectionAssert.AreEqual(new[] { 2, 3, 4, 5, 6 }, StartingGrid.CarOptions(2));
            CollectionAssert.AreEqual(new[] { 4, 5, 6 }, StartingGrid.CarOptions(4));
        }

        [Test]
        public void Vueltas_CuentanDesdeLaParrilla()
        {
            const float lap = 6f, back = 0.5f;
            Assert.AreEqual(0, Racer.LapsFor(0f, back, lap));
            Assert.AreEqual(0, Racer.LapsFor(back + lap - 0.01f, back, lap));
            Assert.AreEqual(1, Racer.LapsFor(back + lap, back, lap));
            Assert.AreEqual(2, Racer.LapsFor(2f * lap, 0f, lap));
        }

        [Test]
        public void Gasolina_DepositoYReserva()
        {
            foreach (int minutes in new[] { 5, 10, 15 })
            {
                float race = minutes * 60f, tank = FuelSystem.TankFor(race);
                // A ritmo normal: al menos dos paradas (pedido de Sergio).
                float normal = race * FuelSystem.Consumption(0.75f, 0.6f, 1f, tank);
                Assert.That(normal, Is.InRange(3.0f, 3.5f), minutes + " min: depósitos a ritmo normal");
                // Siempre a tope: bastante más gasto (más paradas).
                float flatOut = race * FuelSystem.Consumption(1f, 1f, 1f, tank);
                Assert.Greater(flatOut, normal * 2f, minutes + " min: ir a tope tiene que gastar mucho más");
            }
            Assert.That(FuelSystem.Consumption(0f, 1f, 10f, 100f), Is.EqualTo(0f));
        }

        [Test]
        public void ZonaDeBoxes_EnRecta()
        {
            foreach (var layout in new[] { TrackLibrary.CircuitoDelSur(), TrackLibrary.CircuitoDelValle(2), TrackLibrary.CircuitoDelValle(4), TrackLibrary.CircuitoDelPinar() })
            {
                var path = new TrackPath(layout);
                FuelSystem.FindPitZone(path, null, out float start, out float len);
                Assert.That(len, Is.GreaterThanOrEqualTo(0.3f), layout.displayName);
                for (float d = 0f; d <= len; d += 0.05f)
                {
                    var smp = path.Evaluate(start + d);
                    Assert.That(Mathf.Abs(smp.curvature), Is.LessThan(0.2f), layout.displayName + ": la zona de boxes tiene que ser recta");
                }
            }
        }

        [Test]
        public void Boxes_CircuitosDelLanzamiento()
        {
            foreach (var layout in new[] { TrackLibrary.CircuitoDelSur(), TrackLibrary.CircuitoDelValle(2), TrackLibrary.CircuitoDelValle(4), TrackLibrary.CircuitoDelPinar() })
            {
                var path = new TrackPath(layout);
                string n = layout.displayName;
                Assert.IsTrue(path.HasPitLane, n + ": sin boxes");
                Assert.Less(path.ClosureError, 0.01f, n + ": no cierra");
                Assert.IsTrue(path.IsPitAt(0f), n + ": la meta está en la recta de boxes");
                Assert.That(path.PitLaneLength, Is.GreaterThanOrEqualTo(0.4f), n + ": carril de boxes corto");
                // La entrada está antes de la meta (por detrás, al final de la vuelta).
                Assert.Greater(path.DistanceToPitEntry(0f), path.Length * 0.5f, n + ": la entrada a boxes tiene que ir antes de meta");
                Assert.IsTrue(path.IsPitAt(path.PitStopS), n);
                // La calle de boxes no pisa otro tramo del circuito.
                Assert.Greater(path.PitClearance(path.PitSide), 0.02f, n + ": la calle de boxes choca con otra parte de la pista");
                Assert.That(Mathf.Abs(path.PitLaneOffset), Is.EqualTo(layout.trackWidth * 0.5f + layout.laneSpacing * 0.5f).Within(1e-4f), n);
                // Todo recto en las piezas de boxes.
                foreach (var span in path.Pieces)
                    if (span.piece.IsPit)
                        Assert.Less(Mathf.Abs(path.Evaluate((span.start + span.end) * 0.5f).curvature), 0.01f, n);
            }
        }

        [Test]
        public void RaceTv_Reloj()
        {
            Assert.AreEqual("10:00", RaceTv.FormatClock(600f));
            Assert.AreEqual("01:06", RaceTv.FormatClock(65.2f));
            Assert.AreEqual("00:00", RaceTv.FormatClock(-3f));
        }

        [Test]
        public void TextosNuevos_TraducidosAlIngles()
        {
            foreach (var es in new[]
            {
                "PARRILLA DE SALIDA", "RESULTADOS", "CLASIFICACIÓN", "EN DIRECTO", "BOXES", "GASOLINA", "DIF.",
                "Duración:   {0} min   ›", "POR VUELTAS", "Coches en pista:   {0}   ›", "Poca gasolina: para en boxes", "¡Tiempo! Última vuelta",
            })
                Assert.IsTrue(Loc.HasEnglish(es), es);
        }
    }
}
