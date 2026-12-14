using System;
using RailRush.Cars;
using RailRush.Input;
using RailRush.UI;
using RailRush.Util;
using UnityEngine;
using UnityEngine.XR;

namespace RailRush.Player
{
    /// <summary>
    /// Mando de slot en la mano del jugador (empuñadura de pistola con gatillo de émbolo), unido con un cable
    /// a la toma de la caja de conexiones, como en un circuito real. Va en la mano con la que se acelera;
    /// si no hay mando seguido (sin visor o sin seguimiento), queda colgado del gancho de la caja.
    /// El cable cuelga con su peso y nunca baja del suelo.
    /// El modelo es el mando.glb de Sergio, reducido con Tools/controller_model/import_mando.py
    /// (Resources/RailRush/Controllers/mando_*); si faltara, se monta uno sencillo con primitivas.
    /// </summary>
    public class SlotHandset : MonoBehaviour
    {
        /// <summary>Largo del cable (m). Los de verdad miden 1,5-2,5 m.</summary>
        public const float CableLength = 1.8f;
        public const float CableRadius = 0.0022f;
        const int CableSegments = 40, CableSides = 6;

        // Empuñadura en ejes de la pose de agarre de OpenXR: el eje Z atraviesa el puño (de meñique a pulgar,
        // hacia delante y arriba) y los dedos cierran por el lado -Y. Así la empuñadura va a lo largo de Z, con la
        // cabeza arriba (+Z) y el gatillo por delante (-Y), mirando a la pista; el cable sale por abajo (-Z).
        static readonly Quaternion HandleTilt = Quaternion.Euler(90f, 0f, 0f);
        static readonly Vector3 HandleCenter = new Vector3(0f, 0f, -0.012f);
        const float HandleHalf = 0.055f;
        static Vector3 HandleAxis => HandleTilt * Vector3.up;

        /// <summary>Giro máximo del gatillo de palanca sobre su pasador (grados) con el gatillo a fondo.</summary>
        public const float TriggerMaxAngle = 18f;
        const string ModelFolder = "RailRush/Controllers/";

        /// <summary>Datos de montaje del modelo importado (mando_rig.json).</summary>
        [Serializable]
        class RigData
        {
            public float[] triggerPivot, triggerAxis, cableExit, cableDir, top;
        }

        static Vector3 V(float[] a) => a != null && a.Length >= 3 ? new Vector3(a[0], a[1], a[2]) : Vector3.zero;

        ConnectionBox box;
        PlayerRig rig;
        PlayerRacerInput input;
        Transform trigger;
        Vector3 triggerRest;
        /// <summary>Modelo importado: el gatillo gira sobre este eje (local del gatillo). Cero = mando de primitivas.</summary>
        Vector3 triggerAxis;
        /// <summary>Punto más alto del mando (de él cuelga en el gancho).</summary>
        Vector3 hangTop;
        Transform cableExit;
        Mesh cableMesh;
        GameObject cableGo;
        Transform heldBy;
        readonly Vector3[] pts = new Vector3[CableSegments + 1];
        Vector3[] verts;

        public static SlotHandset Build(ConnectionBox box, PlayerRig rig, PlayerRacerInput input)
        {
            var go = new GameObject("Mando de slot");
            var h = go.AddComponent<SlotHandset>();
            h.box = box;
            h.rig = rig;
            h.input = input;
            h.BuildModel();
            h.BuildCable();
            h.Attach(null);
            return h;
        }

        void BuildModel()
        {
            if (!BuildImportedModel()) BuildPrimitiveModel();
        }

        /// <summary>Mando importado: carcasa con sus materiales y gatillo de palanca que gira en su pasador.</summary>
        bool BuildImportedModel()
        {
            var bodyModel = CarModelLibrary.Load("mando_body", ModelFolder);
            var trigModel = CarModelLibrary.Load("mando_trigger", ModelFolder);
            var rigText = Resources.Load<TextAsset>(ModelFolder + "mando_rig");
            if (bodyModel == null || trigModel == null || rigText == null) return false;
            RigData rigData;
            try { rigData = JsonUtility.FromJson<RigData>(rigText.text); }
            catch (Exception) { return false; }
            if (rigData == null) return false;

            var body = new GameObject("Carcasa");
            body.transform.SetParent(transform, false);
            body.AddComponent<MeshFilter>().sharedMesh = bodyModel.mesh;
            var mats = new Material[bodyModel.materialNames.Length];
            for (int i = 0; i < mats.Length; i++) mats[i] = HandsetMaterial(bodyModel.materialNames[i]);
            body.AddComponent<MeshRenderer>().sharedMaterials = mats;

            trigger = new GameObject("Gatillo").transform;
            trigger.SetParent(transform, false);
            triggerRest = V(rigData.triggerPivot);
            trigger.localPosition = triggerRest;
            triggerAxis = V(rigData.triggerAxis);
            if (triggerAxis.sqrMagnitude < 1e-6f) triggerAxis = Vector3.right;
            var tg = new GameObject("Palanca");
            tg.transform.SetParent(trigger, false);
            tg.AddComponent<MeshFilter>().sharedMesh = trigModel.mesh;
            tg.AddComponent<MeshRenderer>().sharedMaterial = HandsetMaterial("trigger");

            // Salida del cable por el culo, con su manguito de goma.
            Vector3 exit = V(rigData.cableExit), dir = V(rigData.cableDir).normalized;
            if (dir.sqrMagnitude < 0.5f) dir = Vector3.back;
            var boot = MaterialLibrary.Primitive(PrimitiveType.Cylinder, transform, exit + dir * 0.004f,
                new Vector3(0.009f, 0.007f, 0.009f), HandsetMaterial("rubber"), "Manguito");
            boot.transform.localRotation = Quaternion.FromToRotation(Vector3.up, dir);
            cableExit = new GameObject("SalidaCable").transform;
            cableExit.SetParent(transform, false);
            cableExit.localPosition = exit + dir * 0.011f;
            cableExit.localRotation = Quaternion.LookRotation(dir);
            hangTop = V(rigData.top);
            return true;
        }

        /// <summary>Materiales del mando con la paleta de RailRush VR (azul #29A8FF, ámbar #FFB31A, fondo oscuro).</summary>
        static Material HandsetMaterial(string slot)
        {
            switch (slot)
            {
                case "panel": return MaterialLibrary.Lit(new Color(0.161f, 0.659f, 1f), 0.62f);
                case "accent":
                case "trigger": return MaterialLibrary.Lit(new Color(1f, 0.702f, 0.102f), 0.55f);
                case "rubber": return MaterialLibrary.Lit(new Color(0.045f, 0.047f, 0.055f), 0.12f);
                case "chrome": return MaterialLibrary.Lit(new Color(0.78f, 0.8f, 0.83f), 0.85f, 1f);
                case "cap": return MaterialLibrary.Lit(new Color(0.16f, 0.18f, 0.22f), 0.35f);
                default: return MaterialLibrary.Lit(new Color(0.105f, 0.12f, 0.16f), 0.5f);
            }
        }

        /// <summary>Mando de reserva hecho con primitivas (si falta el modelo importado).</summary>
        void BuildPrimitiveModel()
        {
            var body = MaterialLibrary.Lit(new Color(0.07f, 0.075f, 0.085f), 0.35f);
            var grip = MaterialLibrary.Lit(new Color(0.03f, 0.03f, 0.035f), 0.1f);
            var red = MaterialLibrary.Lit(new Color(0.85f, 0.1f, 0.08f), 0.55f);
            var chrome = MaterialLibrary.Lit(new Color(0.75f, 0.77f, 0.8f), 0.85f, 1f);
            var amber = MaterialLibrary.Unlit(new Color(1f, 0.702f, 0.102f));

            Vector3 axis = HandleAxis;
            Vector3 fwd = HandleTilt * Vector3.forward;
            // Empuñadura con goma y cabeza donde va el émbolo del gatillo.
            var handle = MaterialLibrary.Primitive(PrimitiveType.Capsule, transform, HandleCenter,
                new Vector3(0.032f, HandleHalf, 0.036f), grip, "Empuñadura");
            handle.transform.localRotation = HandleTilt;
            var head = MaterialLibrary.Primitive(PrimitiveType.Cube, transform, HandleCenter + axis * (HandleHalf - 0.004f) + fwd * 0.012f,
                new Vector3(0.03f, 0.032f, 0.062f), body, "Cabeza");
            head.transform.localRotation = HandleTilt;
            var band = MaterialLibrary.Primitive(PrimitiveType.Cube, transform, HandleCenter + axis * (HandleHalf - 0.004f) + fwd * 0.012f,
                new Vector3(0.031f, 0.006f, 0.063f), amber, "Franja");
            band.transform.localRotation = HandleTilt;

            // Gatillo de émbolo: barra cromada y tirador rojo que se hunde al acelerar.
            triggerRest = HandleCenter + axis * (HandleHalf - 0.02f) + fwd * 0.036f;
            trigger = new GameObject("Gatillo").transform;
            trigger.SetParent(transform, false);
            trigger.localPosition = triggerRest;
            trigger.localRotation = HandleTilt;
            var rod = MaterialLibrary.Primitive(PrimitiveType.Cylinder, trigger, new Vector3(0f, 0f, -0.008f),
                new Vector3(0.006f, 0.012f, 0.006f), chrome, "Embolo");
            rod.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            MaterialLibrary.Primitive(PrimitiveType.Cube, trigger, new Vector3(0f, -0.01f, 0.004f),
                new Vector3(0.016f, 0.034f, 0.01f), red, "Tirador");

            // Salida del cable por el culo de la empuñadura, con su manguito.
            var boot = MaterialLibrary.Primitive(PrimitiveType.Cylinder, transform, HandleCenter - axis * (HandleHalf + 0.004f),
                new Vector3(0.009f, 0.008f, 0.009f), grip, "Manguito");
            boot.transform.localRotation = HandleTilt;
            cableExit = new GameObject("SalidaCable").transform;
            cableExit.SetParent(transform, false);
            cableExit.localPosition = HandleCenter - axis * (HandleHalf + 0.012f);
            cableExit.localRotation = Quaternion.FromToRotation(Vector3.forward, -axis);
        }

        void BuildCable()
        {
            cableGo = new GameObject("Cable mando");
            cableMesh = new Mesh { name = "CableMando" };
            cableMesh.MarkDynamic();
            int ring = CableSides + 1;
            verts = new Vector3[(CableSegments + 1) * ring];
            var normals = new Vector3[verts.Length];
            var tris = new int[CableSegments * CableSides * 6];
            int t = 0;
            for (int i = 0; i < CableSegments; i++)
                for (int k = 0; k < CableSides; k++)
                {
                    int a = i * ring + k, b = a + 1, c = a + ring, d = c + 1;
                    // Caras hacia fuera (orden de Unity).
                    tris[t++] = a; tris[t++] = b; tris[t++] = c;
                    tris[t++] = b; tris[t++] = d; tris[t++] = c;
                }
            cableMesh.vertices = verts;
            cableMesh.normals = normals;
            cableMesh.triangles = tris;
            cableGo.AddComponent<MeshFilter>().sharedMesh = cableMesh;
            var mr = cableGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = MaterialLibrary.Lit(new Color(0.035f, 0.035f, 0.04f), 0.45f);
        }

        void OnDestroy()
        {
            ShowHandPlaceholder(heldBy, true);
            if (cableGo != null) Destroy(cableGo);
            if (cableMesh != null) Destroy(cableMesh);
        }

        /// <summary>
        /// Pone el mando en la mano que acelera (o en el gancho) y rehace el cable. Lo llama la pantalla de la caja
        /// cada fotograma y justo antes de pintar: el mando puede estar dentro de una mano desactivada y no recibir
        /// sus propios eventos.
        /// </summary>
        public void Refresh()
        {
            if (box == null) return;
            Transform hand = null;
            if (rig != null && input != null)
            {
                var h = input.ActiveHand == XRNode.LeftHand ? rig.LeftHand : rig.RightHand;
                if (h != null && h.gameObject.activeInHierarchy) hand = h;
            }
            if (hand != heldBy) Attach(hand);

            if (trigger != null && input != null)
            {
                if (triggerAxis != Vector3.zero)
                    // Gatillo de palanca: gira sobre el pasador hacia la empuñadura.
                    trigger.localRotation = Quaternion.AngleAxis(TriggerMaxAngle * input.RawTrigger, triggerAxis);
                else
                    trigger.localPosition = triggerRest - (HandleTilt * Vector3.forward) * (0.012f * input.RawTrigger);
            }

            UpdateCable();
        }

        /// <summary>Pasa el mando a una mano (o al gancho de la caja si hand es null).</summary>
        void Attach(Transform hand)
        {
            ShowHandPlaceholder(heldBy, true);
            heldBy = hand;
            if (hand != null)
            {
                transform.SetParent(hand, false);
                transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                ShowHandPlaceholder(hand, false);
            }
            else
            {
                // Colgado del gancho por la cabeza, con la empuñadura hacia abajo.
                transform.SetParent(box.transform, false);
                var rot = Quaternion.FromToRotation(HandleAxis, Vector3.up);
                Vector3 top = triggerAxis != Vector3.zero ? hangTop + HandleAxis * 0.004f : HandleCenter + HandleAxis * (HandleHalf + 0.01f);
                transform.SetLocalPositionAndRotation(box.Hook.localPosition - rot * top, rot);
            }
        }

        /// <summary>El mando provisional de PlayerRig (cápsula y aro) se oculta mientras se lleva el de slot.</summary>
        static void ShowHandPlaceholder(Transform hand, bool show)
        {
            if (hand == null) return;
            foreach (var name in new[] { "Mando", "Anillo" })
            {
                var c = hand.Find(name);
                if (c != null) c.gameObject.SetActive(show);
            }
        }

        void UpdateCable()
        {
            Vector3 a = box.PlayerSocket.position;
            Vector3 ta = box.transform.forward;
            Vector3 b = cableExit.position;
            Vector3 tb = cableExit.forward;
            float floorY = rig != null ? rig.transform.position.y : 0f;
            CablePoints(a, ta, b, tb, CableLength, floorY + CableRadius, pts);

            // Tubo de 6 caras con marcos que se transportan a lo largo del cable (sin giros bruscos).
            int ring = CableSides + 1;
            Vector3 prevN = Vector3.zero;
            for (int i = 0; i <= CableSegments; i++)
            {
                Vector3 tan = i == 0 ? pts[1] - pts[0] : i == CableSegments ? pts[i] - pts[i - 1] : pts[i + 1] - pts[i - 1];
                if (tan.sqrMagnitude < 1e-10f) tan = Vector3.forward;
                tan.Normalize();
                Vector3 n = i == 0 ? Vector3.Cross(tan, Mathf.Abs(tan.y) < 0.9f ? Vector3.up : Vector3.right) : prevN - tan * Vector3.Dot(prevN, tan);
                if (n.sqrMagnitude < 1e-8f) n = Vector3.Cross(tan, Vector3.right);
                n.Normalize();
                prevN = n;
                Vector3 bn = Vector3.Cross(tan, n);
                for (int k = 0; k <= CableSides; k++)
                {
                    float ang = k * Mathf.PI * 2f / CableSides;
                    verts[i * ring + k] = pts[i] + (n * Mathf.Cos(ang) + bn * Mathf.Sin(ang)) * CableRadius;
                }
            }
            cableMesh.vertices = verts;
            cableMesh.RecalculateNormals();
            cableMesh.RecalculateBounds();
        }

        /// <summary>
        /// Puntos de un cable de largo L entre a y b que sale de a en la dirección ta y entra en b desde tb.
        /// Curva de Bézier con la flecha de una catenaria aproximada (s = √(3·D·(L − D)/8)) y sin bajar de minY.
        /// </summary>
        public static void CablePoints(Vector3 a, Vector3 ta, Vector3 b, Vector3 tb, float length, float minY, Vector3[] outPts)
        {
            int n = outPts.Length - 1;
            float d = Vector3.Distance(a, b);
            float sag = d < length ? Mathf.Sqrt(3f * d * (length - d) / 8f) : 0f;
            float lead = Mathf.Min(0.06f, d * 0.3f);
            Vector3 p1 = a + ta.normalized * lead, p2 = b + tb.normalized * lead;
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n, u = 1f - t;
                Vector3 p = u * u * u * a + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * b;
                // La flecha empieza suave en los extremos (el cable sale recto de la toma y del mando).
                float w = 4f * t * u;
                p.y -= sag * w * w * (3f - 2f * w);
                if (p.y < minY) p.y = minY;
                outPts[i] = p;
            }
        }
    }
}
