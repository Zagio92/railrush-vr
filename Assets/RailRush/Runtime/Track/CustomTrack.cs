using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static RailRush.Util.Loc;

namespace RailRush.Track
{
    /// <summary>Una pieza del kit puesta en una pista propia (+1 izquierda, −1 derecha en curvas y rizos).</summary>
    [Serializable]
    public class KitEntry
    {
        public int piece;
        public int dir = 1;
        public KitPiece Piece => (KitPiece)piece;
    }

    /// <summary>Un decorado colocado en una pista propia, en ejes de la pista (metros; origen en la línea de salida).</summary>
    [Serializable]
    public class DecorItem
    {
        public int kind;
        public float x, z, yaw;
        public float scale = 1f;
        /// <summary>Variante (anuncio del cartel).</summary>
        public int variant;
    }

    /// <summary>Pista creada por el jugador: piezas del kit en orden (después de la recta de salida) y decorados.</summary>
    [Serializable]
    public class CustomTrackData
    {
        public int version = 1;
        public string name = "";
        public int lanes = 2;
        /// <summary>Ambientación automática (césped, grava, vallas, árboles...) además de los decorados propios.</summary>
        public bool scenery = true;
        public List<KitEntry> pieces = new List<KitEntry>();
        public List<DecorItem> decor = new List<DecorItem>();

        public bool IsEmpty => pieces.Count == 0 && decor.Count == 0;
    }

    /// <summary>Cómo ha quedado una pista propia al cerrarla.</summary>
    public struct TrackCheck
    {
        /// <summary>Piezas de cierre añadidas (curvas y recta calculadas, como la "recta de cierre" de una maqueta).</summary>
        public int closingPieces;
        public float closingLength;
        /// <summary>Desnivel que tiene que bajar (o subir) el cierre para volver a la altura de la salida (m).</summary>
        public float closingRise;
        /// <summary>Puntos donde la pista se pisa consigo misma sin puente ni cruce (en ejes de la pista).</summary>
        public List<Vector3> overlaps;
        public float length;

        public bool Ok => overlaps == null || overlaps.Count == 0;
    }

    /// <summary>
    /// Pistas del creador: 3 huecos guardados en persistentDataPath/pistas, paso a <see cref="TrackLayout"/> y cierre
    /// automático. El cierre une el final con la salida con curva + recta + curva (el camino más corto con un radio fijo,
    /// "curvas de Dubins"), y reparte en él el desnivel que falte.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class CustomTracks
    {
        public const int Slots = 3;
        const string PrefActive = "railrush_pista_propia";
        /// <summary>Carpeta de las pistas (las pruebas usan una temporal).</summary>
        public static string Folder;

        /// <summary>Hueco que se corre o se edita ahora.</summary>
        public static int ActiveSlot
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(PrefActive, 0), 0, Slots - 1);
            set { PlayerPrefs.SetInt(PrefActive, Mathf.Clamp(value, 0, Slots - 1)); PlayerPrefs.Save(); }
        }

        static string Dir => Folder ?? Path.Combine(Application.persistentDataPath, "pistas");
        static string FileOf(int slot) => Path.Combine(Dir, $"pista{slot + 1}.json");

        public static CustomTrackData Load(int slot)
        {
            try
            {
                var f = FileOf(slot);
                if (File.Exists(f))
                {
                    var d = JsonUtility.FromJson<CustomTrackData>(File.ReadAllText(f));
                    if (d != null)
                    {
                        d.pieces ??= new List<KitEntry>();
                        d.decor ??= new List<DecorItem>();
                        d.lanes = d.lanes >= 4 ? 4 : 2;
                        return d;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RailRush] No se pudo leer la pista " + (slot + 1) + ": " + e.Message);
            }
            return new CustomTrackData();
        }

        public static void Save(int slot, CustomTrackData data)
        {
            try
            {
                Directory.CreateDirectory(Dir);
                var f = FileOf(slot);
                var tmp = f + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(data, true));
                if (File.Exists(f)) File.Delete(f);
                File.Move(tmp, f);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RailRush] No se pudo guardar la pista " + (slot + 1) + ": " + e.Message);
            }
        }

        /// <summary>¿Hay una pista guardada en el hueco (con al menos una pieza)?</summary>
        public static bool HasTrack(int slot) => File.Exists(FileOf(slot)) && Load(slot).pieces.Count > 0;

        /// <summary>Borra la pista del hueco.</summary>
        public static void Delete(int slot)
        {
            try
            {
                var f = FileOf(slot);
                if (File.Exists(f)) File.Delete(f);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RailRush] No se pudo borrar la pista " + (slot + 1) + ": " + e.Message);
            }
        }

        public static string Name(int slot, CustomTrackData data = null)
        {
            data ??= Load(slot);
            return string.IsNullOrEmpty(data.name) ? F("Mi pista {0}", slot + 1) : data.name;
        }

        /// <summary>
        /// Identificador para récords, fantasma y medallas: cambia si cambian las piezas (no los decorados), para que un
        /// récord de un trazado no valga para otro.
        /// </summary>
        public static string Id(int slot, CustomTrackData data)
        {
            unchecked
            {
                uint h = 2166136261;
                void Mix(int v) { h = (h ^ (uint)v) * 16777619; }
                Mix(data.lanes);
                foreach (var e in data.pieces) { Mix(e.piece); Mix(e.dir); }
                return $"propia-{slot + 1}-{h:x8}";
            }
        }

        /// <summary>Medidas comunes de una pista propia.</summary>
        public static TrackLayout NewLayout(CustomTrackData data, string id, string name)
        {
            var t = ScriptableObject.CreateInstance<TrackLayout>();
            t.name = "PistaPropia";
            t.trackId = id;
            t.displayName = name;
            t.laneCount = data.lanes >= 4 ? 4 : 2;
            t.trackWidth = 0.078f * t.laneCount;
            t.curveRadii = TrackKit.Radii(t.laneCount);
            return t;
        }

        /// <summary>Piezas del trazado (sin cerrar): la recta de salida y las del jugador.</summary>
        public static void AppendPieces(TrackLayout t, CustomTrackData data)
        {
            t.pieces.Add(TrackPiece.Straight(TrackKit.Straight, T("Recta de meta")));
            foreach (var e in data.pieces) TrackKit.Append(t.pieces, e.Piece, e.dir, t);
        }

        /// <summary>Pista lista para correr: el trazado del jugador cerrado con las piezas de cierre.</summary>
        public static TrackLayout BuildLayout(int slot, CustomTrackData data, out TrackCheck check)
        {
            var t = NewLayout(data, Id(slot, data), Name(slot, data));
            AppendPieces(t, data);
            check = Close(t);
            return t;
        }

        /// <summary>Pista del hueco activo (para <see cref="TrackLibrary.Get"/>).</summary>
        public static TrackLayout ActiveLayout() => BuildLayout(ActiveSlot, Load(ActiveSlot), out _);

        // ------------------------------------------------------------------ cierre

        /// <summary>Pose al final de las piezas (posición en planta, rumbo en grados como TrackPath, altura).</summary>
        public static void EndPose(TrackLayout t, out Vector2 pos, out float yawDeg, out float height)
        {
            var path = new TrackPath(t, 0.02f, closed: false);
            var last = path.Samples[path.Samples.Count - 1];
            pos = new Vector2(last.position.x, last.position.z);
            var f = new Vector2(last.forward.x, last.forward.z);
            // En un rizo el final ya es horizontal; por si acaso, el rumbo de la pieza.
            yawDeg = f.sqrMagnitude > 1e-6f ? Mathf.Atan2(f.x, f.y) * Mathf.Rad2Deg : 0f;
            height = 0f;
            foreach (var p in t.pieces) height += p.rise;
        }

        /// <summary>Añade a <paramref name="t"/> las piezas que lo cierran y comprueba si la pista se pisa consigo misma.</summary>
        public static TrackCheck Close(TrackLayout t)
        {
            var check = new TrackCheck();
            EndPose(t, out var end, out float yaw, out float height);
            var closing = new List<TrackPiece>();
            bool closed = end.magnitude < 0.003f && Mathf.Abs(Mathf.DeltaAngle(yaw, 0f)) < 0.5f;
            if (!closed)
            {
                float bestLen = float.MaxValue;
                List<TrackPiece> best = null;
                // Se prueban los radios 2, 1 y 3 y se queda el cierre más corto.
                foreach (int ri in new[] { 2, 1, 3 })
                {
                    var c = Dubins(end, yaw, Vector2.zero, 0f, t.Radius(ri), out float len);
                    if (c != null && len < bestLen - 1e-4f) { bestLen = len; best = c; }
                }
                closing = best ?? new List<TrackPiece>();
            }
            // Repartir el desnivel que falta entre las piezas de cierre (o una recta si no hay ninguna).
            if (Mathf.Abs(height) > 1e-4f)
            {
                if (closing.Count == 0) closing.Add(TrackPiece.Straight(TrackKit.Straight, T("Cierre")));
                float total = 0f;
                foreach (var p in closing) total += Length(t, p);
                for (int i = 0; i < closing.Count; i++)
                {
                    var p = closing[i];
                    p.rise = -height * Length(t, p) / Mathf.Max(1e-4f, total);
                    closing[i] = p;
                }
            }
            foreach (var p in closing) { check.closingLength += Length(t, p); }
            check.closingPieces = closing.Count;
            check.closingRise = -height;
            t.pieces.AddRange(closing);
            var path = new TrackPath(t, 0.02f);
            check.length = path.Length;
            check.overlaps = Overlaps(path);
            return check;
        }

        static float Length(TrackLayout t, TrackPiece p) => p.type == PieceType.Curve
            ? t.RadiusOf(p) * Mathf.Abs(p.angleDeg) * Mathf.Deg2Rad
            : Mathf.Max(0f, p.length);

        static Vector2 Fwd(float yawDeg) { float r = yawDeg * Mathf.Deg2Rad; return new Vector2(Mathf.Sin(r), Mathf.Cos(r)); }
        /// <summary>Izquierda de un rumbo (en planta x, z): la derecha de TrackPath es (cos, −sin).</summary>
        static Vector2 LeftOf(Vector2 f) => new Vector2(-f.y, f.x);

        /// <summary>
        /// Camino más corto curva-recta-curva con radio r desde (p0, yaw0) hasta (p1, yaw1). Devuelve sus piezas
        /// (curvas con ángulo + izquierda, recta) y su largo, o null si no hay.
        /// </summary>
        public static List<TrackPiece> Dubins(Vector2 p0, float yaw0, Vector2 p1, float yaw1, float r, out float length)
        {
            length = float.MaxValue;
            List<TrackPiece> best = null;
            Vector2 h0 = Fwd(yaw0), h1 = Fwd(yaw1);
            foreach (int s1 in new[] { 1, -1 })
            foreach (int s2 in new[] { 1, -1 })
            {
                // Centro de giro: a la izquierda (s = +1) o a la derecha (s = −1) del rumbo.
                Vector2 c1 = p0 + s1 * r * LeftOf(h0);
                Vector2 c2 = p1 + s2 * r * LeftOf(h1);
                Vector2 D = c2 - c1;
                float d = D.magnitude;
                Vector2 t;
                float straight;
                if (s1 == s2)
                {
                    if (d < 1e-5f) { t = h0; straight = 0f; }
                    else { t = D / d; straight = d; }
                }
                else
                {
                    if (d < 2f * r) continue;
                    Vector2 dh = D / d;
                    float sinB = 2f * s1 * r / d, cosB = Mathf.Sqrt(Mathf.Max(0f, 1f - sinB * sinB));
                    t = cosB * dh + sinB * LeftOf(dh);
                    straight = d * cosB;
                }
                float a1 = TurnAngle(h0, t, s1), a2 = TurnAngle(t, h1, s2);
                float len = r * (a1 + a2) + straight;
                if (len >= length) continue;
                length = len;
                best = new List<TrackPiece>();
                string label = T("Cierre");
                if (a1 > 1e-4f) best.Add(TrackPiece.Arc(r, s1 * a1 * Mathf.Rad2Deg, label));
                if (straight > 0.001f) best.Add(TrackPiece.Straight(straight, label));
                if (a2 > 1e-4f) best.Add(TrackPiece.Arc(r, s2 * a2 * Mathf.Rad2Deg, label));
            }
            return best;
        }

        /// <summary>Ángulo (rad, 0..2π) que hay que girar hacia el lado s (+1 izquierda) para pasar del rumbo a al b.</summary>
        static float TurnAngle(Vector2 a, Vector2 b, int s)
        {
            float left = Mathf.Atan2(Vector2.Dot(b, LeftOf(a)), Vector2.Dot(b, a)); // + = b está girando a la izquierda
            float ang = s > 0 ? left : -left;
            if (ang < 0f) ang += 2f * Mathf.PI;
            if (ang > 2f * Mathf.PI - 1e-4f) ang = 0f;
            return ang;
        }

        // ------------------------------------------------------------------ solapes

        /// <summary>
        /// Puntos donde dos tramos alejados de la pista pasan uno encima del otro a menos de 4,5 cm de altura (no cabe un
        /// coche por debajo) sin ser un cruce. Uno por zona.
        /// </summary>
        public static List<Vector3> Overlaps(TrackPath path)
        {
            var result = new List<Vector3>();
            var pts = new List<TrackPath.Sample>();
            for (float s = 0f; s < path.Length; s += 0.02f) pts.Add(path.Evaluate(s));
            float minDist = path.Layout.trackWidth * 0.92f;
            for (int i = 0; i < pts.Count; i++)
            {
                var a = pts[i];
                if (path.InJumpGap(a.s)) continue;
                bool aCross = path.Pieces[a.pieceIndex].piece.type == PieceType.Crossing;
                for (int j = i + 1; j < pts.Count; j++)
                {
                    var b = pts[j];
                    float ds = Mathf.Abs(a.s - b.s);
                    ds = Mathf.Min(ds, path.Length - ds);
                    if (ds < 0.35f) continue;
                    if (Mathf.Abs(a.position.y - b.position.y) >= 0.045f) continue;
                    var d = new Vector2(a.position.x - b.position.x, a.position.z - b.position.z);
                    if (d.sqrMagnitude >= minDist * minDist) continue;
                    if (path.InJumpGap(b.s)) continue;
                    // Dos cruces que se cruzan entre sí: es justo para lo que están.
                    if (aCross && path.Pieces[b.pieceIndex].piece.type == PieceType.Crossing) continue;
                    var p = (a.position + b.position) * 0.5f;
                    bool near = false;
                    foreach (var o in result) if ((o - p).sqrMagnitude < 0.15f * 0.15f) { near = true; break; }
                    if (!near) result.Add(p);
                }
            }
            return result;
        }
    }
}
