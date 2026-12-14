using RailRush.Modes;
using RailRush.Player;
using RailRush.Util;
using UnityEngine;

namespace RailRush.UI
{
    /// <summary>
    /// Caja de conexiones del piloto, como la de un circuito de slot real: va enganchada al borde de la mesa,
    /// delante del jugador y un poco a su derecha, con dos tomas para los mandos y una pequeña pantalla
    /// inclinada (gatillo, agarre y avisos, ver <see cref="RaceHud"/>). Cuando el jugador cambia de lado de la
    /// mesa, la caja se va con él.
    ///
    /// Ejes locales: origen en el canto de la mesa, +z hacia el jugador (fuera de la mesa), y arriba.
    /// </summary>
    public class ConnectionBox : MonoBehaviour
    {
        public const float BodyWidth = 0.22f, BodyDepth = 0.075f, BodyTop = 0.015f, BodyBottom = -0.06f;
        /// <summary>Altura que sube la pantalla inclinada (45°) sobre la tapa de la caja.</summary>
        public const float ScreenRise = 0.075f;
        /// <summary>Distancia, a lo largo del borde de la mesa, de la caja al centro del lado del jugador (a su derecha).</summary>
        public const float SideOffset = 0.3f;

        /// <summary>Toma del mando del jugador (el cable sale de aquí, hacia +z).</summary>
        public Transform PlayerSocket { get; private set; }
        /// <summary>Gancho del lateral donde se cuelga el mando cuando no se está usando.</summary>
        public Transform Hook { get; private set; }
        /// <summary>Centro de la cara inclinada de la pantalla, mirando al jugador (para colocar el lienzo).</summary>
        public Transform Screen { get; private set; }

        IPlayArea area;
        PlayerRig rig;

        public static ConnectionBox Build(IPlayArea area, PlayerRig rig)
        {
            var go = new GameObject("Caja de conexiones");
            go.transform.SetParent(area.Surface, false);
            var box = go.AddComponent<ConnectionBox>();
            box.area = area;
            box.rig = rig;
            box.BuildGeometry();
            box.Place();
            if (rig != null) rig.SpotApplied += box.Place;
            return box;
        }

        void OnDestroy()
        {
            if (rig != null) rig.SpotApplied -= Place;
        }

        void BuildGeometry()
        {
            var shell = MaterialLibrary.Lit(new Color(0.09f, 0.1f, 0.13f), 0.45f);
            var metal = MaterialLibrary.Lit(new Color(0.6f, 0.62f, 0.66f), 0.75f, 0.9f);
            var rubber = MaterialLibrary.Lit(new Color(0.03f, 0.03f, 0.035f), 0.15f);
            var amber = MaterialLibrary.Unlit(new Color(1f, 0.702f, 0.102f));   // #FFB31A
            var blue = MaterialLibrary.Unlit(new Color(0.161f, 0.659f, 1f));    // #29A8FF
            var ledOn = MaterialLibrary.Unlit(new Color(0.35f, 1f, 0.45f));
            var ledOff = MaterialLibrary.Lit(new Color(0.08f, 0.2f, 0.1f), 0.6f);

            // Cuerpo, fuera de la mesa, y la pestaña que se apoya encima del tablero.
            MaterialLibrary.Primitive(PrimitiveType.Cube, transform, new Vector3(0f, (BodyTop + BodyBottom) * 0.5f, BodyDepth * 0.5f),
                new Vector3(BodyWidth, BodyTop - BodyBottom, BodyDepth), shell, "Cuerpo");
            MaterialLibrary.Primitive(PrimitiveType.Cube, transform, new Vector3(0f, 0.002f, -0.02f),
                new Vector3(BodyWidth * 0.6f, 0.004f, 0.04f), shell, "Pestaña");
            // Mordaza por debajo del tablero, con su tornillo.
            MaterialLibrary.Primitive(PrimitiveType.Cube, transform, new Vector3(0f, BodyBottom + 0.004f, -0.018f),
                new Vector3(0.05f, 0.008f, 0.036f), metal, "Mordaza");
            MaterialLibrary.Primitive(PrimitiveType.Cylinder, transform, new Vector3(0f, BodyBottom - 0.008f, -0.025f),
                new Vector3(0.012f, 0.008f, 0.012f), metal, "Tornillo");

            // Atril de la pantalla: prisma con la cara de delante a 45°.
            var wedge = new GameObject("Atril");
            wedge.transform.SetParent(transform, false);
            wedge.AddComponent<MeshFilter>().sharedMesh = WedgeMesh(BodyWidth, BodyDepth, ScreenRise);
            wedge.AddComponent<MeshRenderer>().sharedMaterial = shell;
            wedge.transform.localPosition = new Vector3(0f, BodyTop, 0f);

            // Marco de la pantalla y referencia para el lienzo.
            float faceLen = Mathf.Sqrt(BodyDepth * BodyDepth + ScreenRise * ScreenRise);
            Vector3 faceMid = new Vector3(0f, BodyTop + ScreenRise * 0.5f, BodyDepth * 0.5f);
            Vector3 faceNormal = new Vector3(0f, BodyDepth, ScreenRise).normalized;
            Screen = new GameObject("Pantalla").transform;
            Screen.SetParent(transform, false);
            // El lienzo de uGUI se ve mirando a lo largo de su +z: que apunte de la cara hacia dentro de la caja.
            Screen.localRotation = Quaternion.LookRotation(-faceNormal, new Vector3(0f, ScreenRise, -BodyDepth).normalized);
            Screen.localPosition = faceMid + faceNormal * 0.0015f;
            var bezel = MaterialLibrary.Primitive(PrimitiveType.Cube, transform, faceMid + faceNormal * 0.0005f,
                new Vector3(BodyWidth - 0.006f, faceLen - 0.006f, 0.001f), rubber, "Marco");
            bezel.transform.localRotation = Screen.localRotation;

            // Dos tomas en el frontal: la del jugador (ámbar, con el piloto encendido) y la libre (azul).
            float sockY = (BodyTop + BodyBottom) * 0.5f - 0.004f;
            for (int i = 0; i < 2; i++)
            {
                float x = i == 0 ? -0.06f : 0.06f; // la del jugador a su derecha (-x), junto al gancho
                var ring = MaterialLibrary.Primitive(PrimitiveType.Cylinder, transform, new Vector3(x, sockY, BodyDepth + 0.002f),
                    new Vector3(0.024f, 0.002f, 0.024f), i == 0 ? amber : blue, i == 0 ? "Toma1Aro" : "Toma2Aro");
                ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                var hole = MaterialLibrary.Primitive(PrimitiveType.Cylinder, transform, new Vector3(x, sockY, BodyDepth + 0.0035f),
                    new Vector3(0.015f, 0.0015f, 0.015f), rubber, i == 0 ? "Toma1" : "Toma2");
                hole.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                MaterialLibrary.Primitive(PrimitiveType.Cube, transform, new Vector3(x + 0.022f, sockY + 0.012f, BodyDepth + 0.001f),
                    new Vector3(0.005f, 0.005f, 0.002f), i == 0 ? ledOn : ledOff, i == 0 ? "Piloto1" : "Piloto2");
            }
            PlayerSocket = new GameObject("TomaJugador").transform;
            PlayerSocket.SetParent(transform, false);
            PlayerSocket.localPosition = new Vector3(-0.06f, sockY, BodyDepth + 0.012f);

            // Gancho en el lateral derecho (visto por el jugador, que mira hacia -z, la derecha es -x).
            var hookGo = MaterialLibrary.Primitive(PrimitiveType.Cylinder, transform, new Vector3(-BodyWidth * 0.5f - 0.008f, -0.01f, BodyDepth * 0.5f),
                new Vector3(0.006f, 0.008f, 0.006f), metal, "Gancho");
            hookGo.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            Hook = new GameObject("PuntoGancho").transform;
            Hook.SetParent(transform, false);
            Hook.localPosition = new Vector3(-BodyWidth * 0.5f - 0.016f, -0.012f, BodyDepth * 0.5f);
        }

        /// <summary>
        /// Coloca la caja en el borde de la mesa más cercano al punto de vista actual, desplazada hacia la derecha
        /// del jugador para no tapar la pista que tiene delante.
        /// </summary>
        public void Place()
        {
            if (area == null || area.ViewSpots.Count == 0) return;
            int index = rig != null ? Mathf.Clamp(rig.SpotIndex, 0, area.ViewSpots.Count - 1) : 0;
            var spot = area.ViewSpots[index];
            Vector3 world = area.Surface.root.TransformPoint(spot.floorPosition);
            Vector3 local = area.Surface.InverseTransformPoint(world);
            Vector2 half = area.SurfaceSize * 0.5f;
            Vector3 edge = new Vector3(Mathf.Clamp(local.x, -half.x, half.x), 0f, Mathf.Clamp(local.z, -half.y, half.y));
            Vector3 n = local - edge;
            n.y = 0f;
            if (n.sqrMagnitude < 1e-6f) n = new Vector3(edge.x, 0f, edge.z);
            if (n.sqrMagnitude < 1e-6f) n = Vector3.back;
            n.Normalize();
            // Con el lado elegido, el punto del borde exacto (por si el punto de vista está en una esquina).
            if (Mathf.Abs(n.x) > Mathf.Abs(n.z)) { n = new Vector3(Mathf.Sign(n.x), 0f, 0f); edge.x = half.x * n.x; }
            else { n = new Vector3(0f, 0f, Mathf.Sign(n.z)); edge.z = half.y * n.z; }

            Vector3 playerRight = Vector3.Cross(Vector3.up, -n);
            float halfLen = Mathf.Abs(n.x) > 0.5f ? half.y : half.x;
            float off = Mathf.Clamp(SideOffset, 0f, Mathf.Max(0f, halfLen - BodyWidth * 0.6f));
            Vector3 pos = edge + playerRight * off;
            pos.x = Mathf.Clamp(pos.x, -half.x, half.x);
            pos.z = Mathf.Clamp(pos.z, -half.y, half.y);
            transform.localPosition = pos;
            transform.localRotation = Quaternion.LookRotation(n, Vector3.up);
        }

        /// <summary>Prisma del atril: base sobre la tapa (z de 0 a depth), cara trasera vertical y cara delantera inclinada.</summary>
        static Mesh WedgeMesh(float width, float depth, float rise)
        {
            float hx = width * 0.5f;
            Vector3 F(float x) => new Vector3(x, 0f, depth);     // canto delantero, abajo
            Vector3 B(float x) => new Vector3(x, 0f, 0f);        // canto trasero, abajo
            Vector3 T(float x) => new Vector3(x, rise, 0f);      // canto trasero, arriba
            var v = new System.Collections.Generic.List<Vector3>();
            var nrm = new System.Collections.Generic.List<Vector3>();
            var tri = new System.Collections.Generic.List<int>();
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n)
            {
                int i = v.Count;
                v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                for (int k = 0; k < 4; k++) nrm.Add(n);
                tri.Add(i); tri.Add(i + 1); tri.Add(i + 2);
                tri.Add(i); tri.Add(i + 2); tri.Add(i + 3);
            }
            void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 n)
            {
                int i = v.Count;
                v.Add(a); v.Add(b); v.Add(c);
                for (int k = 0; k < 3; k++) nrm.Add(n);
                tri.Add(i); tri.Add(i + 1); tri.Add(i + 2);
            }
            Vector3 slope = new Vector3(0f, depth, rise).normalized;
            // Orden de Unity: vértices en sentido horario vistos desde fuera.
            Quad(F(hx), T(hx), T(-hx), F(-hx), slope);
            Quad(B(-hx), T(-hx), T(hx), B(hx), Vector3.back);
            Tri(B(hx), T(hx), F(hx), Vector3.right);
            Tri(B(-hx), F(-hx), T(-hx), Vector3.left);
            var m = new Mesh { name = "AtrilPantalla" };
            m.SetVertices(v);
            m.SetNormals(nrm);
            m.SetTriangles(tri, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
