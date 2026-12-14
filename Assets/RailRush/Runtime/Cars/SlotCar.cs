using System;
using RailRush.Input;
using RailRush.Track;
using UnityEngine;

namespace RailRush.Cars
{
    public enum CarState
    {
        OnTrack,     // en la ranura (incluye el derrape recuperable)
        Off,         // fuera de pista, con física de cuerpo rígido
        Recovering,  // el comisario lo devuelve a la pista
    }

    /// <summary>
    /// Un coche de ranura. Avanza por su carril según el gatillo de su piloto (<see cref="IRacerInput"/>),
    /// derrapa si se pasa del límite de agarre y se sale de la pista si se pasa demasiado.
    /// Toda la posición vive en el espacio local de la pista, así que funciona igual
    /// sobre la mesa virtual que sobre una mesa real en realidad mixta.
    /// </summary>
    public class SlotCar : MonoBehaviour
    {
        [Tooltip("Segundos fuera de pista antes de la recolocación automática.")]
        public float autoResetDelay = 1.5f;
        [Tooltip("Duración de la animación de recolocación.")]
        public float recoverDuration = 0.6f;

        public CarSpec Spec { get; private set; }
        public IRacerInput Driver { get; set; }
        public TrackPath Path { get; private set; }
        public CarState State { get; private set; }

        /// <summary>Distancia por la línea central dentro de la vuelta [0, Length).</summary>
        public float S { get; private set; }
        /// <summary>Distancia total recorrida desde la salida (sirve para vueltas y posiciones).</summary>
        public float TotalDistance { get; private set; }
        public float Speed { get; private set; }
        public float Throttle { get; private set; }
        public float GripRatio { get; private set; }
        public float SlipAngle { get; private set; }
        /// <summary>Aceleración longitudinal filtrada (m/s², + = acelera).</summary>
        public float LongitudinalAccel { get; private set; }
        /// <summary>Aceleración lateral filtrada (m/s², + = hacia la izquierda, curva a izquierdas).</summary>
        public float LateralAccel { get; private set; }

        // Dinámica de la carrocería pivotando sobre la guía.
        // Velocidad de giro de la carrocería en el plano de la pista (rad/s, + = izquierda).
        float yawRate;
        public int Lane { get; private set; }
        public float LaneOffset { get; private set; }
        public bool LaneChangeArmed { get; private set; }
        public bool IsSliding => State == CarState.OnTrack && GripRatio > 1f;
        /// <summary>Mientras está congelado (semáforo), el gatillo no mueve el coche.</summary>
        public bool Frozen { get; set; } = true;
        /// <summary>Si es falso el piloto no controla el coche (p. ej. tras la bandera a cuadros): rueda hasta pararse.</summary>
        public bool InputEnabled { get; set; } = true;

        public event Action<SlotCar> Deslotted;
        public event Action<SlotCar> Recovered;
        public event Action<SlotCar> LaneChanged;
        /// <summary>Golpe con otro coche (intensidad aproximada en m/s).</summary>
        public event Action<SlotCar, float> Bumped;

        /// <summary>Está cruzando de un carril a otro en una pieza de cambio.</summary>
        public bool IsChangingLane => changingLane;
        /// <summary>Va por el carril de boxes (desde que empieza a entrar hasta que termina de salir).</summary>
        public bool InPitLane { get; private set; }
        /// <summary>Boxes abiertos (carreras con gasolina): con el cambio de carril pulsado, la entrada a boxes lleva dentro.</summary>
        [System.NonSerialized] public bool PitLaneOpen;
        /// <summary>El cambio de carril en curso es la entrada o la salida de boxes (no avisa de "cambio de carril").</summary>
        bool pitMove;

        BoxCollider trackCollider;

        Transform trackRoot;
        CarVisual visual;
        Rigidbody body;
        BoxCollider bodyCollider;
        float offTimer;
        float recoverS;
        float recoverT;
        Vector3 recoverFromPos, recoverToPos;
        Quaternion recoverFromRot, recoverToRot;

        // Cambio de carril en curso.
        bool changingLane;
        TrackPath.PieceSpan laneChangeSpan;
        float laneFrom, laneTo;
        int laneTarget;
        int lastPieceIndex = -1;

        public void Init(TrackPath path, Transform trackRoot, int lane, float startS, CarSpec spec, IRacerInput driver)
        {
            Path = path;
            this.trackRoot = trackRoot;
            Spec = spec;
            Driver = driver;
            Lane = lane;
            LaneOffset = path.Layout.LaneOffset(lane);
            InPitLane = false;
            S = path.Wrap(startS);
            TotalDistance = 0f;
            transform.SetParent(trackRoot, false);
            visual = CarVisual.Build(transform, spec);
            // Colisionador mientras va en la pista: los coches que salen volando rebotan contra él.
            var colGo = new GameObject("ColisionPista");
            colGo.transform.SetParent(transform, false);
            trackCollider = colGo.AddComponent<BoxCollider>();
            trackCollider.size = spec.Size;
            trackCollider.center = new Vector3(0f, spec.Size.y * 0.5f, -spec.Size.z * 0.4f);
            ApplyPose(0f);
        }

        /// <summary>Golpe de otro coche en la pista: fija la velocidad tras el choque.</summary>
        public void Bump(float newSpeed, float intensity, float coastSeconds = 0f)
        {
            if (State != CarState.OnTrack) return;
            Speed = Mathf.Max(0f, newSpeed);
            coastTimer = Mathf.Max(coastTimer, coastSeconds);
            Bumped?.Invoke(this, intensity);
        }

        float coastTimer;

        /// <summary>Saca el coche de la ranura por un golpe (lateralSign: hacia qué lado sale, + = derecha).</summary>
        public void KnockOff(float lateralSign, float intensity, float launchSpeed = 0.6f)
        {
            if (State != CarState.OnTrack) return;
            Bumped?.Invoke(this, intensity);
            var smp = Path.Evaluate(S);
            Speed = Mathf.Max(Speed, launchSpeed);
            // Deslot empuja hacia la derecha cuando la curvatura es positiva.
            Deslot(smp, lateralSign >= 0f ? 1f : -1f);
        }

        /// <summary>Vuelve a la parrilla para una nueva carrera.</summary>
        public void ResetTo(float startS, int lane)
        {
            DestroyBody();
            transform.SetParent(trackRoot, true);
            State = CarState.OnTrack;
            carried = false;
            handHeld = false;
            Airborne = false;
            Speed = 0f;
            SlipAngle = 0f;
            GripRatio = 0f;
            yawRate = 0f;
            coastTimer = 0f;
            LongitudinalAccel = 0f;
            LateralAccel = 0f;
            Lane = lane;
            LaneOffset = Path.Layout.LaneOffset(lane);
            InPitLane = false;
            changingLane = false;
            LaneChangeArmed = false;
            S = Path.Wrap(startS);
            TotalDistance = 0f;
            lastPieceIndex = -1;
            Frozen = true;
            InputEnabled = true;
            ApplyPose(0f);
        }

        void Update()
        {
            if (Path == null) return;
            float dt = Time.deltaTime;
            switch (State)
            {
                case CarState.OnTrack:
                {
                    // Polvo del rally bajo las ruedas: cambia el agarre y frena (ver SurfacePowder).
                    float grip = Spec.tireGrip;
                    // Los tacos apartan el polvo y lo notan menos; la goma blanda, más.
                    float powder = 1f - (1f - SurfaceGripScale) * Tires.PowderSensitivity(Spec.tires);
                    float slick = Tires.PieceGrip(Path.Pieces[Path.Evaluate(S).pieceIndex].piece, Spec);
                    Spec.tireGrip = grip * Mathf.Max(0.1f, powder) * slick;
                    try { UpdateOnTrack(dt); }
                    finally { Spec.tireGrip = grip; }
                    if (!Frozen && SurfaceDrag > 0f) Speed = Mathf.Max(0f, Speed - SurfaceDrag * Speed * dt);
                    break;
                }
                case CarState.Off: UpdateOff(dt); break;
                case CarState.Recovering: UpdateRecovering(dt); break;
            }
            visual?.Animate(this, dt);
        }

        /// <summary>Gatillo máximo que llega al motor (1 = normal). Sin gasolina, el coche solo avanza a ritmo de reserva.</summary>
        [System.NonSerialized] public float PowerLimit = 1f;
        /// <summary>Multiplica el agarre de los neumáticos según el polvo que pisan (1 = pista limpia).</summary>
        [System.NonSerialized] public float SurfaceGripScale = 1f;
        /// <summary>Frenado extra por arrastrar polvo (1/s, proporcional a la velocidad).</summary>
        [System.NonSerialized] public float SurfaceDrag;
        /// <summary>Ruedas del modelo (centros), para los surcos del rally.</summary>
        public System.Collections.Generic.IReadOnlyList<Transform> Wheels => visual != null ? visual.Wheels : null;

        /// <summary>Carga normal contra la pista (m/s²). Por debajo de 0 el coche se cae (p. ej. arriba de un rizo).</summary>
        public float NormalLoad { get; private set; }
        /// <summary>La última salida fue por caerse de la pista (rizo), no por pasarse en una curva.</summary>
        public bool FellFromTrack { get; private set; }

        void UpdateOnTrack(float dt)
        {
            bool control = !Frozen && InputEnabled && Driver != null;
            Throttle = control ? Mathf.Min(Driver.Throttle, PowerLimit) : 0f;

            // En el aire (salto): sigue su parábola; el gatillo no hace nada hasta que aterrice.
            if (Airborne) { UpdateAirborne(dt); return; }
            // Dejado (o recolocado) justo encima del hueco de un salto: se cae.
            if (!Frozen && Path.InJumpGap(S)) { Deslot(Path.Evaluate(S), 0f, true); return; }

            if (control && Driver.LaneChangePressed)
                LaneChangeArmed = !LaneChangeArmed;

            var smp = Path.Evaluate(S);
            HandleLaneChange(smp);

            float k = Path.LaneK(smp, LaneOffset);

            float prevSpeed = Speed;
            if (coastTimer > 0f)
            {
                // Tras un empujón el coche rueda suelto un momento (el motor no lo frena en seco).
                coastTimer -= dt;
                Speed = Mathf.Max(0f, Speed - 1.2f * dt);
            }
            else
                Speed = Mathf.Max(0f, Speed + SlotCarPhysics.LongitudinalAccel(Speed, Throttle, Spec) * dt);
            // Turbo: con gatillo, empuja por encima de la velocidad punta (hasta un 30 % más); al salir, el motor frena solo.
            if (!Frozen && Path.Pieces[smp.pieceIndex].piece.boost && Throttle > 0.05f)
                Speed = Mathf.Min(Mathf.Max(Speed, Spec.maxSpeed * JumpPhysics.TurboTopFactor),
                                  Speed + JumpPhysics.TurboAccel * Throttle * dt);
            // La gravedad frena en las subidas y empuja en las bajadas (rizos, puentes).
            if (!Frozen) Speed = Mathf.Max(0f, Speed + SlotCarPhysics.SlopeAccel(smp.forward) * dt);
            if (Frozen) Speed = 0f;

            // ¿Lo sujeta la pista? En un rizo, la velocidad (centrífuga) y el imán tienen que ganar a la gravedad.
            NormalLoad = SlotCarPhysics.NormalLoad(Speed, smp.verticalCurvature, smp.up.y, Spec);
            bool stalled = !Frozen && Speed < 0.12f && smp.forward.y > 0.35f;
            if (!Frozen && (NormalLoad < 0f || stalled))
            {
                Deslot(smp, 0f, true);
                return;
            }

            GripRatio = SlotCarPhysics.GripRatio(Speed, k, Spec, smp.bankDeg);
            if (GripRatio > 1f)
            {
                float excess = (GripRatio - 1f) / Mathf.Max(0.01f, Spec.slideMargin);
                if (excess > 1f)
                {
                    Deslot(smp, k);
                    return;
                }
                Speed = Mathf.Max(0f, Speed - Spec.slideDecel * excess * dt);
            }

            if (UpdateBodyYaw(k, smp.bankDeg, prevSpeed, dt))
            {
                // Trompo: sale hacia el lado al que se ha ido la cola.
                Deslot(smp, SlipAngle);
                return;
            }

            float ds = Path.CenterDistance(Speed * dt, smp, LaneOffset);
            // ¿Despega? Al pasar por el labio de la rampa de un salto.
            if (!Frozen && Path.TryGetJumpGap(smp.pieceIndex, out float gapStart, out _) && S < gapStart && S + ds >= gapStart)
            {
                float toLip = gapStart - S;
                S = gapStart;
                TotalDistance += toLip;
                TakeOff();
                return;
            }
            S = Path.Wrap(S + ds);
            TotalDistance += ds;
            ApplyPose(ds);
        }

        // ------------------------------------------------------------------ saltos

        /// <summary>Va por el aire en un salto (dentro del estado OnTrack: sigue contando vueltas y posiciones).</summary>
        public bool Airborne { get; private set; }
        float airT, airS0, airY0, airVh, airVy, airGapEnd, airPieceEnd;

        void TakeOff()
        {
            var smp = Path.Evaluate(S);
            float horiz = new Vector2(smp.forward.x, smp.forward.z).magnitude;
            Airborne = true;
            airT = 0f;
            airS0 = S;
            airY0 = smp.position.y;
            airVh = Speed * horiz;
            airVy = Speed * smp.forward.y;
            Path.TryGetJumpGap(smp.pieceIndex, out _, out airGapEnd);
            airPieceEnd = Path.Pieces[smp.pieceIndex].end;
            SlipAngle *= 0.5f;
            yawRate = 0f;
            GripRatio = 0f;
        }

        void UpdateAirborne(float dt)
        {
            airT += dt;
            float sAir = airS0 + airVh * airT;
            float y = airY0 + airVy * airT - 0.5f * SlotCarPhysics.Gravity * airT * airT;
            float vy = airVy - SlotCarPhysics.Gravity * airT;
            float ds = sAir - S;
            S = Path.Wrap(sAir);
            TotalDistance += ds;
            Speed = Mathf.Sqrt(airVh * airVh + vy * vy);
            float ground = TrackPath.SurfaceHeight + Path.HeightAtS(S);

            if (sAir < airGapEnd)
            {
                // Sobre el hueco: si ya está por debajo del labio de la rampa de bajada, no llega y se cae dentro.
                float landingLip = TrackPath.SurfaceHeight + Path.HeightAtS(airGapEnd);
                if (y < landingLip - 0.004f)
                {
                    Airborne = false;
                    Speed = airVh;
                    Deslot(Path.Evaluate(S), 0f, true);
                    return;
                }
            }
            else if (y <= ground)
            {
                Airborne = false;
                // Aterriza: demasiado lejos (se pasa de la rampa) es un golpe que lo saca de la ranura.
                if (sAir > airPieceEnd + JumpPhysics.OvershootMargin)
                {
                    Speed = airVh;
                    Deslot(Path.Evaluate(S), 0f, true);
                    return;
                }
                Speed = airVh * JumpPhysics.LandingKeep;
                ApplyPose(ds);
                Landed?.Invoke(this);
                return;
            }

            // Pose en el aire: sobre su carril, a la altura de la parábola y cabeceando con la velocidad.
            var smp = Path.Evaluate(S);
            Vector3 pos = smp.position + smp.right * Path.LaneLateral(smp, LaneOffset);
            pos.y = y;
            Vector3 flat = new Vector3(smp.forward.x, 0f, smp.forward.z).normalized;
            Vector3 dir = (flat * airVh + Vector3.up * vy).normalized;
            Vector3 up = Vector3.Cross(dir, smp.right).normalized;
            transform.localPosition = pos;
            transform.localRotation = Quaternion.LookRotation(dir, up) * Quaternion.Euler(0f, -SlipAngle, 0f);
        }

        /// <summary>Ha aterrizado de un salto.</summary>
        public event Action<SlotCar> Landed;

        /// <summary>
        /// Dinámica de giro de la carrocería alrededor de la guía (sólido rígido pivotando en la ranura).
        /// Convenio: ángulos y giros + = izquierda; curvatura + = curva a izquierdas.
        /// SlipAngle = rumbo de la carrocería − rumbo de la ranura. En curva a izquierdas, SlipAngle &gt; 0
        /// es el morro hacia dentro y la cola hacia fuera (derrape); en curva a derechas es al revés.
        ///
        /// Fuerzas, por unidad de masa, en el sistema de la guía (que acelera con la ranura):
        ///  · Fuerza centrífuga en el centro de gravedad (a distancia d detrás de la guía): saca la cola.
        ///  · Agarre lateral de las ruedas traseras (a distancia L): lineal con su ángulo de deriva hasta
        ///    rearPeakSlip y luego deslizando con algo menos de agarre. Incluye imán y peralte, y se reduce
        ///    al acelerar o frenar (círculo de adherencia).
        ///  · Rozamiento de la guía, que amortigua el giro.
        /// Devuelve true si la carrocería hace un trompo.
        /// </summary>
        bool UpdateBodyYaw(float k, float bankDeg, float prevSpeed, float dt)
        {
            if (dt <= 0f) return false;
            float v = Speed;
            float vDot = Mathf.Clamp((Speed - prevSpeed) / dt, -30f, 30f);
            float psi = SlipAngle;
            SlotCarPhysics.StepBodyYaw(ref psi, ref yawRate, v, vDot, k, bankDeg, Spec, dt);
            SlipAngle = psi;

            // Aceleraciones filtradas para el cabeceo y balanceo de la carrocería y las luces de freno.
            float s = 1f - Mathf.Exp(-10f * dt);
            LongitudinalAccel = Mathf.Lerp(LongitudinalAccel, vDot, s);
            LateralAccel = Mathf.Lerp(LateralAccel, v * v * k, s);

            return Mathf.Abs(SlipAngle) > Spec.spinOutAngle;
        }

        void HandleLaneChange(TrackPath.Sample smp)
        {
            int piece = smp.pieceIndex;
            if (piece != lastPieceIndex)
            {
                var span = Path.Pieces[piece];
                if (span.piece.type == PieceType.LaneChange && LaneChangeArmed && !changingLane && !InPitLane)
                {
                    changingLane = true;
                    pitMove = false;
                    LaneChangeArmed = false;
                    laneChangeSpan = span;
                    laneFrom = LaneOffset;
                    laneTarget = Path.Layout.CrossLane(Lane);
                    laneTo = Path.Layout.LaneOffset(laneTarget);
                }
                else if (span.piece.type == PieceType.PitEntry && LaneChangeArmed && PitLaneOpen && !changingLane && !InPitLane && Path.HasPitLane)
                {
                    // Entrada a boxes: de cualquier carril al carril de boxes, a lo largo de la pieza.
                    changingLane = true;
                    pitMove = true;
                    InPitLane = true;
                    LaneChangeArmed = false;
                    laneChangeSpan = span;
                    laneFrom = LaneOffset;
                    laneTarget = Path.PitReturnLane;
                    laneTo = Path.PitLaneOffset;
                }
                else if (span.piece.type == PieceType.PitExit && InPitLane && !changingLane)
                {
                    // Salida de boxes: al carril exterior de ese lado.
                    changingLane = true;
                    pitMove = true;
                    laneChangeSpan = span;
                    laneFrom = LaneOffset;
                    laneTarget = Path.PitReturnLane;
                    laneTo = Path.Layout.LaneOffset(laneTarget);
                }
                else if (InPitLane && !changingLane && !span.piece.IsPit)
                {
                    // Por si acaso (coche recolocado a mano): fuera de las piezas de boxes no hay carril de boxes.
                    InPitLane = false;
                    Lane = Path.PitReturnLane;
                    LaneOffset = Path.Layout.LaneOffset(Lane);
                }
                lastPieceIndex = piece;
            }

            if (changingLane)
            {
                float u = (S - laneChangeSpan.start) / laneChangeSpan.Length;
                if (u >= 1f || u < -0.01f || piece != laneChangeSpan.index)
                {
                    changingLane = false;
                    Lane = laneTarget;
                    LaneOffset = laneTo;
                    if (pitMove)
                    {
                        // Termina la salida de boxes: vuelve a la pista.
                        if (laneChangeSpan.piece.type == PieceType.PitExit) InPitLane = false;
                        pitMove = false;
                    }
                    else LaneChanged?.Invoke(this);
                }
                else
                {
                    u = Mathf.Clamp01(u);
                    LaneOffset = Mathf.Lerp(laneFrom, laneTo, u * u * (3f - 2f * u));
                }
            }
        }

        void ApplyPose(float ds)
        {
            var smp = Path.Evaluate(S);
            Vector3 pos = smp.position + smp.right * Path.LaneLateral(smp, LaneOffset);
            Quaternion rot = Quaternion.LookRotation(smp.forward, smp.up);

            // Rizo: la carrocería es rígida y va apoyada en la guía y en el eje trasero, los dos sobre la pista. Si se
            // orienta con la tangente en la guía, la cola (9-10 cm detrás) atraviesa la pista curvada por fuera.
            float wheelbase = Mathf.Max(0.02f, Spec.Size.z * Spec.rearAxleFraction);
            var rearSmp = Path.Evaluate(Path.Wrap(S - wheelbase));
            if (Path.Pieces[smp.pieceIndex].piece.type == PieceType.Loop || Path.Pieces[rearSmp.pieceIndex].piece.type == PieceType.Loop)
            {
                Vector3 rearPos = rearSmp.position + rearSmp.right * Path.LaneLateral(rearSmp, LaneOffset);
                Vector3 chord = pos - rearPos;
                if (chord.sqrMagnitude > 1e-6f)
                {
                    Vector3 up = (smp.up + rearSmp.up).normalized;
                    rot = Quaternion.LookRotation(chord.normalized, up);
                }
            }

            // Donde los carriles se separan (rally), el carril va en diagonal respecto a la línea central.
            if (smp.laneSplit != 0f || Path.MaxLaneSplit > 0f)
            {
                const float e = 0.01f;
                float o0 = Path.LaneLateral(Path.Evaluate(S - e), LaneOffset), o1 = Path.LaneLateral(Path.Evaluate(S + e), LaneOffset);
                float slope = (o1 - o0) / (2f * e);
                if (Mathf.Abs(slope) > 1e-4f) rot *= Quaternion.Euler(0f, Mathf.Atan(slope) * Mathf.Rad2Deg, 0f);
            }

            // Ángulo extra al cruzar al otro carril.
            if (changingLane)
            {
                float u = Mathf.Clamp01((S - laneChangeSpan.start) / laneChangeSpan.Length);
                float slope = (laneTo - laneFrom) * 6f * u * (1f - u) / laneChangeSpan.Length;
                rot *= Quaternion.Euler(0f, Mathf.Atan(slope) * Mathf.Rad2Deg, 0f);
            }

            // Derrape: el morro apunta hacia dentro de la curva y la cola se abre.
            rot *= Quaternion.Euler(0f, -SlipAngle, 0f);

            transform.localPosition = pos;
            transform.localRotation = rot;
        }

        void Deslot(TrackPath.Sample smp, float laneCurvature, bool fell = false)
        {
            Airborne = false;
            FellFromTrack = fell;
            State = CarState.Off;
            offTimer = 0f;
            changingLane = false;
            LaneChangeArmed = false;
            // Se vuelve al principio de la pieza; si hay un rizo justo delante (o se ha caído en él), lo bastante
            // atrás para coger la carrerilla que hace falta para darlo a fondo.
            int recoverPiece = smp.pieceIndex;
            for (int guard = 0; guard < 3 && Path.Pieces[recoverPiece].piece.type == PieceType.Loop; guard++)
                recoverPiece = (recoverPiece - 1 + Path.Pieces.Count) % Path.Pieces.Count;
            recoverS = Path.Pieces[recoverPiece].start;
            recoverS = RecoverBeforeLoop(Path, Spec, LaneOffset, recoverS);

            // Velocidad en el mundo: hacia delante y un empujón hacia el exterior de la curva.
            float side = fell ? 0f : Mathf.Sign(laneCurvature);
            Vector3 localVel = smp.forward * Speed + smp.right * side * Speed * 0.35f + smp.up * Speed * 0.25f;
            Vector3 worldVel = trackRoot.TransformVector(localVel);

            transform.SetParent(null, true);
            if (trackCollider != null) trackCollider.enabled = false;
            body = gameObject.AddComponent<Rigidbody>();
            body.mass = Spec.Mass;
            body.linearDamping = 0.05f;
            body.angularDamping = 0.2f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            bodyCollider = gameObject.AddComponent<BoxCollider>();
            float scale = trackRoot.lossyScale.x;
            bodyCollider.size = Spec.Size;
            bodyCollider.center = new Vector3(0f, Spec.Size.y * 0.5f, -Spec.Size.z * 0.4f);
            bodyCollider.sharedMaterial = new PhysicsMaterial("CarroceriaPlastico")
            {
                bounciness = 0.35f,
                dynamicFriction = 0.4f,
                staticFriction = 0.5f,
            };
            body.linearVelocity = worldVel;
            body.angularVelocity = trackRoot.TransformDirection(smp.up) * (-side * Speed * 6f / Mathf.Max(0.2f, scale))
                                   + UnityEngine.Random.insideUnitSphere * 4f;

            Speed = 0f;
            GripRatio = 0f;
            SlipAngle = 0f;
            yawRate = 0f;
            LongitudinalAccel = 0f;
            LateralAccel = 0f;
            Deslotted?.Invoke(this);
        }

        /// <summary>
        /// Si hay un rizo en los próximos metros desde s, devuelve un punto anterior desde el que, saliendo parado y
        /// acelerando casi a fondo (y frenando solo lo justo en las curvas), el coche da la vuelta al rizo.
        /// Si no hay rizo cerca, devuelve s.
        /// </summary>
        public static float RecoverBeforeLoop(TrackPath path, CarSpec spec, float laneOffset, float s, float lookAhead = 4f)
        {
            float best = s;
            foreach (var span in path.Pieces)
            {
                if (span.piece.type != PieceType.Loop) continue;
                float ahead = span.start - s;
                if (ahead < 0f) ahead += path.Length;
                if (ahead > lookAhead) continue;
                float runUp = LoopRunUp(path, spec, laneOffset, span);
                if (runUp > ahead)
                {
                    float candidate = path.Wrap(span.start - runUp);
                    // Nos quedamos con el punto más atrasado (medido hacia atrás desde s).
                    float backBest = path.Wrap(s - best), backCand = path.Wrap(s - candidate);
                    if (backCand > backBest && backCand < path.Length * 0.9f) best = candidate;
                }
            }
            return JumpPhysics.RecoverBeforeJump(path, spec, best);
        }

        /// <summary>
        /// Metros de carrerilla (desde parado) para completar el rizo: lo justo a fondo, más un 60 % y 20 cm de margen,
        /// para que un jugador que no aprieta el gatillo al máximo desde el primer instante también lo dé.
        /// </summary>
        public static float LoopRunUp(TrackPath path, CarSpec spec, float laneOffset, TrackPath.PieceSpan loop)
        {
            const float max = 4f;
            for (float d = 0.2f; d <= max; d += 0.05f)
                if (CompletesLoop(path, spec, laneOffset, loop.start - d, loop.end, 1f))
                    return Mathf.Min(max, d * 1.6f + 0.2f);
            return max;
        }

        /// <summary>Simula salir parado desde s0 hasta loopEnd (sin envolver) con la física del coche.</summary>
        public static bool CompletesLoop(TrackPath path, CarSpec spec, float laneOffset, float s0, float loopEnd, float throttle)
        {
            const float dt = 1f / 120f;
            float s = s0, v = 0f;
            for (int i = 0; i < 6000 && s < loopEnd; i++)
            {
                var smp = path.Evaluate(s);
                v = Mathf.Max(0f, v + (SlotCarPhysics.LongitudinalAccel(v, throttle, spec) + SlotCarPhysics.SlopeAccel(smp.forward)) * dt);
                float k = path.LaneK(smp, laneOffset);
                v = Mathf.Min(v, SlotCarPhysics.CornerSpeedLimit(k, spec, smp.bankDeg)); // en curva, al límite
                if (SlotCarPhysics.NormalLoad(v, smp.verticalCurvature, smp.up.y, spec) < 0f) return false;
                if (v < 0.12f && smp.forward.y > 0.35f && i > 10) return false;
                s += path.CenterDistance(v * dt, smp, laneOffset);
            }
            return s >= loopEnd;
        }

        // ------------------------------------------------------------------ comisario de pista

        /// <summary>
        /// Hay un comisario (el dron) que recoge el coche: al salirse, el coche espera a que lo recoja en vez de
        /// volver solo a la pista. Si el comisario tarda más de <see cref="marshalTimeout"/> s, vuelve solo.
        /// </summary>
        public bool MarshalRecovery { get; set; }
        [Tooltip("Segundos máximos fuera de pista esperando al comisario antes de volver solo.")]
        public float marshalTimeout = 7f;
        /// <summary>El comisario lo lleva colgado (lo mueve él).</summary>
        public bool IsCarried => State == CarState.Recovering && carried;
        /// <summary>Punto de la pista donde se va a dejar el coche (ejes locales de la pista).</summary>
        public Vector3 RecoverPosition => recoverToPos;
        public Quaternion RecoverRotation => recoverToRot;
        /// <summary>Centro de la carrocería respecto al origen del coche (la guía, en el morro).</summary>
        public Vector3 BodyCenter => new Vector3(0f, Spec.Size.y * 0.5f, -Spec.Size.z * 0.42f);

        bool carried;

        /// <summary>El comisario engancha el coche: deja de tener física y lo mueve él con <see cref="SetCarriedPose"/>.</summary>
        public bool MarshalPickUp()
        {
            if (State != CarState.Off) return false;
            BeginRecover();
            carried = true;
            return true;
        }

        /// <summary>Pose del coche colgado del dron, en ejes locales de la pista.</summary>
        public void SetCarriedPose(Vector3 localPos, Quaternion localRot)
        {
            if (!IsCarried) return;
            transform.localPosition = localPos;
            transform.localRotation = localRot;
        }

        /// <summary>El comisario suelta el coche en su ranura.</summary>
        public void MarshalRelease()
        {
            if (!IsCarried) return;
            carried = false;
            FinishRecover();
        }

        // ------------------------------------------------------------------ cogido con la mano

        bool handHeld;
        float pickupS;

        /// <summary>El jugador lo lleva en la mano (lo mueve él con <see cref="SetHeldPose"/>).</summary>
        public bool IsHandHeld => State == CarState.Recovering && handHeld;

        /// <summary>
        /// El jugador coge el coche con la mano (en la pista o tras salirse). Deja la física hasta que lo suelte.
        /// No se puede mientras lo lleva el dron.
        /// </summary>
        public bool HandPickUp()
        {
            if (IsCarried || IsHandHeld) return false;
            if (State == CarState.Recovering) return false; // volviendo solo a la pista: que termine
            DestroyBody();
            transform.SetParent(trackRoot, true);
            pickupS = State == CarState.Off ? recoverS : S;
            Airborne = false;
            State = CarState.Recovering;
            carried = false;
            handHeld = true;
            Speed = 0f;
            yawRate = 0f;
            SlipAngle = 0f;
            changingLane = false;
            LaneChangeArmed = false;
            return true;
        }

        /// <summary>Pose del coche en la mano (mundo).</summary>
        public void SetHeldPose(Vector3 position, Quaternion rotation)
        {
            if (!IsHandHeld) return;
            transform.SetPositionAndRotation(position, rotation);
        }

        /// <summary>
        /// Lo suelta sobre la pista en <paramref name="s"/>, carril <paramref name="lane"/>: sigue desde ahí, parado.
        /// Hacia atrás se descuenta lo retrocedido; hacia delante no se suma (las vueltas no se adelantan con la mano).
        /// </summary>
        public void HandRelease(float s, int lane)
        {
            if (!IsHandHeld) return;
            handHeld = false;
            float delta = Path.Wrap(s - pickupS + Path.Length * 0.5f) - Path.Length * 0.5f; // (-L/2, L/2]
            if (delta < 0f) TotalDistance += delta;
            Lane = Mathf.Clamp(lane, 0, Path.Layout.LaneCount - 1);
            LaneOffset = Path.Layout.LaneOffset(Lane);
            InPitLane = false;
            // Si se deja dentro de un rizo, desde parado no lo subiría: atrás, antes del rizo.
            float safe = RecoverBeforeLoop(Path, Spec, LaneOffset, Path.Wrap(s));
            if (safe != Path.Wrap(s))
            {
                float back = Path.Wrap(s - safe);
                TotalDistance -= Mathf.Min(back, Path.Length * 0.5f);
            }
            S = safe;
            recoverS = S;
            FinishRecover();
        }

        /// <summary>Suelto fuera de la pista: vuelve solo a donde se cogió.</summary>
        public void HandDrop()
        {
            if (!IsHandHeld) return;
            handHeld = false;
            recoverT = 0f;
            recoverFromPos = transform.localPosition;
            recoverFromRot = transform.localRotation;
            S = pickupS;
            LaneOffset = Path.Layout.LaneOffset(Lane);
            InPitLane = false;
            var smp = Path.Evaluate(S);
            recoverToPos = smp.position + smp.right * Path.LaneLateral(smp, LaneOffset);
            recoverToRot = Quaternion.LookRotation(smp.forward, smp.up);
        }

        void UpdateOff(float dt)
        {
            offTimer += dt;
            bool fellAway = transform.position.y < -5f;
            bool waitMarshal = MarshalRecovery && offTimer < marshalTimeout;
            if (fellAway || (!waitMarshal && (offTimer >= autoResetDelay || (Driver != null && InputEnabled && Driver.ResetPressed && offTimer > 0.2f))))
                BeginRecover();
        }

        void BeginRecover()
        {
            DestroyBody();
            transform.SetParent(trackRoot, true);
            State = CarState.Recovering;
            carried = false;
            recoverT = 0f;
            recoverFromPos = transform.localPosition;
            recoverFromRot = transform.localRotation;

            // Volver al principio de la pieza donde se salió, en su carril.
            float back = S - recoverS;
            if (back < 0f) back += Path.Length; // volver atrás cruzando la meta
            if (back > 0f) TotalDistance -= back;
            S = recoverS;
            LaneOffset = Path.Layout.LaneOffset(Lane);
            InPitLane = false;
            var smp = Path.Evaluate(S);
            recoverToPos = smp.position + smp.right * Path.LaneLateral(smp, LaneOffset);
            recoverToRot = Quaternion.LookRotation(smp.forward, smp.up);
        }

        void UpdateRecovering(float dt)
        {
            if (carried || handHeld) return; // lo mueve el comisario o la mano del jugador
            recoverT += dt / Mathf.Max(0.05f, recoverDuration);
            float u = Mathf.Clamp01(recoverT);
            float e = u * u * (3f - 2f * u);
            // Trayectoria en arco, como si una mano lo recogiera y lo volviera a poner.
            Vector3 p = Vector3.Lerp(recoverFromPos, recoverToPos, e);
            p.y += Mathf.Sin(u * Mathf.PI) * 0.12f;
            transform.localPosition = p;
            transform.localRotation = Quaternion.Slerp(recoverFromRot, recoverToRot, e);
            if (u >= 1f) FinishRecover();
        }

        void FinishRecover()
        {
            State = CarState.OnTrack;
            Speed = 0f;
            lastPieceIndex = -1;
            ApplyPose(0f);
            Recovered?.Invoke(this);
        }

        void DestroyBody()
        {
            if (trackCollider != null) trackCollider.enabled = true;
            if (bodyCollider != null) Destroy(bodyCollider);
            if (body != null) Destroy(body);
            bodyCollider = null;
            body = null;
        }
    }
}
