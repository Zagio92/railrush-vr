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
        [Tooltip("Exageración general del pivote sobre la guía (1 = normal, 1,5-2 = muy visible).")]
        [Range(0.5f, 2.5f)] public float pivotAmount = 1f;
        [Tooltip("Distancia de la guía al eje trasero, en fracción del largo del coche. Las ruedas traseras siguen a la guía como un remolque.")]
        [Range(0.4f, 0.9f)] public float rearAxleFraction = 0.68f;
        [Tooltip("Ángulo de cola hacia fuera en el límite de agarre, sin derrapar aún (grados).")]
        public float limitTailOut = 10f;
        [Tooltip("Velocidad de reacción de la cola a baja velocidad (rad/s). Más bajo = cola más pesada.")]
        public float tailResponseLow = 5f;
        [Tooltip("Velocidad de reacción de la cola a velocidad máxima (rad/s).")]
        public float tailResponseHigh = 10f;
        [Tooltip("Amortiguación de la cola (0-1). Más bajo = colea más al salir de las curvas y en las eses.")]
        [Range(0.1f, 1f)] public float tailDamping = 0.38f;
        [Tooltip("Sobreviraje con gas: grados extra de cola al pisar a fondo cerca del límite.")]
        public float throttleTailOut = 6f;
        [Tooltip("Latigazo al entrar en una curva: cuanto más brusco y rápido se entra, más se abre la cola.")]
        public float curveEntryKick = 5f;
        [Tooltip("Trompo: si la cola derrapa más de maxSlipAngle × este factor, el coche se sale.")]
        public float spinOutLimit = 1.45f;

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
