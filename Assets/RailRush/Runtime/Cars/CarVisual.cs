using RailRush.Util;
using UnityEngine;

namespace RailRush.Cars
{
    /// <summary>
    /// Aspecto del coche: el modelo 3D generado (Tools/car_model) o, si falta, uno provisional con primitivas.
    /// El origen del coche es la guía delantera que va en la ranura; la carrocería queda detrás.
    /// </summary>
    public class CarVisual : MonoBehaviour
    {
        Transform[] wheels;
        public System.Collections.Generic.IReadOnlyList<Transform> Wheels => wheels;
        Renderer laneIndicator;
        // Carrocería que se inclina sobre las ruedas (cabeceo al acelerar/frenar y balanceo en curva).
        Transform bodyShell;
        float pitch, roll;

        /// <summary>Grados de cabeceo por m/s² de aceleración (morro arriba al acelerar).</summary>
        const float PitchPerAccel = 0.3f;
        /// <summary>Grados de balanceo hacia fuera por m/s² de aceleración lateral (unos 3° en el límite).</summary>
        const float RollPerAccel = 0.18f;

        public static CarVisual Build(Transform car, CarSpec spec)
        {
            var root = new GameObject("Modelo").transform;
            root.SetParent(car, false);
            var v = root.gameObject.AddComponent<CarVisual>();
            v.wheelRadius = spec.Size.y * 0.32f;
            if (string.IsNullOrEmpty(spec.model) || !v.BuildFromModel(root, spec)) v.BuildPrimitives(root, spec);
            v.BuildGuide(root);
            return v;
        }

        float wheelRadius;
        float[] wheelSpin;
        Material paintedBase, paintSlotMat;
        CarModelLibrary.ModelData paintData;

        /// <summary>
        /// Cambia el color de la chapa en vivo (taller de pintura del menú). Solo vale para coches construidos con
        /// spec.customPaint; devuelve false si no.
        /// </summary>
        public bool SetPaint(Color color)
        {
            if (paintedBase != null) { CarPaint.Material(paintData, color); return true; }
            if (paintSlotMat != null) { MaterialLibrary.SetColor(paintSlotMat, color); return true; }
            return false;
        }
        float[] wheelAngles;

        static Material MaterialFor(string name, CarSpec spec)
        {
            switch (name)
            {
                case "paint": return MaterialLibrary.Lit(spec.bodyColor, 0.82f, 0.15f);
                case "accent": return MaterialLibrary.Lit(spec.accentColor, 0.78f, 0.1f);
                case "glass": return MaterialLibrary.Lit(new Color(0.05f, 0.08f, 0.12f), 0.95f, 0.4f);
                case "lightFront": return MaterialLibrary.Unlit(new Color(1f, 0.96f, 0.82f));
                case "lightRear": return MaterialLibrary.Unlit(new Color(1f, 0.12f, 0.06f));
                case "chrome": return MaterialLibrary.Lit(new Color(0.78f, 0.78f, 0.8f), 0.85f, 0.9f);
                case "darkRim": return MaterialLibrary.Lit(new Color(0.08f, 0.08f, 0.09f), 0.4f, 0.3f);
                case "white": return MaterialLibrary.Lit(new Color(0.95f, 0.95f, 0.93f), 0.78f, 0.1f);
                case "number": return MaterialLibrary.Lit(new Color(0.04f, 0.04f, 0.05f), 0.6f);
                case "sponsor": return MaterialLibrary.Lit(new Color(0.12f, 0.37f, 0.84f), 0.7f);
                case "tire": return MaterialLibrary.Lit(new Color(0.035f, 0.035f, 0.035f), 0.15f);
                default:
                    // Color fijo del modelo importado: "rgb:RRGGBB".
                    if (name != null && name.StartsWith("rgb:") && ColorUtility.TryParseHtmlString("#" + name.Substring(4), out var c))
                        return MaterialLibrary.Lit(c, 0.55f);
                    return MaterialLibrary.Lit(new Color(0.05f, 0.05f, 0.06f), 0.3f); // dark
            }
        }

        static GameObject MeshObject(string name, Transform parent, CarModelLibrary.Model model, CarSpec spec,
                                     Material paintedTexture = null, Material paintSlot = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = model.mesh;
            var mats = new Material[model.materialNames.Length];
            for (int i = 0; i < mats.Length; i++)
            {
                string n = model.materialNames[i];
                if (n == "texture" && paintedTexture != null) mats[i] = paintedTexture;
                else if (n == "paint" && paintSlot != null) mats[i] = paintSlot;
                else mats[i] = n == "texture" && CarModelLibrary.TexturedMaterial(model.data.texture, model.data.metallicMap, model.data.normalMap) != null
                    ? CarModelLibrary.TexturedMaterial(model.data.texture, model.data.metallicMap, model.data.normalMap)
                    : MaterialFor(n, spec);
            }
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            return go;
        }

        /// <summary>Modelo 3D generado (Tools/car_model). Devuelve false si no está disponible.</summary>
        bool BuildFromModel(Transform root, CarSpec spec)
        {
            var body = CarModelLibrary.Load(spec.model + "_body");
            if (body == null) return false;
            var data = body.data;
            // El origen del coche es la guía: el modelo se desplaza hacia atrás.
            var model = new GameObject("Carroceria").transform;
            model.SetParent(root, false);
            // Escala: el modelo se ajusta al largo del coche (size.z × scale).
            float k = data.length > 0f ? spec.Size.z / data.length : spec.scale;
            model.localScale = Vector3.one * k;
            model.localPosition = new Vector3(0f, 0f, -data.guideZ * k);
            // Taller de pintura: la chapa con textura se repinta (CarPaint); la de color plano lleva su propio material.
            if (spec.customPaint)
            {
                paintedBase = CarPaint.Material(data, spec.paintColor);
                paintData = data;
                if (paintedBase == null)
                {
                    paintSlotMat = new Material(MaterialFor("paint", spec)) { name = "RR_Pintura" };
                    MaterialLibrary.SetColor(paintSlotMat, spec.paintColor);
                }
            }
            bodyShell = MeshObject("Cuerpo", model, body, spec, paintedBase, paintSlotMat).transform;

            wheelRadius = data.wheelRadius > 0f ? data.wheelRadius * k : wheelRadius;
            var list = new System.Collections.Generic.List<Transform>();
            var spin = new System.Collections.Generic.List<float>();
            if (data.wheels != null)
            {
                foreach (var w in data.wheels)
                {
                    var wm = CarModelLibrary.Load(w.mesh);
                    if (wm == null) continue;
                    var pivot = new GameObject("Rueda").transform;
                    pivot.SetParent(model, false);
                    pivot.localPosition = new Vector3(w.x, w.y, w.z);
                    var wheel = MeshObject("Llanta", pivot, wm, spec);
                    // La cara con radios mira hacia +X: las ruedas izquierdas se giran.
                    if (w.x < 0f && !data.wheelsOriented) wheel.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                    list.Add(pivot);
                    spin.Add(w.radius > 0f && data.wheelRadius > 0f ? data.wheelRadius / w.radius : 1f);
                }
            }
            wheels = list.ToArray();
            wheelSpin = spin.ToArray();

            // Si el modelo trae sus propios faros y pilotos (submallas lightFront / lightRear), se usan ésos;
            // si no, se añaden unos pegados al morro y a la cola.
            if (!UseModelLights(bodyShell.GetComponent<MeshRenderer>(), body.materialNames, body.data))
                BuildLights(bodyShell, body.mesh.bounds, k);

            float top = body.mesh.bounds.max.y;
            var ind = MaterialLibrary.Primitive(PrimitiveType.Sphere, root, new Vector3(0f, top * k + 0.02f, -data.guideZ * k), Vector3.one * 0.012f, MaterialLibrary.Unlit(new Color(1f, 0.8f, 0.1f)), "IndicadorCarril");
            laneIndicator = ind.GetComponent<Renderer>();
            laneIndicator.enabled = false;
            return true;
        }

        /// <summary>Modelo provisional con primitivas (si falta el modelo 3D).</summary>
        void BuildPrimitives(Transform root, CarSpec spec)
        {
            var v = this;

            Vector3 size = spec.Size;
            float w = size.x, h = size.y, l = size.z;
            float back = -l * 0.42f; // centro de la carrocería, detrás de la guía
            var bodyMat = MaterialLibrary.Lit(spec.bodyColor, 0.75f, 0.1f);
            var accentMat = MaterialLibrary.Lit(spec.accentColor, 0.6f);
            var darkMat = MaterialLibrary.Lit(new Color(0.05f, 0.05f, 0.06f), 0.2f);
            var glassMat = MaterialLibrary.Lit(new Color(0.08f, 0.12f, 0.18f), 0.9f, 0.2f);
            var tireMat = MaterialLibrary.Lit(new Color(0.03f, 0.03f, 0.03f), 0.1f);
            var rimMat = MaterialLibrary.Lit(new Color(0.75f, 0.75f, 0.78f), 0.8f, 0.8f);

            float wheelR = h * 0.32f;
            float bodyY = wheelR + h * 0.18f;

            // Chasis y carrocería.
            MaterialLibrary.Primitive(PrimitiveType.Cube, root, new Vector3(0f, bodyY, back), new Vector3(w * 0.92f, h * 0.36f, l * 0.96f), bodyMat, "Carroceria");
            MaterialLibrary.Primitive(PrimitiveType.Cube, root, new Vector3(0f, bodyY + h * 0.05f, back + l * 0.36f), new Vector3(w * 0.8f, h * 0.28f, l * 0.3f), bodyMat, "Morro");
            MaterialLibrary.Primitive(PrimitiveType.Cube, root, new Vector3(0f, bodyY + h * 0.2f, back), new Vector3(w * 0.12f, h * 0.02f, l * 0.98f), accentMat, "Franja");
            // Cabina.
            MaterialLibrary.Primitive(PrimitiveType.Sphere, root, new Vector3(0f, bodyY + h * 0.26f, back - l * 0.05f), new Vector3(w * 0.6f, h * 0.38f, l * 0.36f), glassMat, "Cabina");
            // Alerón.
            MaterialLibrary.Primitive(PrimitiveType.Cube, root, new Vector3(0f, bodyY + h * 0.42f, back - l * 0.44f), new Vector3(w * 0.98f, h * 0.05f, l * 0.1f), accentMat, "Aleron");
            MaterialLibrary.Primitive(PrimitiveType.Cube, root, new Vector3(-w * 0.35f, bodyY + h * 0.28f, back - l * 0.44f), new Vector3(w * 0.05f, h * 0.3f, l * 0.06f), darkMat, "SoporteI");
            MaterialLibrary.Primitive(PrimitiveType.Cube, root, new Vector3(w * 0.35f, bodyY + h * 0.28f, back - l * 0.44f), new Vector3(w * 0.05f, h * 0.3f, l * 0.06f), darkMat, "SoporteD");
            // Guía (la "quilla" que va en la ranura).
            MaterialLibrary.Primitive(PrimitiveType.Cube, root, new Vector3(0f, wheelR * 0.4f, 0f), new Vector3(w * 0.06f, h * 0.35f, l * 0.12f), darkMat, "Guia");

            // Ruedas.
            v.wheels = new Transform[4];
            float wz0 = back + l * 0.3f, wz1 = back - l * 0.3f;
            Vector3[] wheelPos =
            {
                new Vector3(-w * 0.5f, wheelR, wz0), new Vector3(w * 0.5f, wheelR, wz0),
                new Vector3(-w * 0.5f, wheelR, wz1), new Vector3(w * 0.5f, wheelR, wz1),
            };
            for (int i = 0; i < 4; i++)
            {
                var pivot = new GameObject("Rueda" + i).transform;
                pivot.SetParent(root, false);
                pivot.localPosition = wheelPos[i];
                var tire = MaterialLibrary.Primitive(PrimitiveType.Cylinder, pivot, Vector3.zero, new Vector3(wheelR * 2f, w * 0.1f, wheelR * 2f), tireMat, "Neumatico");
                tire.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                var rim = MaterialLibrary.Primitive(PrimitiveType.Cylinder, pivot, new Vector3(Mathf.Sign(wheelPos[i].x) * w * 0.02f, 0f, 0f), new Vector3(wheelR * 1.1f, w * 0.09f, wheelR * 1.1f), rimMat, "Llanta");
                rim.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                v.wheels[i] = pivot;
            }

            // Indicador de cambio de carril preparado (encima del coche).
            var ind = MaterialLibrary.Primitive(PrimitiveType.Sphere, root, new Vector3(0f, h * 1.6f, back), Vector3.one * h * 0.4f, MaterialLibrary.Unlit(new Color(1f, 0.8f, 0.1f)), "IndicadorCarril");
            v.laneIndicator = ind.GetComponent<Renderer>();
            v.laneIndicator.enabled = false;
        }

        Transform guide;

        // Luces: faros delanteros y pilotos traseros (se apagan si el coche se sale: pierde corriente).
        Renderer[] headLights = new Renderer[0];
        Renderer[] tailLights = new Renderer[0];
        Material headOn, headOff, tailOn, tailBrake, tailOff;
        int lightState = -1;

        /// <summary>Faros y pilotos pegados al morro y a la cola del modelo (en unidades del modelo, escala k).</summary>
        void BuildLights(Transform shell, Bounds b, float k)
        {
            EnsureLightMaterials();

            float inv = 1f / Mathf.Max(1e-5f, k);
            float len = b.size.z, w = b.size.x, h = b.size.y;
            float y = b.min.y + h * 0.42f;
            // Algo metidos en la carrocería para que asomen aunque el morro sea redondeado.
            float zFront = b.max.z - len * 0.035f;
            float zRear = b.min.z + len * 0.03f;
            float xFront = w * 0.31f, xRear = w * 0.33f;
            var headSize = new Vector3(0.0075f, 0.0045f, 0.006f) * inv;
            var tailSize = new Vector3(0.0085f, 0.0035f, 0.005f) * inv;

            headLights = new Renderer[2];
            tailLights = new Renderer[2];
            for (int i = 0; i < 2; i++)
            {
                float sx = i == 0 ? -1f : 1f;
                headLights[i] = MaterialLibrary.Primitive(PrimitiveType.Cube, shell, new Vector3(sx * xFront, y, zFront), headSize, headOn, "Faro").GetComponent<Renderer>();
                tailLights[i] = MaterialLibrary.Primitive(PrimitiveType.Cube, shell, new Vector3(sx * xRear, y, zRear), tailSize, tailOn, "Piloto").GetComponent<Renderer>();
            }
        }

        // Luces que son submallas del propio modelo.
        MeshRenderer modelLightRenderer;
        int[] modelHeadSlots = new int[0], modelTailSlots = new int[0];

        bool UseModelLights(MeshRenderer r, string[] names, CarModelLibrary.ModelData data = null)
        {
            var head = new System.Collections.Generic.List<int>();
            var tail = new System.Collections.Generic.List<int>();
            for (int i = 0; i < names.Length; i++)
            {
                if (names[i] == "lightFront") head.Add(i);
                else if (names[i] == "lightRear") tail.Add(i);
            }
            if (head.Count == 0 || tail.Count == 0) return false;
            EnsureLightMaterials();
            // Modelos con mapa de emisión (Filigrana GT): los faros son parte de la textura y brillan con ella.
            var baseMat = data != null && !string.IsNullOrEmpty(data.emissionMap)
                ? (paintedBase != null ? paintedBase : CarModelLibrary.TexturedMaterial(data.texture, data.metallicMap, data.normalMap)) : null;
            var hOn = CarModelLibrary.GlowMaterial(data, new Color(1.6f, 1.5f, 1.3f), paintedBase);
            var tOn = CarModelLibrary.GlowMaterial(data, new Color(1.1f, 1.1f, 1.1f), paintedBase);
            var tBrake = CarModelLibrary.GlowMaterial(data, new Color(2.6f, 2.4f, 2.4f), paintedBase);
            if (baseMat != null && hOn != null && tOn != null && tBrake != null)
            {
                headOn = hOn; headOff = baseMat;
                tailOn = tOn; tailBrake = tBrake; tailOff = baseMat;
            }
            modelLightRenderer = r;
            modelHeadSlots = head.ToArray();
            modelTailSlots = tail.ToArray();
            return true;
        }

        void EnsureLightMaterials()
        {
            if (headOn != null) return;
            headOn = MaterialLibrary.Unlit(new Color(1f, 0.95f, 0.8f));
            headOff = MaterialLibrary.Lit(new Color(0.55f, 0.55f, 0.5f), 0.9f);
            tailOn = MaterialLibrary.Unlit(new Color(0.85f, 0.05f, 0.03f));
            tailBrake = MaterialLibrary.Unlit(new Color(1f, 0.25f, 0.18f));
            tailOff = MaterialLibrary.Lit(new Color(0.25f, 0.03f, 0.03f), 0.8f);
        }

        void UpdateLights(SlotCar car)
        {
            // 0 = apagadas (fuera de la ranura, sin corriente), 1 = encendidas, 2 = frenando.
            int state = car.State != CarState.OnTrack ? 0 : car.LongitudinalAccel < -2.5f ? 2 : 1;
            if (state == lightState) return;
            lightState = state;
            foreach (var r in headLights) r.sharedMaterial = state == 0 ? headOff : headOn;
            foreach (var r in tailLights) r.sharedMaterial = state == 0 ? tailOff : state == 2 ? tailBrake : tailOn;
            if (modelLightRenderer != null)
            {
                var mats = modelLightRenderer.sharedMaterials;
                foreach (int i in modelHeadSlots) mats[i] = state == 0 ? headOff : headOn;
                foreach (int i in modelTailSlots) mats[i] = state == 0 ? tailOff : state == 2 ? tailBrake : tailOn;
                modelLightRenderer.sharedMaterials = mats;
            }
        }

        /// <summary>
        /// Guía pivotante bajo el morro, como la de un Scalextric: pala negra que entra en la ranura
        /// y dos trencillas de cobre que rozan las pletinas metálicas de la pista.
        /// El origen del coche es el centro de la guía.
        /// </summary>
        void BuildGuide(Transform root)
        {
            guide = new GameObject("Guia").transform;
            guide.SetParent(root, false);
            var black = MaterialLibrary.Lit(new Color(0.06f, 0.06f, 0.07f), 0.35f);
            var copper = MaterialLibrary.Lit(new Color(0.85f, 0.47f, 0.26f), 0.55f, 0.85f);
            // Pala que va dentro de la ranura (baja por debajo de la superficie de la pista).
            MaterialLibrary.Primitive(PrimitiveType.Cube, guide, new Vector3(0f, -0.0008f, 0.0015f), new Vector3(0.0011f, 0.0072f, 0.011f), black, "Pala");
            // Placa redonda y eje del pivote.
            MaterialLibrary.Primitive(PrimitiveType.Cylinder, guide, new Vector3(0f, 0.0034f, 0f), new Vector3(0.011f, 0.0005f, 0.011f), black, "Placa");
            MaterialLibrary.Primitive(PrimitiveType.Cylinder, guide, new Vector3(0f, 0.0058f, 0f), new Vector3(0.003f, 0.002f, 0.003f), black, "Eje");
            // Trencillas: salen de la placa y se apoyan planas sobre las pletinas, hacia atrás.
            foreach (float sx in new[] { -1f, 1f })
            {
                var braid = MaterialLibrary.Primitive(PrimitiveType.Cube, guide, new Vector3(sx * 0.0040f, 0.0012f, -0.0025f), new Vector3(0.0030f, 0.0005f, 0.0135f), copper, "Trencilla");
                braid.transform.localRotation = Quaternion.Euler(-9f, 0f, 0f); // más alta delante, pegada a la pista detrás
                MaterialLibrary.Primitive(PrimitiveType.Cube, guide, new Vector3(sx * 0.0040f, 0.0030f, 0.0040f), new Vector3(0.0032f, 0.0012f, 0.0030f), copper, "TrencillaPliegue");
            }
        }

        public void Animate(SlotCar car, float dt)
        {
            // La guía sigue a la ranura aunque la carrocería derrape.
            if (guide != null)
                guide.localRotation = car.State == CarState.OnTrack ? Quaternion.Euler(0f, car.SlipAngle, 0f) : Quaternion.identity;

            // Inercia de la carrocería: cabecea y se balancea sobre las ruedas, sin mover la guía.
            if (bodyShell != null)
            {
                bool on = car.State == CarState.OnTrack;
                float targetPitch = on ? Mathf.Clamp(-car.LongitudinalAccel * PitchPerAccel, -3f, 3f) : 0f;
                // Euler z + sube el lado derecho; en curva a la izquierda (lateral +) el lado de fuera es el derecho.
                float targetRoll = on ? Mathf.Clamp(-car.LateralAccel * RollPerAccel, -4f, 4f) : 0f;
                float a = 1f - Mathf.Exp(-12f * dt);
                pitch = Mathf.Lerp(pitch, targetPitch, a);
                roll = Mathf.Lerp(roll, targetRoll, a);
                bodyShell.localRotation = Quaternion.Euler(pitch, 0f, roll);
            }

            UpdateLights(car);

            float turn = car.Speed / Mathf.Max(0.001f, wheelRadius) * Mathf.Rad2Deg * dt;
            if (wheelAngles == null || wheelAngles.Length != wheels.Length) wheelAngles = new float[wheels.Length];
            for (int i = 0; i < wheels.Length; i++)
            {
                // Las ruedas pequeñas giran más deprisa (karts y coches con ruedas de distinto tamaño).
                float f = wheelSpin != null && i < wheelSpin.Length ? wheelSpin[i] : 1f;
                wheelAngles[i] = (wheelAngles[i] + turn * f) % 360f;
                wheels[i].localRotation = Quaternion.Euler(wheelAngles[i], 0f, 0f);
            }

            bool showIndicator = car.LaneChangeArmed && car.State == CarState.OnTrack;
            if (showIndicator)
            {
                // Parpadeo suave para que se vea de reojo.
                showIndicator = Mathf.Repeat(Time.time * 3f, 1f) < 0.65f;
            }
            laneIndicator.enabled = showIndicator;
        }
    }
}
