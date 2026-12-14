using NUnit.Framework;
using RailRush.Track;

namespace RailRush.Tests
{
    /// <summary>Los niveles de detalle no deben bailar con pequeños movimientos de cabeza.</summary>
    public class LodTests
    {
        [Test]
        public void Lod_ConHisteresis()
        {
            float t1 = TreeField.Lod1Distance, t2 = TreeField.Lod2Distance;
            Assert.AreEqual(0, TreeField.StickyLod(0, t1 * 1.05f, t1, t2), "Un poco más allá del umbral no cambia");
            Assert.AreEqual(1, TreeField.StickyLod(0, t1 * 1.3f, t1, t2));
            Assert.AreEqual(1, TreeField.StickyLod(1, t1 * 0.95f, t1, t2), "Ni al volver un poco");
            Assert.AreEqual(0, TreeField.StickyLod(1, t1 * 0.7f, t1, t2));
            Assert.AreEqual(2, TreeField.StickyLod(0, t2 * 1.5f, t1, t2));
            Assert.AreEqual(0, TreeField.StickyLod(2, t1 * 0.5f, t1, t2));
        }
    }
}
