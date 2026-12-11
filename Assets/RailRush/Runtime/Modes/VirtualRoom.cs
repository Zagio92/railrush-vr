using System.Collections.Generic;
using RailRush.Util;
using UnityEngine;

namespace RailRush.Modes
{
    /// <summary>
    /// Modo inmersivo: una sala de juegos virtual con una mesa de slot grande, hecha con primitivas.
    /// La mesa se dimensiona según el circuito para que quepa a escala real (~1:32).
    /// </summary>
    public class VirtualRoom : MonoBehaviour, IPlayArea
    {
        public GameMode Mode => GameMode.Inmersivo;
        public Transform Surface { get; private set; }
        public Vector2 SurfaceSize { get; private set; }
        public IReadOnlyList<ViewSpot> ViewSpots => spots;

        const float MinHeight = 0.45f, MaxHeight = 1.3f;
        readonly List<ViewSpot> spots = new List<ViewSpot>();
        Transform tableRoot;

        /// <summary>Crea la sala. trackSize = tamaño del circuito en planta (X, Z) en metros.</summary>
        /// <param name="margin">Hueco alrededor del circuito (tribuna, boxes, árboles; más en el diorama del rally).</param>
        public static VirtualRoom Build(Vector2 trackSize, float tableHeight = 0.92f, float margin = 0.3f)
        {
            var go = new GameObject("Sala virtual");
            var room = go.AddComponent<VirtualRoom>();
            room.BuildInternal(trackSize, tableHeight, margin);
            return room;
        }

        void BuildInternal(Vector2 trackSize, float tableHeight, float margin)
        {
            Vector2 table = trackSize + Vector2.one * margin * 2f;
            SurfaceSize = table;
            float roomW = Mathf.Max(7f, table.x + 4.5f);
            float roomD = Mathf.Max(7f, table.y + 4.5f);
            const float roomH = 3f;

            var floorMat = MaterialLibrary.Lit(new Color(0.32f, 0.22f, 0.15f), 0.35f);
            var wallMat = MaterialLibrary.Lit(new Color(0.18f, 0.2f, 0.26f), 0.1f);
            var ceilMat = MaterialLibrary.Lit(new Color(0.12f, 0.12f, 0.14f), 0.1f);
            var rugMat = MaterialLibrary.Lit(new Color(0.12f, 0.16f, 0.3f), 0.05f);
            var woodMat = MaterialLibrary.Lit(new Color(0.42f, 0.27f, 0.16f), 0.45f);
            // Césped realista de Poly Haven (CC0) repetido a escala de maqueta; si falta, el de franjas de siempre.
            var feltMat = RailRush.Track.GroundTextures.Board(table)
                          ?? MaterialLibrary.LitTextured(RailRush.Track.TrackScenery.GrassTexture(Mathf.Max(6, Mathf.RoundToInt(table.x / 0.3f))), 0.05f);
            var lampMat = MaterialLibrary.Unlit(new Color(1f, 0.95f, 0.85f));

            // Suelo con colisionador (por si un coche sale volando de la mesa).
            var floor = MaterialLibrary.Primitive(PrimitiveType.Cube, transform, new Vector3(0f, -0.05f, 0f), new Vector3(roomW, 0.1f, roomD), floorMat, "Suelo");
            floor.AddComponent<BoxCollider>();
            MaterialLibrary.Primitive(PrimitiveType.Cube, transform, new Vector3(0f, 0.003f, 0f), new Vector3(table.x + 2.6f, 0.006f, table.y + 2.6f), rugMat, "Alfombra");

            // Paredes y techo.
            MaterialLibrary.Primitive(PrimitiveType.Cube, transform, new Vector3(0f, roomH * 0.5f, roomD * 0.5f), new Vector3(roomW, roomH, 0.1f), wallMat, "ParedNorte");
            MaterialLibrary.Primitive(PrimitiveType.Cube, transform, new Vector3(0f, roomH * 0.5f, -roomD * 0.5f), new Vector3(roomW, roomH, 0.1f), wallMat, "ParedSur");
            MaterialLibrary.Primitive(PrimitiveType.Cube, transform, new Vector3(roomW * 0.5f, roomH * 0.5f, 0f), new Vector3(0.1f, roomH, roomD), wallMat, "ParedEste");
            MaterialLibrary.Primitive(PrimitiveType.Cube, transform, new Vector3(-roomW * 0.5f, roomH * 0.5f, 0f), new Vector3(0.1f, roomH, roomD), wallMat, "ParedOeste");
            MaterialLibrary.Primitive(PrimitiveType.Cube, transform, new Vector3(0f, roomH, 0f), new Vector3(roomW, 0.1f, roomD), ceilMat, "Techo");

            // Lámparas (decorativas) sobre la mesa.
            for (int i = -1; i <= 1; i++)
                MaterialLibrary.Primitive(PrimitiveType.Cube, transform, new Vector3(i * table.x * 0.33f, roomH - 0.06f, 0f), new Vector3(0.5f, 0.02f, table.y * 0.6f), lampMat, "Lampara");

            // Cartel con la portada del juego en la pared norte.
            var portada = Resources.Load<Texture2D>("RailRush/Portada");
            if (portada != null)
            {
                float h = 1.3f, w = h * portada.width / Mathf.Max(1f, portada.height);
                MaterialLibrary.Primitive(PrimitiveType.Cube, transform, new Vector3(0f, 1.75f, roomD * 0.5f - 0.07f), new Vector3(w + 0.08f, h + 0.08f, 0.03f), MaterialLibrary.Lit(new Color(0.05f, 0.05f, 0.05f), 0.6f), "MarcoPortada");
                // La cara visible de un Quad mira hacia -Z, es decir, hacia el interior de la sala.
                MaterialLibrary.Primitive(PrimitiveType.Quad, transform, new Vector3(0f, 1.75f, roomD * 0.5f - 0.09f), new Vector3(w, h, 1f), MaterialLibrary.LitTextured(portada), "Portada");
            }

            // Mesa: estructura + tablero de fieltro verde.
            tableRoot = new GameObject("Mesa").transform;
            tableRoot.SetParent(transform, false);
            tableRoot.localPosition = new Vector3(0f, tableHeight, 0f);
            const float topThickness = 0.05f;
            var top = MaterialLibrary.Primitive(PrimitiveType.Cube, tableRoot, new Vector3(0f, -topThickness * 0.5f, 0f), new Vector3(table.x, topThickness, table.y), feltMat, "Tablero");
            top.AddComponent<BoxCollider>();
            MaterialLibrary.Primitive(PrimitiveType.Cube, tableRoot, new Vector3(0f, -topThickness - 0.04f, 0f), new Vector3(table.x + 0.06f, 0.08f, table.y + 0.06f), woodMat, "Marco");
            // Borde de madera alrededor del tablero.
            float rim = 0.03f;
            MaterialLibrary.Primitive(PrimitiveType.Cube, tableRoot, new Vector3(0f, 0.01f, table.y * 0.5f + rim * 0.5f), new Vector3(table.x + rim * 2f, 0.04f, rim), woodMat, "BordeN");
            MaterialLibrary.Primitive(PrimitiveType.Cube, tableRoot, new Vector3(0f, 0.01f, -table.y * 0.5f - rim * 0.5f), new Vector3(table.x + rim * 2f, 0.04f, rim), woodMat, "BordeS");
            MaterialLibrary.Primitive(PrimitiveType.Cube, tableRoot, new Vector3(table.x * 0.5f + rim * 0.5f, 0.01f, 0f), new Vector3(rim, 0.04f, table.y), woodMat, "BordeE");
            MaterialLibrary.Primitive(PrimitiveType.Cube, tableRoot, new Vector3(-table.x * 0.5f - rim * 0.5f, 0.01f, 0f), new Vector3(rim, 0.04f, table.y), woodMat, "BordeO");
            // Patas (se estiran hasta el suelo, ver AdjustHeight).
            legs.Clear();
            for (int ix = -1; ix <= 1; ix += 2)
                for (int iz = -1; iz <= 1; iz += 2)
                {
                    var leg = MaterialLibrary.Primitive(PrimitiveType.Cube, tableRoot, Vector3.zero, Vector3.one, woodMat, "Pata");
                    leg.transform.localPosition = new Vector3(ix * (table.x * 0.5f - 0.1f), 0f, iz * (table.y * 0.5f - 0.1f));
                    legs.Add(leg.transform);
                }
            UpdateLegs();

            Surface = new GameObject("SuperficieMesa").transform;
            Surface.SetParent(tableRoot, false);

            // Puntos de vista: un lado de la mesa cada uno, a 35 cm del borde.
            const float gap = 0.35f;
            spots.Clear();
            spots.Add(new ViewSpot { floorPosition = new Vector3(0f, 0f, -table.y * 0.5f - gap), yaw = 0f });
            spots.Add(new ViewSpot { floorPosition = new Vector3(table.x * 0.5f + gap, 0f, 0f), yaw = -90f });
            spots.Add(new ViewSpot { floorPosition = new Vector3(0f, 0f, table.y * 0.5f + gap), yaw = 180f });
            spots.Add(new ViewSpot { floorPosition = new Vector3(-table.x * 0.5f - gap, 0f, 0f), yaw = 90f });

            // Iluminación.
            var sun = new GameObject("Luz principal").AddComponent<Light>();
            sun.transform.SetParent(transform, false);
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.96f, 0.9f);
            sun.intensity = 1.1f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.7f;
            sun.transform.rotation = Quaternion.Euler(65f, -30f, 0f);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.55f, 0.6f);
            RenderSettings.ambientEquatorColor = new Color(0.35f, 0.32f, 0.3f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.16f, 0.12f);
        }

        readonly List<Transform> legs = new List<Transform>();

        void UpdateLegs()
        {
            float h = tableRoot.localPosition.y - 0.09f;
            foreach (var leg in legs)
            {
                var p = leg.localPosition;
                leg.localPosition = new Vector3(p.x, -0.09f - h * 0.5f, p.z);
                leg.localScale = new Vector3(0.07f, h, 0.07f);
            }
        }

        public void AdjustHeight(float delta)
        {
            var p = tableRoot.localPosition;
            p.y = Mathf.Clamp(p.y + delta, MinHeight, MaxHeight);
            tableRoot.localPosition = p;
            UpdateLegs();
        }
    }
}
