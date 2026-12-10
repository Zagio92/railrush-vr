using RailRush.Cars;
using RailRush.Input;
using RailRush.Modes;
using RailRush.Player;
using RailRush.Race;
using RailRush.Track;
using RailRush.UI;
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
        [Tooltip("Vacío = Circuito del Sur (inspirado en Jerez).")]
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

        [Header("Rival IA (experimental)")]
        public bool aiRival = false;
        [Range(0.5f, 1.1f)] public float aiSkill = 0.9f;
        public CarModelChoice rivalModel = CarModelChoice.GT;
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

        void Start()
        {
            Time.fixedDeltaTime = 1f / 72f;

            var layout = trackOverride != null ? trackOverride : TrackLibrary.CircuitoDelSur();
            Path = new TrackPath(layout);
            if (Path.ClosureError > 0.01f || Mathf.Abs(Path.ClosureHeadingDeg) > 0.5f)
                Debug.LogWarning($"[RailRush] El circuito '{layout.displayName}' no cierra bien: hueco {Path.ClosureError * 100f:0.0} cm, ángulo {Path.ClosureHeadingDeg:0.0}°.");

            // 1) Dónde se juega.
            if (mode == GameMode.RealidadMixta)
                Debug.LogWarning("[RailRush] La realidad mixta todavía no está implementada en este prototipo; se usa el modo inmersivo.");
            var bounds = Path.LocalBounds;
            var room = VirtualRoom.Build(new Vector2(bounds.size.x, bounds.size.z));
            Area = room;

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

            // 3) Carrera y coches.
            Race = new GameObject("Carrera").AddComponent<RaceController>();
            Race.TrackId = layout.trackId;
            Race.Setup(lights, laps);

            var playerInput = new PlayerRacerInput(throttleCurve);
            CarCatalog.Apply(playerCar, playerModel);
            CarCatalog.Apply(rivalCar, rivalModel);
            var playerCarObj = CreateCar("Coche jugador", trackRoot, playerLane, playerCar, playerInput);
            playerCarObj.gameObject.AddComponent<CarFeedback>().playerInput = playerInput;
            Race.AddRacer("Tú", playerCarObj, playerInput, true, playerLane);

            if (aiRival)
            {
                int aiLane = 1 - playerLane;
                var aiCar = CreateCar("Coche IA", trackRoot, aiLane, rivalCar, null);
                var ai = new AIRacerInput(aiCar, aiSkill);
                aiCar.Driver = ai;
                aiCar.gameObject.AddComponent<CarFeedback>();
                Race.AddRacer(rivalCar.displayName, aiCar, ai, false, aiLane);
            }

            // 4) Jugador en el lado de la mesa más cercano a la línea de meta.
            Rig = PlayerRig.Build(Area, NearestSpot(trackRoot.TransformPoint(Path.Evaluate(0f).position)));

            // 5) Marcador y salida.
            RaceHud.Build(Race, Rig, Area);
            Race.StartRace();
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
