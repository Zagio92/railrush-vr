using RailRush.Cars;
using RailRush.Create;
using RailRush.Input;
using RailRush.Modes;
using RailRush.Player;
using RailRush.Progress;
using RailRush.Race;
using RailRush.Track;
using RailRush.UI;
using System.Collections.Generic;
using UnityEngine;
using static RailRush.Util.Loc;

namespace RailRush.Core
{
    /// <summary>
    /// Punto de entrada del prototipo. Un único componente en la escena construye todo por código:
    /// sala o mesa, pista, coches, jugador, semáforo y marcador.
    /// Los ajustes de este componente se pueden cambiar en el Inspector sin tocar código.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class RailRushGame : MonoBehaviour
    {
        [Header("Modo")]
        [Tooltip("Sin menú: modo con el que arranca. Con menú manda la opción de Ajustes (realidad mixta apagada, mesa o suelo).")]
        public GameMode mode = GameMode.Inmersivo;

        [Header("Circuito")]
        [Tooltip("Circuito al empezar (el menú recuerda el último elegido).")]
        public TrackChoice track = TrackChoice.Sur;
        [Tooltip("Circuito propio (asset). Si se asigna, se usa en lugar del de arriba.")]
        public TrackLayout trackOverride;
        [Range(1, 50)] public int laps = 10;

        [Header("Coche del jugador")]
        public ThrottleCurve throttleCurve = ThrottleCurve.Lineal;
        [Tooltip("Coche del jugador (modelo, colores y medidas). La física se ajusta en Player Car.")]
        public CarModelChoice playerModel = CarModelChoice.BestiaV8;
        public CarSpec playerCar = new CarSpec();
        [Tooltip("Carril de salida del jugador: 0 = izquierdo, 1 = derecho.")]
        [Range(0, 1)] public int playerLane = 1;

        [Tooltip("Árboles, grava, tribuna, boxes y vallas alrededor del circuito.")]
        public bool scenery = true;

        [Tooltip("Comisario de pista: un dron recoge los coches que se salen y los devuelve a la ranura.")]
        public bool trackMarshal = true;

        [Tooltip("Mostrar el menú principal al empezar. Si se desactiva, arranca directamente una carrera con los valores de abajo.")]
        public bool showMenu = true;

        [Header("Contrarreloj")]
        [Tooltip("Fantasma translúcido con tu mejor vuelta en el circuito.")]
        public bool ghost = true;
        [Tooltip("Margen sobre la vuelta ideal (la de un piloto perfecto) para cada medalla. 1,08 = un 8 % más lenta.")]
        [Range(1f, 1.5f)] public float goldFactor = 1.08f;
        [Range(1f, 1.7f)] public float silverFactor = 1.18f;
        [Range(1f, 2f)] public float bronzeFactor = 1.32f;

        [Header("Rivales IA")]
        [Tooltip("Sin menú: carrera contra la IA en lugar de contrarreloj.")]
        public bool aiRival = false;
        [Tooltip("Sin menú: perfiles de los rivales (el menú recuerda el último elegido).")]
        public RivalMix aiRivals = RivalMix.Variados;
        [Tooltip("Sin menú: dificultad de los rivales (el menú recuerda la última elegida).")]
        public AIDifficulty aiDifficulty = AIDifficulty.Normal;
        public CarModelChoice rivalModel = CarModelChoice.Saeta;
        public CarSpec rivalCar = new CarSpec
        {
            displayName = "Rival",
            bodyColor = new Color(0.1f, 0.35f, 0.95f),
            accentColor = new Color(1f, 0.75f, 0.1f),
        };

        public TrackPath Path { get; private set; }
        public RaceController Race { get; private set; }
        public PlayerRig Rig { get; private set; }
        public IPlayArea Area { get; private set; }

        const string PrefTrack = "railrush_circuito";
        readonly List<GameObject> worldObjects = new List<GameObject>();

        void Start()
        {
            Time.fixedDeltaTime = 1f / 72f;
            XRStartup.Ensure(gameObject);
            Leaderboards.Init(gameObject);
            if (showMenu && PlayerPrefs.HasKey(PrefTrack))
            {
                var saved = (TrackChoice)PlayerPrefs.GetInt(PrefTrack);
                if (System.Array.IndexOf(TrackLibrary.All, saved) >= 0) track = saved;
                // Pista propia: solo si el hueco sigue teniendo pista.
                else if (saved == TrackChoice.Custom && CustomTracks.HasTrack(CustomTracks.ActiveSlot)) track = saved;
            }
            BuildWorld();
        }

        /// <summary>Cambia de circuito: quita la sala, la pista y el menú y lo monta todo de nuevo.</summary>
        public void ChangeTrack(TrackChoice choice)
        {
            workshopSlot = -1;
            if (choice == TrackChoice.Custom && !CustomTracks.HasTrack(CustomTracks.ActiveSlot)) choice = TrackChoice.Sur;
            RebuildWorld(choice);
        }

        /// <summary>Abre el taller del creador de pistas con la pista del hueco <paramref name="slot"/> (o uno vacío).</summary>
        public void EnterWorkshop(int slot)
        {
            workshopSlot = Mathf.Clamp(slot, 0, CustomTracks.Slots - 1);
            CustomTracks.ActiveSlot = workshopSlot;
            RebuildWorld(track);
        }

        void RebuildWorld(TrackChoice choice)
        {
            EndSession();
            track = choice;
            PlayerPrefs.SetInt(PrefTrack, (int)choice);
            PlayerPrefs.Save();
            foreach (var go in worldObjects)
                if (go != null) Destroy(go);
            worldObjects.Clear();
            Menu = null;
            Board = null;
            Records = null;
            BuildWorld();
        }

        Coroutine building;

        /// <summary>Monta el mundo. Es asíncrono: en realidad mixta hay que esperar a que se detecte la mesa real.</summary>
        void BuildWorld()
        {
            if (building != null) StopCoroutine(building);
            building = null;
            if (workshopSlot >= 0)
            {
                // El taller va siempre en la sala virtual, con su mesa grande.
                MixedRealityPassthrough.Set(gameObject, false);
                BuildWorkshop();
                return;
            }
            building = StartCoroutine(BuildWorldRoutine());
        }

        /// <summary>Opción de realidad mixta en uso (sin menú, la del Inspector).</summary>
        MixedRealityChoice CurrentMixedReality()
        {
            var choice = MixedRealityPrefs.Current;
            if (!showMenu) choice = mode == GameMode.RealidadMixta ? (choice == MixedRealityChoice.Apagada ? MixedRealityChoice.Mesa : choice) : MixedRealityChoice.Apagada;
            return choice;
        }

        System.Collections.IEnumerator BuildWorldRoutine()
        {
            var layout = trackOverride != null ? trackOverride : TrackLibrary.Get(track);
            Path = new TrackPath(layout);
            if (Path.ClosureError > 0.01f || Mathf.Abs(Path.ClosureHeadingDeg) > 0.5f)
                Debug.LogWarning($"[RailRush] El circuito '{layout.displayName}' no cierra bien: hueco {Path.ClosureError * 100f:0.0} cm, ángulo {Path.ClosureHeadingDeg:0.0}°.");

            // 1) Dónde se juega: sala virtual (inmersivo) o mesa / suelo reales con passthrough (realidad mixta).
            var bounds = Path.LocalBounds;
            // Escenario modelado (bosque): la mesa se ajusta al diorama, que se apoya en ella con la pradera 22 cm más arriba.
            bool forest = layout.sceneModel == ForestScenery.ModelName;
            float lift = 0f;
            if (forest)
            {
                var r = ForestScenery.Bounds;
                lift = ForestScenery.BaseDepth;
                bounds = new Bounds(new Vector3(r.center.x, 0f, r.center.y), new Vector3(r.width, 0.5f, r.height));
            }
            var trackSize = new Vector2(bounds.size.x, bounds.size.z);
            float margin = forest ? 0.06f : layout.rally ? 0.45f : 0.3f;
            var mrChoice = CurrentMixedReality();
            MixedRealityPassthrough.Set(gameObject, mrChoice != MixedRealityChoice.Apagada);
            MixedRealityArea mixed = null;
            if (mrChoice != MixedRealityChoice.Apagada)
            {
                mixed = MixedRealityArea.Build(trackSize, mrChoice, margin);
                worldObjects.Add(mixed.gameObject);
                yield return mixed.Detect(gameObject);
                Area = mixed;
            }
            else
            {
                // Con diorama, la mesa más baja para que la pista quede a la altura de siempre (92 cm).
                var room = VirtualRoom.Build(trackSize, tableHeight: 0.92f - lift, margin: margin);
                Area = room;
                worldObjects.Add(room.gameObject);
            }

            // 2) La pista, centrada sobre la superficie y escalada si no cabe.
            var trackRoot = new GameObject("Pista - " + layout.displayName).transform;
            trackRoot.SetParent(Area.Surface, false);
            float scale = Mathf.Min(1f, Area.SurfaceSize.x / bounds.size.x, Area.SurfaceSize.y / bounds.size.z);
            trackRoot.localScale = Vector3.one * scale;
            trackRoot.localPosition = new Vector3(-bounds.center.x * scale, lift * scale, -bounds.center.z * scale);

            var meshGo = new GameObject("Malla pista");
            meshGo.transform.SetParent(trackRoot, false);
            meshGo.AddComponent<MeshFilter>().sharedMesh = TrackMeshBuilder.Build(Path);
            var mr = meshGo.AddComponent<MeshRenderer>();
            mr.sharedMaterials = TrackMeshBuilder.Materials(layout);
            // Colisión de la pista: los coches que se salen o se caen de un rizo rebotan en ella, nunca la atraviesan.
            var colGo = new GameObject("Colision pista");
            colGo.transform.SetParent(trackRoot, false);
            var trackCol = colGo.AddComponent<MeshCollider>();
            trackCol.sharedMesh = TrackMeshBuilder.BuildCollider(Path);
            trackCol.sharedMaterial = new PhysicsMaterial("PistaPlastico") { dynamicFriction = 0.45f, staticFriction = 0.55f, bounciness = 0.25f };
            var lights = StartLights.Build(trackRoot, Path);
            // Rally de tierra o nieve: capa de Colacao o harina que los coches van apartando.
            Powder = layout.surface != TrackSurface.Asfalto ? SurfacePowder.Build(trackRoot, Path, layout.surface) : null;

            // Decorado de maqueta (césped, grava, guardarraíles, tribuna, boxes, vallas y árboles).
            var free = Area.SurfaceSize / scale;
            var areaRect = new Rect(bounds.center.x - free.x * 0.5f, bounds.center.z - free.y * 0.5f, free.x, free.y);
            // Pista propia: ambientación si el jugador la quiere, y sus decorados.
            bool custom = trackOverride == null && track == TrackChoice.Custom;
            CustomTrackData customData = custom ? CustomTracks.Load(CustomTracks.ActiveSlot) : null;
            if (custom) DecorCatalog.BuildAll(trackRoot, customData.decor);
            if (forest)
            {
                // El escenario del bosque ya trae su terreno, árboles, rocas y el lago; el helipuerto va en su claro.
                ForestScenery.Build(trackRoot);
                helipad = layout.helipad;
                pitsDecor = null;
            }
            else if (scenery && (customData == null || customData.scenery))
            {
                TrackScenery.Build(trackRoot, Path, areaRect);
                helipad = TrackScenery.Helipad;
                pitsDecor = TrackScenery.PitsAt;
            }
            else
            {
                helipad = TrackScenery.FindHelipad(Path, areaRect);
                pitsDecor = null;
            }

            this.trackRoot = trackRoot;
            this.lights = lights;
            trackId = layout.trackId;

            // 3) Jugador en el lado de la mesa más cercano a la línea de meta.
            Rig = PlayerRig.Build(Area, NearestSpot(trackRoot.TransformPoint(Path.Evaluate(0f).position)));
            worldObjects.Add(Rig.gameObject);
            // Realidad mixta: clic del joystick fuera de carrera = buscar otra vez la mesa o colocar la pista delante.
            Rig.ReplaceRequested += () =>
            {
                if (Race == null || Race.Phase == RacePhase.Finished) ChangeTrack(track);
            };

            // Tablón de tiempos en el suelo, al otro lado de la mesa, mirando al jugador.
            {
                int start = NearestSpot(trackRoot.TransformPoint(Path.Evaluate(0f).position));
                var spots = Area.ViewSpots;
                var root = Area.Surface.root;
                var far = root.TransformPoint(spots[(start + 2) % spots.Count].floorPosition);
                var near = root.TransformPoint(spots[start].floorPosition);
                var toPlayer = near - far;
                toPlayer.y = 0f;
                Board = TimingBoard.Build(far - toPlayer.normalized * 0.15f, toPlayer, Area.Surface.position.y + 1.2f, layout.trackId);
                worldObjects.Add(Board.gameObject);

                // Tablón de récords en el lateral izquierdo del jugador, mirando hacia donde está él.
                var side = root.TransformPoint(spots[(start + 3) % spots.Count].floorPosition);
                var center = Area.Surface.position;
                center.y = side.y;
                var outward = side - center;
                outward.y = 0f;
                var boardPos = side + outward.normalized * 0.25f + toPlayer.normalized * 0.35f;
                Records = RecordsBoard.Build(boardPos, near - boardPos, Area.Surface.position.y + 0.6f, layout.trackId, layout.displayName, Rig);
                // Race TV: pantalla grande al otro lateral, frente al tablón de récords, mirando al jugador.
                var tvSide = root.TransformPoint(spots[(start + 1) % spots.Count].floorPosition);
                var tvOut = tvSide - center;
                tvOut.y = 0f;
                var tvPos = tvSide + tvOut.normalized * 0.35f + toPlayer.normalized * 0.2f;
                Tv = RaceTv.Build(tvPos, near - tvPos, Area.Surface.position.y + 1.15f, layout.displayName);
                Tv.SetTrackId(layout.trackId);
                worldObjects.Add(Tv.gameObject);
                Records.CanInteract = () => Race == null || Race.Phase == RacePhase.Finished || (Menu != null && Menu.IsOpen);
                worldObjects.Add(Records.gameObject);
            }

            // 4) Menú principal (o carrera directa si se desactiva en el Inspector).
            if (showMenu)
            {
                Menu = MainMenu.Build(Rig, track, Path.Layout.LaneCount);
                worldObjects.Add(Menu.gameObject);
                Menu.Play += sel => StartSession(sel.mode == RaceMode.ContraIA, sel.car, sel.laps, sel.rivals, sel.difficulty, sel.lane, sel.cars, sel.minutes);
                Menu.LaneFinder = FindLane;
                Menu.TrackChanged += ChangeTrack;
                Menu.EditTrack += EnterWorkshop;
                Menu.LanguageChanged += () => ChangeTrack(track);
                // Realidad mixta encendida o apagada en Ajustes: se monta todo de nuevo (sala virtual o habitación real).
                Menu.MixedRealityChanged += () => ChangeTrack(track);
                if (mixed != null)
                    Menu.SetMixedRealityNote(!string.IsNullOrEmpty(mixed.Notice) ? mixed.Notice
                        : mixed.OnTable ? F("Pista sobre tu mesa (escala {0:0}%).", scale * 100f) : T("Pista a tamaño real sobre tu suelo."));
                Rig.SpotApplied += () => { if (Menu.IsOpen) Menu.Reposition(); };
                Menu.Open();
            }
            else
            {
                StartSession(aiRival, playerModel, laps, aiRivals, aiDifficulty);
            }
        }

        /// <summary>Hueco que se edita en el taller (−1 = no se está en el taller).</summary>
        int workshopSlot = -1;

        /// <summary>
        /// Taller del creador de pistas: sala con una mesa grande y libre, la pista en obras sobre ella (la recta de meta en
        /// el centro, a lo largo de la mesa) y el menú en la página del taller. No hay carrera hasta que se prueba la pista.
        /// </summary>
        void BuildWorkshop()
        {
            var room = VirtualRoom.Build(new Vector2(3.2f, 2.2f), margin: 0.2f);
            Area = room;
            worldObjects.Add(room.gameObject);
            var root = new GameObject("Taller - pista en obras").transform;
            root.SetParent(Area.Surface, false);
            root.localPosition = Vector3.zero;
            // La recta de salida avanza por +Z de la pista: se gira para que vaya a lo largo de la mesa.
            root.localRotation = Quaternion.Euler(0f, 90f, 0f);
            var surface = Area.SurfaceSize;
            var workshop = TrackWorkshop.Build(root, new Vector2(surface.y, surface.x), workshopSlot);
            trackRoot = root;
            Path = null;
            lights = null;
            helipad = null;
            Powder = null;
            trackId = null;

            // El jugador en un lado largo de la mesa, frente a la recta de salida.
            Rig = PlayerRig.Build(Area, NearestSpot(root.TransformPoint(new Vector3(0.8f, 0f, 0f))));
            worldObjects.Add(Rig.gameObject);

            Menu = MainMenu.Build(Rig, track, 2, workshop);
            worldObjects.Add(Menu.gameObject);
            Menu.TrackChanged += ChangeTrack;
            Menu.EditTrack += EnterWorkshop;
            Rig.SpotApplied += () => { if (Menu.IsOpen) Menu.Reposition(); };
            Menu.Open();
        }

        Transform trackRoot;
        Vector2? helipad;
        /// <summary>Boxes del decorado (punto de la vuelta y largo), para la zona de repostaje.</summary>
        Vector2? pitsDecor;
        StartLights lights;
        string trackId;
        readonly List<GameObject> sessionObjects = new List<GameObject>();

        public MainMenu Menu { get; private set; }
        /// <summary>Polvo del rally (null en asfalto).</summary>
        public SurfacePowder Powder { get; private set; }
        public TimingBoard Board { get; private set; }
        /// <summary>Pantalla grande de retransmisión: parrilla, posiciones en directo y resultados.</summary>
        public RaceTv Tv { get; private set; }

        /// <summary>Máximo de coches en pista (rendimiento en Quest).</summary>
        public const int MaxCars = 6;
        /// <summary>Hueco entre filas de la parrilla, además del largo del coche (m).</summary>
        const float GridGap = 0.07f;
        public RecordsBoard Records { get; private set; }

        /// <summary>Monta una carrera: coches, marcador y semáforo. Se llama desde el menú.</summary>
        /// <param name="chosenLane">Carril del jugador elegido en el menú (dejando el coche en la pista); -1 = el de siempre.</param>
        /// <param name="carCount">Coches en pista contra la IA, jugador incluido (0 = uno por carril). Con más coches que carriles
        /// se sale en filas y varios comparten carril.</param>
        /// <param name="enduranceMinutes">Carrera de resistencia de estos minutos, con gasolina y boxes (0 = por vueltas).</param>
        public void StartSession(bool withAI, CarModelChoice car, int lapCount, RivalMix rivals = RivalMix.Variados, AIDifficulty difficulty = AIDifficulty.Normal, int chosenLane = -1,
                                 int carCount = 0, int enduranceMinutes = 0)
        {
            EndSession();
            if (Menu != null) Menu.Close();
            // El rally se gana contra el crono (decidido por Sergio): siempre contrarreloj, sin rivales.
            var layout = Path.Layout;
            if (layout.rally) withAI = false;

            Race = new GameObject("Carrera").AddComponent<RaceController>();
            Race.TrackId = trackId;
            // La contrarreloj no tiene límite de vueltas: se sale con el botón Menú.
            // La resistencia tampoco: termina por tiempo.
            bool endurance = withAI && enduranceMinutes > 0;
            Race.Setup(lights, withAI && !endurance ? lapCount : 0);
            if (endurance) Race.RaceDuration = enduranceMinutes * 60f;
            sessionObjects.Add(Race.gameObject);

            // Contrarreloj: medallas a partir de la vuelta ideal con la física del coche del jugador.
            Race.TimeTrial = !withAI;
            if (Race.TimeTrial)
            {
                Medals.GoldFactor = goldFactor;
                Medals.SilverFactor = Mathf.Max(goldFactor, silverFactor);
                Medals.BronzeFactor = Mathf.Max(Medals.SilverFactor, bronzeFactor);
                // En el rally, con el agarre de la superficie (tierra y nieve son más lentas).
                var medalSpec = CloneSpec(playerCar);
                SurfaceGrip.Apply(medalSpec, layout.surface);
                Tires.Apply(medalSpec, TireCompound.Estandar, layout.surface);
                Race.MedalTargets = Medals.For(Path, medalSpec);
            }

            var playerInput = new PlayerRacerInput(throttleCurve);
            car = CarCatalog.Valid(car, CarModelChoice.BestiaV8);
            CarCatalog.Apply(playerCar, car);
            // El rival lleva otro coche distinto al del jugador.
            var rivalChoice = CarCatalog.Valid(rivalModel, CarModelChoice.Saeta);
            // Coches de los rivales: todos menos el del jugador, empezando por el rival elegido.
            var rivalCars = new List<CarModelChoice>();
            foreach (var c in CarCatalog.All) if (c != car) rivalCars.Add(c);
            if (rivalCars.Count == 0) rivalCars.Add(car);
            int firstRival = Mathf.Max(0, rivalCars.IndexOf(rivalChoice));
            rivalChoice = rivalCars[firstRival];
            CarCatalog.Apply(rivalCar, rivalChoice);
            int playerLaneUsed = Mathf.Clamp(chosenLane >= 0 ? chosenLane : Path.Layout.LaneCount > 2 ? playerLane + 1 : playerLane, 0, Path.Layout.LaneCount - 1);
            // Parrilla: un coche por carril o, con más coches, en filas (el jugador sale el último de su carril).
            int lanes = Path.Layout.LaneCount;
            int cars = withAI ? Mathf.Clamp(carCount > 0 ? carCount : lanes, 2, MaxCars) : 1;
            float maxLen = Mathf.Max(playerCar.Size.z, rivalCar.Size.z);
            foreach (var c in CarCatalog.All)
            {
                var probe = new CarSpec();
                CarCatalog.Apply(probe, c);
                maxLen = Mathf.Max(maxLen, probe.Size.z);
            }
            var grid = StartingGrid.Build(cars, lanes, playerLaneUsed, maxLen + GridGap);
            // Mejoras del garaje, sobre una copia (el coche del Inspector y las medallas usan la física de serie).
            var playerSpec = CloneSpec(playerCar);
            Progression.ApplyUpgrades(playerSpec, car);
            SurfaceGrip.Apply(playerSpec, layout.surface);
            // Neumáticos elegidos para este coche (los rivales y las medallas van con los de serie).
            Tires.Apply(playerSpec, Tires.Chosen(car), layout.surface);
            // Color del taller de pintura (solo el coche del jugador).
            CarPaint.Apply(playerSpec, car);
            var playerCarObj = CreateCar("Coche jugador", trackRoot, playerLaneUsed, playerSpec, playerInput);
            playerCarObj.gameObject.AddComponent<CarFeedback>().playerInput = playerInput;
            sessionObjects.Add(playerCarObj.gameObject);
            var playerRacer = Race.AddRacer(T("Tú"), playerCarObj, playerInput, true, playerLaneUsed, grid[0].back);
            playerRacer.GridPosition = grid[0].position;
            playerRacer.Color = RaceTv.PlayerColor;

            // Fantasma: se graba siempre la vuelta del jugador; en contrarreloj se ve la mejor.
            var bestGhost = GhostLap.Load(trackId);
            var recorder = Race.gameObject.AddComponent<GhostRecorder>();
            recorder.Init(Race, trackRoot, car, bestGhost);
            if (Race.TimeTrial && ghost)
            {
                var ghostCar = GhostCar.Build(trackRoot, Race, bestGhost);
                recorder.NewBest += ghostCar.SetLap;
                sessionObjects.Add(ghostCar.gameObject);
            }

            if (withAI)
            {
                // Un rival en cada plaza de la parrilla (por defecto, uno en cada carril libre).
                int rivalCount = grid.Count - 1;
                var names = new List<string>();
                var aiInputs = new List<AIRacerInput>();
                var allCars = new List<SlotCar> { playerCarObj };
                for (int n = 0; n < rivalCount; n++)
                {
                    var slot = grid[n + 1];
                    var spec = n == 0 ? rivalCar : CloneSpec(rivalCar);
                    var choice = rivalCars[(firstRival + n) % rivalCars.Count];
                    CarCatalog.Apply(spec, choice);
                    int repeat = n / rivalCars.Count; // segundo coche igual: otra decoración
                    if (repeat > 0) CarCatalog.Livery(spec, choice, repeat);
                    var aiCar = CreateCar("Coche IA " + (n + 1), trackRoot, slot.lane, spec, null);
                    var ai = new AIRacerInput(aiCar);
                    var profile = AIProfiles.ProfileFor(rivals, n, rivalCount);
                    ai.Apply(profile, difficulty);
                    aiCar.Driver = ai;
                    aiCar.gameObject.AddComponent<CarFeedback>();
                    sessionObjects.Add(aiCar.gameObject);
                    // Segundo coche del mismo modelo: con su número de unidad ("Saeta 57 #2").
                    string name = repeat > 0 ? $"{spec.displayName} #{repeat + 1}" : spec.displayName;
                    var racer = Race.AddRacer(name, aiCar, ai, false, slot.lane, slot.back);
                    racer.GridPosition = slot.position;
                    racer.Color = RaceTv.RivalColor(n);
                    names.Add(AIProfiles.Name(profile).ToLowerInvariant());
                    aiInputs.Add(ai);
                    allCars.Add(aiCar);
                }
                // Cada piloto de la IA ve a todos los demás coches (tráfico, adelantamientos y cruces).
                foreach (var ai in aiInputs) ai.others.AddRange(allCars);
                // Con muchos rivales la lista de perfiles no cabe: se resume.
                string who = names.Count <= 3 ? string.Join(", ", names) : F("{0} coches", names.Count);
                startMessage = (names.Count == 1 ? T("Rival ") : T("Rivales: ")) + who + " · " + AIProfiles.Name(difficulty);
                if (endurance) startMessage += "\n" + F("Resistencia {0} min · para en boxes a repostar", enduranceMinutes);
            }
            else
            {
                var m = Race.MedalTargets;
                startMessage = (layout.rally ? F("Rally sobre {0} · contra el crono", SurfaceGrip.Name(layout.surface)) + "\n" : "") + F("Oro {0}  ·  Plata {1}  ·  Bronce {2}", RaceController.FormatTime(m.gold), RaceController.FormatTime(m.silver), RaceController.FormatTime(m.bronze));
            }

            // Choques entre coches y comisario de pista.
            var collisions = Race.gameObject.AddComponent<CarCollisions>();
            TrackMarshal marshal = null;
            if (trackMarshal && helipad.HasValue)
            {
                marshal = TrackMarshal.Build(trackRoot, helipad.Value, Path.GroundAt(new Vector3(helipad.Value.x, 0f, helipad.Value.y)));
                sessionObjects.Add(marshal.gameObject);
            }
            if (Powder != null) { Powder.ClearCars(); Powder.ResetPowder(); }
            // Resistencia: gasolina y zona de boxes frente al edificio de boxes del decorado.
            if (endurance) FuelSystem.Attach(Race, Path, trackRoot, pitsDecor);
            foreach (var go in sessionObjects.ToArray())
            {
                if (go == null || !go.TryGetComponent<SlotCar>(out var sc)) continue;
                collisions.Add(sc);
                if (Powder != null) Powder.Track(sc);
                if (marshal != null) marshal.Watch(sc);
            }

            // Coger el coche con la mano y dejarlo en cualquier punto de la pista: sigue desde ahí.
            if (Rig != null) sessionObjects.Add(CarGrab.Build(Rig, playerCarObj, FindLane).gameObject);

            // En las pistas propias no se ganan monedas ni cuentan los retos (se podría montar una pista "fácil" a propósito).
            bool customTrack = trackOverride == null && track == TrackChoice.Custom;
            if (!customTrack) ProgressTracker.Attach(Race, Race.TimeTrial, difficulty, layout.rally);
            sessionObjects.Add(RaceHud.Build(Race, Rig, Area).gameObject);
            if (Board != null) Board.SetRace(Race);
            if (Tv != null) Tv.SetRace(Race);
            // Cada vuelta del jugador va a la clasificación (se queda la mejor por piloto y coche).
            string recordTrack = trackId;
            Race.LapCompleted += r =>
            {
                if (r.IsPlayer && r.LastLapTime > 0f && !customTrack) Leaderboards.Service.Submit(recordTrack, r.LastLapTime, r.Car.Spec.displayName);
            };
            Race.StartRace();
            Race.Announce(startMessage, 3f);
        }

        /// <summary>Quita la carrera en curso (coches, marcador) y deja la pista vacía.</summary>
        public void EndSession()
        {
            foreach (var go in sessionObjects)
                if (go != null) Destroy(go);
            sessionObjects.Clear();
            Race = null;
            if (Board != null) Board.SetRace(null);
            if (Tv != null) Tv.SetRace(null);
            Time.timeScale = 1f;
            Time.fixedDeltaTime = 1f / 72f;
        }

        void Update()
        {
            if (Menu == null || Menu.IsOpen || workshopSlot >= 0) return;
            if (MenuPressed())
            {
                EndSession();
                Menu.Open();
            }
        }

        /// <summary>Botón Menú del mando izquierdo, Esc en el teclado o Select en el mando de consola.</summary>
        static bool MenuPressed()
        {
            XRControllers.Update();
            bool pressed = XRControllers.Left.menuDown || XRControllers.Right.menuDown;
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null) pressed |= kb.escapeKey.wasPressedThisFrame;
            var gp = UnityEngine.InputSystem.Gamepad.current;
            if (gp != null) pressed |= gp.selectButton.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            pressed |= UnityEngine.Input.GetKeyDown(KeyCode.Escape);
#endif
            return pressed;
        }

        string startMessage;

        static CarSpec CloneSpec(CarSpec src) => JsonUtility.FromJson<CarSpec>(JsonUtility.ToJson(src));

        /// <summary>
        /// Carril más cercano a un punto del mundo, si está sobre la pista (hasta 3 cm fuera del borde y 8 cm por encima):
        /// para dejar el coche del menú en el carril con el que se quiere correr.
        /// </summary>
        LaneHit? FindLane(Vector3 world)
        {
            if (trackRoot == null || Path == null) return null;
            var p = trackRoot.InverseTransformPoint(world);
            var samples = Path.Samples;
            int best = -1;
            float bestD = float.MaxValue;
            for (int i = 0; i < samples.Count; i++)
            {
                float d = (samples[i].position - p).sqrMagnitude;
                if (d < bestD) { bestD = d; best = i; }
            }
            if (best < 0) return null;
            var smp = samples[best];
            var rel = p - smp.position;
            float lateral = Vector3.Dot(rel, smp.right);
            float height = Vector3.Dot(rel, smp.up);
            if (Mathf.Abs(lateral) > Path.HalfWidth(smp) + 0.03f || height < -0.02f || height > 0.08f) return null;
            var layout = Path.Layout;
            int lane = 0;
            float laneLat = 0f, laneErr = float.MaxValue;
            for (int l = 0; l < layout.LaneCount; l++)
            {
                float x = Path.LaneLateral(smp, layout.LaneOffset(l));
                if (Mathf.Abs(x - lateral) < laneErr) { laneErr = Mathf.Abs(x - lateral); lane = l; laneLat = x; }
            }
            var pos = smp.position + smp.right * laneLat;
            return new LaneHit
            {
                lane = lane,
                s = smp.s,
                position = trackRoot.TransformPoint(pos),
                rotation = Quaternion.LookRotation(trackRoot.TransformDirection(smp.forward), trackRoot.TransformDirection(smp.up)),
                scale = trackRoot.lossyScale.x,
            };
        }

        SlotCar CreateCar(string name, Transform trackRoot, int lane, CarSpec spec, IRacerInput driver)
        {
            var car = new GameObject(name).AddComponent<SlotCar>();
            car.Init(Path, trackRoot, lane, 0f, spec, driver);
            return car;
        }

        int NearestSpot(Vector3 worldPoint)
        {
            int best = 0;
            float bestD = float.MaxValue;
            var root = Area.Surface.root;
            for (int i = 0; i < Area.ViewSpots.Count; i++)
            {
                float d = (root.TransformPoint(Area.ViewSpots[i].floorPosition) - worldPoint).sqrMagnitude;
                if (d < bestD)
                {
                    bestD = d;
                    best = i;
                }
            }
            return best;
        }
    }
}
