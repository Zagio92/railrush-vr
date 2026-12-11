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
    /// Menú principal en el mundo (panel flotante sobre la mesa), con el estilo RailRush VR Look.
    /// Se maneja apuntando con el mando y apretando el gatillo (rayo láser), con el joystick + A,
    /// o en el PC con el ratón o las flechas + Intro. Dos páginas: principal y selección de coche,
    /// con el coche girando sobre una peana.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class MainMenu : MonoBehaviour
    {
        public event Action<MenuSelection> Play;
        /// <summary>El jugador ha elegido otro circuito (hay que reconstruir la pista).</summary>
        public event Action<TrackChoice> TrackChanged;
        TrackChoice track;

        static readonly Color Bg = new Color(0.078f, 0.094f, 0.141f, 0.94f);   // #141824
        static readonly Color Blue = new Color(0.161f, 0.659f, 1f);            // #29A8FF
        static readonly Color Amber = new Color(1f, 0.702f, 0.102f);           // #FFB31A
        static readonly Color ButtonIdle = new Color(0.16f, 0.19f, 0.27f, 1f);
        static readonly Color ButtonOff = new Color(0.12f, 0.13f, 0.17f, 1f);
        static readonly int[] LapOptions = { 3, 5, 10, 20 };
        const float Width = 1100f, Height = 900f, Scale = 0.0008f;
        const string PrefCar = "railrush_coche", PrefLaps = "railrush_vueltas";
        const string PrefRivals = "railrush_rivales", PrefDifficulty = "railrush_dificultad";

        class MenuButton
        {
            public RectTransform rt;
            public Image bg;
            public Text label;
            public Action onClick;
            public bool enabled = true;
        }

        PlayerRig rig;
        Font font;
        enum Page { Main, Car, Race, Garage, Records }

        Transform pageMain, pageCar, pageRace, pageGarage, pageRecords;
        readonly List<MenuButton> garageButtons = new List<MenuButton>();
        readonly List<MenuButton> recordsButtons = new List<MenuButton>();
        Text coinsMain, coinsGarage, garageCar, garageEffect, garageStatus, recordsText;
        Page page;
        readonly List<MenuButton> mainButtons = new List<MenuButton>();
        readonly List<MenuButton> carButtons = new List<MenuButton>();
        readonly List<MenuButton> raceButtons = new List<MenuButton>();
        Text rivalsDesc;
        List<MenuButton> active;
        MenuButton carButton, lapsButton, trackButton, rivalsButton, difficultyButton;
        Text carName, carDesc, hint, tireDesc;
        MenuButton tireButton;
        MenuButton goButton;
        Transform turntable;
        GameObject previewCar;
        LineRenderer laser;
        int focus;
        float prevTriggerL, prevTriggerR, stickTimer;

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

        // ------------------------------------------------------------------ construcción

        void BuildInternal()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = rig.Camera;
            var rt = (RectTransform)transform;
            rt.sizeDelta = new Vector2(Width, Height);
            rt.localScale = Vector3.one * Scale;

            var bg = NewRect("Fondo", transform, Vector2.zero, new Vector2(Width, Height));
            bg.gameObject.AddComponent<Image>().color = Bg;
            var frame = NewRect("Marco", transform, new Vector2(0f, -Height * 0.5f + 3f), new Vector2(Width, 6f));
            frame.gameObject.AddComponent<Image>().color = Blue;

            // Preferencias guardadas.
            int savedCar = PlayerPrefs.GetInt(PrefCar, (int)CarModelChoice.BestiaV8);
            carIndex = Mathf.Max(0, Array.IndexOf(CarCatalog.All, (CarModelChoice)savedCar));
            lapIndex = Mathf.Max(0, Array.IndexOf(LapOptions, PlayerPrefs.GetInt(PrefLaps, 5)));
            rivalsIndex = Mathf.Max(0, Array.IndexOf(AIProfiles.Mixes, (RivalMix)PlayerPrefs.GetInt(PrefRivals, 0)));
            difficultyIndex = Mathf.Max(0, Array.IndexOf(AIProfiles.Levels, (AIDifficulty)PlayerPrefs.GetInt(PrefDifficulty, (int)AIDifficulty.Normal)));

            // Página principal.
            pageMain = NewRect("Principal", transform, Vector2.zero, new Vector2(Width, Height));
            var logoTex = Resources.Load<Texture2D>("RailRush/Logo");
            if (logoTex != null)
            {
                var logo = NewRect("Logo", pageMain, new Vector2(0f, 325f), new Vector2(460f, 211f));
                logo.gameObject.AddComponent<RawImage>().texture = logoTex;
            }
            float y = 160f;
            const float dy = 68f;
            AddButton(mainButtons, pageMain, "Contrarreloj", y, () => StartRace(RaceMode.Contrarreloj)); y -= dy;
            AddButton(mainButtons, pageMain, "Carrera contra la IA  ›", y, () => ShowPage(Page.Race)); y -= dy;
            var mr = AddButton(mainButtons, pageMain, "Realidad mixta  (próximamente)", y, null); mr.enabled = false; y -= dy;
            trackButton = AddButton(mainButtons, pageMain, "", y, CycleTrack); y -= dy;
            carButton = AddButton(mainButtons, pageMain, "", y, () => ShowPage(Page.Car)); y -= dy;
            AddButton(mainButtons, pageMain, "Garaje  ›", y, () => ShowPage(Page.Garage)); y -= dy;
            AddButton(mainButtons, pageMain, "Récords y retos  ›", y, () => ShowPage(Page.Records)); y -= dy;
            AddButton(mainButtons, pageMain, "Salir", y, Quit);
            coinsMain = Label(pageMain, "", 34, new Vector2(330f, 400f), new Vector2(380f, 50f), Amber);
            coinsMain.alignment = TextAnchor.MiddleRight;

            // Garaje: mejoras del coche elegido, pagadas con las monedas ganadas corriendo.
            pageGarage = NewRect("Garaje", transform, Vector2.zero, new Vector2(Width, Height));
            var garageTitle = Label(pageGarage, "Garaje", 54, new Vector2(-250f, 330f), new Vector2(540f, 80f), Amber);
            garageTitle.fontStyle = FontStyle.Bold;
            garageCar = Label(pageGarage, "", 50, new Vector2(-250f, 255f), new Vector2(540f, 70f), Color.white);
            garageCar.fontStyle = FontStyle.Bold;
            coinsGarage = Label(pageGarage, "", 34, new Vector2(-250f, 195f), new Vector2(540f, 50f), Amber);
            float gy = 115f;
            foreach (var up in Progression.Upgrades)
            {
                var u = up;
                AddButton(garageButtons, pageGarage, "", gy, () => BuyUpgrade(u), -250f, 540f);
                gy -= dy;
            }
            garageEffect = Label(pageGarage, "", 28, new Vector2(-250f, -110f), new Vector2(540f, 80f), new Color(0.8f, 0.85f, 0.95f));
            garageStatus = Label(pageGarage, "", 28, new Vector2(-250f, -170f), new Vector2(540f, 44f), Amber);
            AddButton(garageButtons, pageGarage, "‹  Volver", -250f, () => ShowPage(Page.Main), -380f, 260f);
            AddButton(garageButtons, pageGarage, "Otro coche  ›", -250f, () => { ChangeCar(1); RefreshGarage(); }, -110f, 260f);

            // Récords y retos de todos los circuitos.
            pageRecords = NewRect("Records", transform, Vector2.zero, new Vector2(Width, Height));
            var recTitle = Label(pageRecords, "Récords y retos", 54, new Vector2(0f, 340f), new Vector2(900f, 80f), Amber);
            recTitle.fontStyle = FontStyle.Bold;
            recTitle.alignment = TextAnchor.MiddleCenter;
            recordsText = Label(pageRecords, "", 28, new Vector2(0f, 20f), new Vector2(960f, 560f), Color.white);
            recordsText.alignment = TextAnchor.UpperLeft;
            recordsText.supportRichText = true;
            AddButton(recordsButtons, pageRecords, "‹  Volver", -330f, () => ShowPage(Page.Main));

            // Página de la carrera contra la IA: todos sus ajustes y la salida.
            pageRace = NewRect("CarreraIA", transform, Vector2.zero, new Vector2(Width, Height));
            var raceTitle = Label(pageRace, "Carrera contra la IA", 58, new Vector2(0f, 330f), new Vector2(800f, 80f), Amber);
            raceTitle.fontStyle = FontStyle.Bold;
            raceTitle.alignment = TextAnchor.MiddleCenter;
            y = 210f;
            lapsButton = AddButton(raceButtons, pageRace, "", y, CycleLaps); y -= dy;
            rivalsButton = AddButton(raceButtons, pageRace, "", y, CycleRivals); y -= dy;
            difficultyButton = AddButton(raceButtons, pageRace, "", y, CycleDifficulty); y -= dy;
            rivalsDesc = Label(pageRace, "", 28, new Vector2(0f, y - 20f), new Vector2(760f, 100f), new Color(0.8f, 0.85f, 0.95f));
            rivalsDesc.alignment = TextAnchor.MiddleCenter;
            y -= 150f;
            goButton = AddButton(raceButtons, pageRace, "¡A correr!", y, () => StartRace(RaceMode.ContraIA)); y -= dy;
            AddButton(raceButtons, pageRace, "‹  Volver", y, () => ShowPage(Page.Main));

            // Página de coche.
            pageCar = NewRect("Coche", transform, Vector2.zero, new Vector2(Width, Height));
            var title = Label(pageCar, "Elige tu coche", 54, new Vector2(-250f, 300f), new Vector2(560f, 80f), Amber);
            title.fontStyle = FontStyle.Bold;
            carName = Label(pageCar, "", 64, new Vector2(-250f, 180f), new Vector2(560f, 90f), Color.white);
            carName.fontStyle = FontStyle.Bold;
            carDesc = Label(pageCar, "", 28, new Vector2(-250f, 55f), new Vector2(560f, 160f), new Color(0.8f, 0.85f, 0.95f));
            AddButton(carButtons, pageCar, "‹  Anterior", -60f, () => ChangeCar(-1), -380f, 260f);
            AddButton(carButtons, pageCar, "Siguiente  ›", -60f, () => ChangeCar(1), -110f, 260f);
            // Neumáticos del coche (se guardan por coche).
            tireButton = AddButton(carButtons, pageCar, "", -160f, CycleTires, -250f, 540f);
            tireDesc = Label(pageCar, "", 24, new Vector2(-250f, -245f), new Vector2(560f, 90f), new Color(0.8f, 0.85f, 0.95f));
            AddButton(carButtons, pageCar, "Elegir este coche", -340f, () => ShowPage(Page.Main), -250f, 540f);
            // Peana para el coche, delante de la mitad derecha del panel.
            var pedestalMat = MaterialLibrary.Lit(new Color(0.12f, 0.14f, 0.2f), 0.6f, 0.3f);
            var ringMat = MaterialLibrary.Unlit(Blue);
            turntable = new GameObject("Peana").transform;
            turntable.SetParent(transform, false);
            turntable.localPosition = new Vector3(260f, -170f, -120f);
            turntable.localScale = Vector3.one / Scale; // trabajar en metros dentro de la peana
            var disc = MaterialLibrary.Primitive(PrimitiveType.Cylinder, turntable, new Vector3(0f, -0.006f, 0f), new Vector3(0.36f, 0.006f, 0.36f), pedestalMat, "Disco");
            disc.transform.SetParent(turntable, false);
            MaterialLibrary.Primitive(PrimitiveType.Cylinder, turntable, new Vector3(0f, -0.005f, 0f), new Vector3(0.375f, 0.004f, 0.375f), ringMat, "Aro");

            hint = Label(transform, "", 26, new Vector2(0f, -Height * 0.5f + 34f), new Vector2(Width - 80f, 36f), new Color(0.6f, 0.66f, 0.78f));
            hint.alignment = TextAnchor.MiddleCenter;

            // Rayo del mando.
            laser = new GameObject("Laser").AddComponent<LineRenderer>();
            laser.transform.SetParent(rig.transform, false);
            laser.useWorldSpace = true;
            laser.positionCount = 2;
            laser.widthMultiplier = 0.004f;
            laser.sharedMaterial = MaterialLibrary.Unlit(Blue);
            laser.enabled = false;

            RefreshLabels();
            ShowPage(Page.Main);
        }

        MenuButton AddButton(List<MenuButton> list, Transform page, string text, float y, Action onClick, float x = 0f, float width = 640f)
        {
            var rt = NewRect("Boton", page, new Vector2(x, y), new Vector2(width, 62f));
            var b = new MenuButton { rt = rt, bg = rt.gameObject.AddComponent<Image>(), onClick = onClick };
            b.label = Label(rt, text, 34, Vector2.zero, new Vector2(width - 20f, 58f), Color.white);
            b.label.alignment = TextAnchor.MiddleCenter;
            list.Add(b);
            return b;
        }

        static RectTransform NewRect(string name, Transform parent, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        Text Label(Transform parent, string text, int size, Vector2 pos, Vector2 box, Color color)
        {
            var rt = NewRect("Texto", parent, pos, box);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.text = text;
            t.color = color;
            t.alignment = TextAnchor.MiddleLeft;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;   // si no cabe, reduce la letra en vez de salirse
            t.resizeTextMinSize = 14;
            t.resizeTextMaxSize = size;
            t.raycastTarget = false;
            return t;
        }

        // ------------------------------------------------------------------ lógica

        CarModelChoice SelectedCar => CarCatalog.All[carIndex];

        void RefreshLabels()
        {
            carButton.label.text = "Coche:  " + CarCatalog.Name(SelectedCar);
            lapsButton.label.text = "Vueltas:  " + LapOptions[lapIndex];
            var medal = Medals.Earned(TrackLibrary.Id(track));
            trackButton.label.text = "Circuito:  " + TrackLibrary.Name(track) + (medal != Medal.Ninguna ? "   ·   " + MedalTag(medal) : "")
                                     + (Unlocks.IsUnlocked(track) ? "" : "   ·   bloqueado");
            rivalsButton.label.text = "Rivales:  " + AIProfiles.Name(AIProfiles.Mixes[rivalsIndex]);
            difficultyButton.label.text = "Dificultad:  " + AIProfiles.Name(AIProfiles.Levels[difficultyIndex]);
            rivalsDesc.text = RivalsDescription(AIProfiles.Mixes[rivalsIndex]);
            bool canRaceAI = Unlocks.IsUnlocked(track) && !TrackLibrary.IsRally(track);
            goButton.label.text = canRaceAI ? "¡A correr!" : TrackLibrary.IsRally(track) ? "Rally: solo contrarreloj" : "Circuito bloqueado";
            carName.text = CarCatalog.Name(SelectedCar);
            var weighed = new CarSpec();
            CarCatalog.Apply(weighed, SelectedCar);
            carDesc.text = CarCatalog.Description(SelectedCar) + "\n" + CarCatalog.CategoryName(CarCatalog.Category(SelectedCar))
                           + " · " + CarCatalog.WeightLine(weighed);
            var tires = Tires.Chosen(SelectedCar);
            var surface = TrackLibrary.Surface(track);
            var best = Tires.Best(surface);
            tireButton.label.text = "Neumáticos:  " + Tires.Name(tires) + "   ›";
            tireDesc.text = Tires.Description(tires) + "\nPara " + TrackLibrary.Name(track) + ": " + Tires.Name(best)
                            + (best == tires ? " (los llevas)" : "");
        }

        void CycleTires()
        {
            var c = Tires.Chosen(SelectedCar);
            int i = System.Array.IndexOf(Tires.All, c);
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

        void ShowPage(Page page)
        {
            this.page = page;
            bool car = page == Page.Car || page == Page.Garage;
            pageMain.gameObject.SetActive(page == Page.Main);
            pageCar.gameObject.SetActive(page == Page.Car);
            pageRace.gameObject.SetActive(page == Page.Race);
            pageGarage.gameObject.SetActive(page == Page.Garage);
            pageRecords.gameObject.SetActive(page == Page.Records);
            turntable.gameObject.SetActive(car);
            active = page switch
            {
                Page.Car => carButtons,
                Page.Race => raceButtons,
                Page.Garage => garageButtons,
                Page.Records => recordsButtons,
                _ => mainButtons,
            };
            // En la página de carrera, el foco empieza en "¡A correr!".
            focus = page switch
            {
                Page.Car => carButtons.Count - 1,
                Page.Race => raceButtons.Count - 2,
                _ => 0,
            };
            if (car) BuildPreview();
            if (page == Page.Garage) RefreshGarage();
            if (page == Page.Records) RefreshRecords();
            RefreshCoins();
            hint.text = XRControllers.XRActive
                ? "Apunta con el mando y aprieta el gatillo  ·  Joystick y A también valen"
                : "Ratón: clic  ·  Flechas e Intro  ·  Esc: volver";
            PlayerPrefs.SetInt(PrefCar, (int)SelectedCar);
            PlayerPrefs.SetInt(PrefLaps, LapOptions[lapIndex]);
        }

        void ChangeCar(int dir)
        {
            carIndex = (carIndex + dir + CarCatalog.All.Length) % CarCatalog.All.Length;
            RefreshLabels();
            BuildPreview();
        }

        void CycleTrack()
        {
            int i = Mathf.Max(0, Array.IndexOf(TrackLibrary.All, track));
            track = TrackLibrary.All[(i + 1) % TrackLibrary.All.Length];
            RefreshLabels();
            TrackChanged?.Invoke(track);
        }

        void RefreshCoins()
        {
            string text = Progression.Data.coins + " monedas";
            coinsMain.text = text;
            coinsGarage.text = text;
        }

        void RefreshGarage()
        {
            var car = SelectedCar;
            var up = Progression.Data.For(car);
            var weighed = new CarSpec();
            CarCatalog.Apply(weighed, car);
            Progression.ApplyUpgrades(weighed, up);
            garageCar.text = $"{CarCatalog.Name(car)}  ·  {weighed.TotalGrams:0.#} g";
            for (int i = 0; i < Progression.Upgrades.Length; i++)
            {
                var u = Progression.Upgrades[i];
                int level = up.Level(u);
                int price = Progression.Price(u, level);
                string dots = new string('■', level) + new string('□', Progression.MaxLevel - level);
                garageButtons[i].label.text = $"{Progression.Name(u)}   {dots}   " + (price < 0 ? "al máximo" : $"{price} monedas");
                garageButtons[i].enabled = price >= 0;
            }
            RefreshCoins();
        }

        void BuyUpgrade(Upgrade u)
        {
            var car = SelectedCar;
            int level = Progression.Data.For(car).Level(u);
            int price = Progression.Price(u, level);
            if (price < 0) return;
            if (Progression.Buy(car, u))
                garageStatus.text = $"{Progression.Name(u)} mejorado a nivel {level + 1}.";
            else
                garageStatus.text = $"Te faltan {price - Progression.Data.coins} monedas. Gana carreras o cumple retos.";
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
            sb.Append($"\n<b>Retos de {TrackLibrary.Name(track)}</b>\n");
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

        static string MedalTag(Medal m) => m switch
        {
            Medal.Oro => "Oro",
            Medal.Plata => "Plata",
            _ => "Bronce",
        };

        void CycleRivals()
        {
            rivalsIndex = (rivalsIndex + 1) % AIProfiles.Mixes.Length;
            RefreshLabels();
            PlayerPrefs.SetInt(PrefRivals, (int)AIProfiles.Mixes[rivalsIndex]);
        }

        void CycleDifficulty()
        {
            difficultyIndex = (difficultyIndex + 1) % AIProfiles.Levels.Length;
            RefreshLabels();
            PlayerPrefs.SetInt(PrefDifficulty, (int)AIProfiles.Levels[difficultyIndex]);
        }

        void CycleLaps()
        {
            lapIndex = (lapIndex + 1) % LapOptions.Length;
            RefreshLabels();
            PlayerPrefs.SetInt(PrefLaps, LapOptions[lapIndex]);
        }

        void BuildPreview()
        {
            if (previewCar != null) Destroy(previewCar);
            var spec = new CarSpec();
            CarCatalog.Apply(spec, SelectedCar);
            previewCar = new GameObject("CochePrevia");
            previewCar.transform.SetParent(turntable, false);
            previewCar.transform.localScale = Vector3.one * 2.6f;
            var visual = CarVisual.Build(previewCar.transform, spec);
            // Centrar el coche en la peana (el origen del modelo es la guía, en el morro).
            visual.transform.localPosition = new Vector3(0f, 0f, spec.Size.z * 0.42f);
        }

        void StartRace(RaceMode mode)
        {
            // Circuitos que se desbloquean jugando, y el rally, que solo se corre contra el crono.
            // Si no se puede correr, se explica en la misma página (antes se volvía al menú principal sin más
            // y en el visor parecía que el botón no hacía nada).
            if (!Unlocks.IsUnlocked(track))
            {
                string why = "Circuito bloqueado: " + Unlocks.Requirement(track);
                if (mode == RaceMode.ContraIA) rivalsDesc.text = why;
                else trackButton.label.text = why;
                return;
            }
            if (TrackLibrary.IsRally(track) && mode == RaceMode.ContraIA)
            {
                rivalsDesc.text = "El rally se corre solo contra el crono. Elige otro circuito en el menú principal " +
                                  "o corre el rally en Contrarreloj.";
                return;
            }
            PlayerPrefs.SetInt(PrefCar, (int)SelectedCar);
            PlayerPrefs.SetInt(PrefLaps, LapOptions[lapIndex]);
            PlayerPrefs.Save();
            PlayerPrefs.SetInt(PrefRivals, (int)AIProfiles.Mixes[rivalsIndex]);
            PlayerPrefs.SetInt(PrefDifficulty, (int)AIProfiles.Levels[difficultyIndex]);
            PlayerPrefs.Save();
            Play?.Invoke(new MenuSelection
            {
                mode = mode,
                car = SelectedCar,
                laps = LapOptions[lapIndex],
                rivals = AIProfiles.Mixes[rivalsIndex],
                difficulty = AIProfiles.Levels[difficultyIndex],
            });
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        /// <summary>Abre el menú (página principal) delante del jugador.</summary>
        public void Open()
        {
            gameObject.SetActive(true);
            ShowPage(Page.Main);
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
                transform.position = head.position + fwd * 0.95f + Vector3.down * 0.12f;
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
            laser.enabled = false;
            gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ entrada

        void Update()
        {
            if (active == null) return;
            if (turntable.gameObject.activeSelf) turntable.Rotate(0f, 40f * Time.unscaledDeltaTime, 0f, Space.Self);

            int hovered = -1;
            bool click = false;

            if (XRControllers.XRActive)
            {
                XRControllers.Update();
                var l = XRControllers.Left;
                var r = XRControllers.Right;
                // El mando que apunte al panel manda; si los dos, el derecho.
                bool rightOk = TryHandRay(XRNode.RightHand, rig.RightHand, out var rayR);
                bool leftOk = TryHandRay(XRNode.LeftHand, rig.LeftHand, out var rayL);
                Vector3 pR = default, pL = default;
                int hitR = rightOk ? HitButton(rayR, out pR) : -1;
                int hitL = leftOk ? HitButton(rayL, out pL) : -1;
                laser.enabled = false;
                if (hitR >= 0 || (rightOk && hitL < 0))
                {
                    hovered = hitR;
                    DrawLaser(rayR, hitR >= 0 ? pR : rayR.GetPoint(0.6f));
                    click |= hitR >= 0 && r.trigger > 0.7f && prevTriggerR <= 0.7f;
                }
                else if (leftOk)
                {
                    hovered = hitL;
                    DrawLaser(rayL, hitL >= 0 ? pL : rayL.GetPoint(0.6f));
                    click |= hitL >= 0 && l.trigger > 0.7f && prevTriggerL <= 0.7f;
                }
                prevTriggerL = l.trigger;
                prevTriggerR = r.trigger;

                // Joystick + A como alternativa.
                float sy = Mathf.Abs(l.stick.y) > Mathf.Abs(r.stick.y) ? l.stick.y : r.stick.y;
                stickTimer -= Time.unscaledDeltaTime;
                if (Mathf.Abs(sy) > 0.6f && stickTimer <= 0f) { MoveFocus(sy > 0 ? -1 : 1); stickTimer = 0.3f; }
                if (Mathf.Abs(sy) < 0.3f) stickTimer = 0f;
                if (l.primaryDown || r.primaryDown) ActivateFocus();
                if ((l.secondaryDown || r.secondaryDown) && active != mainButtons) ShowPage(Page.Main);
            }
            else
            {
                laser.enabled = false;
#if ENABLE_INPUT_SYSTEM
                var ms = Mouse.current;
                if (ms != null && rig.Camera != null)
                {
                    var ray = rig.Camera.ScreenPointToRay(ms.position.ReadValue());
                    hovered = HitButton(ray, out _);
                    click = hovered >= 0 && ms.leftButton.wasPressedThisFrame;
                }
                var kb = Keyboard.current;
                if (kb != null)
                {
                    if (kb.upArrowKey.wasPressedThisFrame) MoveFocus(-1);
                    if (kb.downArrowKey.wasPressedThisFrame) MoveFocus(1);
                    if (kb.leftArrowKey.wasPressedThisFrame && active == carButtons) ChangeCar(-1);
                    if (kb.rightArrowKey.wasPressedThisFrame && active == carButtons) ChangeCar(1);
                    if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) ActivateFocus();
                    if (kb.escapeKey.wasPressedThisFrame && active != mainButtons) ShowPage(Page.Main);
                }
#elif ENABLE_LEGACY_INPUT_MANAGER
                if (rig.Camera != null)
                {
                    var ray = rig.Camera.ScreenPointToRay(UnityEngine.Input.mousePosition);
                    hovered = HitButton(ray, out _);
                    click = hovered >= 0 && UnityEngine.Input.GetMouseButtonDown(0);
                }
                if (UnityEngine.Input.GetKeyDown(KeyCode.UpArrow)) MoveFocus(-1);
                if (UnityEngine.Input.GetKeyDown(KeyCode.DownArrow)) MoveFocus(1);
                if (UnityEngine.Input.GetKeyDown(KeyCode.Return)) ActivateFocus();
                if (UnityEngine.Input.GetKeyDown(KeyCode.Escape) && active != mainButtons) ShowPage(Page.Main);
#endif
            }

            if (hovered >= 0 && active[hovered].enabled) focus = hovered;
            if (click && hovered >= 0) Activate(active[hovered]);
            Paint();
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

        int HitButton(Ray ray, out Vector3 point)
        {
            point = default;
            var plane = new Plane(-transform.forward, transform.position);
            if (!plane.Raycast(ray, out float dist) || dist > 5f) return -1;
            point = ray.GetPoint(dist);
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
            if (page == Page.Garage && garageEffect != null)
                garageEffect.text = focus >= 0 && focus < Progression.Upgrades.Length ? Progression.Effect(Progression.Upgrades[focus]) : "";
            for (int i = 0; i < active.Count; i++)
            {
                var b = active[i];
                bool f = i == focus && b.enabled;
                b.bg.color = !b.enabled ? ButtonOff : f ? Blue : ButtonIdle;
                b.label.color = !b.enabled ? new Color(0.45f, 0.48f, 0.55f) : f ? new Color(0.05f, 0.06f, 0.1f) : Color.white;
            }
        }
    }
}
