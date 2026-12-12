using System.Collections.Generic;
using RailRush.Track;
using RailRush.Util;
using UnityEngine;
using static RailRush.Util.Loc;

namespace RailRush.Create
{
    /// <summary>
    /// Taller del creador de pistas, sobre la mesa: la pista crece pieza a pieza desde la recta de salida (el final abierto
    /// lleva una flecha ámbar), una línea discontinua enseña por dónde la cerraría el cierre automático y unos aros rojos
    /// marcan dónde se pisa consigo misma. Los decorados se colocan apuntando a la mesa con el rayo (o el ratón).
    /// Lo maneja la página "Taller" del menú (<see cref="UI.MainMenu"/>); guarda en el hueco elegido.
    /// </summary>
    public class TrackWorkshop : MonoBehaviour
    {
        public int Slot { get; private set; }
        public CustomTrackData Data { get; private set; }
        /// <summary>Cómo quedaría al cerrarla (largo, piezas de cierre, solapes).</summary>
        public TrackCheck Check { get; private set; }
        public float OpenLength { get; private set; }
        public int PiecesOffTable { get; private set; }
        /// <summary>Aviso de la última pieza que no se pudo poner porque la pista ya no cabría en la mesa (null = ninguno).</summary>
        public string Rejected { get; private set; }
        public bool Dirty { get; private set; }

        /// <summary>Decorado que se coloca al apuntar a la mesa (null = ninguno).</summary>
        public DecorKind? Placing { get; private set; }
        /// <summary>Modo quitar: el gatillo quita el decorado señalado.</summary>
        public bool Removing { get; private set; }
        /// <summary>Algo ha cambiado (el menú refresca sus textos).</summary>
        public event System.Action Changed;

        // trackRoot (ejes de la pista) va dentro de la mesa y se desplaza para que la pista cerrada quede centrada en ella.
        Transform tableRoot, trackRoot, decorRoot;
        Vector3 offset, targetOffset;
        /// <summary>Margen entre la pista y el borde de la mesa (m).</summary>
        const float TableMargin = 0.04f;
        Vector2 tableHalf;
        GameObject trackMesh, endMarker, ghost, ring;
        LineRenderer closingLine;
        readonly List<GameObject> overlapMarks = new List<GameObject>();
        readonly List<GameObject> decorObjects = new List<GameObject>();
        float ghostYaw;
        int nextVariant;
        TrackPath openPath;

        /// <param name="tableSize">Superficie libre de la mesa (m), centrada en <paramref name="root"/>.</param>
        public static TrackWorkshop Build(Transform root, Vector2 tableSize, int slot)
        {
            var go = new GameObject("Taller de pistas");
            go.transform.SetParent(root, false);
            var w = go.AddComponent<TrackWorkshop>();
            w.tableRoot = root;
            w.trackRoot = new GameObject("Pista").transform;
            w.trackRoot.SetParent(root, false);
            w.tableHalf = tableSize * 0.5f;
            w.Slot = slot;
            w.Data = CustomTracks.Load(slot);
            w.decorRoot = new GameObject("Decorados").transform;
            w.decorRoot.SetParent(w.trackRoot, false);
            foreach (var it in w.Data.decor) w.decorObjects.Add(DecorCatalog.Build(w.decorRoot, it, false));
            w.nextVariant = w.Data.decor.Count;
            w.Rebuild();
            w.offset = w.targetOffset;
            w.trackRoot.localPosition = w.offset;
            return w;
        }

        // ------------------------------------------------------------------ piezas

        /// <summary>
        /// Añade una pieza al final. Si con ella la pista (ya cerrada) no cabe en la mesa ni centrándola, no se pone y
        /// se avisa en <see cref="Rejected"/>. Devuelve si se ha puesto.
        /// </summary>
        public bool Add(KitPiece piece, int dir)
        {
            Data.pieces.Add(new KitEntry { piece = (int)piece, dir = TrackKit.Turns(piece) ? (dir >= 0 ? 1 : -1) : 1 });
            if (!FitsOnTable())
            {
                Data.pieces.RemoveAt(Data.pieces.Count - 1);
                Rejected = F("«{0}» no cabe: la pista se saldría de la mesa. Prueba otra pieza o gira hacia el otro lado.", TrackKit.Name(piece));
                Changed?.Invoke();
                return false;
            }
            Dirty = true;
            Rebuild();
            return true;
        }

        /// <summary>¿Cabe la pista cerrada en la mesa (centrándola)?</summary>
        bool FitsOnTable()
        {
            var layout = CustomTracks.BuildLayout(Slot, Data, out _);
            var path = new TrackPath(layout, 0.02f);
            bool fits = Fits(path, layout.trackWidth, out _);
            Object.Destroy(layout);
            return fits;
        }

        bool Fits(TrackPath path, float trackWidth, out Vector3 center)
        {
            var b = path.LocalBounds;
            center = new Vector3(b.center.x, 0f, b.center.z);
            float pad = trackWidth * 0.5f + TableMargin;
            return b.size.x + pad * 2f <= tableHalf.x * 2f && b.size.z + pad * 2f <= tableHalf.y * 2f;
        }

        /// <summary>Punto de la pista (ejes de la pista) en ejes de la mesa (centro de la mesa = 0).</summary>
        Vector3 ToTable(Vector3 local) => local + targetOffset;

        void Update()
        {
            // La pista se desliza hasta quedar centrada en la mesa (sin saltos al añadir piezas).
            if ((offset - targetOffset).sqrMagnitude < 1e-8f) return;
            offset = Vector3.Lerp(offset, targetOffset, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 8f));
            if ((offset - targetOffset).sqrMagnitude < 1e-8f) offset = targetOffset;
            trackRoot.localPosition = offset;
        }

        public void Undo()
        {
            if (Data.pieces.Count == 0) return;
            Data.pieces.RemoveAt(Data.pieces.Count - 1);
            Dirty = true;
            Rebuild();
        }

        public void ClearPieces()
        {
            Data.pieces.Clear();
            Dirty = true;
            Rebuild();
        }

        public void ClearDecor()
        {
            Data.decor.Clear();
            foreach (var g in decorObjects) if (g != null) Destroy(g);
            decorObjects.Clear();
            Dirty = true;
            Changed?.Invoke();
        }

        public void SetLanes(int lanes)
        {
            lanes = lanes >= 4 ? 4 : 2;
            if (Data.lanes == lanes) return;
            Data.lanes = lanes;
            Dirty = true;
            Rebuild();
        }

        public void ToggleScenery()
        {
            Data.scenery = !Data.scenery;
            Dirty = true;
            Changed?.Invoke();
        }

        public void Save()
        {
            CustomTracks.Save(Slot, Data);
            Dirty = false;
            Changed?.Invoke();
        }

        /// <summary>Rehace la pista abierta, la línea de cierre y las marcas de solape.</summary>
        void Rebuild()
        {
            Rejected = null;
            var layout = CustomTracks.NewLayout(Data, CustomTracks.Id(Slot, Data), CustomTracks.Name(Slot, Data));
            CustomTracks.AppendPieces(layout, Data);
            openPath = new TrackPath(layout, 0.01f, closed: false);
            OpenLength = openPath.Length;

            if (trackMesh != null) Destroy(trackMesh);
            trackMesh = new GameObject("Pista en obras");
            trackMesh.transform.SetParent(trackRoot, false);
            trackMesh.AddComponent<MeshFilter>().sharedMesh = TrackMeshBuilder.Build(openPath);
            trackMesh.AddComponent<MeshRenderer>().sharedMaterials = TrackMeshBuilder.Materials(layout);

            // Flecha ámbar en el final abierto: ahí va la siguiente pieza.
            var end = openPath.Samples[openPath.Samples.Count - 1];
            if (endMarker == null) endMarker = BuildArrow();
            endMarker.transform.localPosition = end.position + end.up * 0.004f + end.forward * 0.03f;
            endMarker.transform.localRotation = Quaternion.LookRotation(end.forward, end.up);

            // Cierre automático: línea discontinua ámbar por el centro de las piezas de cierre.
            var closed = CustomTracks.NewLayout(Data, layout.trackId, layout.displayName);
            CustomTracks.AppendPieces(closed, Data);
            Check = CustomTracks.Close(closed);
            var closedPath = new TrackPath(closed, 0.02f);
            // Se centra en la mesa la pista cerrada (la que se va a correr): así la salida se desplaza sola a un lado.
            Fits(closedPath, closed.trackWidth, out var center);
            targetOffset = -center;
            PiecesOffTable = 0;
            float edgePad = closed.trackWidth * 0.5f;
            foreach (var smp in closedPath.Samples)
            {
                var t = ToTable(smp.position);
                if (Mathf.Abs(t.x) + edgePad > tableHalf.x || Mathf.Abs(t.z) + edgePad > tableHalf.y) PiecesOffTable++;
            }
            float closeStart = 0f;
            int userPieces = closed.pieces.Count - Check.closingPieces;
            if (userPieces > 0 && userPieces <= closedPath.Pieces.Count) closeStart = closedPath.Pieces[userPieces - 1].end;
            if (closingLine == null) closingLine = BuildLine();
            var pts = new List<Vector3>();
            for (float s = closeStart; s <= closedPath.Length; s += 0.02f) pts.Add(closedPath.Evaluate(s).position + Vector3.up * 0.003f);
            pts.Add(closedPath.Evaluate(0f).position + Vector3.up * 0.003f);
            closingLine.positionCount = pts.Count;
            closingLine.SetPositions(pts.ToArray());
            closingLine.enabled = Check.closingPieces > 0 && pts.Count > 1;
            Object.Destroy(closed);

            foreach (var m in overlapMarks) if (m != null) Destroy(m);
            overlapMarks.Clear();
            if (Check.overlaps != null)
                foreach (var p in Check.overlaps) overlapMarks.Add(BuildRing(p, layout.trackWidth * 0.75f, new Color(1f, 0.15f, 0.1f)));
            Object.Destroy(layout);
            Changed?.Invoke();
        }

        GameObject BuildArrow()
        {
            var go = new GameObject("Siguiente pieza");
            go.transform.SetParent(trackRoot, false);
            var mesh = new Mesh { name = "Flecha" };
            const float w = 0.05f, l = 0.06f;
            mesh.vertices = new[] { new Vector3(-w, 0f, 0f), new Vector3(0f, 0f, l), new Vector3(w, 0f, 0f), new Vector3(0f, 0f, l * 0.45f) };
            mesh.triangles = new[] { 0, 1, 3, 3, 1, 2 };
            mesh.RecalculateNormals();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = MaterialLibrary.Unlit(UI.UiKit.Amber);
            go.AddComponent<WorkshopPulse>();
            return go;
        }

        LineRenderer BuildLine()
        {
            var go = new GameObject("Cierre automatico");
            go.transform.SetParent(trackRoot, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.widthMultiplier = 0.006f * trackRoot.lossyScale.x;
            lr.sharedMaterial = MaterialLibrary.Unlit(new Color(1f, 0.7f, 0.1f));
            lr.textureMode = LineTextureMode.Tile;
            lr.numCornerVertices = 2;
            return lr;
        }

        GameObject BuildRing(Vector3 localPos, float radius, Color color)
        {
            var go = new GameObject("Aro");
            go.transform.SetParent(trackRoot, false);
            go.transform.localPosition = localPos + Vector3.up * 0.01f;
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.widthMultiplier = 0.005f * trackRoot.lossyScale.x;
            lr.sharedMaterial = MaterialLibrary.Unlit(color);
            const int n = 32;
            lr.positionCount = n;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
            }
            return go;
        }

        // ------------------------------------------------------------------ decorados

        public void StartPlacing(DecorKind kind)
        {
            Removing = false;
            if (Placing == kind) { StopPlacing(); return; }
            Placing = kind;
            if (ghost != null) Destroy(ghost);
            ghost = DecorCatalog.Build(trackRoot, new DecorItem { kind = (int)kind, yaw = ghostYaw, variant = nextVariant }, false);
            if (ghost != null) ghost.SetActive(false);
            Changed?.Invoke();
        }

        public void StopPlacing()
        {
            Placing = null;
            if (ghost != null) Destroy(ghost);
            ghost = null;
            if (ring != null) ring.SetActive(false);
            Changed?.Invoke();
        }

        public void ToggleRemove()
        {
            StopPlacing();
            Removing = !Removing;
            Changed?.Invoke();
        }

        /// <summary>Gira el decorado que se va a colocar (pasos de 15°).</summary>
        public void Rotate(float dir)
        {
            ghostYaw = Mathf.Repeat(ghostYaw + Mathf.Sign(dir) * 15f, 360f);
            if (ghost != null) ghost.transform.localRotation = Quaternion.Euler(0f, ghostYaw, 0f);
        }

        /// <summary>
        /// El rayo apunta fuera del menú: si se está colocando o quitando decorados y toca la mesa, se maneja aquí.
        /// Devuelve el punto de la mesa (para dibujar el rayo hasta ahí) o null si no se usa.
        /// </summary>
        public Vector3? Pointer(Ray worldRay, bool click)
        {
            if (Placing == null && !Removing)
            {
                if (ghost != null) ghost.SetActive(false);
                return null;
            }
            var plane = new Plane(trackRoot.up, trackRoot.position);
            if (!plane.Raycast(worldRay, out float dist) || dist > 6f) { HideHelpers(); return null; }
            var world = worldRay.GetPoint(dist);
            var local = trackRoot.InverseTransformPoint(world);
            var onTable = tableRoot.InverseTransformPoint(world);
            if (Mathf.Abs(onTable.x) > tableHalf.x || Mathf.Abs(onTable.z) > tableHalf.y) { HideHelpers(); return world; }

            if (Removing)
            {
                int best = Nearest(local, out float d);
                if (best >= 0 && d < DecorCatalog.Radius((DecorKind)Data.decor[best].kind) + 0.03f)
                {
                    ShowRing(new Vector3(Data.decor[best].x, 0f, Data.decor[best].z), DecorCatalog.Radius((DecorKind)Data.decor[best].kind) + 0.01f, new Color(1f, 0.2f, 0.15f));
                    if (click)
                    {
                        if (decorObjects[best] != null) Destroy(decorObjects[best]);
                        decorObjects.RemoveAt(best);
                        Data.decor.RemoveAt(best);
                        Dirty = true;
                        Changed?.Invoke();
                    }
                }
                else if (ring != null) ring.SetActive(false);
                return world;
            }

            var kind = Placing.Value;
            float yaw = ghostYaw;
            // El semáforo se coloca solo encima de la pista, atravesado y mirando a los coches que llegan.
            if (kind == DecorKind.Semaforo && openPath != null && SnapToTrack(local, out var snapPos, out float snapYaw))
            {
                local = snapPos;
                yaw = snapYaw;
            }
            local.y = 0f;
            if (ghost != null)
            {
                ghost.SetActive(true);
                ghost.transform.localPosition = local;
                ghost.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            }
            ShowRing(local, DecorCatalog.Radius(kind) + 0.005f, UI.UiKit.Amber);
            if (click)
            {
                var item = new DecorItem { kind = (int)kind, x = local.x, z = local.z, yaw = yaw, variant = nextVariant++ };
                Data.decor.Add(item);
                decorObjects.Add(DecorCatalog.Build(decorRoot, item, false));
                Dirty = true;
                // El siguiente cartel con otro anuncio.
                if (kind == DecorKind.Cartel) StartPlacingAgain(kind);
                Changed?.Invoke();
            }
            return world;
        }

        void StartPlacingAgain(DecorKind kind)
        {
            Placing = null;
            StartPlacing(kind);
        }

        bool SnapToTrack(Vector3 local, out Vector3 pos, out float yaw)
        {
            pos = local;
            yaw = 0f;
            float best = float.MaxValue;
            TrackPath.Sample bs = default;
            foreach (var smp in openPath.Samples)
            {
                float d = new Vector2(smp.position.x - local.x, smp.position.z - local.z).sqrMagnitude;
                if (d < best) { best = d; bs = smp; }
            }
            float reach = openPath.Layout.trackWidth * 0.8f;
            if (best > reach * reach || Mathf.Abs(bs.curvature) > 1.5f || bs.position.y > TrackPath.SurfaceHeight + 0.01f) return false;
            pos = new Vector3(bs.position.x, 0f, bs.position.z);
            yaw = Mathf.Atan2(bs.forward.x, bs.forward.z) * Mathf.Rad2Deg;
            return true;
        }

        int Nearest(Vector3 local, out float dist)
        {
            int best = -1;
            dist = float.MaxValue;
            for (int i = 0; i < Data.decor.Count; i++)
            {
                float d = new Vector2(Data.decor[i].x - local.x, Data.decor[i].z - local.z).magnitude;
                if (d < dist) { dist = d; best = i; }
            }
            return best;
        }

        void ShowRing(Vector3 local, float radius, Color color)
        {
            if (ring == null) ring = BuildRing(Vector3.zero, 1f, color);
            ring.SetActive(true);
            ring.transform.localPosition = local + Vector3.up * 0.002f;
            ring.transform.localScale = new Vector3(radius, 1f, radius);
            var lr = ring.GetComponent<LineRenderer>();
            lr.sharedMaterial = MaterialLibrary.Unlit(color);
        }

        void HideHelpers()
        {
            if (ghost != null) ghost.SetActive(false);
            if (ring != null) ring.SetActive(false);
        }

        void OnDestroy()
        {
            if (Dirty) CustomTracks.Save(Slot, Data);
        }

        /// <summary>Texto de estado para el menú.</summary>
        public string Status()
        {
            var c = Check;
            string s = F("{0} piezas  ·  {1:0.0} m montados  ·  {2:0.0} m por vuelta al cerrarla", Data.pieces.Count + 1, OpenLength, c.length);
            if (c.closingPieces > 0) s += "\n" + F("Cierre automático: {0:0.00} m (línea ámbar)", c.closingLength);
            else s += "\n" + T("Cierra sola: ¡perfecto!");
            if (Mathf.Abs(c.closingRise) > 0.001f) s += "  ·  " + F("baja {0:0} cm", -c.closingRise * 100f);
            if (!c.Ok) s += "\n<color=#FF5A4A>" + F("Se pisa consigo misma en {0} sitio(s) (aros rojos): sube una parte con rampas o usa cruces.", c.overlaps.Count) + "</color>";
            if (PiecesOffTable > 0) s += "\n<color=#FFB31A>" + T("Una parte se sale de la mesa.") + "</color>";
            if (Rejected != null) s += "\n<color=#FFB31A>" + Rejected + "</color>";
            return s;
        }

    }

    /// <summary>Hace latir la flecha del final de la pista del taller.</summary>
    public class WorkshopPulse : MonoBehaviour
    {
        Vector3 baseScale;
        void Awake() => baseScale = transform.localScale;
        void Update() => transform.localScale = baseScale * (1f + 0.15f * Mathf.Sin(Time.unscaledTime * 5f));
    }
}
