using System.Collections.Generic;
using RailRush.Cars;
using RailRush.Input;
using RailRush.Track;
using RailRush.Util;
using UnityEngine;
using static RailRush.Util.Loc;

namespace RailRush.Race
{
    /// <summary>
    /// Gasolina y boxes de las carreras de resistencia (idea de Sergio, como en el Carrera Digital):
    /// - el depósito se gasta con el gatillo y, sobre todo, yendo rápido mucho rato (la gasolina sube con el cuadrado de
    ///   la velocidad): a ritmo normal da para un tercio de la carrera, así que hacen falta al menos dos paradas
    ///   (pedido de Sergio), y quien va siempre a tope para más;
    /// - sin gasolina, el coche solo avanza a ritmo de reserva (35 % del gatillo) hasta llegar a boxes;
    /// - para repostar, se entra en boxes (cambio de carril pulsado antes de la pieza de entrada a boxes), se para el
    ///   coche en el carril de boxes con el gatillo suelto (se llena en unos cinco segundos) y se sale cuando se quiera;
    /// - la IA para cuando no le llega para otra vuelta y media, y solo pone lo que necesita para acabar.
    /// En los circuitos sin piezas de boxes (pruebas, pistas propias) se reposta parando en una zona amarilla de la recta.
    /// </summary>
    public class FuelSystem : MonoBehaviour
    {
        /// <summary>Tramos por carrera a ritmo normal: un depósito da para 1/3,2 de la carrera (2 paradas, 3 si se va a tope).</summary>
        public const float StintsPerRace = 3.2f;
        /// <summary>Gasto "a ritmo normal" (75 % de gatillo a un 60 % de la punta): con él, el depósito dura Tank segundos.</summary>
        public const float TypicalRate = 0.75f * (0.35f + 0.65f * 0.36f);
        /// <summary>Segundos que dura un depósito a ritmo normal en esta carrera.</summary>
        public float Tank { get; private set; } = 90f;

        /// <summary>Depósito para una carrera de esa duración (segundos a ritmo normal).</summary>
        public static float TankFor(float raceSeconds) => Mathf.Max(45f, raceSeconds / StintsPerRace);
        /// <summary>Gatillo máximo sin gasolina.</summary>
        public const float ReservePower = 0.35f;
        /// <summary>Segundos para llenar el depósito vacío.</summary>
        public const float FillSeconds = 5f;
        /// <summary>Por debajo de esto se avisa al jugador.</summary>
        public const float LowFuel = 0.2f;
        /// <summary>Velocidad (m/s) por debajo de la cual el coche cuenta como parado en boxes.</summary>
        public const float StoppedSpeed = 0.04f;

        RaceController race;
        TrackPath path;
        /// <summary>Zona de boxes: desde PitStart, PitLength metros (puntos de la vuelta).</summary>
        public float PitStart { get; private set; }
        public float PitLength { get; private set; }
        readonly HashSet<Racer> warned = new HashSet<Racer>();
        readonly HashSet<Racer> emptyWarned = new HashSet<Racer>();
        GameObject markings;

        public static FuelSystem Attach(RaceController race, TrackPath path, Transform trackRoot, Vector2? pitsDecor)
        {
            var fs = race.gameObject.AddComponent<FuelSystem>();
            fs.race = race;
            fs.path = path;
            fs.Tank = TankFor(race.RaceDuration > 0f ? race.RaceDuration : 300f);
            if (path.HasPitLane)
            {
                // Carril de boxes: se para en cualquier punto de él; la IA, en el centro.
                fs.markings = BuildPitBox(path, trackRoot);
                foreach (var r in race.Racers)
                {
                    if (r.Car != null) r.Car.PitLaneOpen = true;
                    if (r.Input is AIRacerInput ai) ai.PitStopS = path.PitStopS;
                }
                return fs;
            }
            FindPitZone(path, pitsDecor, out float start, out float len);
            fs.PitStart = start;
            fs.PitLength = len;
            fs.markings = BuildMarkings(path, trackRoot, start, len);
            foreach (var r in race.Racers)
                if (r.Input is AIRacerInput ai) ai.PitStopS = path.Wrap(start + len * 0.6f);
            return fs;
        }

        void OnDestroy()
        {
            if (markings != null) Destroy(markings);
            if (race == null) return;
            foreach (var r in race.Racers)
            {
                if (r.Car != null) { r.Car.PowerLimit = 1f; r.Car.PitLaneOpen = false; }
                if (r.Input is AIRacerInput ai) ai.PitRequested = false;
            }
        }

        /// <summary>¿Está el punto s de la vuelta dentro de la zona de boxes?</summary>
        public bool InPitZone(TrackPath path, float s) => path.Wrap(s - PitStart) <= PitLength;

        /// <summary>
        /// Gasolina (fracción del depósito) que se gasta en dt segundos con ese gatillo y esa velocidad (fracción de la punta):
        /// algo por acelerar y mucho más por ir rápido. A fondo y a la punta gasta 2,3 veces el ritmo normal.
        /// </summary>
        public static float Consumption(float throttle, float speedRatio, float dt, float tank)
        {
            float v = Mathf.Clamp(speedRatio, 0f, 1.3f);
            return Mathf.Clamp01(throttle) * (0.35f + 0.65f * v * v) / TypicalRate * dt / Mathf.Max(1f, tank);
        }

        void Update()
        {
            if (race == null) return;
            bool racing = race.Phase == RacePhase.Racing;
            float dt = Time.deltaTime;
            foreach (var r in race.Racers)
            {
                var car = r.Car;
                if (car == null) continue;
                if (!racing || r.Finished)
                {
                    r.Refuelling = false;
                    if (race.Phase == RacePhase.Countdown) { car.PowerLimit = 1f; warned.Remove(r); emptyWarned.Remove(r); }
                    continue;
                }

                // Gasto: lo que pide el motor de verdad (con PowerLimit aplicado).
                if (car.State == CarState.OnTrack)
                    r.Fuel = Mathf.Max(0f, r.Fuel - Consumption(car.Throttle, car.Speed / Mathf.Max(0.1f, car.Spec.maxSpeed), dt, Tank));

                // Repostaje: parado en la zona de boxes, sin gatillo.
                bool inBox = path.HasPitLane
                    ? car.InPitLane && !car.IsChangingLane && path.Pieces[path.PieceIndexAt(car.S)].piece.type == PieceType.PitLane
                    : InPitZone(car.Path, car.S);
                bool stopped = car.State == CarState.OnTrack && !car.Airborne && car.Speed < StoppedSpeed
                               && (r.Input == null || r.Input.Throttle < 0.05f) && inBox;
                bool wasRefuelling = r.Refuelling;
                r.Refuelling = stopped && r.Fuel < 0.999f && (!(r.Input is AIRacerInput a0) || a0.PitRequested || r.IsPlayer);
                if (r.Refuelling)
                {
                    if (!wasRefuelling)
                    {
                        r.PitStops++;
                        if (r.IsPlayer) race.Announce(T("Repostando…"), 1.2f);
                    }
                    r.Fuel = Mathf.Min(1f, r.Fuel + dt / FillSeconds);
                    r.NoteRefuel();
                    warned.Remove(r);
                    emptyWarned.Remove(r);
                }
                else if (wasRefuelling && r.IsPlayer)
                {
                    race.Announce(F("Depósito al {0:0} %", r.Fuel * 100f), 1.5f);
                }

                car.PowerLimit = r.Fuel > 0f ? 1f : ReservePower;

                if (r.IsPlayer)
                {
                    if (r.Fuel <= 0f && emptyWarned.Add(r)) race.Announce(T("¡Sin gasolina! Llega como puedas a boxes"), 2.5f);
                    else if (r.Fuel < LowFuel && r.Fuel > 0f && warned.Add(r))
                        race.Announce(path.HasPitLane ? T("Poca gasolina: cambio de carril antes de la entrada a boxes") : T("Poca gasolina: para en boxes"), 2.5f);
                }
                else if (r.Input is AIRacerInput ai)
                {
                    ai.PitRequested = AIWantsPit(r, ai.PitRequested);
                }
            }
        }

        /// <summary>
        /// La IA pide boxes si no le llega para vuelta y media más (y aún queda carrera), y sale cuando lleva lo que
        /// necesita para terminar con un poco de margen (o el depósito lleno).
        /// </summary>
        bool AIWantsPit(Racer r, bool already)
        {
            float lapFuel = r.LastLapFuel > 0f ? r.LastLapFuel
                : (r.LastLapTime > 0f ? r.LastLapTime : 15f) / Tank;
            float lapTime = r.LastLapTime > 0f ? r.LastLapTime : 15f;
            float lapsLeft = race.TimeUp ? 1f : race.TimeLeft / lapTime + 1f;
            float needed = Mathf.Min(1f, lapsLeft * lapFuel * 1.1f + 0.03f);
            if (already) return r.Fuel < needed;
            // Al final de la carrera no merece la pena parar si llega (aunque sea justo).
            if (r.Fuel >= needed) return false;
            return r.Fuel < lapFuel * 1.5f;
        }

        /// <summary>
        /// Zona de boxes: delante del edificio de boxes del decorado si lo hay (hasta 0,5 m de largo) y, si no, en la
        /// recta de meta justo después de la línea. Siempre dentro de la recta (los coches paran sin curvas).
        /// </summary>
        public static void FindPitZone(TrackPath path, Vector2? pitsDecor, out float start, out float length)
        {
            length = 0.45f;
            if (pitsDecor.HasValue)
            {
                length = Mathf.Clamp(pitsDecor.Value.y, 0.3f, 0.5f);
                start = path.Wrap(pitsDecor.Value.x - length * 0.5f);
                if (IsStraight(path, start, length)) return;
            }
            // Primer tramo recto de "length" metros desde la meta (dejando 15 cm tras la línea).
            for (float s = 0.15f; s < path.Length; s += 0.05f)
            {
                if (!IsStraight(path, s, length)) continue;
                start = path.Wrap(s);
                return;
            }
            start = 0.15f;
        }

        static bool IsStraight(TrackPath path, float start, float length)
        {
            for (float d = 0f; d <= length; d += 0.03f)
            {
                var smp = path.Evaluate(start + d);
                if (Mathf.Abs(smp.curvature) > 0.15f || Mathf.Abs(smp.forward.y) > 0.05f) return false;
                var type = path.Pieces[smp.pieceIndex].piece.type;
                if (type == PieceType.Loop || type == PieceType.Jump || type == PieceType.LaneChange) return false;
            }
            return true;
        }

        /// <summary>Marcas amarillas en la pista: líneas de entrada y salida de boxes y un rectángulo por carril.</summary>
        static GameObject BuildMarkings(TrackPath path, Transform trackRoot, float start, float length)
        {
            var root = new GameObject("Zona de boxes");
            root.transform.SetParent(trackRoot, false);
            var yellow = MaterialLibrary.Unlit(new Color(1f, 0.78f, 0.1f));
            var layout = path.Layout;
            const float line = 0.006f, lift = 0.0006f;
            foreach (float d in new[] { 0f, length })
            {
                var smp = path.Evaluate(start + d);
                float w = path.HalfWidth(smp) * 2f;
                Stripe(root.transform, yellow, smp.position + smp.up * lift, smp.forward, smp.up, new Vector3(w, 0.0008f, line), "Linea boxes");
            }
            // Bordes de cada carril a lo largo de la zona (sin tapar la ranura).
            for (int lane = 0; lane < layout.LaneCount; lane++)
            {
                // La zona es recta: una raya larga a cada lado del carril.
                var smp = path.Evaluate(start + length * 0.5f);
                foreach (float side in new[] { -1f, 1f })
                {
                    float x = path.LaneLateral(smp, layout.LaneOffset(lane)) + side * layout.trackWidth / layout.LaneCount * 0.36f;
                    Stripe(root.transform, yellow, smp.position + smp.right * x + smp.up * lift, smp.forward, smp.up, new Vector3(0.003f, 0.0008f, length), "Borde boxes");
                }
            }
            return root;
        }

        /// <summary>Plaza de repostaje en el carril de boxes: rectángulo amarillo alrededor del punto de parada.</summary>
        static GameObject BuildPitBox(TrackPath path, Transform trackRoot)
        {
            var root = new GameObject("Plaza de boxes");
            root.transform.SetParent(trackRoot, false);
            var yellow = MaterialLibrary.Unlit(new Color(1f, 0.78f, 0.1f));
            const float lift = 0.0008f, line = 0.004f;
            float half = Mathf.Min(0.12f, path.PitLaneLength * 0.3f);
            float w = path.PitRoadWidth * 0.8f;
            foreach (float d in new[] { -half, half })
            {
                var smp = path.Evaluate(path.PitStopS + d);
                var c = smp.position + smp.right * path.PitLaneOffset + smp.up * lift;
                Stripe(root.transform, yellow, c, smp.forward, smp.up, new Vector3(w, 0.0008f, line), "Linea plaza");
            }
            var mid = path.Evaluate(path.PitStopS);
            foreach (float side in new[] { -1f, 1f })
            {
                var c = mid.position + mid.right * (path.PitLaneOffset + side * w * 0.5f) + mid.up * lift;
                Stripe(root.transform, yellow, c, mid.forward, mid.up, new Vector3(line, 0.0008f, half * 2f), "Borde plaza");
            }
            return root;
        }

        static void Stripe(Transform parent, Material mat, Vector3 pos, Vector3 fwd, Vector3 up, Vector3 size, string name)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.LookRotation(fwd, up);
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }
    }
}
