using System;
using System.Collections.Generic;
using RailRush.Cars;
using RailRush.Input;
using RailRush.Player;
using RailRush.Progress;
using RailRush.Race;
using RailRush.Track;
using RailRush.Util;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace RailRush.UI
{
    /// <summary>Modos de juego del menú principal.</summary>
    public enum RaceMode
    {
        Contrarreloj,   // solo, contra el reloj
        ContraIA,       // un rival controlado por la IA
    }

    /// <summary>Lo que el jugador ha elegido en el menú.</summary>
    public struct MenuSelection
    {
        public RaceMode mode;
        public CarModelChoice car;
        public int laps;
        public RivalMix rivals;
        public AIDifficulty difficulty;
    }

    /// <summary>
    /// Menú principal en el mundo con el estilo RailRush VR Look: panel flotante oscuro con migas de pan y título grande,
    /// carril de iconos redondos a la izquierda (Coche, Garaje, Circuitos, Récords, Multijugador, Ajustes) y dos pestañas
    /// abajo (PREPARAR y CORRER). Página de coche con el coche girando en una ventana, flechas para cambiarlo, bloque INFO
    /// y taller de pintura (tono, saturación, brillo, colores rápidos y valor hexadecimal).
    /// Se maneja apuntando con el mando y apretando el gatillo (los deslizadores se arrastran con el gatillo apretado),
    /// con el joystick + A, o en el PC con el ratón o las flechas + Intro.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class MainMenu : MonoBehaviour
    {
        public event Action<MenuSelection> Play;
        /// <summary>El jugador ha elegido otro circuito (hay que reconstruir la pista).</summary>
        public event Action<TrackChoice> TrackChanged;
        TrackChoice track;

        static readonly int[] LapOptions = { 3, 5, 10, 20 };
        const float Width = 1280f, Height = 1080f, Scale = 0.0007f;
        // Panel principal (el carril de iconos va a su izquierda y las pestañas debajo).
        const float PanelX = 70f, PanelY = 70f, PanelW = 1140f, PanelH = 920f;
        const float Left = -470f, Right = 610f, ContentTop = 330f, ContentBottom = -375f;
        const string PrefCar = "railrush_coche", PrefLaps = "railrush_vueltas", PrefMode = "railrush_modo";
        const string PrefRivals = "railrush_rivales", PrefDifficulty = "railrush_dificultad";
        const float PaintInterval = 0.08f;

        enum Page { Car, Garage, Upgrades, Race, Tracks, Records, Settings, Shop }
        enum Style { Normal, Primary, Rail, Tab, Arrow, Card, Toggle, Slider, Swatch }

        class MenuButton
        {
            public RectTransform rt;
            public Image bg, outline, icon;
            public Text label, caption;
            public Action onClick;
            public Action<float> onDrag;
            public Func<bool> selected;
            public bool enabled = true;
            public Style style;
            public RectTransform track, knob;
            public Color swatch;
        }

        /// <summary>Página que se abre la próxima vez (sobrevive a la reconstrucción del mundo al cambiar de circuito).</summary>
        static Page? pendingPage;

        PlayerRig rig;
        Page page;
        readonly Dictionary<Page, Transform> pages = new Dictionary<Page, Transform>();
        readonly Dictionary<Page, List<MenuButton>> pageButtons = new Dictionary<Page, List<MenuButton>>();
        readonly List<MenuButton> globalButtons = new List<MenuButton>();
        readonly List<MenuButton> active = new List<MenuButton>();
        Text breadcrumb, title, coins, hint;
        LineRenderer laser;
        int focus;
        float prevTriggerL, prevTriggerR, stickTimer, stickTimerX;
        MenuButton dragging;

        // Coche y pintura.
        Transform turntable;
        GameObject previewCar;
        CarVisual previewVisual;
        Text carName, carCategory, carDesc, carWeight, carIndexText, tireHint, hexText;
        Image categoryChip, swatchBig;
        MenuButton tireButton, hueSlider, satSlider, valSlider;
        Texture2D hueRamp, satRamp, valRamp;
        float hue, sat, val;
        bool paintDirty;
        float lastPaint;

        // Garaje y mejoras.
        readonly MenuButton[][] upgradeRows = new MenuButton[3][];
        Text garageCar, garageParts, garageEffect, garageStatus, upgradesCar, upgradesEffect;

        // Carrera.
        RaceMode mode = RaceMode.ContraIA;
        MenuButton lapsButton, rivalsButton, difficultyButton, goButton, timeTrialToggle, aiToggle;
        Text raceTrackName, raceTrackInfo, raceDesc;
        RawImage raceMap;

        // Récords y ajustes.
        Text recordsText, heightText;

        int carIndex;
        int lapIndex = 1;
        int rivalsIndex;
        int difficultyIndex = 1;

        public bool IsOpen => gameObject.activeSelf;

        public static MainMenu Build(PlayerRig rig, TrackChoice track = TrackChoice.Sur, int laneCount = 2)
        {
            var go = new GameObject("Menu principal", typeof(RectTransform));
            var menu = go.AddComponent<MainMenu>();
            menu.rig = rig;
            menu.track = track;
            menu.BuildInternal();
            return menu;
        }

        CarModelChoice SelectedCar => CarCatalog.All[carIndex];

        // ------------------------------------------------------------------ construcción

        void BuildInternal()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = rig.Camera;
            var rt = (RectTransform)transform;
            rt.sizeDelta = new Vector2(Width, Height);
            rt.localScale = Vector3.one * Scale;

            // Preferencias guardadas.
            int savedCar = PlayerPrefs.GetInt(PrefCar, (int)CarModelChoice.BestiaV8);
            carIndex = Mathf.Max(0, Array.IndexOf(CarCatalog.All, (CarModelChoice)savedCar));
            lapIndex = Mathf.Max(0, Array.IndexOf(LapOptions, PlayerPrefs.GetInt(PrefLaps, 5)));
            rivalsIndex = Mathf.Max(0, Array.IndexOf(AIProfiles.Mixes, (RivalMix)PlayerPrefs.GetInt(PrefRivals, 0)));
            difficultyIndex = Mathf.Max(0, Array.IndexOf(AIProfiles.Levels, (AIDifficulty)PlayerPrefs.GetInt(PrefDifficulty, (int)AIDifficulty.Normal)));
            mode = PlayerPrefs.GetInt(PrefMode, (int)RaceMode.ContraIA) == (int)RaceMode.Contrarreloj ? RaceMode.Contrarreloj : RaceMode.ContraIA;

            BuildFrame();
            BuildRail();
            BuildTabs();
            BuildCarPage();
            BuildGaragePage();
            BuildUpgradesPage();
            BuildShopPage();
            BuildRacePage();
            BuildTracksPage();
            BuildRecordsPage();
            BuildSettingsPage();
            BuildTurntable();

            // Rayo del mando.
            laser = new GameObject("Laser").AddComponent<LineRenderer>();
            laser.transform.SetParent(rig.transform, false);
            laser.useWorldSpace = true;
            laser.positionCount = 2;
            laser.widthMultiplier = 0.004f;
            laser.sharedMaterial = MaterialLibrary.Unlit(UiKit.Blue);
            laser.enabled = false;

            RefreshLabels();
            ShowPage(Page.Race);
        }

        void BuildFrame()
        {
            // Sombra suave y panel.
            UiKit.Box("Sombra", transform, new Vector2(PanelX + 6f, PanelY - 10f), new Vector2(PanelW + 24f, PanelH + 24f), new Color(0f, 0f, 0f, 0.35f), 40f);
            UiKit.Box("Panel", transform, new Vector2(PanelX, PanelY), new Vector2(PanelW, PanelH), UiKit.Bg, 30f);
            UiKit.Box("Borde", transform, new Vector2(PanelX, PanelY), new Vector2(PanelW, PanelH), new Color(UiKit.Blue.r, UiKit.Blue.g, UiKit.Blue.b, 0.35f), 30f, UiKit.RoundedOutline);

            float top = PanelY + PanelH * 0.5f;
            breadcrumb = UiKit.Label(transform, "", UiKit.BodySemi, 24, new Vector2(Left + 330f, top - 46f), new Vector2(660f, 40f), UiKit.Muted);
            UiKit.Disc("Moneda", transform, new Vector2(Right - 250f, top - 46f), 26f, UiKit.Amber);
            UiKit.Disc("MonedaAro", transform, new Vector2(Right - 250f, top - 46f), 18f, new Color(0.75f, 0.5f, 0.05f), 0.25f);
            coins = UiKit.Label(transform, "", UiKit.BodySemi, 26, new Vector2(Right - 250f + 22f + 120f, top - 46f), new Vector2(240f, 40f), UiKit.Amber);
            var line = UiKit.Rect("Linea", transform, new Vector2(PanelX, top - 80f), new Vector2(PanelW - 60f, 2f)).gameObject.AddComponent<Image>();
            line.color = new Color(UiKit.Blue.r, UiKit.Blue.g, UiKit.Blue.b, 0.25f);
            line.raycastTarget = false;

            var bar = UiKit.Rect("BarraTitulo", transform, new Vector2(Left + 4f, top - 135f), new Vector2(8f, 58f)).gameObject.AddComponent<Image>();
            bar.color = UiKit.Blue;
            bar.raycastTarget = false;
            title = UiKit.Label(transform, "", UiKit.Title, 72, new Vector2(Left + 30f + 400f, top - 133f), new Vector2(800f, 84f), Color.white);

            hint = UiKit.Label(transform, "", UiKit.Body, 22, new Vector2(PanelX, -Height * 0.5f + 22f), new Vector2(PanelW, 32f), UiKit.Muted, TextAnchor.MiddleCenter);
        }

        void BuildRail()
        {
            float x = -575f, cy = PanelY - 20f;
            UiKit.Box("Carril", transform, new Vector2(x, cy), new Vector2(120f, 880f), UiKit.Bg, 60f);
            UiKit.Box("CarrilBorde", transform, new Vector2(x, cy), new Vector2(120f, 880f), new Color(UiKit.Blue.r, UiKit.Blue.g, UiKit.Blue.b, 0.3f), 60f, UiKit.RoundedOutline);
            var items = new (string icon, string caption, Page? page)[]
            {
                ("coche", "Coche", Page.Car),
                ("garaje", "Garaje", Page.Garage),
                ("circuitos", "Circuitos", Page.Tracks),
                ("records", "Récords", Page.Records),
                ("multijugador", "Multijugador", null),
                ("tienda", "Tienda", Page.Shop),
                ("crear", "Crear pistas", null),
                ("ajustes", "Ajustes", Page.Settings),
            };
            float y = cy + 370f;
            foreach (var it in items)
            {
                var target = it.page;
                var b = AddRound(globalButtons, transform, it.icon, new Vector2(x, y), 72f, Style.Rail,
                                 target.HasValue ? () => ShowPage(target.Value) : (Action)null);
                b.caption = UiKit.Label(b.rt, it.caption, UiKit.BodySemi, 16, new Vector2(0f, -50f), new Vector2(118f, 24f), UiKit.Soft, TextAnchor.MiddleCenter);
                if (target.HasValue)
                {
                    var pg = target.Value;
                    b.selected = () => page == pg || (pg == Page.Garage && page == Page.Upgrades);
                }
                else
                {
                    // Multijugador y editor de pistas: todavía no.
                    b.enabled = false;
                    b.caption.text = it.caption + "\n<size=12>próximamente</size>";
                    b.caption.rectTransform.sizeDelta = new Vector2(118f, 40f);
                    b.caption.rectTransform.anchoredPosition = new Vector2(0f, -56f);
                }
                y -= 108f;
            }
        }

        void BuildTabs()
        {
            float y = PanelY - PanelH * 0.5f - 62f;
            var prep = AddButton(globalButtons, transform, "PREPARAR", new Vector2(PanelX - 155f, y), new Vector2(290f, 76f), () => ShowPage(Page.Car), Style.Tab, "preparar");
            prep.selected = () => page == Page.Car || page == Page.Garage || page == Page.Upgrades;
            var run = AddButton(globalButtons, transform, "CORRER", new Vector2(PanelX + 155f, y), new Vector2(290f, 76f), () => ShowPage(Page.Race), Style.Tab, "correr");
            run.selected = () => page == Page.Race || page == Page.Tracks;
        }

        Transform NewPage(Page p)
        {
            var t = UiKit.Rect(p.ToString(), transform, Vector2.zero, new Vector2(Width, Height));
            pages[p] = t;
            pageButtons[p] = new List<MenuButton>();
            return t;
        }

        static Vector2 Center(float x0, float x1, float y0, float y1) => new Vector2((x0 + x1) * 0.5f, (y0 + y1) * 0.5f);
        static Vector2 Size(float x0, float x1, float y0, float y1) => new Vector2(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0));

        void PreviewWindow(Transform parent, float x0, float x1, float y0, float y1)
        {
            UiKit.Box("Ventana", parent, Center(x0, x1, y0, y1), Size(x0, x1, y0, y1), Color.white, 22f,
                      UiKit.RoundedGradient(new Color(0.16f, 0.25f, 0.4f), new Color(0.05f, 0.07f, 0.11f)));
            UiKit.Box("VentanaBorde", parent, Center(x0, x1, y0, y1), Size(x0, x1, y0, y1), new Color(1f, 1f, 1f, 0.08f), 22f, UiKit.RoundedOutline);
        }

        void BuildCarPage()
        {
            var p = NewPage(Page.Car);
            var list = pageButtons[Page.Car];
            // Ventana con el coche girando (la peana va delante, en 3D) y flechas para cambiarlo.
            const float wx0 = Left, wx1 = 150f, wy0 = ContentTop, wy1 = -50f;
            PreviewWindow(p, wx0, wx1, wy0, wy1);
            carIndexText = UiKit.Label(p, "", UiKit.BodySemi, 22, new Vector2(wx1 - 70f, wy0 - 30f), new Vector2(110f, 32f), UiKit.Soft, TextAnchor.MiddleRight);
            AddRound(list, p, "izquierda", new Vector2(wx0 + 50f, (wy0 + wy1) * 0.5f), 72f, Style.Arrow, () => ChangeCar(-1));
            AddRound(list, p, "derecha", new Vector2(wx1 - 50f, (wy0 + wy1) * 0.5f), 72f, Style.Arrow, () => ChangeCar(1));

            // Bloque INFO.
            const float ix0 = 180f, ix1 = Right;
            UiKit.Box("Info", p, Center(ix0, ix1, wy0, wy1), Size(ix0, ix1, wy0, wy1), UiKit.Card, 22f);
            float cx = (ix0 + ix1) * 0.5f, w = ix1 - ix0 - 40f;
            UiKit.Label(p, "INFO", UiKit.BodySemi, 22, new Vector2(cx, wy0 - 32f), new Vector2(w, 30f), UiKit.Blue);
            carName = UiKit.Label(p, "", UiKit.Title, 50, new Vector2(cx, wy0 - 78f), new Vector2(w, 58f), Color.white);
            categoryChip = UiKit.Box("Categoria", p, new Vector2(ix0 + 20f + 55f, wy0 - 128f), new Vector2(110f, 34f), UiKit.Amber, 17f);
            carCategory = UiKit.Label(categoryChip.transform, "", UiKit.BodySemi, 19, Vector2.zero, new Vector2(102f, 30f), UiKit.Ink, TextAnchor.MiddleCenter);
            carWeight = UiKit.Label(p, "", UiKit.BodySemi, 18, new Vector2(cx + 65f, wy0 - 128f), new Vector2(w - 130f, 32f), UiKit.Soft, TextAnchor.MiddleRight);
            carDesc = UiKit.Label(p, "", UiKit.Body, 21, new Vector2(cx, wy0 - 202f), new Vector2(w, 88f), UiKit.Soft, TextAnchor.UpperLeft);
            // Pista de neumáticos por encima del botón, sin tocar su marco de foco (antes se tapaba al señalarlo).
            tireHint = UiKit.Label(p, "", UiKit.Body, 18, new Vector2(cx, wy1 + 100f), new Vector2(w, 44f), UiKit.Muted, TextAnchor.MiddleLeft);
            tireButton = AddButton(list, p, "", new Vector2(cx, wy1 + 38f), new Vector2(w, 56f), CycleTires);

            // Taller de pintura.
            const float py0 = -75f, py1 = ContentBottom;
            UiKit.Box("Pintura", p, Center(Left, Right, py0, py1), Size(Left, Right, py0, py1), UiKit.Card, 22f);
            UiKit.IconImage("pintura", p, new Vector2(Left + 38f, py0 - 32f), 30f, UiKit.Blue);
            UiKit.Label(p, "TALLER DE PINTURA", UiKit.BodySemi, 22, new Vector2(Left + 60f + 200f, py0 - 32f), new Vector2(400f, 30f), UiKit.Blue);
            swatchBig = UiKit.Box("Muestra", p, new Vector2(Left + 100f, -210f), new Vector2(140f, 140f), Color.white, 18f);
            UiKit.Box("MuestraBorde", p, new Vector2(Left + 100f, -210f), new Vector2(140f, 140f), new Color(1f, 1f, 1f, 0.25f), 18f, UiKit.RoundedOutline);
            hexText = UiKit.Label(p, "", UiKit.TitleSemi, 32, new Vector2(Left + 100f, -320f), new Vector2(170f, 40f), Color.white, TextAnchor.MiddleCenter);

            hueRamp = UiKit.Ramp("tono");
            UiKit.FillRamp(hueRamp, t => Color.HSVToRGB(t, 0.85f, 1f));
            satRamp = UiKit.Ramp("saturacion");
            valRamp = UiKit.Ramp("brillo");
            hueSlider = AddSlider(list, p, "Tono", -150f, hueRamp, t => { hue = t; paintDirty = true; });
            satSlider = AddSlider(list, p, "Saturación", -222f, satRamp, t => { sat = t; paintDirty = true; });
            valSlider = AddSlider(list, p, "Brillo", -294f, valRamp, t => { val = t; paintDirty = true; });

            // Colores rápidos y "De serie".
            for (int i = 0; i < CarPaint.Presets.Length; i++)
            {
                var c = CarPaint.Presets[i];
                var pos = new Vector2(415f + (i % 3) * 70f, -158f - (i / 3) * 70f);
                var b = AddRound(list, p, null, pos, 54f, Style.Swatch, () => SetPaintColor(c));
                b.swatch = c;
                b.bg.color = c;
                b.selected = () => CarPaint.Hex(CurrentPaint()) == CarPaint.Hex(c);
            }
            AddButton(list, p, "De serie", new Vector2(485f, -320f), new Vector2(210f, 52f), ResetPaint);
        }

        void BuildGaragePage()
        {
            var p = NewPage(Page.Garage);
            var list = pageButtons[Page.Garage];
            // Elegir el coche en el garaje (el mismo que en la página Coche) y ver lo que lleva montado.
            const float wx0 = Left, wx1 = 150f, wy0 = ContentTop, wy1 = -50f;
            PreviewWindow(p, wx0, wx1, wy0, wy1);
            AddRound(list, p, "izquierda", new Vector2(wx0 + 50f, (wy0 + wy1) * 0.5f), 72f, Style.Arrow, () => { ChangeCar(-1); RefreshGarage(); });
            AddRound(list, p, "derecha", new Vector2(wx1 - 50f, (wy0 + wy1) * 0.5f), 72f, Style.Arrow, () => { ChangeCar(1); RefreshGarage(); });

            const float ix0 = 180f, ix1 = Right;
            float cx = (ix0 + ix1) * 0.5f, w = ix1 - ix0 - 40f;
            UiKit.Box("Montado", p, Center(ix0, ix1, ContentTop, ContentBottom), Size(ix0, ix1, ContentTop, ContentBottom), UiKit.Card, 22f);
            UiKit.Label(p, "COCHE", UiKit.BodySemi, 22, new Vector2(cx, ContentTop - 32f), new Vector2(w, 30f), UiKit.Blue);
            garageCar = UiKit.Label(p, "", UiKit.Title, 44, new Vector2(cx, ContentTop - 80f), new Vector2(w, 54f), Color.white);
            UiKit.Label(p, "LLEVA MONTADO", UiKit.BodySemi, 22, new Vector2(cx, ContentTop - 140f), new Vector2(w, 30f), UiKit.Blue);
            garageParts = UiKit.Label(p, "", UiKit.Body, 22, new Vector2(cx, ContentTop - 245f), new Vector2(w, 170f), Color.white, TextAnchor.UpperLeft);
            var up = AddButton(list, p, "Mejoras  ›", new Vector2(cx, ContentBottom + 62f), new Vector2(w, 90f), () => ShowPage(Page.Upgrades), Style.Normal, "mejoras");
            up.label.font = UiKit.Title;
            up.label.fontSize = up.label.resizeTextMaxSize = 40;

            // Cómo anda con lo montado, bajo la ventana.
            UiKit.Box("Datos", p, Center(Left, 150f, -75f, ContentBottom), Size(Left, 150f, -75f, ContentBottom), UiKit.Card, 22f);
            UiKit.Label(p, "CÓMO ANDA", UiKit.BodySemi, 22, new Vector2((Left + 150f) * 0.5f, -107f), new Vector2(580f, 30f), UiKit.Blue);
            garageEffect = UiKit.Label(p, "", UiKit.Body, 22, new Vector2((Left + 150f) * 0.5f, -235f), new Vector2(580f, 200f), UiKit.Soft, TextAnchor.UpperLeft);
        }

        void BuildUpgradesPage()
        {
            var p = NewPage(Page.Upgrades);
            var list = pageButtons[Page.Upgrades];
            upgradesCar = UiKit.Label(p, "", UiKit.TitleSemi, 34, new Vector2(Right - 260f, ContentTop + 60f), new Vector2(500f, 44f), UiKit.Soft, TextAnchor.MiddleRight);
            const float cw = 340f, gap = 30f, top = ContentTop, bottom = -150f;
            var icons = new[] { "garaje", "circuitos", "coche" };
            for (int k = 0; k < Progression.Upgrades.Length; k++)
            {
                var u = Progression.Upgrades[k];
                float cx = Left + cw * 0.5f + k * (cw + gap);
                UiKit.Box("Columna", p, new Vector2(cx, (top + bottom) * 0.5f), new Vector2(cw, top - bottom), UiKit.Card, 22f);
                UiKit.Label(p, Progression.Name(u).ToUpperInvariant(), UiKit.Title, 40, new Vector2(cx, top - 38f), new Vector2(cw - 40f, 50f), Color.white, TextAnchor.MiddleCenter);
                var row = new MenuButton[Progression.MaxLevel + 1];
                for (int level = 0; level <= Progression.MaxLevel; level++)
                {
                    int lv = level;
                    var b = AddButton(list, p, "", new Vector2(cx, top - 112f - level * 90f), new Vector2(cw - 30f, 78f), () => ChooseUpgrade(u, lv));
                    b.label.alignment = TextAnchor.MiddleLeft;
                    b.label.fontSize = b.label.resizeTextMaxSize = 22;
                    b.selected = () => Progression.Data.For(SelectedCar).Equipped(u) == lv;
                    row[level] = b;
                }
                upgradeRows[k] = row;
            }
            UiKit.Box("Efecto", p, Center(Left, Right, -170f, -285f), Size(Left, Right, -170f, -285f), UiKit.Card, 22f);
            upgradesEffect = UiKit.Label(p, "", UiKit.Body, 24, Center(Left + 30f, Right - 30f, -175f, -280f), Size(Left + 30f, Right - 30f, -175f, -280f), UiKit.Soft);
            AddButton(list, p, "‹  Garaje", new Vector2(Left + 150f, ContentBottom + 38f), new Vector2(300f, 64f), () => ShowPage(Page.Garage));
            garageStatus = UiKit.Label(p, "", UiKit.Body, 22, new Vector2(240f, ContentBottom + 38f), new Vector2(740f, 64f), UiKit.Amber);
        }

        void BuildShopPage()
        {
            var p = NewPage(Page.Shop);
            UiKit.Label(p, "Aquí verás los coches y circuitos nuevos que se puedan comprar: en paquetes (salen más a cuenta) o sueltos. " +
                           "Lo que ganas jugando sirve para mejorar los coches del juego base.", UiKit.Body, 24,
                        new Vector2((Left + Right) * 0.5f, ContentTop - 45f), new Vector2(Right - Left, 90f), UiKit.Soft, TextAnchor.UpperLeft);
            var cards = new (string icon, string name, string desc)[]
            {
                ("coche", "Paquete de coches", "Varios coches nuevos de una categoría (GT, rally, clásicos...)."),
                ("circuitos", "Paquete de circuitos", "Circuitos nuevos con su decorado y sus retos."),
                ("coche", "Coches sueltos", "Un coche nuevo, con su pintura y sus mejoras."),
                ("circuitos", "Circuitos sueltos", "Un circuito nuevo para correr contra el crono o la IA."),
            };
            const float cw = 525f, ch = 250f;
            for (int i = 0; i < cards.Length; i++)
            {
                var c = cards[i];
                var pos = new Vector2(Left + cw * 0.5f + (i % 2) * (cw + 30f), ContentTop - 130f - ch * 0.5f - (i / 2) * (ch + 25f));
                var card = UiKit.Box("Tarjeta", p, pos, new Vector2(cw, ch), UiKit.Card, 22f);
                UiKit.Disc("Fondo", card.transform, new Vector2(-cw * 0.5f + 80f, 30f), 104f, UiKit.ButtonIdle);
                UiKit.IconImage(c.icon, card.transform, new Vector2(-cw * 0.5f + 80f, 30f), 60f, UiKit.Blue);
                UiKit.Label(card.transform, c.name, UiKit.Title, 38, new Vector2(70f, 60f), new Vector2(cw - 200f, 48f), Color.white);
                UiKit.Label(card.transform, c.desc, UiKit.Body, 20, new Vector2(70f, -5f), new Vector2(cw - 200f, 70f), UiKit.Soft, TextAnchor.UpperLeft);
                var chip = UiKit.Box("Pronto", card.transform, new Vector2(cw * 0.5f - 110f, -ch * 0.5f + 34f), new Vector2(180f, 36f), new Color(0.35f, 0.38f, 0.45f), 18f);
                UiKit.Label(chip.transform, "PRÓXIMAMENTE", UiKit.BodySemi, 17, Vector2.zero, new Vector2(170f, 32f), UiKit.Ink, TextAnchor.MiddleCenter);
            }
        }

        void BuildRacePage()
        {
            var p = NewPage(Page.Race);
            var list = pageButtons[Page.Race];
            // Tarjeta del circuito con su plano.
            const float cx0 = Left, cx1 = 150f;
            float ccx = (cx0 + cx1) * 0.5f, cw = cx1 - cx0 - 40f;
            UiKit.Box("Circuito", p, Center(cx0, cx1, ContentTop, ContentBottom), Size(cx0, cx1, ContentTop, ContentBottom), UiKit.Card, 22f);
            PreviewWindow(p, cx0 + 14f, cx1 - 14f, ContentTop - 14f, -40f);
            raceMap = UiKit.Rect("Plano", p, Center(cx0 + 30f, cx1 - 30f, ContentTop - 30f, -24f), Size(cx0 + 30f, cx1 - 30f, ContentTop - 30f, -24f)).gameObject.AddComponent<RawImage>();
            raceMap.raycastTarget = false;
            raceTrackName = UiKit.Label(p, "", UiKit.Title, 46, new Vector2(ccx, -85f), new Vector2(cw, 56f), Color.white);
            raceTrackInfo = UiKit.Label(p, "", UiKit.Body, 21, new Vector2(ccx, -175f), new Vector2(cw, 110f), UiKit.Soft, TextAnchor.UpperLeft);
            AddButton(list, p, "Cambiar circuito  ›", new Vector2(ccx, ContentBottom + 50f), new Vector2(cw, 60f), () => ShowPage(Page.Tracks), Style.Normal, "circuitos");

            // Modo y ajustes.
            const float rx0 = 180f, rx1 = Right;
            float rcx = (rx0 + rx1) * 0.5f, rw = rx1 - rx0;
            UiKit.Label(p, "MODO", UiKit.BodySemi, 22, new Vector2(rcx, ContentTop - 18f), new Vector2(rw, 30f), UiKit.Blue);
            timeTrialToggle = AddButton(list, p, "CONTRARRELOJ", new Vector2(rx0 + rw * 0.25f - 4f, ContentTop - 72f), new Vector2(rw * 0.5f - 8f, 62f), () => SetMode(RaceMode.Contrarreloj), Style.Toggle);
            timeTrialToggle.selected = () => mode == RaceMode.Contrarreloj;
            aiToggle = AddButton(list, p, "CONTRA LA IA", new Vector2(rx0 + rw * 0.75f + 4f, ContentTop - 72f), new Vector2(rw * 0.5f - 8f, 62f), () => SetMode(RaceMode.ContraIA), Style.Toggle);
            aiToggle.selected = () => mode == RaceMode.ContraIA;
            foreach (var tg in new[] { timeTrialToggle, aiToggle })
            {
                tg.label.fontSize = tg.label.resizeTextMaxSize = 22;
                tg.label.horizontalOverflow = HorizontalWrapMode.Overflow;
            }
            UiKit.Label(p, "AJUSTES DE CARRERA", UiKit.BodySemi, 22, new Vector2(rcx, ContentTop - 140f), new Vector2(rw, 30f), UiKit.Blue);
            lapsButton = AddButton(list, p, "", new Vector2(rcx, ContentTop - 192f), new Vector2(rw, 58f), CycleLaps);
            rivalsButton = AddButton(list, p, "", new Vector2(rcx, ContentTop - 260f), new Vector2(rw, 58f), CycleRivals);
            difficultyButton = AddButton(list, p, "", new Vector2(rcx, ContentTop - 328f), new Vector2(rw, 58f), CycleDifficulty);
            raceDesc = UiKit.Label(p, "", UiKit.Body, 20, new Vector2(rcx, -95f), new Vector2(rw, 100f), UiKit.Soft, TextAnchor.UpperLeft);
            goButton = AddButton(list, p, "¡A CORRER!", new Vector2(rcx, ContentBottom + 62f), new Vector2(rw, 116f), () => StartRace(mode), Style.Primary);
        }

        void BuildTracksPage()
        {
            var p = NewPage(Page.Tracks);
            var list = pageButtons[Page.Tracks];
            var all = TrackLibrary.All;
            const float cw = 340f, ch = 214f, gap = 30f;
            for (int i = 0; i < all.Length; i++)
            {
                var t = all[i];
                int col = i % 3, row = i / 3;
                var pos = new Vector2(Left + cw * 0.5f + col * (cw + gap), ContentTop - ch * 0.5f - row * (ch + 20f));
                var b = AddButton(list, p, "", pos, new Vector2(cw, ch), () => ChooseTrack(t), Style.Card);
                b.selected = () => track == t;
                var map = UiKit.Rect("Plano", b.rt, new Vector2(0f, 22f), new Vector2(cw - 40f, ch - 80f)).gameObject.AddComponent<RawImage>();
                map.texture = TrackMaps.Get(t);
                map.raycastTarget = false;
                b.label.rectTransform.anchoredPosition = new Vector2(0f, -ch * 0.5f + 26f);
                b.label.rectTransform.sizeDelta = new Vector2(cw - 30f, 34f);
                b.label.fontSize = 22;
                b.label.resizeTextMaxSize = 22;
                b.label.text = TrackLibrary.Name(t);
                var medal = Medals.Earned(TrackLibrary.Id(t));
                string tag = !Unlocks.IsUnlocked(t) ? "BLOQUEADO" : medal != Medal.Ninguna ? MedalTag(medal).ToUpperInvariant() : TrackLibrary.IsRally(t) ? "RALLY" : "";
                if (tag.Length > 0)
                {
                    var chip = UiKit.Box("Etiqueta", b.rt, new Vector2(cw * 0.5f - 72f, ch * 0.5f - 24f), new Vector2(124f, 28f),
                                         !Unlocks.IsUnlocked(t) ? new Color(0.35f, 0.38f, 0.45f) : UiKit.Amber, 14f);
                    UiKit.Label(chip.transform, tag, UiKit.BodySemi, 15, Vector2.zero, new Vector2(118f, 24f), UiKit.Ink, TextAnchor.MiddleCenter);
                }
            }
        }

        void BuildRecordsPage()
        {
            var p = NewPage(Page.Records);
            UiKit.Box("Records", p, Center(Left, Right, ContentTop, ContentBottom), Size(Left, Right, ContentTop, ContentBottom), UiKit.Card, 22f);
            recordsText = UiKit.Label(p, "", UiKit.Body, 24, Center(Left, Right, ContentTop, ContentBottom), Size(Left + 30f, Right - 30f, ContentTop - 25f, ContentBottom + 25f), Color.white, TextAnchor.UpperLeft);
        }

        void BuildSettingsPage()
        {
            var p = NewPage(Page.Settings);
            var list = pageButtons[Page.Settings];
            float cx = (Left + Right) * 0.5f, w = Right - Left;
            UiKit.Box("Mesa", p, new Vector2(cx, ContentTop - 70f), new Vector2(w, 140f), UiKit.Card, 22f);
            UiKit.Label(p, "ALTURA DE LA MESA", UiKit.BodySemi, 22, new Vector2(Left + 230f, ContentTop - 40f), new Vector2(420f, 30f), UiKit.Blue);
            UiKit.Label(p, "Ajústala para que quede a la altura de la cintura (también con el joystick derecho).", UiKit.Body, 20,
                        new Vector2(Left + 300f, ContentTop - 95f), new Vector2(560f, 56f), UiKit.Soft, TextAnchor.UpperLeft);
            heightText = UiKit.Label(p, "", UiKit.Title, 52, new Vector2(Right - 185f, ContentTop - 70f), new Vector2(150f, 60f), Color.white, TextAnchor.MiddleCenter);
            BigLabel(AddButton(list, p, "−", new Vector2(Right - 310f, ContentTop - 70f), new Vector2(80f, 80f), () => AdjustTable(-0.01f), Style.Arrow));
            BigLabel(AddButton(list, p, "+", new Vector2(Right - 60f, ContentTop - 70f), new Vector2(80f, 80f), () => AdjustTable(0.01f), Style.Arrow));

            UiKit.Box("Mixta", p, new Vector2(cx, ContentTop - 245f), new Vector2(w, 150f), UiKit.Card, 22f);
            UiKit.Label(p, "REALIDAD MIXTA", UiKit.BodySemi, 22, new Vector2(Left + 230f, ContentTop - 200f), new Vector2(420f, 30f), UiKit.Blue);
            UiKit.Label(p, "La pista sobre tu mesa o tu suelo de verdad.", UiKit.Body, 20, new Vector2(Left + 300f, ContentTop - 250f), new Vector2(560f, 40f), UiKit.Soft, TextAnchor.UpperLeft);
            AddButton(list, p, "Próximamente", new Vector2(Right - 160f, ContentTop - 245f), new Vector2(260f, 62f), null).enabled = false;

            AddButton(list, p, "Salir del juego", new Vector2(cx, ContentBottom + 50f), new Vector2(360f, 64f), Quit);
        }

        void BuildTurntable()
        {
            var pedestalMat = MaterialLibrary.Lit(new Color(0.1f, 0.12f, 0.18f), 0.6f, 0.3f);
            var ringMat = MaterialLibrary.Unlit(UiKit.Blue);
            turntable = new GameObject("Peana").transform;
            turntable.SetParent(transform, false);
            turntable.localPosition = new Vector3((Left + 150f) * 0.5f, 40f, -110f);
            turntable.localScale = Vector3.one / Scale; // trabajar en metros dentro de la peana
            MaterialLibrary.Primitive(PrimitiveType.Cylinder, turntable, new Vector3(0f, -0.006f, 0f), new Vector3(0.3f, 0.006f, 0.3f), pedestalMat, "Disco");
            MaterialLibrary.Primitive(PrimitiveType.Cylinder, turntable, new Vector3(0f, -0.005f, 0f), new Vector3(0.312f, 0.004f, 0.312f), ringMat, "Aro");
        }

        // ------------------------------------------------------------------ piezas

        MenuButton AddButton(List<MenuButton> list, Transform parent, string text, Vector2 pos, Vector2 size, Action onClick,
                             Style style = Style.Normal, string icon = null)
        {
            float radius = style == Style.Tab ? size.y * 0.5f : style == Style.Primary ? 26f : style == Style.Card ? 20f : 14f;
            var bg = UiKit.Box("Boton", parent, pos, size, UiKit.ButtonIdle, radius);
            var b = new MenuButton { rt = bg.rectTransform, bg = bg, onClick = onClick, style = style };
            b.outline = UiKit.Box("Foco", b.rt, Vector2.zero, size + new Vector2(10f, 10f), UiKit.Amber, radius + 5f, UiKit.RoundedOutline);
            b.outline.enabled = false;
            var font = style == Style.Primary || style == Style.Tab ? UiKit.Title : UiKit.BodySemi;
            int fs = style == Style.Primary ? 60 : style == Style.Tab ? 36 : 26;
            float textX = 0f;
            if (!string.IsNullOrEmpty(icon))
            {
                float isz = style == Style.Tab ? 40f : 30f;
                float textW = style == Style.Tab ? 150f : size.x - 120f;
                b.icon = UiKit.IconImage(icon, b.rt, new Vector2(-(textW * 0.5f) - 10f, 0f), isz, Color.white);
                textX = isz * 0.5f + 4f;
            }
            b.label = UiKit.Label(b.rt, text, font, fs, new Vector2(textX, 0f), new Vector2(size.x - 28f - textX * 2f, size.y - 8f), Color.white, TextAnchor.MiddleCenter);
            list.Add(b);
            return b;
        }

        MenuButton AddRound(List<MenuButton> list, Transform parent, string icon, Vector2 pos, float diameter, Style style, Action onClick)
        {
            var bg = UiKit.Disc("Redondo", parent, pos, diameter, UiKit.ButtonIdle);
            var b = new MenuButton { rt = bg.rectTransform, bg = bg, onClick = onClick, style = style };
            b.outline = UiKit.Disc("Foco", b.rt, Vector2.zero, diameter + 14f, UiKit.Amber, 0.14f);
            b.outline.enabled = false;
            if (icon != null) b.icon = UiKit.IconImage(icon, b.rt, Vector2.zero, diameter * 0.56f, Color.white);
            list.Add(b);
            return b;
        }

        MenuButton AddSlider(List<MenuButton> list, Transform parent, string name, float y, Texture2D ramp, Action<float> onDrag)
        {
            UiKit.Label(parent, name, UiKit.BodySemi, 22, new Vector2(-195f, y), new Vector2(150f, 30f), UiKit.Soft);
            var hit = UiKit.Rect("Deslizador", parent, new Vector2(120f, y), new Vector2(440f, 58f));
            var b = new MenuButton { rt = hit, style = Style.Slider, onDrag = onDrag };
            var trackBg = UiKit.Box("Pista", hit, Vector2.zero, new Vector2(420f, 26f), new Color(0f, 0f, 0f, 0.5f), 13f);
            var trackImg = UiKit.Rect("Degradado", trackBg.transform, Vector2.zero, new Vector2(408f, 16f)).gameObject.AddComponent<RawImage>();
            trackImg.texture = ramp;
            trackImg.raycastTarget = false;
            b.track = trackImg.rectTransform;
            var knob = UiKit.Disc("Tirador", hit, Vector2.zero, 40f, Color.white);
            b.knob = knob.rectTransform;
            b.bg = knob;
            b.outline = UiKit.Disc("Foco", b.knob, Vector2.zero, 54f, UiKit.Amber, 0.16f);
            b.outline.enabled = false;
            list.Add(b);
            return b;
        }

        static void BigLabel(MenuButton b)
        {
            b.label.font = UiKit.Title;
            b.label.fontSize = b.label.resizeTextMaxSize = 56;
        }

        static void SetKnob(MenuButton s, float t)
        {
            if (s == null || s.knob == null) return;
            float w = s.track.rect.width;
            s.knob.anchoredPosition = new Vector2(Mathf.Lerp(-w * 0.5f, w * 0.5f, Mathf.Clamp01(t)), 0f);
        }

        // ------------------------------------------------------------------ lógica

        static readonly (Page page, string crumb, string title)[] Titles =
        {
            (Page.Car, "PREPARAR  ›  COCHE", "TU COCHE"),
            (Page.Garage, "PREPARAR  ›  GARAJE", "GARAJE"),
            (Page.Upgrades, "PREPARAR  ›  GARAJE  ›  MEJORAS", "MEJORAS"),
            (Page.Shop, "TIENDA", "TIENDA"),
            (Page.Race, "CORRER  ›  CARRERA", "CARRERA"),
            (Page.Tracks, "CORRER  ›  CIRCUITOS", "CIRCUITOS"),
            (Page.Records, "RÉCORDS Y RETOS", "RÉCORDS Y RETOS"),
            (Page.Settings, "AJUSTES", "AJUSTES"),
        };

        void RefreshLabels()
        {
            var car = SelectedCar;
            carName.text = CarCatalog.Name(car);
            carIndexText.text = $"{carIndex + 1} / {CarCatalog.All.Length}";
            carCategory.text = CarCatalog.CategoryName(CarCatalog.Category(car)).ToUpperInvariant();
            var weighed = new CarSpec();
            CarCatalog.Apply(weighed, car);
            carWeight.text = CarCatalog.WeightLine(weighed);
            carDesc.text = CarCatalog.Description(car);
            var tires = Tires.Chosen(car);
            var best = Tires.Best(TrackLibrary.Surface(track));
            tireButton.label.text = "Neumáticos:  " + Tires.Name(tires) + "   ›";
            tireHint.text = Tires.Description(tires) + "  Para " + TrackLibrary.Name(track) + ": " + Tires.Name(best)
                            + (best == tires ? " (los llevas)." : ".");

            // Carrera.
            bool rally = TrackLibrary.IsRally(track);
            if (rally) mode = RaceMode.Contrarreloj;
            bool unlocked = Unlocks.IsUnlocked(track);
            aiToggle.enabled = !rally;
            bool ai = mode == RaceMode.ContraIA;
            lapsButton.label.text = ai ? $"Vueltas:   {LapOptions[lapIndex]}   ›" : "Vueltas:   sin límite";
            rivalsButton.label.text = "Rivales:   " + AIProfiles.Name(AIProfiles.Mixes[rivalsIndex]) + "   ›";
            difficultyButton.label.text = "Dificultad:   " + AIProfiles.Name(AIProfiles.Levels[difficultyIndex]) + "   ›";
            lapsButton.enabled = rivalsButton.enabled = difficultyButton.enabled = ai;
            raceDesc.text = !unlocked ? "Circuito bloqueado: " + Unlocks.Requirement(track)
                : ai ? RivalsDescription(AIProfiles.Mixes[rivalsIndex])
                : rally ? "El rally se corre solo contra el crono. Gana medallas para abrir la siguiente superficie."
                : "Tú solo contra el reloj, con tu mejor vuelta como fantasma. Vuelve al menú cuando quieras.";
            goButton.enabled = unlocked;
            goButton.label.text = unlocked ? "¡A CORRER!" : "BLOQUEADO";

            raceTrackName.text = TrackLibrary.Name(track);
            raceMap.texture = TrackMaps.Get(track);
            string id = TrackLibrary.Id(track);
            var medal = Medals.Earned(id);
            float bestLap = PlayerPrefs.GetFloat("railrush_mejor_vuelta_" + id, -1f);
            raceTrackInfo.text = $"{TrackMaps.Length(track):0.0} m por vuelta   ·   {Tires.Name(best)} recomendados\n"
                                 + $"Récord {RaceController.FormatTime(bestLap)}   ·   Medalla {(medal == Medal.Ninguna ? "—" : MedalTag(medal))}"
                                 + (unlocked ? "" : "\n<color=#FFB31A>" + Unlocks.Requirement(track) + "</color>");
        }

        void RefreshHeader()
        {
            foreach (var t in Titles)
                if (t.page == page) { breadcrumb.text = "RAILRUSH VR  ›  " + t.crumb; title.text = t.title; }
            coins.text = Progression.Data.coins + " monedas";
            hint.text = XRControllers.XRActive
                ? "Apunta con el mando y aprieta el gatillo  ·  Arrastra los deslizadores con el gatillo apretado  ·  B: carrera"
                : "Ratón: clic y arrastrar  ·  Flechas e Intro  ·  Esc: carrera";
        }

        void CycleTires()
        {
            var c = Tires.Chosen(SelectedCar);
            int i = Array.IndexOf(Tires.All, c);
            Tires.Choose(SelectedCar, Tires.All[(i + 1) % Tires.All.Length]);
            RefreshLabels();
        }

        static string RivalsDescription(RivalMix mix) => mix switch
        {
            RivalMix.Prudentes => "Frenan antes, casi no se salen y solo cambian de carril con hueco de sobra.",
            RivalMix.Agresivos => "Apuran las curvas, adelantan siempre que pueden y te cierran en el cambio de carril. Se salen más.",
            RivalMix.Inconsistentes => "Unas vueltas van rapidísimo y otras se duermen. Fallan sin avisar.",
            _ => "Uno de cada: prudente, agresivo e inconsistente (con un solo rival, uno al azar).",
        };

        void ShowPage(Page p)
        {
            page = p;
            foreach (var kv in pages) kv.Value.gameObject.SetActive(kv.Key == p);
            bool car = p == Page.Car || p == Page.Garage;
            turntable.gameObject.SetActive(car);
            active.Clear();
            active.AddRange(pageButtons[p]);
            active.AddRange(globalButtons);
            // Foco inicial: el botón principal de cada página.
            focus = p switch
            {
                Page.Race => pageButtons[p].IndexOf(goButton),
                Page.Car => pageButtons[p].IndexOf(tireButton),
                Page.Garage => pageButtons[p].Count - 1,
                _ => 0,
            };
            if (focus < 0 || !active[focus].enabled) focus = active.FindIndex(b => b.enabled);
            dragging = null;
            if (car) { LoadPaint(); BuildPreview(); }
            if (p == Page.Garage || p == Page.Upgrades) RefreshGarage();
            if (p == Page.Records) RefreshRecords();
            if (p == Page.Settings) RefreshHeight();
            RefreshLabels();
            RefreshHeader();
            PlayerPrefs.SetInt(PrefCar, (int)SelectedCar);
        }

        void ChangeCar(int dir)
        {
            SavePaintIfDirty();
            carIndex = (carIndex + dir + CarCatalog.All.Length) % CarCatalog.All.Length;
            PlayerPrefs.SetInt(PrefCar, (int)SelectedCar);
            LoadPaint();
            RefreshLabels();
            BuildPreview();
        }

        void ChooseTrack(TrackChoice t)
        {
            if (t == track) { ShowPage(Page.Race); return; }
            track = t;
            // Cambiar de circuito reconstruye el mundo (y este menú): al volver a abrirse, que lo haga en la carrera.
            pendingPage = Page.Race;
            RefreshLabels();
            TrackChanged?.Invoke(track);
        }

        void SetMode(RaceMode m)
        {
            if (m == RaceMode.ContraIA && TrackLibrary.IsRally(track)) return;
            mode = m;
            PlayerPrefs.SetInt(PrefMode, (int)m);
            RefreshLabels();
        }

        void RefreshGarage()
        {
            var car = SelectedCar;
            var up = Progression.Data.For(car);
            var stock = new CarSpec();
            CarCatalog.Apply(stock, car);
            var tuned = new CarSpec();
            CarCatalog.Apply(tuned, car);
            Progression.ApplyUpgrades(tuned, up);
            garageCar.text = CarCatalog.Name(car);
            upgradesCar.text = CarCatalog.Name(car);
            var sb = new System.Text.StringBuilder();
            foreach (var u in Progression.Upgrades)
                sb.Append($"<color=#C8D1E6>{Progression.Name(u)}</color>\n<b>{Progression.PartName(u, up.Equipped(u))}</b>\n");
            garageParts.text = sb.ToString().TrimEnd();
            garageEffect.text =
                $"Velocidad punta   {Pct(tuned.maxSpeed, stock.maxSpeed)}\n" +
                $"Aceleración   {Pct(tuned.accelRate, stock.accelRate)}\n" +
                $"Imán   {Pct(tuned.magnetGrip, stock.magnetGrip)}\n" +
                $"Peso   {tuned.TotalGrams:0.#} g  (de serie {stock.TotalGrams:0.#} g)";

            for (int k = 0; k < Progression.Upgrades.Length; k++)
            {
                var u = Progression.Upgrades[k];
                int owned = up.Level(u), on = up.Equipped(u);
                for (int level = 0; level <= Progression.MaxLevel; level++)
                {
                    var b = upgradeRows[k][level];
                    string state;
                    if (level == on) state = "Montada";
                    else if (level == 0) state = "Pieza de serie · montar";
                    else if (level <= owned) state = "Comprada · montar";
                    else if (level == owned + 1) state = $"<color=#FFB31A>{Progression.Price(u, owned)} monedas</color>";
                    else state = $"Compra antes la fase {level - 1}";
                    b.label.text = $"{Progression.PartName(u, level)}\n<size=18>{state}</size>";
                    b.enabled = level <= owned + 1;
                }
            }
            RefreshHeader();
        }

        static string Pct(float v, float stock)
        {
            float d = (v / Mathf.Max(1e-4f, stock) - 1f) * 100f;
            return Mathf.Abs(d) < 0.5f ? "de serie" : $"<color=#29A8FF>{(d > 0 ? "+" : "")}{d:0} %</color>";
        }

        /// <summary>Pieza elegida: si está comprada se monta; si es la siguiente fase, se compra (y se monta).</summary>
        void ChooseUpgrade(Upgrade u, int level)
        {
            var car = SelectedCar;
            var up = Progression.Data.For(car);
            int owned = up.Level(u);
            if (level <= owned)
            {
                Progression.Equip(car, u, level);
                garageStatus.text = $"{Progression.Name(u)}: montada la pieza {Progression.PartName(u, level).ToLowerInvariant()}.";
            }
            else if (level == owned + 1)
            {
                int price = Progression.Price(u, owned);
                if (Progression.Buy(car, u))
                    garageStatus.text = $"Comprada y montada: {Progression.Name(u)} {Progression.PartName(u, level)}.";
                else
                    garageStatus.text = $"Te faltan {price - Progression.Data.coins} monedas. Gana carreras o cumple retos.";
            }
            RefreshGarage();
        }

        void RefreshRecords()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var t in TrackLibrary.All)
            {
                string id = TrackLibrary.Id(t);
                float best = PlayerPrefs.GetFloat("railrush_mejor_vuelta_" + id, -1f);
                var medal = Medals.Earned(id);
                int done = 0;
                var list = Progression.ChallengesFor(t);
                foreach (var c in list) if (Progression.Data.HasChallenge(id, c)) done++;
                string state = Unlocks.IsUnlocked(t) ? "" : "   <color=#FFB31A>(bloqueado)</color>";
                sb.Append($"<b>{TrackLibrary.Name(t)}</b>{state}    récord {RaceController.FormatTime(best)}    medalla {(medal == Medal.Ninguna ? "—" : MedalTag(medal))}    retos {done}/{list.Length}\n");
            }
            sb.Append($"\n<color=#29A8FF><b>RETOS DE {TrackLibrary.Name(track).ToUpperInvariant()}</b></color>\n");
            string cur = TrackLibrary.Id(track);
            foreach (var c in Progression.ChallengesFor(track))
            {
                bool ok = Progression.Data.HasChallenge(cur, c);
                sb.Append(ok ? "<color=#4CFF66>HECHO</color>   " : $"<color=#FFB31A>+{Progression.ChallengeReward(c)}</color>   ");
                sb.Append(Progression.Describe(c)).Append('\n');
            }
            sb.Append($"\nCarreras ganadas: {Progression.Data.racesWon}    Monedas ganadas en total: {Progression.Data.totalCoins}");
            recordsText.text = sb.ToString();
        }

        void AdjustTable(float delta)
        {
            rig.AdjustTableAndSave(delta);
            RefreshHeight();
        }

        void RefreshHeight()
        {
            heightText.text = $"{rig.TableHeight * 100f:0} cm";
        }

        static string MedalTag(Medal m) => m switch
        {
            Medal.Oro => "Oro",
            Medal.Plata => "Plata",
            _ => "Bronce",
        };

        void CycleRivals()
        {
            rivalsIndex = (rivalsIndex + 1) % AIProfiles.Mixes.Length;
            PlayerPrefs.SetInt(PrefRivals, (int)AIProfiles.Mixes[rivalsIndex]);
            RefreshLabels();
        }

        void CycleDifficulty()
        {
            difficultyIndex = (difficultyIndex + 1) % AIProfiles.Levels.Length;
            PlayerPrefs.SetInt(PrefDifficulty, (int)AIProfiles.Levels[difficultyIndex]);
            RefreshLabels();
        }

        void CycleLaps()
        {
            lapIndex = (lapIndex + 1) % LapOptions.Length;
            PlayerPrefs.SetInt(PrefLaps, LapOptions[lapIndex]);
            RefreshLabels();
        }

        // ------------------------------------------------------------------ pintura

        Color CurrentPaint() => Color.HSVToRGB(hue, sat, val);

        void LoadPaint()
        {
            Color.RGBToHSV(CarPaint.Current(SelectedCar), out hue, out sat, out val);
            paintDirty = false;
            RefreshPaintWidgets();
        }

        void SetPaintColor(Color c)
        {
            Color.RGBToHSV(c, out hue, out sat, out val);
            ApplyPaint();
        }

        void ResetPaint()
        {
            CarPaint.Clear(SelectedCar);
            PlayerPrefs.Save();
            LoadPaint();
            BuildPreview();
        }

        void ApplyPaint()
        {
            paintDirty = false;
            lastPaint = Time.unscaledTime;
            var c = CurrentPaint();
            CarPaint.Save(SelectedCar, c);
            if (previewVisual == null || !previewVisual.SetPaint(c)) BuildPreview();
            RefreshPaintWidgets();
        }

        void SavePaintIfDirty()
        {
            if (paintDirty) ApplyPaint();
            PlayerPrefs.Save();
        }

        void RefreshPaintWidgets()
        {
            var c = CurrentPaint();
            swatchBig.color = c;
            hexText.text = CarPaint.Hex(c);
            float h = hue, s = sat, v = val;
            UiKit.FillRamp(satRamp, t => Color.HSVToRGB(h, t, Mathf.Max(0.25f, v)));
            UiKit.FillRamp(valRamp, t => Color.HSVToRGB(h, s, t));
            SetKnob(hueSlider, hue);
            SetKnob(satSlider, sat);
            SetKnob(valSlider, val);
        }

        void BuildPreview()
        {
            if (previewCar != null) Destroy(previewCar);
            var spec = new CarSpec();
            CarCatalog.Apply(spec, SelectedCar);
            // Con color guardado, el coche se construye "pintable" para poder cambiarlo en vivo.
            CarPaint.Apply(spec, SelectedCar);
            previewCar = new GameObject("CochePrevia");
            previewCar.transform.SetParent(turntable, false);
            previewCar.transform.localScale = Vector3.one * 2.6f;
            previewVisual = CarVisual.Build(previewCar.transform, spec);
            // Centrar el coche en la peana (el origen del modelo es la guía, en el morro).
            previewVisual.transform.localPosition = new Vector3(0f, 0f, spec.Size.z * 0.42f);
        }

        // ------------------------------------------------------------------ abrir, cerrar, salir

        void StartRace(RaceMode m)
        {
            if (!Unlocks.IsUnlocked(track))
            {
                raceDesc.text = "Circuito bloqueado: " + Unlocks.Requirement(track);
                return;
            }
            if (TrackLibrary.IsRally(track)) m = RaceMode.Contrarreloj;
            SavePaintIfDirty();
            PlayerPrefs.SetInt(PrefCar, (int)SelectedCar);
            PlayerPrefs.SetInt(PrefLaps, LapOptions[lapIndex]);
            PlayerPrefs.SetInt(PrefRivals, (int)AIProfiles.Mixes[rivalsIndex]);
            PlayerPrefs.SetInt(PrefDifficulty, (int)AIProfiles.Levels[difficultyIndex]);
            PlayerPrefs.SetInt(PrefMode, (int)mode);
            PlayerPrefs.Save();
            Play?.Invoke(new MenuSelection
            {
                mode = m,
                car = SelectedCar,
                laps = LapOptions[lapIndex],
                rivals = AIProfiles.Mixes[rivalsIndex],
                difficulty = AIProfiles.Levels[difficultyIndex],
            });
        }

        static void Quit()
        {
            PlayerPrefs.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        /// <summary>Abre el menú delante del jugador (en la página de carrera, o en la que quedó pendiente).</summary>
        public void Open()
        {
            gameObject.SetActive(true);
            ShowPage(pendingPage ?? Page.Race);
            pendingPage = null;
            Reposition();
        }

        /// <summary>Coloca el panel delante de la cabeza, mirando al jugador.</summary>
        public void Reposition()
        {
            var head = rig.Head;
            Vector3 fwd;
            if (XRControllers.XRActive)
            {
                // En el visor: a la altura de los ojos, sin seguir la inclinación de la cabeza.
                fwd = head.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude < 1e-4f) fwd = rig.transform.forward;
                fwd.Normalize();
                transform.position = head.position + fwd * 0.95f + Vector3.down * 0.1f;
                transform.rotation = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(8f, 0f, 0f);
            }
            else
            {
                // En el PC: centrado en la vista de la cámara.
                fwd = head.forward;
                transform.position = head.position + fwd * 1.0f;
                transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);
            }
        }

        public void Close()
        {
            SavePaintIfDirty();
            laser.enabled = false;
            gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            if (hueRamp != null) Destroy(hueRamp);
            if (satRamp != null) Destroy(satRamp);
            if (valRamp != null) Destroy(valRamp);
            if (laser != null) Destroy(laser.gameObject);
        }

        // ------------------------------------------------------------------ entrada

        void Update()
        {
            if (active.Count == 0) return;
            if (turntable.gameObject.activeSelf) turntable.Rotate(0f, 40f * Time.unscaledDeltaTime, 0f, Space.Self);

            int hovered = -1;
            bool click = false, held = false;
            Vector3 point = default;
            bool hasPoint = false;
            float stepX = 0f;

            if (XRControllers.XRActive)
            {
                XRControllers.Update();
                var l = XRControllers.Left;
                var r = XRControllers.Right;
                // El mando que apunte al panel manda; si los dos, el derecho.
                bool rightOk = TryHandRay(XRNode.RightHand, rig.RightHand, out var rayR);
                bool leftOk = TryHandRay(XRNode.LeftHand, rig.LeftHand, out var rayL);
                Vector3 pR = default, pL = default;
                bool onR = rightOk && PanelPoint(rayR, out pR);
                bool onL = leftOk && PanelPoint(rayL, out pL);
                int hitR = onR ? HitButton(pR) : -1;
                int hitL = onL ? HitButton(pL) : -1;
                laser.enabled = false;
                bool useRight = dragging != null ? r.trigger > 0.3f || l.trigger <= 0.3f : hitR >= 0 || (rightOk && hitL < 0);
                if (rightOk && useRight)
                {
                    hovered = hitR;
                    point = pR; hasPoint = onR;
                    DrawLaser(rayR, onR ? pR : rayR.GetPoint(0.6f));
                    click = hitR >= 0 && r.trigger > 0.7f && prevTriggerR <= 0.7f;
                    held = r.trigger > 0.3f;
                }
                else if (leftOk)
                {
                    hovered = hitL;
                    point = pL; hasPoint = onL;
                    DrawLaser(rayL, onL ? pL : rayL.GetPoint(0.6f));
                    click = hitL >= 0 && l.trigger > 0.7f && prevTriggerL <= 0.7f;
                    held = l.trigger > 0.3f;
                }
                prevTriggerL = l.trigger;
                prevTriggerR = r.trigger;

                // Joystick + A como alternativa (izquierda/derecha mueven deslizadores y cambian de coche).
                float sy = Mathf.Abs(l.stick.y) > Mathf.Abs(r.stick.y) ? l.stick.y : r.stick.y;
                float sx = Mathf.Abs(l.stick.x) > Mathf.Abs(r.stick.x) ? l.stick.x : r.stick.x;
                stickTimer -= Time.unscaledDeltaTime;
                stickTimerX -= Time.unscaledDeltaTime;
                if (Mathf.Abs(sy) > 0.6f && stickTimer <= 0f) { MoveFocus(sy > 0 ? -1 : 1); stickTimer = 0.3f; }
                if (Mathf.Abs(sy) < 0.3f) stickTimer = 0f;
                if (Mathf.Abs(sx) > 0.6f && stickTimerX <= 0f) { stepX = Mathf.Sign(sx); stickTimerX = 0.12f; }
                if (Mathf.Abs(sx) < 0.3f) stickTimerX = 0f;
                if (l.primaryDown || r.primaryDown) ActivateFocus();
                if ((l.secondaryDown || r.secondaryDown) && page != Page.Race) ShowPage(Page.Race);
            }
            else
            {
                laser.enabled = false;
#if ENABLE_INPUT_SYSTEM
                var ms = Mouse.current;
                if (ms != null && rig.Camera != null)
                {
                    var ray = rig.Camera.ScreenPointToRay(ms.position.ReadValue());
                    hasPoint = PanelPoint(ray, out point);
                    hovered = hasPoint ? HitButton(point) : -1;
                    click = hovered >= 0 && ms.leftButton.wasPressedThisFrame;
                    held = ms.leftButton.isPressed;
                }
                var kb = Keyboard.current;
                if (kb != null)
                {
                    if (kb.upArrowKey.wasPressedThisFrame) MoveFocus(-1);
                    if (kb.downArrowKey.wasPressedThisFrame) MoveFocus(1);
                    if (kb.leftArrowKey.wasPressedThisFrame) stepX = -1f;
                    if (kb.rightArrowKey.wasPressedThisFrame) stepX = 1f;
                    if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) ActivateFocus();
                    if (kb.escapeKey.wasPressedThisFrame && page != Page.Race) ShowPage(Page.Race);
                }
#elif ENABLE_LEGACY_INPUT_MANAGER
                if (rig.Camera != null)
                {
                    var ray = rig.Camera.ScreenPointToRay(UnityEngine.Input.mousePosition);
                    hasPoint = PanelPoint(ray, out point);
                    hovered = hasPoint ? HitButton(point) : -1;
                    click = hovered >= 0 && UnityEngine.Input.GetMouseButtonDown(0);
                    held = UnityEngine.Input.GetMouseButton(0);
                }
                if (UnityEngine.Input.GetKeyDown(KeyCode.UpArrow)) MoveFocus(-1);
                if (UnityEngine.Input.GetKeyDown(KeyCode.DownArrow)) MoveFocus(1);
                if (UnityEngine.Input.GetKeyDown(KeyCode.LeftArrow)) stepX = -1f;
                if (UnityEngine.Input.GetKeyDown(KeyCode.RightArrow)) stepX = 1f;
                if (UnityEngine.Input.GetKeyDown(KeyCode.Return)) ActivateFocus();
                if (UnityEngine.Input.GetKeyDown(KeyCode.Escape) && page != Page.Race) ShowPage(Page.Race);
#endif
            }

            // Arrastre de deslizadores: empieza al apretar sobre uno y sigue mientras se mantenga apretado.
            if (click && hovered >= 0 && active[hovered].onDrag != null) dragging = active[hovered];
            if (dragging != null)
            {
                if (!held) { dragging = null; SavePaintIfDirty(); }
                else if (hasPoint) DragTo(dragging, point);
            }
            else if (hovered >= 0 && active[hovered].enabled) focus = hovered;

            if (stepX != 0f) StepFocused(stepX);
            if (click && hovered >= 0 && dragging == null) Activate(active[hovered]);
            if (paintDirty && Time.unscaledTime - lastPaint >= PaintInterval) ApplyPaint();
            Paint();
        }

        void DragTo(MenuButton s, Vector3 worldPoint)
        {
            Vector2 local = s.track.InverseTransformPoint(worldPoint);
            var rect = s.track.rect;
            float t = Mathf.Clamp01((local.x - rect.xMin) / Mathf.Max(1f, rect.width));
            s.onDrag?.Invoke(t);
            SetKnob(s, t);
        }

        /// <summary>Izquierda/derecha: mueve el deslizador señalado o cambia de coche.</summary>
        void StepFocused(float dir)
        {
            var f = focus >= 0 && focus < active.Count ? active[focus] : null;
            if (f != null && f.style == Style.Slider)
            {
                float v = f == hueSlider ? hue : f == satSlider ? sat : val;
                v = Mathf.Clamp01(v + dir * 0.02f);
                f.onDrag?.Invoke(v);
                SetKnob(f, v);
                return;
            }
            if (page == Page.Car) ChangeCar(dir > 0 ? 1 : -1);
            else if (page == Page.Garage || page == Page.Upgrades) { ChangeCar(dir > 0 ? 1 : -1); RefreshGarage(); }
        }

        bool TryHandRay(XRNode node, Transform hand, out Ray ray)
        {
            ray = default;
            if (hand == null || !hand.gameObject.activeInHierarchy) return false;
            // Rayo con la pose de apuntar (no la de agarre, que apunta demasiado arriba), pasada al mundo
            // con el mismo origen de seguimiento que la mano.
            if (XRControllers.TryGetAimPose(node, out var p, out var r) && hand.parent != null)
            {
                ray = new Ray(hand.parent.TransformPoint(p), hand.parent.rotation * (r * Vector3.forward));
                return true;
            }
            ray = new Ray(hand.position, hand.rotation * Quaternion.Euler(XRControllers.AimPitchFromGrip, 0f, 0f) * Vector3.forward);
            return true;
        }

        bool PanelPoint(Ray ray, out Vector3 point)
        {
            point = default;
            var plane = new Plane(-transform.forward, transform.position);
            if (!plane.Raycast(ray, out float dist) || dist > 5f) return false;
            point = ray.GetPoint(dist);
            return true;
        }

        int HitButton(Vector3 point)
        {
            for (int i = 0; i < active.Count; i++)
            {
                var b = active[i];
                if (!b.rt.gameObject.activeInHierarchy) continue;
                Vector2 local = b.rt.InverseTransformPoint(point);
                if (b.rt.rect.Contains(local)) return i;
            }
            return -1;
        }

        void DrawLaser(Ray ray, Vector3 end)
        {
            laser.enabled = true;
            laser.SetPosition(0, ray.origin);
            laser.SetPosition(1, end);
        }

        void MoveFocus(int dir)
        {
            for (int n = 0; n < active.Count; n++)
            {
                focus = (focus + dir + active.Count) % active.Count;
                if (active[focus].enabled) break;
            }
        }

        void ActivateFocus()
        {
            if (focus >= 0 && focus < active.Count) Activate(active[focus]);
        }

        void Activate(MenuButton b)
        {
            if (!b.enabled || b.onClick == null) return;
            if (XRControllers.XRActive) XRControllers.Haptic(XRNode.RightHand, 0.3f, 0.05f);
            b.onClick();
        }

        void Paint()
        {
            if (page == Page.Upgrades && upgradesEffect != null)
            {
                string text = "Señala una pieza para ver qué cambia. Las compradas se pueden montar y desmontar cuando quieras.";
                var f = focus >= 0 && focus < active.Count ? active[focus] : null;
                for (int k = 0; k < upgradeRows.Length && f != null; k++)
                {
                    int level = Array.IndexOf(upgradeRows[k], f);
                    if (level >= 0) text = $"<b>{Progression.Name(Progression.Upgrades[k])} · {Progression.PartName(Progression.Upgrades[k], level)}</b>\n"
                                           + Progression.PartEffect(Progression.Upgrades[k], level);
                }
                upgradesEffect.text = text;
            }
            for (int i = 0; i < active.Count; i++)
            {
                var b = active[i];
                bool f = i == focus && b.enabled;
                bool sel = b.enabled && b.selected != null && b.selected();
                if (b.outline != null) b.outline.enabled = f || (dragging == b);
                Color bg, fg;
                switch (b.style)
                {
                    case Style.Slider:
                        continue;
                    case Style.Swatch:
                        if (b.outline != null)
                        {
                            b.outline.enabled = f || sel;
                            b.outline.color = f ? UiKit.Amber : Color.white;
                        }
                        continue;
                    case Style.Primary:
                        bg = !b.enabled ? UiKit.ButtonOff : f ? new Color(1f, 0.8f, 0.3f) : UiKit.Amber;
                        fg = !b.enabled ? UiKit.TextOff : UiKit.Ink;
                        if (b.outline != null) b.outline.color = Color.white;
                        break;
                    case Style.Card:
                        bg = sel ? new Color(0.1f, 0.27f, 0.45f) : f ? UiKit.ButtonHover : UiKit.Card;
                        fg = Color.white;
                        if (b.outline != null) { b.outline.enabled = f || sel; b.outline.color = f ? UiKit.Amber : UiKit.Blue; }
                        break;
                    default:
                        bg = !b.enabled ? UiKit.ButtonOff : sel ? UiKit.Blue : f ? UiKit.ButtonHover : UiKit.ButtonIdle;
                        fg = !b.enabled ? UiKit.TextOff : sel ? UiKit.Ink : Color.white;
                        if (b.outline != null) b.outline.color = UiKit.Amber;
                        break;
                }
                b.bg.color = bg;
                if (b.label != null) b.label.color = fg;
                if (b.icon != null) b.icon.color = fg;
                if (b.caption != null) b.caption.color = !b.enabled ? UiKit.TextOff : sel ? UiKit.Blue : UiKit.Soft;
            }
        }
    }
}
