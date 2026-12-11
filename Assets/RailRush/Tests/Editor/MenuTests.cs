using NUnit.Framework;
using RailRush.Cars;
using RailRush.Track;
using RailRush.UI;
using UnityEngine;

namespace RailRush.Tests
{
    /// <summary>Piezas del menú nuevo: planos de circuitos, fuentes, iconos y taller de pintura.</summary>
    public class MenuTests
    {
        [Test]
        public void TodosLosCircuitosTienenPlano()
        {
            foreach (var t in TrackLibrary.All)
            {
                var map = TrackMaps.Get(t);
                Assert.IsNotNull(map, t.ToString());
                Assert.Greater(TrackMaps.Length(t), 3f, t.ToString());
            }
        }

        [Test]
        public void FuentesEIconosDelEstilo()
        {
            foreach (var f in new[] { "Rajdhani-Bold", "Rajdhani-SemiBold", "Inter-Regular", "Inter-SemiBold" })
                Assert.IsNotNull(Resources.Load<Font>("RailRush/Fonts/" + f), f);
            foreach (var i in new[] { "coche", "garaje", "circuitos", "records", "multijugador", "ajustes", "correr", "preparar", "izquierda", "derecha", "pintura", "tienda", "crear", "mejoras" })
                Assert.IsNotNull(Resources.Load<Texture2D>("RailRush/UI/icon_" + i), i);
        }

        [Test]
        public void PinturaSeGuardaPorCoche()
        {
            var car = CarModelChoice.Filigrana;
            string key = CarPaint.PrefPrefix + (int)car;
            string before = PlayerPrefs.GetString(key, null);
            try
            {
                CarPaint.Save(car, new Color(0.161f, 0.659f, 1f));
                Assert.IsTrue(CarPaint.TryGetSaved(car, out var c));
                Assert.AreEqual("#29A8FF", CarPaint.Hex(c));
                var spec = new CarSpec();
                CarCatalog.Apply(spec, car);
                CarPaint.Apply(spec, car);
                Assert.IsTrue(spec.customPaint);
                CarPaint.Clear(car);
                Assert.IsFalse(CarPaint.TryGetSaved(car, out _));
            }
            finally
            {
                if (before != null) PlayerPrefs.SetString(key, before); else PlayerPrefs.DeleteKey(key);
            }
        }

        [Test]
        public void RocasDePolyHaven()
        {
            foreach (var r in new[] { "roca_a", "roca_b", "roca_c" })
                Assert.IsNotNull(CarModelLibrary.Load(r, "RailRush/Rocks/"), r);
        }

        [Test]
        public void CochesConTexturaTienenMascaraDePintura()
        {
            foreach (var m in new[] { "muscle", "kart", "filigrana" })
                Assert.IsNotNull(Resources.Load<Texture2D>("RailRush/Cars/" + m + "_paint"), m);
        }
    
        [Test]
        public void IdiomaInglesTraduceYVuelveAlEspanol()
        {
            var before = RailRush.Util.Loc.Current;
            try
            {
                RailRush.Util.Loc.Current = RailRush.Util.Language.English;
                Assert.AreEqual("Garage", RailRush.Util.Loc.T("Garaje"));
                Assert.AreEqual("12 coins", RailRush.Util.Loc.F("{0} monedas", 12));
                Assert.AreEqual("sin traducir", RailRush.Util.Loc.T("sin traducir"), "Sin traducción sale el texto original");
                RailRush.Util.Loc.Current = RailRush.Util.Language.Espanol;
                Assert.AreEqual("Garaje", RailRush.Util.Loc.T("Garaje"));
            }
            finally
            {
                RailRush.Util.Loc.Current = before;
            }
        }

        [Test]
        public void MandosDeQuest()
        {
            foreach (var hand in new[] { "left", "right" })
            {
                Assert.IsNotNull(RailRush.Cars.CarModelLibrary.Load($"quest_{hand}_body", "RailRush/Controllers/"), hand + ": carcasa");
                Assert.IsNotNull(UnityEngine.Resources.Load<UnityEngine.TextAsset>($"RailRush/Controllers/quest_{hand}_rig"), hand + ": piezas");
            }
        }
}
}
