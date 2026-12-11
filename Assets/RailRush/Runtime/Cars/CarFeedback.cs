using RailRush.Input;
using RailRush.Util;
using UnityEngine;

namespace RailRush.Cars
{
    /// <summary>
    /// Sonido del coche y, para el del jugador, vibración del mando:
    /// - motor, engranajes, rodadura y derrape con <see cref="SlotCarSynth"/> (sintetizado en tiempo real);
    /// - "clac" en cada unión de piezas de pista;
    /// - chasquido al salir de pista y golpecitos de plástico al rebotar por la mesa;
    /// - vibración proporcional a la velocidad, pulsos al derrapar y golpe al salir.
    /// </summary>
    [RequireComponent(typeof(SlotCar))]
    public class CarFeedback : MonoBehaviour
    {
        [System.NonSerialized] public PlayerRacerInput playerInput; // null para coches de la IA (se asigna por código)

        [Tooltip("Distancia entre uniones de pista (m). Una pieza recta estándar mide unos 35 cm.")]
        public float jointSpacing = 0.35f;

        SlotCar car;
        SlotCarSynth synth;
        AudioSource fx;
        float hapticTimer;
        float nextJoint;
        int lastPiece = -1;
        float lastClackTime;
        int clackVariant;

        void Awake()
        {
            car = GetComponent<SlotCar>();

            // El sintetizador va en un hijo con su propio AudioSource: los filtros de audio
            // se aplican a la fuente de su mismo objeto y así no afectan a los efectos.
            var motorObj = new GameObject("Sonido motor");
            motorObj.transform.SetParent(transform, false);
            motorObj.AddComponent<AudioSource>();
            synth = motorObj.AddComponent<SlotCarSynth>();

            fx = gameObject.AddComponent<AudioSource>();
            fx.playOnAwake = false;
            fx.spatialBlend = 1f;
            fx.rolloffMode = AudioRolloffMode.Linear;
            fx.minDistance = 0.5f;
            fx.maxDistance = 8f;
            fx.dopplerLevel = 0f;
        }

        void Start()
        {
            // playerInput se asigna justo después de AddComponent: el rival suena algo más bajo.
            synth.masterVolume = playerInput != null ? 0.7f : 0.5f;
        }

        void OnEnable()
        {
            if (car == null) car = GetComponent<SlotCar>();
            car.Deslotted += OnDeslotted;
            car.Bumped += OnBumped;
        }

        void OnDisable()
        {
            car.Deslotted -= OnDeslotted;
            car.Bumped -= OnBumped;
        }

        void OnBumped(SlotCar c, float intensity)
        {
            fx.pitch = Random.Range(0.8f, 1.1f);
            fx.PlayOneShot(ProceduralAudio.Clack(clackVariant++), Mathf.Clamp(intensity, 0.3f, 1f));
            if (playerInput != null && XRControllers.XRActive)
                XRControllers.Haptic(playerInput.ActiveHand, Mathf.Clamp(0.3f + intensity * 0.4f, 0.3f, 1f), 0.08f);
        }

        void Update()
        {
            float v01 = car.Spec != null ? Mathf.Clamp01(car.Speed / car.Spec.maxSpeed) : 0f;
            bool onTrack = car.State == CarState.OnTrack;
            float slide = 0f;
            if (car.IsSliding && car.Spec != null)
                slide = Mathf.Clamp01(0.3f + 0.7f * (car.GripRatio - 1f) / Mathf.Max(0.01f, car.Spec.slideMargin));
            synth.SetState(v01, car.Throttle, slide, onTrack);

            UpdateJoints(onTrack);

            if (playerInput == null || !XRControllers.XRActive) return;

            hapticTimer -= Time.unscaledDeltaTime;
            if (hapticTimer > 0f) return;
            hapticTimer = 0.08f;
            if (car.IsSliding)
            {
                XRControllers.Haptic(playerInput.ActiveHand, 0.45f + 0.5f * slide, 0.1f);
            }
            else if (onTrack && car.Speed > 0.05f)
            {
                // Rumor del motor: más fuerte cuanto más rápido.
                XRControllers.Haptic(playerInput.ActiveHand, 0.04f + 0.18f * v01, 0.1f);
            }
        }

        /// <summary>Un "clac" cada vez que el coche cruza una unión entre piezas.</summary>
        void UpdateJoints(bool onTrack)
        {
            if (!onTrack || car.Path == null)
            {
                lastPiece = -1;
                nextJoint = car.TotalDistance + jointSpacing;
                return;
            }
            int piece = car.Path.PieceIndexAt(car.S);
            bool click = false;
            if (lastPiece >= 0 && piece != lastPiece) click = true;
            if (car.TotalDistance >= nextJoint) click = true;
            if (click)
            {
                synth.TrackJoint();
                nextJoint = car.TotalDistance + jointSpacing;
            }
            lastPiece = piece;
        }

        void OnDeslotted(SlotCar c)
        {
            fx.pitch = Random.Range(0.92f, 1.08f);
            fx.PlayOneShot(ProceduralAudio.Crash, 0.9f);
            lastClackTime = Time.time;
            if (playerInput != null) XRControllers.Haptic(playerInput.ActiveHand, 1f, 0.3f);
        }

        // El coche suelto (con Rigidbody) rebota por la mesa: golpecitos de plástico.
        void OnCollisionEnter(Collision collision)
        {
            if (car.State == CarState.OnTrack) return;
            if (Time.time - lastClackTime < 0.06f) return;
            float impact = collision.relativeVelocity.magnitude;
            if (impact < 0.15f) return;
            lastClackTime = Time.time;
            fx.pitch = Random.Range(0.85f, 1.2f);
            fx.PlayOneShot(ProceduralAudio.Clack(clackVariant++), Mathf.Clamp01(impact / 1.5f) * 0.8f);
            if (playerInput != null && XRControllers.XRActive)
                XRControllers.Haptic(playerInput.ActiveHand, Mathf.Clamp01(impact / 2f) * 0.6f, 0.04f);
        }
    }
}
