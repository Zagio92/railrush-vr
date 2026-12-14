using System;
using System.Collections.Generic;
using RailRush.Cars;
using RailRush.Input;
using RailRush.Util;
using UnityEngine;

namespace RailRush.Player
{
    /// <summary>
    /// Mando virtual con el modelo del mando de Meta Quest 3 (Touch Plus, de WebXR Input Profiles, licencia MIT; ver
    /// Tools/controller_model/import_controllers.py). Va colgado de la mano de PlayerRig, que sigue la pose de agarre de
    /// OpenXR (la misma que usa el modelo). Gatillo, agarre, botones y joystick se mueven con el mando real.
    /// </summary>
    public class QuestControllerModel : MonoBehaviour
    {
        const string Folder = "RailRush/Controllers/";
        const float StickTilt = 20f;

        [Serializable] class Pose { public float px, py, pz, rx, ry, rz, rw; }
        [Serializable] class Part { public string mesh; public string input; public Pose min; public Pose max; }
        [Serializable] class Rig { public Part[] parts; }

        struct Moving
        {
            public Transform t;
            public string input;
            public Vector3 p0, p1;
            public Quaternion r0, r1;
        }

        readonly List<Moving> parts = new List<Moving>();
        bool left;

        /// <summary>Crea el modelo dentro de <paramref name="parent"/>. Devuelve null si faltan los recursos.</summary>
        public static QuestControllerModel Build(Transform parent, bool leftHand, string name)
        {
            string hand = leftHand ? "left" : "right";
            var body = CarModelLibrary.Load($"quest_{hand}_body", Folder);
            var rigText = Resources.Load<TextAsset>(Folder + $"quest_{hand}_rig");
            if (body == null || rigText == null) return null;
            Rig rig;
            try { rig = JsonUtility.FromJson<Rig>(rigText.text); }
            catch (Exception e)
            {
                Debug.LogWarning("[RailRush] Mando de Quest no válido: " + e.Message);
                return null;
            }

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var model = go.AddComponent<QuestControllerModel>();
            model.left = leftHand;
            var mat = CarModelLibrary.TexturedMaterial(body.data.texture, null, null, Folder)
                      ?? MaterialLibrary.Lit(new Color(0.9f, 0.9f, 0.9f), 0.45f);
            AddMesh(go.transform, body.mesh, mat, "Carcasa");
            foreach (var p in rig.parts ?? new Part[0])
            {
                var m = CarModelLibrary.Load(p.mesh, Folder);
                if (m == null || p.min == null || p.max == null) continue;
                var pivot = new GameObject(p.input).transform;
                pivot.SetParent(go.transform, false);
                var mv = new Moving
                {
                    t = pivot,
                    input = p.input,
                    p0 = new Vector3(p.min.px, p.min.py, p.min.pz),
                    p1 = new Vector3(p.max.px, p.max.py, p.max.pz),
                    r0 = Norm(new Quaternion(p.min.rx, p.min.ry, p.min.rz, p.min.rw)),
                    r1 = Norm(new Quaternion(p.max.rx, p.max.ry, p.max.rz, p.max.rw)),
                };
                pivot.SetLocalPositionAndRotation(mv.p0, mv.r0);
                AddMesh(pivot, m.mesh, mat, "Pieza");
                model.parts.Add(mv);
            }
            return model;
        }

        static Quaternion Norm(Quaternion q)
        {
            float n = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            return n < 1e-6f ? Quaternion.identity : new Quaternion(q.x / n, q.y / n, q.z / n, q.w / n);
        }

        static void AddMesh(Transform parent, Mesh mesh, Material mat, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void LateUpdate()
        {
            if (!XRControllers.XRActive) return;
            var s = left ? XRControllers.Left : XRControllers.Right;
            foreach (var m in parts)
            {
                float v;
                Quaternion extra = Quaternion.identity;
                switch (m.input)
                {
                    case "trigger": v = s.trigger; break;
                    case "grip": v = s.grip; break;
                    case "primary": v = s.primary ? 1f : 0f; break;
                    case "secondary": v = s.secondary ? 1f : 0f; break;
                    case "stick":
                        v = s.stickClick ? 1f : 0f;
                        // Inclinación del joystick (en el marco del modelo: X a la derecha, Z hacia delante).
                        extra = Quaternion.AngleAxis(-StickTilt * s.stick.x, Vector3.forward) * Quaternion.AngleAxis(StickTilt * s.stick.y, Vector3.right);
                        break;
                    default: v = 0f; break;
                }
                m.t.SetLocalPositionAndRotation(Vector3.Lerp(m.p0, m.p1, v), Quaternion.Slerp(m.r0, m.r1, v) * extra);
            }
        }
    }
}
