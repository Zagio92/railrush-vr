using System.Collections.Generic;
using System.Text;
using RailRush.Race;
using RailRush.Util;
using UnityEngine;
using UnityEngine.UI;
using static RailRush.Util.Loc;

namespace RailRush.UI
{
    /// <summary>
    /// Tablón de tiempos de circuito: pantalla LED negra sobre un poste con soporte en V, como los de
    /// los circuitos reales. Muestra en vivo la clasificación: posición, número, piloto, última y mejor
    /// vuelta, con dígitos de colores tipo LED. Sin carrera, muestra el récord del circuito.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class TimingBoard : MonoBehaviour
    {
        static readonly Color LedRed = new Color(1f, 0.22f, 0.15f);
        static readonly Color LedGreen = new Color(0.3f, 1f, 0.35f);
        static readonly Color LedYellow = new Color(1f, 0.78f, 0.15f);
        static readonly Color LedPurple = new Color(0.85f, 0.4f, 1f);
        static readonly Color LedOff = new Color(0.16f, 0.17f, 0.18f);
        static readonly Color Header = new Color(0.93f, 0.93f, 0.95f);

        const int Rows = 4;
        const int Cols = 6;
        const float PanelW = 1000f, PanelH = 620f;   // unidades del canvas
        const float Scale = 0.0016f;                 // panel de 1,6 × 1,0 m: legible desde lejos en el visor

        RaceController race;
        string trackId;
        Text title, lapInfo;
        readonly Text[,] cells = new Text[Rows, Cols];
        readonly List<Racer> order = new List<Racer>();
        readonly StringBuilder sb = new StringBuilder();
        float refresh;

        /// <param name="floorPos">Punto del suelo donde va el poste.</param>
        /// <param name="facing">Hacia dónde mira la pantalla (horizontal).</param>
        public static TimingBoard Build(Vector3 floorPos, Vector3 facing, float boardCenterHeight, string trackId)
        {
            var go = new GameObject("Tablon de tiempos");
            facing.y = 0f;
            go.transform.SetPositionAndRotation(floorPos, Quaternion.LookRotation(facing.normalized, Vector3.up));
            var board = go.AddComponent<TimingBoard>();
            board.trackId = trackId;
            board.BuildInternal(boardCenterHeight);
            return board;
        }

        public void SetRace(RaceController r) => race = r;

        void BuildInternal(float centerY)
        {
            var steel = MaterialLibrary.Lit(new Color(0.55f, 0.57f, 0.6f), 0.5f, 0.7f);
            var black = MaterialLibrary.Lit(new Color(0.02f, 0.02f, 0.025f), 0.6f);
            var frame = MaterialLibrary.Lit(new Color(0.12f, 0.12f, 0.13f), 0.4f, 0.4f);
            float w = PanelW * Scale, h = PanelH * Scale;
            float bottom = centerY - h * 0.5f;

            // Poste central y soporte en V bajo la pantalla.
            float vTop = bottom - 0.02f, vBottom = bottom - 0.32f;
            MaterialLibrary.Primitive(PrimitiveType.Cylinder, transform, new Vector3(0f, vBottom * 0.5f, -0.03f), new Vector3(0.06f, vBottom * 0.5f, 0.06f), steel, "Poste");
            foreach (float sx in new[] { -1f, 1f })
            {
                var arm = MaterialLibrary.Primitive(PrimitiveType.Cylinder, transform, Vector3.zero, new Vector3(0.035f, 1f, 0.035f), steel, "BrazoV");
                var a = new Vector3(0f, vBottom, -0.03f);
                var b = new Vector3(sx * w * 0.38f, vTop, -0.03f);
                arm.transform.localPosition = (a + b) * 0.5f;
                arm.transform.localRotation = Quaternion.FromToRotation(Vector3.up, (b - a).normalized);
                arm.transform.localScale = new Vector3(0.035f, (b - a).magnitude * 0.5f, 0.035f);
            }
            MaterialLibrary.Primitive(PrimitiveType.Cube, transform, new Vector3(0f, vTop, -0.03f), new Vector3(w * 0.8f, 0.03f, 0.04f), steel, "Travesano");
            // Caja de la pantalla con marco.
            MaterialLibrary.Primitive(PrimitiveType.Cube, transform, new Vector3(0f, centerY, -0.03f), new Vector3(w + 0.04f, h + 0.04f, 0.08f), frame, "Caja");
            MaterialLibrary.Primitive(PrimitiveType.Cube, transform, new Vector3(0f, centerY, 0.0110f), new Vector3(w, h, 0.002f), black, "Pantalla");

            // Canvas sobre la cara delantera (+Z local del tablón, que mira hacia "facing").
            var cgo = new GameObject("Texto", typeof(RectTransform));
            cgo.transform.SetParent(transform, false);
            var canvas = cgo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)cgo.transform;
            rt.sizeDelta = new Vector2(PanelW, PanelH);
            rt.localScale = Vector3.one * Scale;
            rt.localPosition = new Vector3(0f, centerY, 0.0125f);
            // El tablón "mira" hacia facing (+Z); el texto de uGUI se lee mirando hacia +Z del canvas,
            // así que se gira 180° para leerse desde delante.
            rt.localRotation = Quaternion.Euler(0f, 180f, 0f);

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            title = Cell(rt, font, "RAILRUSH VR", 52, new Vector2(-PanelW * 0.5f + 30f, PanelH * 0.5f - 50f), new Vector2(560f, 60f), LedYellow, TextAnchor.MiddleLeft);
            lapInfo = Cell(rt, font, "", 52, new Vector2(PanelW * 0.5f - 30f - 380f, PanelH * 0.5f - 50f), new Vector2(380f, 60f), LedGreen, TextAnchor.MiddleRight);

            // Columnas: POS · Nº · PILOTO · ÚLTIMA · MEJOR.
            // Columnas: POS · Nº · PILOTO · SALIDAS · ÚLTIMA · MEJOR.
            float[] colX = { 25f, 115f, 205f, 425f, 545f, 775f };
            float[] colW = { 85f, 85f, 215f, 115f, 225f, 215f };
            string[] heads = { T("POS"), T("Nº"), T("PILOTO"), T("SAL."), T("ÚLTIMA"), T("MEJOR") };
            float y0 = PanelH * 0.5f - 125f;
            for (int c = 0; c < Cols; c++)
                Cell(rt, font, heads[c], 38, new Vector2(-PanelW * 0.5f + colX[c], y0), new Vector2(colW[c], 50f), Header, TextAnchor.MiddleLeft);
            for (int r = 0; r < Rows; r++)
            {
                float y = y0 - 92f - r * 100f;
                for (int c = 0; c < Cols; c++)
                    cells[r, c] = Cell(rt, font, "", 66, new Vector2(-PanelW * 0.5f + colX[c], y), new Vector2(colW[c], 90f), LedOff, TextAnchor.MiddleLeft);
            }
            Refresh();
        }

        static Text Cell(RectTransform parent, Font font, string text, int size, Vector2 topLeft, Vector2 box, Color color, TextAnchor align)
        {
            var go = new GameObject("Celda", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = topLeft;
            rt.sizeDelta = box;
            var t = go.AddComponent<Text>();
            t.font = font;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = FontStyle.Bold;
            t.color = color;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 12;
            t.resizeTextMaxSize = size;
            t.raycastTarget = false;
            return t;
        }

        void Update()
        {
            refresh -= Time.unscaledDeltaTime;
            if (refresh > 0f) return;
            refresh = 0.2f; // como un tablón real: se actualiza a saltos
            Refresh();
        }

        void Refresh()
        {
            order.Clear();
            if (race != null) order.AddRange(race.Racers);
            // Clasificación: más vueltas y, a igualdad, más distancia recorrida.
            order.Sort((a, b) =>
            {
                int byLaps = b.LapsCompleted.CompareTo(a.LapsCompleted);
                if (byLaps != 0) return byLaps;
                float da = a.Car != null ? a.Car.TotalDistance : 0f, db = b.Car != null ? b.Car.TotalDistance : 0f;
                return db.CompareTo(da);
            });

            float bestOverall = float.MaxValue;
            foreach (var r in order) if (r.BestLapTime > 0f) bestOverall = Mathf.Min(bestOverall, r.BestLapTime);

            if (race != null)
            {
                int lead = order.Count > 0 ? order[0].LapsCompleted + 1 : 0;
                if (race.totalLaps > 0) lead = Mathf.Min(lead, race.totalLaps);
                lapInfo.text = race.Phase == RacePhase.Finished ? T("FINAL")
                    : race.totalLaps > 0 ? F("VUELTA {0}/{1}", lead, race.totalLaps) : F("VUELTA {0}", lead);
            }
            else
            {
                float record = PlayerPrefs.GetFloat("railrush_mejor_vuelta_" + trackId, -1f);
                lapInfo.text = record > 0f ? T("RÉCORD ") + RaceController.FormatTime(record) : "";
            }

            // Contrarreloj: debajo del jugador, los tiempos de las medallas (OK si tu récord ya la alcanza).
            bool medals = race != null && race.TimeTrial;
            for (int row = 0; row < Rows; row++)
            {
                if (medals && row >= order.Count && row - order.Count < 3)
                {
                    var medal = (Medal)(3 - (row - order.Count));
                    float target = race.MedalTargets.TimeFor(medal);
                    var colour = Medals.ColorOf(medal);
                    bool done = race.Player != null && race.Player.BestLapTime > 0f && race.Player.BestLapTime <= target;
                    Set(row, 0, done ? "OK" : "", LedGreen);
                    Set(row, 1, "", LedOff);
                    Set(row, 2, Medals.Name(medal).ToUpperInvariant(), colour);
                    Set(row, 3, "", LedOff);
                    Set(row, 4, "", LedOff);
                    Set(row, 5, RaceController.FormatTime(target), colour);
                }
                else if (row < order.Count)
                {
                    var r = order[row];
                    Set(row, 0, (row + 1).ToString(), row == 0 ? LedGreen : LedRed);
                    Set(row, 1, r.IsPlayer ? "25" : (7 + row * 4).ToString(), LedYellow);
                    Set(row, 2, r.IsPlayer ? T("TÚ") : r.Name.ToUpperInvariant(), Header);
                    Set(row, 3, r.Deslots.ToString(), r.Deslots > 0 ? LedRed : LedGreen);
                    Set(row, 4, r.LastLapTime > 0f ? RaceController.FormatTime(r.LastLapTime) : "--", LedGreen);
                    bool fastest = r.BestLapTime > 0f && Mathf.Approximately(r.BestLapTime, bestOverall);
                    Set(row, 5, r.BestLapTime > 0f ? RaceController.FormatTime(r.BestLapTime) : "--", fastest ? LedPurple : LedYellow);
                }
                else
                {
                    // Filas apagadas, como los LED sin datos.
                    Set(row, 0, (row + 1).ToString(), LedOff);
                    for (int c = 1; c < Cols; c++) Set(row, c, c >= 4 ? "0.000" : "--", LedOff);
                }
            }
        }

        void Set(int row, int col, string text, Color color)
        {
            var t = cells[row, col];
            if (t.text != text) t.text = text;
            t.color = color;
        }
    }
}
