using RailRush.Cars;
using RailRush.Input;
using RailRush.Modes;
using RailRush.Player;
using RailRush.Race;
using RailRush.Track;
using RailRush.UI;
using System.Collections.Generic;
using UnityEngine;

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
        [Tooltip("Inmersivo funciona ya. Realidad mixta es el siguiente paso (de momento usa el inmersivo).")]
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

        [Tooltip("Mostrar el menú principal al empezar. Si se desactiva, arranca directamente una carrera con los valores de abajo.")]
        public bool showMenu = true;

        [Header("Rival IA (experimental)")]
        public bool aiRival = false;
        [Range(0.5f, 1.1f)] public float aiSkill = 0.9f;
        [Tooltip("Probabilidad de que la IA entre pasada en cada curva (derrape o salida de pista).")]
        [Range(0f, 0.5f)] public float aiMistakeChance = 0.07f;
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
            if (showMenu && PlayerPrefs.HasKey(PrefTrack))
            {
                var saved = (TrackChoice)PlayerPrefs.GetInt(PrefTrack);
                if (System.Array.IndexOf(TrackLibrary.All, saved) >= 0) track = saved;
            }
            BuildWorld();
        }

        /// <summary>Cambia de circuito: quita la sala, la pista y el menú y lo monta todo de nuevo.</summary>
        public void ChangeTrack(TrackChoice choice)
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
            BuildWorld();
        }

        void BuildWorld()
        {
            var layout = trackOverride != null ? trackOverride : TrackLibrary.Get(track);
            Path = new TrackPath(layout);
            if (Path.ClosureError > 0.01f || Mathf.Abs(Path.ClosureHeadingDeg) > 0.5f)
                Debug.LogWarning($"[RailRush] El circuito '{layout.displayName}' no cierra bien: hueco {Path.ClosureError * 100f:0.0} cm, ángulo {Path.ClosureHeadingDeg:0.0}°.");

            // 1) Dónde se juega.
            if (mode == GameMode.RealidadMixta)
                Debug.LogWarning("[RailRush] La realidad mixta todavía no está implementada en este prototipo; se usa el modo inmersivo.");
            var bounds = Path.LocalBounds;
            var room = VirtualRoom.Build(new Vector2(bounds.size.x, bounds.size.z));
            Area = room;
            worldObjects.Add(room.gameObject);

            // 2) La pista, centrada sobre la superficie y escalada si no cabe.
            var trackRoot = new GameObject("Pista - " + layout.displayName).transform;
            trackRoot.SetParent(Area.Surface, false);
            float scale = Mathf.Min(1f, Area.SurfaceSize.x / bounds.size.x, Area.SurfaceSize.y / bounds.size.z);
            trackRoot.localScale = Vector3.one * scale;
            trackRoot.localPosition = new Vector3(-bounds.center.x * scale, 0f, -bounds.center.z * scale);

            var meshGo = new GameObject("Malla pista");
            meshGo.transform.SetParent(trackRoot, false);
            meshGo.AddComponent<MeshFilter>().sharedMesh = TrackMeshBuilder.Build(Path);
            var mr = meshGo.AddComponent<MeshRenderer>();
            mr.sharedMaterials = TrackMeshBuilder.Materials();
            var lights = StartLights.Build(trackRoot, Path);

            // Decorado de maqueta (césped, grava, guardarraíles, tribuna, boxes, vallas y árboles).
            if (scenery)
            {
                var free = Area.SurfaceSize / scale;
                var areaRect = new Rect(bounds.center.x - free.x * 0.5f, bounds.center.z - free.y * 0.5f, free.x, free.y);
                TrackScenery.Build(trackRoot, Path, areaRect);
            }

            this.trackRoot = trackRoot;
            this.lights = lights;
            trackId = layout.trackId;

            // 3) Jugador en el lado de la mesa más cercano a la línea de meta.
            Rig = PlayerRig.Build(Area, NearestSpot(trackRoot.TransformPoint(Path.Evaluate(0f).position)));
            worldObjects.Add(Rig.gameObject);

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
            }

            // 4) Menú principal (o carrera directa si se desactiva en el Inspector).
            if (showMenu)
            {
                Menu = MainMenu.Build(Rig, track, Path.Layout.LaneCount);
                worldObjects.Add(Menu.gameObject);
                Menu.Play += sel => StartSession(sel.mode == RaceMode.ContraIA, sel.car, sel.laps);
                Menu.TrackChanged += ChangeTrack;
                Rig.SpotApplied += () => { if (Menu.IsOpen) Menu.Reposition(); };
                Menu.Open();
            }
            else
            {
                StartSession(aiRival, playerModel, laps);
            }
        }

        Transform trackRoot;
        StartLights lights;
        string trackId;
        readonly List<GameObject> sessionObjects = new List<GameObject>();

        public MainMenu Menu { get; private set; }
        public TimingBoard Board { get; private set; }

        /// <summary>Monta una carrera: coches, marcador y semáforo. Se llama desde el menú.</summary>
        public void StartSession(bool withAI, CarModelChoice car, int lapCount)
        {
            EndSession();
            if (Menu != null) Menu.Close();

            Race = new GameObject("Carrera").AddComponent<RaceController>();
            Race.TrackId = trackId;
            Race.Setup(lights, lapCount);
            sessionObjects.Add(Race.gameObject);

            var playerInput = new PlayerRacerInput(throttleCurve);
            car = CarCatalog.Valid(car, CarModelChoice.BestiaV8);
            CarCatalog.Apply(playerCar, car);
            // El rival lleva otro coche distinto al del jugador.
            var rivalChoice = CarCatalog.Valid(rivalModel, CarModelChoice.Saeta);
            if (rivalChoice == car) rivalChoice = car == CarModelChoice.Saeta ? CarModelChoice.BestiaV8 : CarModelChoice.Saeta;
            CarCatalog.Apply(rivalCar, rivalChoice);
            int playerLaneUsed = Mathf.Clamp(Path.Layout.LaneCount > 2 ? playerLane + 1 : playerLane, 0, Path.Layout.LaneCount - 1);
            var playerCarObj = CreateCar("Coche jugador", trackRoot, playerLaneUsed, playerCar, playerInput);
            playerCarObj.gameObject.AddComponent<CarFeedback>().playerInput = playerInput;
            sessionObjects.Add(playerCarObj.gameObject);
            Race.AddRacer("Tú", playerCarObj, playerInput, true, playerLaneUsed);

            if (withAI)
            {
                // Un rival en cada carril libre (1 en pistas de 2 carriles, 3 en las de 4).
                int lanes = Path.Layout.LaneCount;
                int n = 0;
                for (int lane = 0; lane < lanes; lane++)
                {
                    if (lane == playerLaneUsed) continue;
                    var spec = n == 0 ? rivalCar : CloneSpec(rivalCar);
                    var choice = n % 2 == 0 ? rivalChoice : (rivalChoice == CarModelChoice.Saeta ? CarModelChoice.BestiaV8 : CarModelChoice.Saeta);
                    CarCatalog.Apply(spec, choice);
                    if (n > 0) CarCatalog.Livery(spec, choice, n);
                    var aiCar = CreateCar("Coche IA " + (n + 1), trackRoot, lane, spec, null);
                    float skill = Mathf.Clamp(aiSkill - 0.03f * n, 0.5f, 1.1f);
                    var ai = new AIRacerInput(aiCar, skill) { mistakeChance = aiMistakeChance, opponent = playerCarObj };
                    aiCar.Driver = ai;
                    aiCar.gameObject.AddComponent<CarFeedback>();
                    sessionObjects.Add(aiCar.gameObject);
                    string name = lanes > 2 ? $"{spec.displayName} {n + 1}" : spec.displayName;
                    Race.AddRacer(name, aiCar, ai, false, lane);
                    n++;
                }
            }

            // Choques entre coches.
            var collisions = Race.gameObject.AddComponent<CarCollisions>();
            foreach (var go in sessionObjects)
                if (go != null && go.TryGetComponent<SlotCar>(out var sc)) collisions.Add(sc);

            sessionObjects.Add(RaceHud.Build(Race, Rig, Area).gameObject);
            if (Board != null) Board.SetRace(Race);
            Race.StartRace();
        }

        /// <summary>Quita la carrera en curso (coches, marcador) y deja la pista vacía.</summary>
        public void EndSession()
        {
            foreach (var go in sessionObjects)
                if (go != null) Destroy(go);
            sessionObjects.Clear();
            Race = null;
            if (Board != null) Board.SetRace(null);
            Time.timeScale = 1f;
            Time.fixedDeltaTime = 1f / 72f;
        }

        void Update()
        {
            if (Menu == null || Menu.IsOpen) return;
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

        static CarSpec CloneSpec(CarSpec src) => JsonUtility.FromJson<CarSpec>(JsonUtility.ToJson(src));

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
