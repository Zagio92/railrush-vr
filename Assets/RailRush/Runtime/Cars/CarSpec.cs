using System;
using UnityEngine;

namespace RailRush.Cars
{
    public enum ThrottleCurve
    {
        Lineal,
        Suave,     // más precisión con poco gatillo
        Agresiva,  // más potencia al principio del recorrido
    }

    /// <summary>
    /// Parámetros de un coche. Valores en metros, segundos y "g" (gravedades), a escala de la pista.
    /// Todos son valores iniciales para ajustar probando en el visor.
    /// </summary>
    [Serializable]
    public class CarSpec
    {
        public string displayName = "Prototipo GT";
        [Tooltip("Modelo 3D en Resources/RailRush/Cars (vacío = modelo provisional con primitivas).")]
        public string model = "gt";
        public Color bodyColor = new Color(0.9f, 0.15f, 0.1f);
        public Color accentColor = new Color(0.95f, 0.95f, 0.95f);

        [Header("Motor")]
        [Tooltip("Velocidad máxima en recta con el gatillo a fondo (m/s).")]
        public float maxSpeed = 3.4f;
        [Tooltip("Rapidez con la que el motor alcanza la velocidad pedida (1/s).")]
        public float accelRate = 1.5f;
        [Tooltip("Freno motor al soltar el gatillo (1/s). Un slot real frena fuerte sin gatillo.")]
        public float brakeRate = 3.2f;
        [Tooltip("Rozamiento aerodinámico y de rodadura.")]
        public float drag = 0.03f;

        [Header("Agarre")]
        [Tooltip("Agarre lateral de los neumáticos, en g.")]
        public float tireGrip = 0.7f;
        [Tooltip("Agarre extra del imán, en g.")]
        public float magnetGrip = 1.0f;
        [Tooltip("Zona de derrape: cuánto se puede pasar del límite antes de salirse (0,15 = 15 %).")]
        public float slideMargin = 0.15f;
        [Tooltip("Pérdida de velocidad al derrapar en el borde de la zona (m/s²).")]
        public float slideDecel = 5f;
        [Tooltip("Ángulo máximo de cola abierta al derrapar (grados).")]
        public float maxSlipAngle = 28f;

        [Header("Inercia sobre la guía")]
        [Tooltip("Rigidez del giro de la carrocería alrededor de la guía a baja velocidad (rad/s). Más bajo = cola más perezosa.")]
        public float pivotFrequencyLow = 8f;
        [Tooltip("Rigidez a velocidad máxima (rad/s). A más velocidad la cola reacciona más rápido y con más golpe.")]
        public float pivotFrequencyHigh = 16f;
        [Tooltip("Amortiguación del giro (0-1). Por debajo de 1 la cola se pasa y colea al salir de las curvas o en las eses.")]
        [Range(0.1f, 1f)] public float pivotDamping = 0.45f;
        [Tooltip("Ángulo de cola que se ve aun sin derrapar, en el límite de agarre (fracción de maxSlipAngle).")]
        [Range(0f, 0.5f)] public float baseSlipFraction = 0.12f;
        [Tooltip("Sobreviraje con gas: grados extra de cola al pisar a fondo cerca del límite.")]
        public float powerOversteer = 5f;
        [Tooltip("Latigazo al entrar en una curva: cuanto más brusco y rápido se entra, más se abre la cola.")]
        public float entryKick = 4f;
        [Tooltip("Trompo: si la cola pasa de maxSlipAngle × este factor, el coche se sale.")]
        public float spinOutFactor = 1.4f;

        [Header("Cuerpo")]
        public float mass = 0.09f;
        public Vector3 size = new Vector3(0.064f, 0.034f, 0.146f);
        [Tooltip("Escala del coche respecto a 'size' (modelo y colisionador). 0,85 deja sitio para dos coches en las horquillas.")]
        [Range(0.5f, 1.2f)] public float scale = 0.85f;

        /// <summary>Medidas reales del coche (size × scale).</summary>
        public Vector3 Size => size * scale;
    }

    /// <summary>
    /// Física arcade del coche, sin estado de Unity: funciones puras fáciles de probar y de
    /// reutilizar por la IA (que necesita predecir el límite de cada curva).
    /// </summary>
    public static class SlotCarPhysics
    {
        public const float Gravity = 9.81f;

        public static float ApplyCurve(float trigger, ThrottleCurve curve)
        {
            trigger = Mathf.Clamp01(trigger);
            switch (curve)
            {
                case ThrottleCurve.Suave: return Mathf.Pow(trigger, 1.7f);
                case ThrottleCurve.Agresiva: return Mathf.Pow(trigger, 0.6f);
                default: return trigger;
            }
        }

        /// <summary>
        /// Aceleración longitudinal. Como un motor de continua: el gatillo fija la velocidad
        /// objetivo y el coche tiende a ella; si va más rápido que lo pedido, el motor frena.
        /// </summary>
        public static float LongitudinalAccel(float speed, float throttle, CarSpec spec)
        {
            float target = throttle * spec.maxSpeed;
            float diff = target - speed;
            float rate = diff >= 0f ? spec.accelRate : spec.brakeRate;
            return diff * rate - spec.drag * speed * speed;
        }

        /// <summary>Aceleración lateral máxima que aguanta el coche (m/s²), con peralte.</summary>
        public static float LateralLimit(CarSpec spec, float bankDeg)
        {
            float bank = Mathf.Tan(Mathf.Abs(bankDeg) * Mathf.Deg2Rad);
            return Gravity * (spec.tireGrip + spec.magnetGrip + bank);
        }

        /// <summary>Fuerza lateral pedida / límite. Por encima de 1 el coche derrapa.</summary>
        public static float GripRatio(float speed, float laneCurvature, CarSpec spec, float bankDeg)
        {
            float lateral = speed * speed * Mathf.Abs(laneCurvature);
            return lateral / LateralLimit(spec, bankDeg);
        }

        /// <summary>Velocidad máxima sin derrapar en una curvatura dada.</summary>
        public static float CornerSpeedLimit(float laneCurvature, CarSpec spec, float bankDeg)
        {
            float k = Mathf.Abs(laneCurvature);
            if (k < 1e-4f) return float.PositiveInfinity;
            return Mathf.Sqrt(LateralLimit(spec, bankDeg) / k);
        }
    }
}
