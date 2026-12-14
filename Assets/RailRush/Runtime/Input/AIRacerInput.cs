using System.Collections.Generic;
using RailRush.Cars;
using RailRush.Track;
using UnityEngine;

namespace RailRush.Input
{
    /// <summary>
    /// Piloto de IA: mira la pista por delante, calcula la velocidad máxima de cada curva con la
    /// misma física que el coche y suelta el gatillo a tiempo para frenar.
    ///
    /// No es perfecta a propósito:
    /// - "skill" (0..1) decide cuánto se acerca al límite en general;
    /// - en cada curva hay una probabilidad "mistakeChance" de equivocarse y entrar pasada: unas veces
    ///   solo derrapa y pierde tiempo, otras se sale de la pista;
    /// - "inconsistency" añade pequeñas variaciones de ritmo y algún frenazo tardío.
    ///
    /// En las piezas de cambio de carril decide si cruzar: para adelantar a un coche que lleva delante,
    /// para coger el carril interior de la siguiente curva o, a veces, por variar. No cruza si el otro
    /// coche le va a cerrar el hueco.
    ///
    /// Con varios coches por carril (parrilla de 5 en 2 carriles) mira el tráfico: frena detrás del coche que lleva
    /// delante en su carril en vez de embestirlo. En resistencia, para en boxes cuando se lo pide la gasolina.
    /// </summary>
    public class AIRacerInput : IRacerInput
    {
        public float skill = 0.9f;
        public float inconsistency = 0.05f;
        public float mistakeChance = 0.07f;
        public float lookAhead = 1.2f;
        /// <summary>Variación de ritmo entre vueltas (±): cada vuelta sale una "forma" distinta.</summary>
        public float lapForm = 0.01f;
        public float overtakeChance = 0.8f;
        public float blockChance = 0f;
        public float crossingGap = 0.35f;
        public AIProfile Profile { get; private set; } = AIProfile.Prudente;
        /// <summary>Los demás coches de la carrera (para no embestirlos, adelantar y no cerrarse en los cruces).</summary>
        public readonly List<SlotCar> others = new List<SlotCar>();
        /// <summary>Atajo para carreras de dos: añade un rival a "others".</summary>
        public SlotCar opponent
        {
            set { if (value != null && !others.Contains(value)) others.Add(value); }
        }
        /// <summary>Hueco (m, de parachoques a parachoques) que deja con el coche de delante en su carril.</summary>
        public float followGap = 0.05f;

        /// <summary>Resistencia: quiere parar en boxes (lo decide FuelSystem según la gasolina).</summary>
        public bool PitRequested;
        /// <summary>Punto de la vuelta (m) donde se para a repostar.</summary>
        public float PitStopS;
        /// <summary>Velocidad (m/s) a la que entra en el carril de boxes.</summary>
        public float PitEntrySpeed = 1.3f;

        public float Throttle { get; private set; }
        public bool LaneChangePressed { get; private set; }
        public bool ResetPressed => false;

        readonly SlotCar car;
        float noise;
        float noiseTimer;
        // Margen elegido para cada curva por delante (se decide una vez por pasada).
        readonly Dictionary<int, float> cornerMargin = new Dictionary<int, float>();
        int lastPiece = -1;
        int decidedCrossing = -1;

        public AIRacerInput(SlotCar car, float skill = 0.9f)
        {
            this.car = car;
            this.skill = skill;
        }

        /// <summary>Aplica un perfil (prudente, agresiva, inconsistente) con una dificultad.</summary>
        public void Apply(AIProfile profile, AIDifficulty difficulty)
        {
            var t = AIProfiles.Tuning(profile, difficulty);
            Profile = profile;
            skill = t.skill;
            mistakeChance = t.mistakeChance;
            inconsistency = t.inconsistency;
            lapForm = t.lapForm;
            overtakeChance = t.overtakeChance;
            blockChance = t.blockChance;
            crossingGap = t.crossingGap;
        }

        float form;
        int formLap = -1;

        public void Tick(float dt)
        {
            LaneChangePressed = false;
            if (car == null || car.Path == null) return;
            var path = car.Path;
            var spec = car.Spec;

            // Al dejar atrás una pieza, se olvida su decisión: en la siguiente vuelta se vuelve a decidir.
            int piece = path.PieceIndexAt(car.S);
            if (piece != lastPiece)
            {
                // Al salir de una curva (o de una recta) se olvida su decisión.
                if (lastPiece >= 0 && CornerOf(piece) != CornerOf(lastPiece)) cornerMargin.Remove(CornerOf(lastPiece));
                if (lastPiece == decidedCrossing) decidedCrossing = -1;
                lastPiece = piece;
            }

            // Forma de esta vuelta (los inconsistentes alternan vueltas buenas y malas).
            int lap = Mathf.FloorToInt(car.TotalDistance / path.Length);
            if (lap != formLap)
            {
                formLap = lap;
                form = Random.Range(-lapForm, lapForm * 0.5f);
                cornerMargin.Clear();
            }

            noiseTimer -= dt;
            if (noiseTimer <= 0f)
            {
                noiseTimer = Random.Range(0.4f, 1.2f);
                noise = Random.Range(-inconsistency, inconsistency);
            }

            // Velocidad que podemos llevar ahora para llegar a cada punto por debajo de su límite.
            float allowed = spec.maxSpeed;
            float brake = spec.BrakeRateEff;
            // Un rizo hay que atacarlo a fondo: se mira solo hasta su entrada y dentro se va con todo.
            bool inLoop = path.Pieces[piece].piece.type == PieceType.Loop;
            bool loopAhead = false;
            for (float d = 0f; d <= lookAhead && !inLoop; d += 0.05f)
            {
                var smp = path.Evaluate(car.S + d);
                if (path.Pieces[smp.pieceIndex].piece.type == PieceType.Loop) { loopAhead = true; break; }
                float k = path.LaneK(smp, car.LaneOffset);
                float vLimit = SlotCarPhysics.CornerSpeedLimit(k, spec, smp.bankDeg,
                    Tires.PieceGrip(path.Pieces[smp.pieceIndex].piece, spec));
                if (float.IsInfinity(vLimit)) continue;
                float vCorner = vLimit * MarginFor(smp.pieceIndex);
                // Con el freno motor la velocidad cae de forma aproximadamente exponencial: v' = -brake·v.
                allowed = Mathf.Min(allowed, vCorner + brake * d);
            }

            allowed = Mathf.Min(allowed, TrafficLimit(path, brake));
            if (PitRequested)
            {
                if (path.HasPitLane && !car.InPitLane)
                {
                    // Hacia la entrada a boxes: llegar a ella a velocidad de calle de boxes.
                    float d = path.DistanceToPitEntry(car.S);
                    if (d >= 0f && d < 2.5f) allowed = Mathf.Min(allowed, PitEntrySpeed + brake * d);
                }
                else
                {
                    // Frenar para quedarse parado en el punto de repostaje (y no salir hasta tener gasolina).
                    float toPit = path.Wrap(PitStopS - car.S);
                    if (toPit > path.Length * 0.5f) toPit = 0f; // se ha pasado un poco: para ya
                    if (toPit < 3f) allowed = Mathf.Min(allowed, brake * Mathf.Max(0f, toPit - 0.02f));
                }
            }

            float throttle = allowed / spec.maxSpeed;
            if (car.Speed > allowed) throttle = 0f;
            if (inLoop || (loopAhead && car.Speed <= allowed)) throttle = 1f;
            throttle = JumpThrottle(path, spec, throttle);
            Throttle = Mathf.Clamp01(throttle);

            DecideLaneChange(path);
        }

        /// <summary>
        /// Velocidad máxima para no embestir al coche que va delante en el mismo carril (o que se le está metiendo en
        /// él con un cambio de carril): la suya más lo que se puede frenar en el hueco que queda.
        /// </summary>
        float TrafficLimit(TrackPath path, float brake)
        {
            float limit = float.MaxValue;
            float myLen = car.Spec.Size.z;
            foreach (var o in others)
            {
                if (o == null || o == car || o.State != CarState.OnTrack) continue;
                float ds = path.Wrap(o.S - car.S);
                if (ds > 1.5f) continue;
                bool inMyLane = Mathf.Abs(o.LaneOffset - car.LaneOffset) < 0.01f
                                || (o.IsChangingLane && Mathf.Abs(path.Layout.LaneOffset(o.Lane) - car.LaneOffset) < 0.01f);
                if (!inMyLane) continue;
                // El origen del coche es la guía (en el morro): el hueco es la distancia menos el largo del de delante.
                float gap = ds - Mathf.Max(o.Spec.Size.z, myLen) * 0.9f - followGap;
                limit = Mathf.Min(limit, o.Speed + brake * Mathf.Max(0f, gap));
            }
            return limit;
        }

        /// <summary>
        /// Saltos del creador de pistas: llegar al labio con la velocidad ideal (ni corto ni largo). Si hay un turbo delante del
        /// salto y ya va rápido, suelta el gatillo para que no lo empuje de más.
        /// </summary>
        float JumpThrottle(TrackPath path, CarSpec spec, float throttle)
        {
            if (car.Airborne) return 0f;
            for (int i = 0; i < path.Pieces.Count; i++)
            {
                var span = path.Pieces[i];
                if (span.piece.type != PieceType.Jump) continue;
                float lip = span.start + span.Length * TrackPath.JumpGapStart;
                float ahead = path.Wrap(lip - car.S);
                if (ahead > 1.2f) continue;
                if (!JumpPhysics.Window(path, i, out _, out float ideal, out _)) continue;
                // Lo que pide la curva más cercana manda si es más lento (no estrellarse antes de llegar).
                float want = Mathf.Min(ideal * 1.03f, throttle * spec.maxSpeed + 0.05f);
                bool onTurbo = path.Pieces[path.PieceIndexAt(car.S)].piece.boost;
                if (onTurbo && car.Speed >= want * 0.97f) return 0f;
                if (car.Speed > want) return 0f;
                return Mathf.Clamp01(want / spec.maxSpeed + 0.08f);
            }
            return throttle;
        }

        /// <summary>Margen sobre el límite de una curva: normalmente por debajo, a veces (error) por encima.</summary>
        float MarginFor(int pieceIndex)
        {
            // Una curva hecha de varias piezas seguidas cuenta como una sola decisión.
            pieceIndex = CornerOf(pieceIndex);
            if (cornerMargin.TryGetValue(pieceIndex, out float m)) return m + (m > 1f ? 0f : noise);
            // Un error por curva como mucho: la mitad de las veces solo derrapa (hasta +5 % de velocidad,
            // ~+10 % de agarre) y la otra mitad se pasa lo bastante para salirse.
            if (Random.value < mistakeChance)
                m = Random.value < 0.5f ? Random.Range(1.0f, 1.05f) : Random.Range(1.08f, 1.16f);
            else
                m = Mathf.Min(skill + form, 1f);
            cornerMargin[pieceIndex] = m;
            return m + (m > 1f ? 0f : noise);
        }

        int[] cornerOf;

        /// <summary>Primera pieza de la curva (piezas curvas seguidas hacia el mismo lado) a la que pertenece la pieza.</summary>
        int CornerOf(int pieceIndex)
        {
            var pieces = car.Path.Pieces;
            if (cornerOf == null || cornerOf.Length != pieces.Count)
            {
                cornerOf = new int[pieces.Count];
                for (int i = 0; i < pieces.Count; i++)
                {
                    var p = pieces[i].piece;
                    cornerOf[i] = i;
                    if (i > 0 && p.IsCurve && pieces[i - 1].piece.IsCurve
                        && Mathf.Sign(p.angleDeg) == Mathf.Sign(pieces[i - 1].piece.angleDeg))
                        cornerOf[i] = cornerOf[i - 1];
                }
            }
            return cornerOf[Mathf.Clamp(pieceIndex, 0, cornerOf.Length - 1)];
        }

        void DecideLaneChange(TrackPath path)
        {
            if (car.State != CarState.OnTrack || car.IsChangingLane) return;
            // La siguiente pieza que usa el cambio de carril (cambio de carril o, con boxes abiertos, entrada a boxes):
            // solo la más cercana, para no deshacer lo decidido para un cambio de carril con la entrada que viene detrás.
            int next = -1;
            float nextAhead = float.MaxValue;
            for (int i = 0; i < path.Pieces.Count; i++)
            {
                var span = path.Pieces[i];
                bool pitEntry = span.piece.type == PieceType.PitEntry && car.PitLaneOpen && !car.InPitLane;
                if (span.piece.type != PieceType.LaneChange && !pitEntry) continue;
                float ahead = span.start - car.S;
                if (ahead < 0f) ahead += path.Length;
                if (ahead < 0.05f) continue;
                if (ahead < nextAhead) { nextAhead = ahead; next = i; }
            }
            if (next < 0 || next == decidedCrossing || nextAhead > 0.8f) return;

            var chosen = path.Pieces[next];
            decidedCrossing = next;
            // Entrada a boxes: el cambio de carril pulsado lleva dentro (solo si quiere repostar).
            bool want = chosen.piece.type == PieceType.PitEntry ? PitRequested : WantsToCross(path, chosen);
            if (want != car.LaneChangeArmed) LaneChangePressed = true;
        }

        bool WantsToCross(TrackPath path, TrackPath.PieceSpan crossing)
        {
            float otherLane = path.Layout.LaneOffset(path.Layout.CrossLane(car.Lane));
            bool overtake = false, block = false;
            foreach (var o in others)
            {
                if (o == null || o == car || o.State != CarState.OnTrack) continue;
                float ds = o.S - car.S;
                if (ds > path.Length * 0.5f) ds -= path.Length;
                if (ds < -path.Length * 0.5f) ds += path.Length;
                bool sameLane = Mathf.Abs(o.LaneOffset - car.LaneOffset) < 0.01f;
                bool inTarget = Mathf.Abs(o.LaneOffset - otherLane) < 0.01f;
                // No cruzar si hay alguien justo al lado en el carril de destino: chocaríamos en el cruce.
                if (inTarget && Mathf.Abs(ds) < crossingGap) return false;
                // Adelantar: lleva a alguien delante y cerca en el mismo carril (o parado en boxes).
                if (sameLane && ds > 0f && ds < 1.0f) overtake = true;
                // Cerrar la puerta: el otro viene pegado por detrás en el otro carril; cruzar a su carril
                // le obliga a frenar detrás o a cambiar él.
                if (inTarget && ds < 0f && ds > -0.9f) block = true;
            }
            // En resistencia, con boxes pedido, no se cambia por capricho: se sigue en el carril.
            if (overtake) return Random.value < overtakeChance;
            if (block) return Random.value < blockChance;
            if (PitRequested) return false;
            // Carril interior de la siguiente curva (más corto).
            for (float d = crossing.Length; d < crossing.Length + 2.5f; d += 0.1f)
            {
                var smp = path.Evaluate(crossing.start + d);
                if (Mathf.Abs(smp.curvature) < 0.5f) continue;
                // Curvatura + = izquierda; el carril de la izquierda tiene desplazamiento negativo.
                bool otherIsInner = smp.curvature > 0f ? otherLane < car.LaneOffset : otherLane > car.LaneOffset;
                return Random.value < (otherIsInner ? 0.45f : 0.12f);
            }
            return Random.value < 0.2f;
        }
    }
}
