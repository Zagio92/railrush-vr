using System.Collections.Generic;
using RailRush.Cars;
using UnityEngine;

namespace RailRush.Race
{
    /// <summary>
    /// Choques entre coches que van en la pista. Como los coches siguen la ranura (no usan física
    /// mientras están dentro), los contactos se detectan aquí con cajas orientadas en planta:
    /// - por detrás en el mismo carril: el de atrás frena y empuja al de delante; si llega muy rápido, se sale;
    /// - de lado (en un cruce del cambio de carril o con la cola abierta al derrapar): ambos pierden
    ///   velocidad y, si el golpe es fuerte, el que cruza o derrapa sale de la pista.
    /// Los coches que ya han salido volando chocan con la física normal de Unity.
    /// </summary>
    public class CarCollisions : MonoBehaviour
    {
        [Tooltip("Diferencia de velocidad (m/s) a partir de la cual el que embiste también puede salirse.")]
        public float rearEndDeslotSpeed = 1.6f;
        [Tooltip("Diferencia de velocidad (m/s) a partir de la cual un golpe por detrás saca de pista al coche golpeado (en recta; en curva basta menos).")]
        public float frontDeslotSpeed = 1.1f;
        [Tooltip("Velocidad relativa (m/s) a partir de la cual un golpe lateral saca de pista.")]
        public float sideDeslotSpeed = 0.7f;

        readonly List<SlotCar> cars = new List<SlotCar>();
        readonly Dictionary<int, float> cooldown = new Dictionary<int, float>();

        public void Add(SlotCar car) => cars.Add(car);

        void LateUpdate()
        {
            for (int i = 0; i < cars.Count; i++)
            for (int j = i + 1; j < cars.Count; j++)
            {
                var a = cars[i];
                var b = cars[j];
                if (a == null || b == null) continue;
                if (a.State != CarState.OnTrack || b.State != CarState.OnTrack) continue;
                if (a.Frozen && b.Frozen) continue;
                // La lista no cambia durante la carrera: el par de índices identifica el contacto.
                int key = i * 64 + j;
                if (cooldown.TryGetValue(key, out float until) && Time.time < until) continue;
                // Un coche que pasa por un puente no choca con el de abajo.
                if (Mathf.Abs(a.transform.position.y - b.transform.position.y) > 0.03f * a.transform.lossyScale.y + 0.01f) continue;
                if (!Overlap(a, b)) continue;
                cooldown[key] = Time.time + 0.25f;
                Resolve(a, b);
            }
        }

        void Resolve(SlotCar a, SlotCar b)
        {
            var path = a.Path;
            // Cruce a nivel (el ocho): se embisten de lado. El que llega con el morro empuja al otro fuera.
            var fa2 = new Vector2(a.transform.forward.x, a.transform.forward.z).normalized;
            var fb2 = new Vector2(b.transform.forward.x, b.transform.forward.z).normalized;
            if (Mathf.Abs(Vector2.Dot(fa2, fb2)) < 0.7f)
            {
                var pa = new Vector2(a.transform.position.x, a.transform.position.z);
                var pb = new Vector2(b.transform.position.x, b.transform.position.z);
                // Embiste el que tiene al otro delante.
                var hitter = Vector2.Dot(fa2, pb - pa) > Vector2.Dot(fb2, pa - pb) ? a : b;
                var hit = hitter == a ? b : a;
                var fh = hitter == a ? fa2 : fb2;
                var rightHit = new Vector2(hit.transform.right.x, hit.transform.right.z);
                float impact = hitter.Speed + 0.3f * hit.Speed;
                if (impact > sideDeslotSpeed)
                {
                    hit.KnockOff(Mathf.Sign(Vector2.Dot(fh, rightHit)), impact);
                    if (impact > rearEndDeslotSpeed && Random.value < 0.5f) hitter.KnockOff(Random.value < 0.5f ? -1f : 1f, impact * 0.5f);
                    else hitter.Bump(hitter.Speed * 0.3f, impact);
                }
                else
                {
                    hitter.Bump(hitter.Speed * 0.4f, impact);
                    hit.Bump(hit.Speed * 0.8f, impact);
                }
                return;
            }
            // Quién va delante (distancia más corta a lo largo de la vuelta).
            float ds = b.S - a.S;
            if (ds > path.Length * 0.5f) ds -= path.Length;
            if (ds < -path.Length * 0.5f) ds += path.Length;
            var front = ds >= 0f ? b : a;
            var rear = ds >= 0f ? a : b;

            bool sameLane = Mathf.Abs(a.LaneOffset - b.LaneOffset) < 0.01f && !a.IsChangingLane && !b.IsChangingLane;
            if (sameLane)
            {
                float closing = rear.Speed - front.Speed;
                if (closing <= 0.05f) return;
                // En curva el golpe saca antes al de delante (ya va apoyado en el límite de agarre).
                var smp = path.Evaluate(front.S);
                float curveFactor = Mathf.Clamp01(Mathf.Abs(smp.curvature) * 0.25f); // 0 en recta, ~1 en horquilla
                float frontOffAt = Mathf.Lerp(frontDeslotSpeed, frontDeslotSpeed * 0.6f, curveFactor);

                if (closing > frontOffAt)
                {
                    // Golpe fuerte: el de delante sale despedido hacia delante y hacia fuera.
                    float outward = Mathf.Abs(smp.curvature) > 0.5f ? Mathf.Sign(smp.curvature) : (Random.value < 0.5f ? -1f : 1f);
                    front.KnockOff(outward, closing, front.Speed + closing * 0.75f);
                    // El que embiste pierde casi toda la velocidad y, si iba muy lanzado, también se sale.
                    if (closing > rearEndDeslotSpeed && Random.value < 0.5f)
                        rear.KnockOff(-outward, closing, rear.Speed * 0.5f);
                    else
                        rear.Bump(rear.Speed * 0.35f, closing);
                }
                else
                {
                    // Empujón: el de delante sale lanzado y rueda suelto un momento; el de detrás se frena.
                    float vFront = front.Speed + closing * 0.8f;
                    front.Bump(vFront, closing, 0.5f);
                    rear.Bump(Mathf.Min(rear.Speed, vFront * 0.9f), closing);
                }
                return;
            }

            // Golpe lateral: en el cruce o por la cola abierta en un derrape.
            float rel = Mathf.Abs(a.Speed - b.Speed) + 0.5f * Mathf.Max(a.Speed, b.Speed) * (a.IsChangingLane || b.IsChangingLane ? 1f : 0.4f);
            SlotCar culprit = a.IsChangingLane ? a : b.IsChangingLane ? b
                : Mathf.Abs(a.SlipAngle) >= Mathf.Abs(b.SlipAngle) ? a : b;
            var victim = culprit == a ? b : a;
            if (rel > sideDeslotSpeed)
            {
                float away = Mathf.Sign(culprit.LaneOffset - victim.LaneOffset);
                culprit.KnockOff(away == 0f ? 1f : away, rel);
                victim.Bump(victim.Speed * 0.7f, rel);
            }
            else
            {
                a.Bump(a.Speed * 0.75f, rel);
                b.Bump(b.Speed * 0.75f, rel);
            }
        }

        /// <summary>Choque de cajas orientadas en planta (teorema de los ejes separadores).</summary>
        static bool Overlap(SlotCar a, SlotCar b)
        {
            Box(a, out var ca, out var fa, out var ra, out var ha);
            Box(b, out var cb, out var fb, out var rb, out var hb);
            var axes = new[] { fa, ra, fb, rb };
            var d = cb - ca;
            foreach (var ax in axes)
            {
                float pa = ha.x * Mathf.Abs(Vector2.Dot(ra, ax)) + ha.y * Mathf.Abs(Vector2.Dot(fa, ax));
                float pb = hb.x * Mathf.Abs(Vector2.Dot(rb, ax)) + hb.y * Mathf.Abs(Vector2.Dot(fb, ax));
                if (Mathf.Abs(Vector2.Dot(d, ax)) > pa + pb) return false;
            }
            return true;
        }

        static void Box(SlotCar car, out Vector2 center, out Vector2 fwd, out Vector2 right, out Vector2 half)
        {
            var t = car.transform;
            var size = car.Spec.Size * t.lossyScale.x;
            Vector3 c = t.TransformPoint(new Vector3(0f, 0f, -car.Spec.Size.z * 0.42f));
            center = new Vector2(c.x, c.z);
            fwd = new Vector2(t.forward.x, t.forward.z).normalized;
            right = new Vector2(fwd.y, -fwd.x);
            // Un poco más estrecha que la carrocería: en recta, carril con carril no se tocan.
            half = new Vector2(size.x * 0.45f, size.z * 0.5f);
        }
    }
}
