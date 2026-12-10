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
        float slipVel;
        float prevRatio;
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
            Speed = 0f;
            SlipAngle = 0f;
            GripRatio = 0f;
            slipVel = 0f;
            prevRatio = 0f;
            coastTimer = 0f;
            LongitudinalAccel = 0f;
            LateralAccel = 0f;
            Lane = lane;
            LaneOffset = Path.Layout.LaneOffset(lane);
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
                case CarState.OnTrack: UpdateOnTrack(dt); break;
                case CarState.Off: UpdateOff(dt); break;
                case CarState.Recovering: UpdateRecovering(dt); break;
            }
            visual?.Animate(this, dt);
        }

        void UpdateOnTrack(float dt)
        {
            bool control = !Frozen && InputEnabled && Driver != null;
            Throttle = control ? Driver.Throttle : 0f;

            if (control && Driver.LaneChangePressed)
                LaneChangeArmed = !LaneChangeArmed;

            var smp = Path.Evaluate(S);
            HandleLaneChange(smp);

            float k = TrackPath.LaneCurvature(smp.curvature, LaneOffset);

            float prevSpeed = Speed;
            if (coastTimer > 0f)
            {
                // Tras un empujón el coche rueda suelto un momento (el motor no lo frena en seco).
                coastTimer -= dt;
                Speed = Mathf.Max(0f, Speed - 1.2f * dt);
            }
            else
                Speed = Mathf.Max(0f, Speed + SlotCarPhysics.LongitudinalAccel(Speed, Throttle, Spec) * dt);
            if (Frozen) Speed = 0f;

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

            if (UpdateBodyYaw(k, prevSpeed, dt))
            {
                Deslot(smp, k);
                return;
            }

            float ds = TrackPath.CenterDistanceFromLane(Speed * dt, smp.curvature, LaneOffset);
            S = Path.Wrap(S + ds);
            TotalDistance += ds;
            ApplyPose(ds);
        }

        /// <summary>
        /// La carrocería gira alrededor de la guía como un muelle amortiguado: la cola se abre
        /// hacia fuera según la fuerza lateral, se pasa y colea al cambiar de curva, y reacciona
        /// más rápido cuanto más rápido va el coche. Devuelve true si hace un trompo.
        /// </summary>
        bool UpdateBodyYaw(float k, float prevSpeed, float dt)
        {
            if (dt <= 0f) return false;
            float side = Mathf.Abs(k) > 1e-4f ? Mathf.Sign(k) : 0f;
            float ratio = GripRatio;
            float speedFrac = Mathf.Clamp01(Speed / Mathf.Max(0.1f, Spec.maxSpeed));

            // Ángulo al que tiende la cola.
            float target = Spec.baseSlipFraction * Spec.maxSlipAngle * Mathf.Clamp01(ratio) * Mathf.Clamp01(ratio);
            if (ratio > 1f)
                target += Spec.maxSlipAngle * (ratio - 1f) / Mathf.Max(0.01f, Spec.slideMargin);
            if (ratio > 0.85f)
                target += Throttle * Spec.powerOversteer * Mathf.Clamp01((ratio - 0.85f) / 0.15f);
            target *= side;

            // Latigazo al entrar de golpe en una curva (la curvatura cambia de pieza a pieza).
            float dRatio = ratio - prevRatio;
            if (dRatio > 0.05f && ratio > 0.5f)
                slipVel += Spec.entryKick * dRatio * Spec.maxSlipAngle * speedFrac * side;
            prevRatio = ratio;

            // Muelle amortiguado (semi-implícito, estable con pasos grandes).
            float w = Mathf.Lerp(Spec.pivotFrequencyLow, Spec.pivotFrequencyHigh, speedFrac);
            float z = Spec.pivotDamping;
            float steps = Mathf.Ceil(dt / 0.008f);
            float h = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                slipVel += (w * w * (target - SlipAngle) - 2f * z * w * slipVel) * h;
                SlipAngle += slipVel * h;
            }

            // Aceleraciones filtradas para el cabeceo y balanceo de la carrocería.
            float a = 1f - Mathf.Exp(-10f * dt);
            LongitudinalAccel = Mathf.Lerp(LongitudinalAccel, (Speed - prevSpeed) / dt, a);
            LateralAccel = Mathf.Lerp(LateralAccel, Speed * Speed * k, a);

            return Mathf.Abs(SlipAngle) > Spec.maxSlipAngle * Spec.spinOutFactor;
        }

        void HandleLaneChange(TrackPath.Sample smp)
        {
            int piece = smp.pieceIndex;
            if (piece != lastPieceIndex)
            {
                var span = Path.Pieces[piece];
                if (span.piece.type == PieceType.LaneChange && LaneChangeArmed && !changingLane)
                {
                    changingLane = true;
                    LaneChangeArmed = false;
                    laneChangeSpan = span;
                    laneFrom = LaneOffset;
                    laneTarget = 1 - Lane;
                    laneTo = Path.Layout.LaneOffset(laneTarget);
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
                    LaneChanged?.Invoke(this);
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
            Vector3 pos = smp.position + smp.right * LaneOffset;
            Quaternion rot = Quaternion.LookRotation(smp.forward, smp.up);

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

        void Deslot(TrackPath.Sample smp, float laneCurvature)
        {
            State = CarState.Off;
            offTimer = 0f;
            changingLane = false;
            LaneChangeArmed = false;
            recoverS = Path.Pieces[smp.pieceIndex].start;

            // Velocidad en el mundo: hacia delante y un empujón hacia el exterior de la curva.
            float side = Mathf.Sign(laneCurvature);
            Vector3 localVel = smp.forward * Speed + smp.right * side * Speed * 0.35f + smp.up * Speed * 0.25f;
            Vector3 worldVel = trackRoot.TransformVector(localVel);

            transform.SetParent(null, true);
            if (trackCollider != null) trackCollider.enabled = false;
            body = gameObject.AddComponent<Rigidbody>();
            body.mass = Spec.mass;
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
            slipVel = 0f;
            prevRatio = 0f;
            LongitudinalAccel = 0f;
            LateralAccel = 0f;
            Deslotted?.Invoke(this);
        }

        void UpdateOff(float dt)
        {
            offTimer += dt;
            bool fellAway = transform.position.y < -5f;
            if (offTimer >= autoResetDelay || fellAway || (Driver != null && InputEnabled && Driver.ResetPressed && offTimer > 0.2f))
                BeginRecover();
        }

        void BeginRecover()
        {
            DestroyBody();
            transform.SetParent(trackRoot, true);
            State = CarState.Recovering;
            recoverT = 0f;
            recoverFromPos = transform.localPosition;
            recoverFromRot = transform.localRotation;

            // Volver al principio de la pieza donde se salió, en su carril.
            float back = S - recoverS;
            if (back > 0f) TotalDistance -= back;
            S = recoverS;
            LaneOffset = Path.Layout.LaneOffset(Lane);
            var smp = Path.Evaluate(S);
            recoverToPos = smp.position + smp.right * LaneOffset;
            recoverToRot = Quaternion.LookRotation(smp.forward, smp.up);
        }

        void UpdateRecovering(float dt)
        {
            recoverT += dt / Mathf.Max(0.05f, recoverDuration);
            float u = Mathf.Clamp01(recoverT);
            float e = u * u * (3f - 2f * u);
            // Trayectoria en arco, como si una mano lo recogiera y lo volviera a poner.
            Vector3 p = Vector3.Lerp(recoverFromPos, recoverToPos, e);
            p.y += Mathf.Sin(u * Mathf.PI) * 0.12f;
            transform.localPosition = p;
            transform.localRotation = Quaternion.Slerp(recoverFromRot, recoverToRot, e);
            if (u >= 1f)
            {
                State = CarState.OnTrack;
                Speed = 0f;
                lastPieceIndex = -1;
                ApplyPose(0f);
                Recovered?.Invoke(this);
            }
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
