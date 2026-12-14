using System.Collections.Generic;
using RailRush.Cars;
using RailRush.Track;
using RailRush.Util;
using UnityEngine;

namespace RailRush.Race
{
    /// <summary>
    /// Comisario de pista: un dron que espera en su helipuerto junto a la pista. Cuando un coche se sale,
    /// despega, vuela hasta él, lo engancha con su cable, lo lleva colgando hasta la ranura donde se salió,
    /// lo deja en su carril y vuelve a casa (o va a por el siguiente). Todo el viaje es la penalización
    /// por salirse: unos 2,5 s, como pide el diseño.
    ///
    /// Vive en los ejes locales de la pista, así que funciona igual en la mesa virtual y en una mesa real.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class TrackMarshal : MonoBehaviour
    {
        enum Phase { Parked, TakeOff, ToCar, Hook, Carry, Lower, Return, Land }

        [Tooltip("Velocidad de crucero (m/s, en metros de la pista).")]
        public float cruiseSpeed = 1.8f;
        [Tooltip("Altura de vuelo sobre la mesa (m).")]
        public float cruiseHeight = 0.32f;

        static readonly Color EyeIdle = new Color(0.161f, 0.659f, 1f);     // #29A8FF
        static readonly Color EyeBusy = new Color(1f, 0.702f, 0.102f);     // #FFB31A
        /// <summary>Del centro de la esfera a su parte de abajo (modelo de 20 cm de ancho).</summary>
        const float BellyDrop = 0.029f;
        /// <summary>Cable entre la panza del dron y el techo del coche.</summary>
        const float Tether = 0.03f;

        readonly Queue<SlotCar> queue = new Queue<SlotCar>();
        readonly List<SlotCar> cars = new List<SlotCar>();
        Transform drone, model;
        readonly List<Transform> rotors = new List<Transform>();
        Material eyeMat;
        LineRenderer cable;
        AudioSource buzz;
        Vector3 padPos;
        Phase phase = Phase.Parked;
        SlotCar target;
        Vector3 legFrom, legTo;
        float legT, legDur, legArc;
        Quaternion carFromRot;
        float rotorSpeed;          // vueltas por segundo
        Vector3 lastPos, velocity;
        float heading;

        /// <summary>Crea el dron y su helipuerto en <paramref name="pad"/> (x, z locales de la pista), a la altura <paramref name="padY"/> (suelo del escenario).</summary>
        public static TrackMarshal Build(Transform trackRoot, Vector2 pad, float padY = 0f)
        {
            var go = new GameObject("Comisario de pista");
            go.transform.SetParent(trackRoot, false);
            var m = go.AddComponent<TrackMarshal>();
            m.padPos = new Vector3(pad.x, padY, pad.y);
            m.BuildPad(go.transform);
            m.BuildModel();
            m.drone.localPosition = m.ParkedPosition;
            m.lastPos = m.drone.localPosition;
            return m;
        }

        /// <summary>El comisario atiende a este coche cuando se salga.</summary>
        public void Watch(SlotCar car)
        {
            if (car == null || cars.Contains(car)) return;
            cars.Add(car);
            car.MarshalRecovery = true;
            car.Deslotted += OnDeslotted;
        }

        void OnDestroy()
        {
            if (eyeMat != null) Destroy(eyeMat);
            foreach (var c in cars)
            {
                if (c == null) continue;
                c.Deslotted -= OnDeslotted;
                c.MarshalRecovery = false;
                if (c.IsCarried) c.MarshalRelease();
            }
        }

        void OnDeslotted(SlotCar car)
        {
            if (!queue.Contains(car) && car != target) queue.Enqueue(car);
        }

        /// <summary>Alto de la base del helipuerto (encima van el aro y el centro, 1,5 mm más cada uno).</summary>
        const float PadBase = 0.008f;
        Vector3 ParkedPosition => padPos + Vector3.up * (BellyDrop + PadBase + 0.004f);

        // ------------------------------------------------------------------ construcción

        void BuildPad(Transform parent)
        {
            var pad = new GameObject("Helipuerto").transform;
            pad.SetParent(parent, false);
            pad.localPosition = padPos;
            const float r = TrackScenery.HelipadRadius;
            var concrete = MaterialLibrary.Lit(new Color(0.2f, 0.21f, 0.23f), 0.3f);
            var amber = MaterialLibrary.Lit(EyeBusy, 0.4f);
            var white = MaterialLibrary.Lit(new Color(0.92f, 0.92f, 0.9f), 0.3f);
            // Capas con escalones de 1,5 mm: con solo medio milímetro entre caras, en el visor (mesa a 1-3 m) parpadeaban
            // unas sobre otras y con el césped del tablero.
            MaterialLibrary.Primitive(PrimitiveType.Cylinder, pad, new Vector3(0f, PadBase * 0.5f, 0f), new Vector3(r * 2f, PadBase * 0.5f, r * 2f), concrete, "Base");
            MaterialLibrary.Primitive(PrimitiveType.Cylinder, pad, new Vector3(0f, (PadBase + 0.0015f) * 0.5f, 0f), new Vector3(r * 1.8f, (PadBase + 0.0015f) * 0.5f, r * 1.8f), amber, "Aro");
            MaterialLibrary.Primitive(PrimitiveType.Cylinder, pad, new Vector3(0f, (PadBase + 0.003f) * 0.5f, 0f), new Vector3(r * 1.62f, (PadBase + 0.003f) * 0.5f, r * 1.62f), concrete, "Centro");
            // Una "H" de helipuerto.
            float hy = PadBase + 0.003f + 0.001f;
            MaterialLibrary.Primitive(PrimitiveType.Cube, pad, new Vector3(-0.03f, hy, 0f), new Vector3(0.012f, 0.002f, 0.08f), white, "H");
            MaterialLibrary.Primitive(PrimitiveType.Cube, pad, new Vector3(0.03f, hy, 0f), new Vector3(0.012f, 0.002f, 0.08f), white, "H");
            MaterialLibrary.Primitive(PrimitiveType.Cube, pad, new Vector3(0f, hy, 0f), new Vector3(0.06f, 0.002f, 0.012f), white, "H");
        }

        void BuildModel()
        {
            drone = new GameObject("Dron").transform;
            drone.SetParent(transform, false);
            model = new GameObject("Modelo").transform;
            model.SetParent(drone, false);
            eyeMat = new Material(MaterialLibrary.Unlit(EyeIdle)) { name = "RR_Dron_Ojo" };

            var body = CarModelLibrary.Load("drone_body", "RailRush/Drone/");
            if (body != null)
            {
                AddMesh(model, body, "Cuerpo");
                foreach (var w in body.data.wheels ?? new CarModelLibrary.WheelData[0])
                {
                    var rm = CarModelLibrary.Load(w.mesh, "RailRush/Drone/");
                    if (rm == null) continue;
                    var rotor = new GameObject("Rotor").transform;
                    rotor.SetParent(model, false);
                    rotor.localPosition = new Vector3(w.x, w.y, w.z);
                    AddMesh(rotor, rm, "Palas");
                    rotors.Add(rotor);
                }
            }
            else
            {
                // Sin el modelo (no debería pasar): una esfera con tres brazos.
                var white = MaterialLibrary.Lit(Color.white, 0.7f);
                MaterialLibrary.Primitive(PrimitiveType.Sphere, model, Vector3.zero, Vector3.one * 0.058f, white, "Cuerpo");
                Debug.LogWarning("[RailRush] Falta el modelo del dron (Resources/RailRush/Drone).");
            }

            // Cable con el gancho, oculto hasta que engancha un coche.
            cable = new GameObject("Cable").AddComponent<LineRenderer>();
            cable.transform.SetParent(drone, false);
            cable.useWorldSpace = false;
            cable.positionCount = 2;
            cable.widthMultiplier = 0.0015f;
            cable.sharedMaterial = MaterialLibrary.Unlit(new Color(0.08f, 0.08f, 0.09f));
            cable.enabled = false;

            buzz = drone.gameObject.AddComponent<AudioSource>();
            buzz.clip = ProceduralAudio.DroneBuzz;
            buzz.loop = true;
            buzz.spatialBlend = 1f;
            buzz.minDistance = 0.3f;
            buzz.maxDistance = 6f;
            buzz.rolloffMode = AudioRolloffMode.Linear;
            buzz.volume = 0f;
            buzz.playOnAwake = false;
        }

        void AddMesh(Transform parent, CarModelLibrary.Model m, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = m.mesh;
            var mats = new Material[m.materialNames.Length];
            for (int i = 0; i < mats.Length; i++)
                mats[i] = m.materialNames[i] == "texture"
                    ? CarModelLibrary.TexturedMaterial(m.data.texture, null, null, "RailRush/Drone/") ?? MaterialFor("white")
                    : MaterialFor(m.materialNames[i]);
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
        }

        Material MaterialFor(string slot)
        {
            switch (slot)
            {
                case "accent": return MaterialLibrary.Lit(EyeBusy, 0.75f);                       // franja ámbar de comisario
                case "dark": return MaterialLibrary.Lit(new Color(0.11f, 0.12f, 0.14f), 0.55f);
                case "metal": return MaterialLibrary.Lit(new Color(0.62f, 0.64f, 0.68f), 0.7f, 0.8f);
                case "blade": return MaterialLibrary.Lit(new Color(0.06f, 0.06f, 0.07f), 0.5f);
                case "eye": return eyeMat;
                default: return MaterialLibrary.Lit(new Color(0.94f, 0.94f, 0.92f), 0.8f);       // blanco brillante
            }
        }

        // ------------------------------------------------------------------ vuelo

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            switch (phase)
            {
                case Phase.Parked:
                    drone.localPosition = ParkedPosition;
                    if (NextCar()) StartLeg(Phase.TakeOff, drone.localPosition, drone.localPosition + Vector3.up * 0.06f, 0f, 0.25f);
                    break;
                case Phase.TakeOff:
                    if (Fly(dt)) StartLeg(Phase.ToCar, drone.localPosition, HookPoint(target), cruiseHeight, -1f);
                    break;
                case Phase.ToCar:
                    if (!TargetStillOff()) { GoNext(); break; }
                    legTo = HookPoint(target); // el coche puede seguir rodando
                    if (Fly(dt))
                    {
                        StartLeg(Phase.Hook, drone.localPosition, drone.localPosition, 0f, 0.22f);
                    }
                    break;
                case Phase.Hook:
                    if (!TargetStillOff()) { GoNext(); break; }
                    if (Fly(dt))
                    {
                        // Engancha: el coche deja la física y cuelga del cable.
                        carFromRot = Quaternion.Inverse(transform.rotation) * target.transform.rotation;
                        if (!target.MarshalPickUp()) { GoNext(); break; }
                        StartLeg(Phase.Carry, drone.localPosition, DropPoint(target), cruiseHeight * 0.8f, -1f);
                    }
                    break;
                case Phase.Carry:
                    if (target == null || !target.IsCarried) { GoNext(); break; }
                    bool arrived = Fly(dt);
                    HoldCar(Mathf.Clamp01(legT));
                    if (arrived) StartLeg(Phase.Lower, drone.localPosition, DropPoint(target) + Vector3.down * 0.012f, 0f, 0.2f);
                    break;
                case Phase.Lower:
                    if (target == null || !target.IsCarried) { GoNext(); break; }
                    bool down = Fly(dt);
                    HoldCar(1f);
                    if (down)
                    {
                        target.MarshalRelease();
                        target = null;
                        GoNext();
                    }
                    break;
                case Phase.Return:
                    if (NextCar()) { StartLeg(Phase.ToCar, drone.localPosition, HookPoint(target), cruiseHeight, -1f); break; }
                    if (Fly(dt)) StartLeg(Phase.Land, drone.localPosition, ParkedPosition, 0f, 0.35f);
                    break;
                case Phase.Land:
                    if (NextCar()) { StartLeg(Phase.ToCar, drone.localPosition, HookPoint(target), cruiseHeight, -1f); break; }
                    if (Fly(dt)) phase = Phase.Parked;
                    break;
            }

            UpdateLook(dt);
        }

        bool NextCar()
        {
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                if (c != null && c.State == CarState.Off)
                {
                    target = c;
                    return true;
                }
            }
            return false;
        }

        bool TargetStillOff() => target != null && target.State == CarState.Off;

        void GoNext()
        {
            if (target != null && target.IsCarried) target.MarshalRelease();
            target = null;
            if (NextCar()) StartLeg(Phase.ToCar, drone.localPosition, HookPoint(target), cruiseHeight, -1f);
            else
            {
                var above = ParkedPosition + Vector3.up * 0.06f;
                StartLeg(Phase.Return, drone.localPosition, above, cruiseHeight * 0.6f, -1f);
            }
        }

        /// <summary>Tramo de vuelo de a a b con un arco de altura; duración fija o (si es &lt; 0) según la distancia.</summary>
        void StartLeg(Phase p, Vector3 a, Vector3 b, float arcHeight, float duration)
        {
            phase = p;
            legFrom = a;
            legTo = b;
            legT = 0f;
            float dist = Vector3.Distance(a, b);
            legDur = duration > 0f ? duration : Mathf.Clamp(dist / cruiseSpeed, 0.45f, 1.3f);
            // Altura extra en el centro del arco para volar a la altura de crucero (sin bajar de la línea recta).
            legArc = Mathf.Max(0f, arcHeight - Mathf.Max(a.y, b.y));
        }

        /// <summary>Avanza el tramo; true al llegar.</summary>
        bool Fly(float dt)
        {
            legT += dt / legDur;
            float u = Mathf.Clamp01(legT);
            float e = u * u * (3f - 2f * u);
            var p = Vector3.Lerp(legFrom, legTo, e);
            p.y += Mathf.Sin(u * Mathf.PI) * legArc;
            drone.localPosition = p;
            return u >= 1f;
        }

        /// <summary>Punto del dron para enganchar el coche: sobre el centro de su carrocería.</summary>
        Vector3 HookPoint(SlotCar car)
        {
            Vector3 center = transform.InverseTransformPoint(car.transform.TransformPoint(car.BodyCenter));
            return center + Vector3.up * (car.Spec.Size.y * 0.5f + Tether + BellyDrop);
        }

        /// <summary>Punto del dron para dejar el coche en su ranura.</summary>
        Vector3 DropPoint(SlotCar car)
        {
            Vector3 center = car.RecoverPosition + car.RecoverRotation * car.BodyCenter;
            return center + Vector3.up * (car.Spec.Size.y * 0.5f + Tether + BellyDrop + 0.012f);
        }

        /// <summary>El coche cuelga bajo el dron y se va enderezando hacia su orientación en la pista.</summary>
        void HoldCar(float u)
        {
            if (target == null) return;
            var rot = Quaternion.Slerp(carFromRot, target.RecoverRotation, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u * 1.4f)));
            // Un ligero balanceo al colgar del cable.
            float sway = Mathf.Sin(Time.time * 7f) * 4f * (1f - u);
            rot = Quaternion.AngleAxis(sway, Vector3.right) * rot;
            Vector3 center = drone.localPosition + Vector3.down * (BellyDrop + Tether + target.Spec.Size.y * 0.5f);
            target.SetCarriedPose(center - rot * target.BodyCenter, rot);
        }

        void UpdateLook(float dt)
        {
            var pos = drone.localPosition;
            var v = (pos - lastPos) / dt;
            lastPos = pos;
            velocity = Vector3.Lerp(velocity, v, 1f - Mathf.Exp(-8f * dt));

            // Mira hacia donde va; se inclina hacia delante al acelerar, como un dron de verdad.
            var flat = new Vector3(velocity.x, 0f, velocity.z);
            if (flat.magnitude > 0.05f)
                heading = Mathf.LerpAngle(heading, Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg, 1f - Mathf.Exp(-6f * dt));
            float tilt = Mathf.Clamp(flat.magnitude * 12f, 0f, 22f);
            bool flying = phase != Phase.Parked;
            float hover = flying ? Mathf.Sin(Time.time * 2.3f) * 0.003f : 0f;
            model.localPosition = new Vector3(0f, hover, 0f);
            model.localRotation = Quaternion.Euler(0f, heading, 0f) * Quaternion.Euler(tilt, 0f, 0f);

            // Rotores, ojo y sonido.
            float targetSpin = flying ? (target != null && target.IsCarried ? 32f : 26f) : 0f;
            rotorSpeed = Mathf.MoveTowards(rotorSpeed, targetSpin, (flying ? 60f : 18f) * dt);
            for (int i = 0; i < rotors.Count; i++)
                rotors[i].Rotate(0f, (i == 1 || i == 2 ? -1f : 1f) * rotorSpeed * 360f * dt, 0f, Space.Self);
            var eye = target != null ? EyeBusy : EyeIdle;
            if (target != null) eye *= 0.75f + 0.25f * Mathf.Sin(Time.time * 12f); // parpadeo en servicio
            if (eyeMat.HasProperty("_BaseColor")) eyeMat.SetColor("_BaseColor", eye);

            float level = rotorSpeed / 32f;
            if (level > 0.01f && !buzz.isPlaying) buzz.Play();
            buzz.volume = 0.22f * level;
            buzz.pitch = 0.6f + 0.5f * level;
            if (level <= 0.01f && buzz.isPlaying) buzz.Stop();

            // Cable hasta el techo del coche.
            bool hooked = target != null && target.IsCarried;
            cable.enabled = hooked;
            if (hooked)
            {
                cable.SetPosition(0, model.localPosition + Vector3.down * BellyDrop);
                cable.SetPosition(1, Vector3.down * (BellyDrop + Tether));
            }
        }
    }
}
