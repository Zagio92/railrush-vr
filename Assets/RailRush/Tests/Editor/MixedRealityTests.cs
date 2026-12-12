using NUnit.Framework;
using RailRush.Modes;
using UnityEngine;

namespace RailRush.Tests
{
    /// <summary>Realidad mixta: orientación de la pista sobre una mesa real según dónde está el jugador.</summary>
    public class MixedRealityTests
    {
        static RealSurface Table() => new RealSurface
        {
            center = new Vector3(0f, 0.75f, 1f),
            axisA = Vector3.right,
            axisB = Vector3.forward,
            sizeA = 1.6f,
            sizeB = 0.8f,
        };

        [Test]
        public void Mesa_DelanteDelJugador_FondoHaciaDelante()
        {
            var rot = MixedRealityArea.FacingFrame(Table(), Vector3.zero, out var size);
            Assert.That(Vector3.Dot(rot * Vector3.forward, Vector3.forward), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(size.x, Is.EqualTo(1.6f).Within(1e-4f), "El ancho es el lado largo, de cara al jugador");
            Assert.That(size.y, Is.EqualTo(0.8f).Within(1e-4f));
        }

        [Test]
        public void Mesa_JugadorAlLado_GiraYIntercambiaMedidas()
        {
            // Jugador a la izquierda de la mesa: el fondo de la pista apunta hacia +X.
            var rot = MixedRealityArea.FacingFrame(Table(), new Vector3(-2f, 0f, 1f), out var size);
            Assert.That(Vector3.Dot(rot * Vector3.forward, Vector3.right), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(size.x, Is.EqualTo(0.8f).Within(1e-4f));
            Assert.That(size.y, Is.EqualTo(1.6f).Within(1e-4f));
        }

        [Test]
        public void Mesa_JugadorDetras_FondoHaciaAtras()
        {
            var rot = MixedRealityArea.FacingFrame(Table(), new Vector3(0f, 0f, 3f), out _);
            Assert.That(Vector3.Dot(rot * Vector3.forward, Vector3.back), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(Mathf.Abs((rot * Vector3.up).y - 1f), Is.LessThan(1e-4f), "La superficie queda horizontal");
        }
    }
}
