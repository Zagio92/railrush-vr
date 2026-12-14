using System.Collections.Generic;
using RailRush.Cars;
using RailRush.Race;
using RailRush.Util;
using UnityEngine;
using UnityEngine.UI;
using static RailRush.Util.Loc;

namespace RailRush.UI
{
    /// <summary>
    /// "Race TV": pantalla grande de retransmisión junto a la mesa (idea sacada del programa FasLaps del vídeo de
    /// Carrera Digital que pasó Sergio). Con el estilo RailRush VR Look (fondo #141824, azul y ámbar, Rajdhani e Inter):
    /// - antes del verde, la parrilla de salida (puesto, dorsal, piloto, carril y coche);
    /// - en carrera, la torre de posiciones en directo: las filas se deslizan al adelantar y se iluminan en verde
    ///   (gana un puesto) o rojo (lo pierde); vueltas, diferencia con el líder, mejor vuelta y, en resistencia,
    ///   la gasolina de cada coche y quién está en boxes;
    /// - al final, los resultados con el podio;
    /// - abajo, un rótulo con lo último que ha pasado ("¡Vuelta rápida!", "¡Fuera de pista!"...).
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class RaceTv : MonoBehaviour
    {
        public static readonly Color PlayerColor = UiKit.Blue;
        static readonly Color[] RivalPalette =
        {
            new Color(0.93f, 0.23f, 0.2f),   // rojo
            new Color(1f, 0.85f, 0.2f),      // amarillo
            new Color(0.3f, 0.85f, 0.4f),    // verde
            new Color(0.72f, 0.45f, 1f),     // morado
            new Color(1f, 0.55f, 0.15f),     // naranja
            new Color(0.92f, 0.93f, 0.95f),  // blanco
        };
        public static Color RivalColor(int n) => RivalPalette[((n % RivalPalette.Length) + RivalPalette.Length) % RivalPalette.Length];

        static readonly Color Gold = new Color(1f, 0.8f, 0.22f);
        static readonly Color Silver = new Color(0.76f, 0.79f, 0.84f);
        static readonly Color Bronze = new Color(0.82f, 0.52f, 0.27f);
        static readonly Color Purple = new Color(0.78f, 0.45f, 1f);
        static readonly Color Live = new Color(0.95f, 0.2f, 0.2f);
        static readonly Color Up = new Color(0.25f, 0.85f, 0.4f);
        static readonly Color Down = new Color(0.95f, 0.25f, 0.2f);

        const float W = 1600f, H = 900f;
        const float Scale = 0.001f;   // 1,6 × 0,9 m
        const int MaxRows = 6;
        const float RowStep = 92f, RowH = 82f, FirstRowY = 178f, FuelW = 160f;

        class Row
        {
            public RectTransform rt;
            public Image bg, posBox, chip, fuelBack, fuelFill, tagBox;
            public Text pos, num, name, a, b, c, tag;
            public Racer racer;
            public float y;
            public int index = -1;
            public float flash;
            public Color flashColor;
        }

        RaceController race;
        string trackName;
        RectTransform screen;
        Text status, title, ticker, idleText;
        Text[] heads;
        GameObject idle, table;
        Image liveDot;
        readonly List<Row> rows = new List<Row>();
        readonly List<Racer> order = new List<Racer>();
        string tickerText;
        float tickerTimer;
        float refresh;

        public static RaceTv Build(Vector3 floorPos, Vector3 facing, float centerY, string trackName)
        {
            var go = new GameObject("Race TV");
            facing.y = 0f;
            if (facing.sqrMagnitude < 1e-6f) facing = Vector3.forward;
            go.transform.SetPositionAndRotation(floorPos, Quaternion.LookRotation(facing.normalized, Vector3.up));
            var tv = go.AddComponent<RaceTv>();
            tv.trackName = trackName;
            tv.BuildInternal(centerY);
            return tv;
        }

        public void SetRace(RaceController r)
        {
            if (race != null) race.Message -= OnMessage;
            race = r;
            if (race != null) race.Message += OnMessage;
            foreach (var row in rows) Destroy(row.rt.gameObject);
            rows.Clear();
            tickerText = null;
            tickerTimer = 0f;
            refresh = 0f;
        }

        void OnDestroy()
        {
            if (race != null) race.Message -= OnMessage;
        }

        void OnMessage(string text, float seconds)
        {
            if (string.IsNullOrEmpty(text)) return;
            // Los avisos de varias líneas (salida) se leen en una.
            tickerText = text.Replace("\n", "   ·   ");
            tickerTimer = Mathf.Max(3.5f, seconds + 1.5f);
        }

        // ------------------------------------------------------------------ construcción

        void BuildInternal(float centerY)
        {
            float w = W * Scale, h = H * Scale;
            var steel = MaterialLibrary.Lit(new Color(0.2f, 0.21f, 0.24f), 0.5f, 0.6f);
            var frame = MaterialLibrary.Lit(new Color(0.05f, 0.055f, 0.07f), 0.5f, 0.3f);
            var black = MaterialLibrary.Lit(new Color(0.01f, 0.012f, 0.018f), 0.7f);
            // Pie de televisor de plató: dos patas y base.
            float bottom = centerY - h * 0.5f;
            foreach (float sx in new[] { -1f, 1f })
            {
                MaterialLibrary.Primitive(PrimitiveType.Cube, transform, new Vector3(sx * w * 0.32f, bottom * 0.5f, -0.04f), new Vector3(0.05f, bottom, 0.05f), steel, "Pata");
                MaterialLibrary.Primitive(PrimitiveType.Cube, transform, new Vector3(sx * w * 0.32f, 0.01f, -0.04f), new Vector3(0.12f, 0.02f, 0.45f), steel, "Base");
            }
            MaterialLibrary.Primitive(PrimitiveType.Cube, transform, new Vector3(0f, centerY, -0.035f), new Vector3(w + 0.05f, h + 0.05f, 0.06f), frame, "Marco");
            MaterialLibrary.Primitive(PrimitiveType.Cube, transform, new Vector3(0f, centerY, 0.0005f), new Vector3(w, h, 0.002f), black, "Pantalla");

            var cgo = new GameObject("Imagen", typeof(RectTransform));
            cgo.transform.SetParent(transform, false);
            var canvas = cgo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            screen = (RectTransform)cgo.transform;
            screen.sizeDelta = new Vector2(W, H);
            screen.localScale = Vector3.one * Scale;
            screen.localPosition = new Vector3(0f, centerY, 0.002f);
            // Como el tablón de tiempos: el texto de uGUI se lee mirando hacia +Z del canvas.
            screen.localRotation = Quaternion.Euler(0f, 180f, 0f);

            UiKit.Box("Fondo", screen, Vector2.zero, new Vector2(W, H), new Color(0.078f, 0.094f, 0.141f, 1f), 0f);

            // Cabecera: marca, circuito, estado de la carrera y "en directo".
            UiKit.Box("Cabecera", screen, new Vector2(0f, H * 0.5f - 55f), new Vector2(W, 110f), new Color(0.106f, 0.129f, 0.2f, 1f), 0f);
            var brand = UiKit.Box("Marca", screen, new Vector2(-W * 0.5f + 175f, H * 0.5f - 55f), new Vector2(300f, 72f), UiKit.Amber, 14f);
            UiKit.Label(brand.transform, "RAILRUSH TV", UiKit.Title, 50, Vector2.zero, new Vector2(280f, 70f), UiKit.Ink, TextAnchor.MiddleCenter);
            UiKit.Label(screen, (trackName ?? "").ToUpperInvariant(), UiKit.TitleSemi, 46, new Vector2(-145f, H * 0.5f - 55f), new Vector2(560f, 80f), Color.white);
            status = UiKit.Label(screen, "", UiKit.Title, 60, new Vector2(W * 0.5f - 400f, H * 0.5f - 55f), new Vector2(420f, 90f), UiKit.Amber, TextAnchor.MiddleRight);
            liveDot = UiKit.Disc("Directo", screen, new Vector2(W * 0.5f - 150f, H * 0.5f - 55f), 22f, Live);
            UiKit.Label(screen, T("EN DIRECTO"), UiKit.BodySemi, 22, new Vector2(W * 0.5f - 70f, H * 0.5f - 55f), new Vector2(130f, 40f), UiKit.Soft);

            title = UiKit.Label(screen, "", UiKit.Title, 44, new Vector2(-W * 0.5f + 330f, 290f), new Vector2(600f, 60f), UiKit.Blue);

            // Pantalla sin carrera.
            idle = UiKit.Rect("Sin carrera", screen, Vector2.zero, new Vector2(W, H)).gameObject;
            var logo = Resources.Load<Texture2D>("RailRush/Logo");
            if (logo != null)
            {
                var raw = UiKit.Rect("Logo", idle.transform, new Vector2(0f, 60f), new Vector2(560f, 560f * logo.height / Mathf.Max(1f, logo.width))).gameObject.AddComponent<RawImage>();
                raw.texture = logo;
                raw.raycastTarget = false;
            }
            idleText = UiKit.Label(idle.transform, "", UiKit.BodySemi, 34, new Vector2(0f, -250f), new Vector2(1300f, 120f), UiKit.Soft, TextAnchor.MiddleCenter);

            // Tabla: cabeceras de columna (las filas se crean al empezar cada carrera).
            table = UiKit.Rect("Tabla", screen, Vector2.zero, new Vector2(W, H)).gameObject;
            heads = new Text[7];
            heads[0] = UiKit.Label(table.transform, T("POS"), UiKit.BodySemi, 22, new Vector2(-730f, 235f), new Vector2(90f, 34f), UiKit.Muted, TextAnchor.MiddleCenter);
            heads[1] = UiKit.Label(table.transform, T("PILOTO"), UiKit.BodySemi, 22, new Vector2(-430f, 235f), new Vector2(320f, 34f), UiKit.Muted);
            heads[2] = UiKit.Label(table.transform, "", UiKit.BodySemi, 22, new Vector2(-130f, 235f), new Vector2(230f, 34f), UiKit.Muted, TextAnchor.MiddleCenter);
            heads[3] = UiKit.Label(table.transform, "", UiKit.BodySemi, 22, new Vector2(130f, 235f), new Vector2(250f, 34f), UiKit.Muted, TextAnchor.MiddleCenter);
            heads[4] = UiKit.Label(table.transform, "", UiKit.BodySemi, 22, new Vector2(380f, 235f), new Vector2(230f, 34f), UiKit.Muted, TextAnchor.MiddleCenter);
            heads[5] = UiKit.Label(table.transform, "", UiKit.BodySemi, 22, new Vector2(585f, 235f), new Vector2(170f, 34f), UiKit.Muted, TextAnchor.MiddleCenter);
            heads[6] = UiKit.Label(table.transform, "", UiKit.BodySemi, 22, new Vector2(725f, 235f), new Vector2(110f, 34f), UiKit.Muted, TextAnchor.MiddleCenter);

            // Rótulo inferior.
            var bar = UiKit.Box("Rotulo", screen, new Vector2(0f, -H * 0.5f + 42f), new Vector2(W, 84f), new Color(0.106f, 0.129f, 0.2f, 1f), 0f);
            UiKit.Box("Franja", bar.transform, new Vector2(-W * 0.5f + 6f, 0f), new Vector2(12f, 84f), UiKit.Amber, 0f);
            ticker = UiKit.Label(bar.transform, "", UiKit.BodySemi, 32, new Vector2(10f, 0f), new Vector2(W - 80f, 70f), Color.white);
            Refresh();
        }

        Row NewRow(Racer r)
        {
            var row = new Row { racer = r };
            var bg = UiKit.Box("Fila", table.transform, new Vector2(0f, FirstRowY), new Vector2(W - 40f, RowH), new Color(0.106f, 0.129f, 0.2f, 1f), 12f);
            row.rt = bg.rectTransform;
            row.bg = bg;
            var t = row.rt;
            float x0 = -(W - 40f) * 0.5f; // borde izquierdo de la fila (coordenadas locales de la fila)
            row.posBox = UiKit.Box("Puesto", t, new Vector2(x0 + 50f, 0f), new Vector2(80f, RowH - 12f), UiKit.ButtonIdle, 10f);
            row.pos = UiKit.Label(row.posBox.transform, "", UiKit.Title, 52, Vector2.zero, new Vector2(78f, RowH - 12f), Color.white, TextAnchor.MiddleCenter);
            row.chip = UiKit.Box("Color", t, new Vector2(x0 + 104f, 0f), new Vector2(12f, RowH - 18f), r.Color, 4f);
            row.num = UiKit.Label(t, "", UiKit.TitleSemi, 34, new Vector2(x0 + 150f, 0f), new Vector2(70f, 60f), UiKit.Muted, TextAnchor.MiddleCenter);
            row.name = UiKit.Label(t, "", UiKit.Title, 44, new Vector2(x0 + 345f, 0f), new Vector2(320f, 70f), Color.white);
            row.a = UiKit.Label(t, "", UiKit.TitleSemi, 44, new Vector2(-130f, 0f), new Vector2(230f, 70f), Color.white, TextAnchor.MiddleCenter);
            row.b = UiKit.Label(t, "", UiKit.TitleSemi, 44, new Vector2(130f, 0f), new Vector2(250f, 70f), UiKit.Soft, TextAnchor.MiddleCenter);
            row.c = UiKit.Label(t, "", UiKit.TitleSemi, 44, new Vector2(380f, 0f), new Vector2(230f, 70f), UiKit.Soft, TextAnchor.MiddleCenter);
            row.fuelBack = UiKit.Box("Gasolina", t, new Vector2(585f, 0f), new Vector2(FuelW, 24f), new Color(1f, 1f, 1f, 0.12f), 6f);
            var fill = UiKit.Rect("Nivel", row.fuelBack.transform, new Vector2(-FuelW * 0.5f, 0f), new Vector2(FuelW, 24f));
            fill.pivot = new Vector2(0f, 0.5f);
            row.fuelFill = fill.gameObject.AddComponent<Image>();
            row.fuelFill.raycastTarget = false;
            row.tagBox = UiKit.Box("Etiqueta", t, new Vector2(725f, 0f), new Vector2(100f, 44f), UiKit.Amber, 10f);
            row.tag = UiKit.Label(row.tagBox.transform, "", UiKit.BodySemi, 22, Vector2.zero, new Vector2(96f, 40f), UiKit.Ink, TextAnchor.MiddleCenter);
            if (r.IsPlayer)
            {
                // El jugador, con un marco azul para encontrarse de un vistazo.
                var outline = UiKit.Box("Marco", t, Vector2.zero, new Vector2(W - 40f, RowH), UiKit.Blue, 12f, UiKit.RoundedOutline);
                outline.transform.SetAsFirstSibling();
                bg.color = new Color(0.12f, 0.2f, 0.33f, 1f);
            }
            return row;
        }

        // ------------------------------------------------------------------ actualización

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (race != null && race.Phase == RacePhase.Racing)
                liveDot.color = Mathf.Repeat(Time.unscaledTime, 1.2f) < 0.8f ? Live : new Color(Live.r, Live.g, Live.b, 0.25f);
            else
                liveDot.color = new Color(Live.r, Live.g, Live.b, race != null ? 0.9f : 0.25f);

            refresh -= dt;
            if (refresh <= 0f)
            {
                refresh = 0.25f;
                Refresh();
            }

            // Las filas se deslizan hasta su puesto y se apagan los destellos.
            foreach (var row in rows)
            {
                float target = row.index >= 0 ? FirstRowY - row.index * RowStep : row.y;
                row.y = Mathf.Lerp(row.y, target, 1f - Mathf.Exp(-8f * dt));
                row.rt.anchoredPosition = new Vector2(0f, row.y);
                if (row.flash > 0f)
                {
                    row.flash -= dt;
                    var baseColor = row.racer.IsPlayer ? new Color(0.12f, 0.2f, 0.33f, 1f) : new Color(0.106f, 0.129f, 0.2f, 1f);
                    row.bg.color = Color.Lerp(baseColor, row.flashColor, Mathf.Clamp01(row.flash / 1.5f) * 0.7f);
                }
            }

            if (tickerTimer > 0f)
            {
                tickerTimer -= dt;
                if (tickerTimer <= 0f) tickerText = null;
            }
        }

        void Refresh()
        {
            bool hasRace = race != null && race.Racers.Count > 0;
            idle.SetActive(!hasRace);
            table.SetActive(hasRace);
            if (!hasRace)
            {
                title.text = "";
                status.text = "";
                float record = PlayerPrefs.GetFloat("railrush_mejor_vuelta_" + TrackIdOrEmpty(), -1f);
                idleText.text = T("Elige una carrera en el menú y sal a la pista");
                ticker.text = record > 0f ? F("Récord de vuelta {0}", RaceController.FormatTime(record)) : T("RailRush TV · retransmisión en directo desde la mesa");
                return;
            }

            // Filas: una por piloto (se crean al empezar la carrera).
            if (rows.Count != Mathf.Min(MaxRows, race.Racers.Count) || (rows.Count > 0 && rows[0].racer.Car == null))
            {
                foreach (var row in rows) Destroy(row.rt.gameObject);
                rows.Clear();
                for (int i = 0; i < race.Racers.Count && i < MaxRows; i++) rows.Add(NewRow(race.Racers[i]));
            }

            var phase = race.Phase;
            bool endurance = race.Endurance;
            order.Clear();
            if (phase == RacePhase.Countdown)
            {
                order.AddRange(race.Racers);
                order.Sort((x, y) => x.GridPosition.CompareTo(y.GridPosition));
            }
            else
            {
                order.AddRange(race.Standings);
            }

            // Cabecera y títulos.
            Racer leader = order.Count > 0 ? order[0] : null;
            if (phase == RacePhase.Countdown)
            {
                title.text = T("PARRILLA DE SALIDA");
                status.text = race.LightStage >= 1 && race.LightStage <= 3 ? F("SALIDA EN {0}", 4 - race.LightStage) : T("A PARRILLA");
                SetHeads(T("CARRIL"), T("COCHE"), "", "", "");
            }
            else
            {
                title.text = phase == RacePhase.Finished ? T("RESULTADOS")
                    : endurance ? T("RESISTENCIA") : race.TimeTrial ? T("CONTRARRELOJ") : T("CLASIFICACIÓN");
                if (phase == RacePhase.Finished) status.text = T("FINAL");
                else if (endurance) status.text = race.TimeUp ? T("ÚLTIMA VUELTA") : FormatClock(race.TimeLeft);
                else if (race.totalLaps > 0)
                {
                    int lap = leader != null ? Mathf.Min(leader.LapsCompleted + 1, race.totalLaps) : 1;
                    status.text = lap >= race.totalLaps ? T("ÚLTIMA VUELTA") : F("VUELTA {0}/{1}", lap, race.totalLaps);
                }
                else status.text = F("VUELTA {0}", leader != null ? leader.LapsCompleted + 1 : 1);
                SetHeads(T("VUELTAS"), phase == RacePhase.Finished ? T("TIEMPO") : T("DIF."), T("MEJOR"), endurance ? T("GASOLINA") : "", "");
            }

            float bestOverall = float.MaxValue;
            foreach (var r in order) if (r.BestLapTime > 0f) bestOverall = Mathf.Min(bestOverall, r.BestLapTime);

            for (int i = 0; i < order.Count; i++)
            {
                var r = order[i];
                var row = rows.Find(x => x.racer == r);
                if (row == null) continue;
                if (row.index < 0) row.y = FirstRowY - i * RowStep; // primera vez: sin animación
                else if (phase == RacePhase.Racing && i != row.index)
                {
                    row.flash = 1.5f;
                    row.flashColor = i < row.index ? Up : Down;
                }
                row.index = i;
                FillRow(row, r, i, leader, phase, endurance, bestOverall);
            }

            ticker.text = tickerText ?? TickerSummary(leader);
        }

        void FillRow(Row row, Racer r, int i, Racer leader, RacePhase phase, bool endurance, float bestOverall)
        {
            bool finished = phase == RacePhase.Finished;
            row.pos.text = (i + 1).ToString();
            Color posColor = finished && i == 0 ? Gold : finished && i == 1 ? Silver : finished && i == 2 ? Bronze
                : i == 0 && phase != RacePhase.Countdown ? UiKit.Amber : UiKit.ButtonIdle;
            row.posBox.color = posColor;
            row.pos.color = posColor == UiKit.ButtonIdle ? Color.white : UiKit.Ink;
            row.chip.color = r.Color;
            row.num.text = "#" + r.Number;
            row.name.text = r.IsPlayer ? T("TÚ") : r.Name.ToUpperInvariant();

            if (phase == RacePhase.Countdown)
            {
                row.a.text = r.Car != null ? (r.Car.Lane + 1).ToString() : "";
                row.b.text = r.Car != null ? r.Car.Spec.displayName : "";
                row.b.color = UiKit.Soft;
                row.c.text = "";
            }
            else
            {
                row.a.text = r.LapsCompleted.ToString();
                if (finished)
                    row.b.text = i == 0 ? RaceController.FormatTime(r.TotalTime) : r.Finished ? RaceStandings.Gap(leader, r) : T("—");
                else
                    row.b.text = i == 0 ? T("LÍDER") : RaceStandings.Gap(leader, r);
                row.b.color = i == 0 && !finished ? UiKit.Amber : UiKit.Soft;
                bool fastest = r.BestLapTime > 0f && Mathf.Approximately(r.BestLapTime, bestOverall);
                row.c.text = r.BestLapTime > 0f ? RaceController.FormatTime(r.BestLapTime) : "--";
                row.c.color = fastest ? Purple : UiKit.Soft;
            }

            // Gasolina (resistencia).
            bool showFuel = endurance && phase != RacePhase.Countdown;
            row.fuelBack.gameObject.SetActive(showFuel);
            if (showFuel)
            {
                float f = Mathf.Clamp01(r.Fuel);
                row.fuelFill.rectTransform.sizeDelta = new Vector2(FuelW * f, 24f);
                row.fuelFill.color = f < FuelSystem.LowFuel ? Down : f < 0.45f ? UiKit.Amber : Up;
            }

            // Etiqueta: en boxes, fuera de pista o en meta.
            string tag = null;
            Color tagColor = UiKit.Amber;
            if (r.Finished && phase != RacePhase.Countdown) { tag = T("META"); tagColor = Color.white; }
            else if (r.Refuelling || (r.Car != null && r.Car.InPitLane)) { tag = T("BOXES"); tagColor = UiKit.Amber; }
            else if (r.Car != null && r.Car.State != CarState.OnTrack && phase == RacePhase.Racing) { tag = T("FUERA"); tagColor = Down; }
            else if (endurance && r.Fuel <= 0f && phase == RacePhase.Racing) { tag = T("SECO"); tagColor = Down; }
            row.tagBox.gameObject.SetActive(tag != null);
            if (tag != null)
            {
                row.tag.text = tag;
                row.tagBox.color = tagColor;
            }
        }

        string TickerSummary(Racer leader)
        {
            var p = race.Player;
            if (p == null) return "";
            if (race.Phase == RacePhase.Countdown)
                return race.Endurance ? F("Resistencia de {0} minutos · {1} coches en pista", Mathf.RoundToInt(race.RaceDuration / 60f), race.Racers.Count)
                     : race.totalLaps > 0 ? F("Carrera a {0} vueltas · {1} coches en pista", race.totalLaps, race.Racers.Count)
                     : T("Contrarreloj · tu mejor vuelta es el fantasma");
            int pos = race.PositionOf(p);
            string s = F("TÚ  P{0}", pos);
            if (p.BestLapTime > 0f) s += "   ·   " + F("Mejor vuelta {0}", RaceController.FormatTime(p.BestLapTime));
            if (race.Endurance) s += "   ·   " + F("Gasolina {0:0} %   ·   Paradas {1}", p.Fuel * 100f, p.PitStops);
            if (race.Phase == RacePhase.Finished && leader != null)
                s = leader.IsPlayer ? T("¡Has ganado!") + "   ·   " + s : F("Gana {0}", leader.Name) + "   ·   " + s;
            return s;
        }

        void SetHeads(string a, string b, string c, string d, string e)
        {
            heads[2].text = a;
            heads[3].text = b;
            heads[4].text = c;
            heads[5].text = d;
            heads[6].text = e;
        }

        string TrackIdOrEmpty() => race != null ? race.TrackId : lastTrackId;

        string lastTrackId = "";

        /// <summary>Identificador del circuito para el récord que se enseña sin carrera.</summary>
        public void SetTrackId(string id) => lastTrackId = id ?? "";

        public static string FormatClock(float seconds)
        {
            int t = Mathf.CeilToInt(Mathf.Max(0f, seconds));
            return $"{t / 60:00}:{t % 60:00}";
        }
    }
}
