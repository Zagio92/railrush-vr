using System;
using System.Collections.Generic;
using RailRush.Create;
using RailRush.Race;
using RailRush.Track;
using static RailRush.Util.Loc;
using UnityEngine;
using UnityEngine.UI;

namespace RailRush.UI
{
    /// <summary>
    /// Páginas del creador de pistas: "Mis pistas" (3 huecos con su plano: editar, correr o borrar) y el taller, que se
    /// abre en una sala propia con la pista en obras sobre la mesa. El taller tiene dos pestañas: Piezas del circuito
    /// (la pieza elegida se añade al final, con el sentido de giro elegido) y Decorados (se colocan apuntando a la mesa).
    /// </summary>
    public partial class MainMenu
    {
        /// <summary>El jugador quiere editar (o crear) la pista de un hueco: hay que abrir el taller.</summary>
        public event Action<int> EditTrack;

        TrackWorkshop workshop;
        MenuButton createRail;

        // Mis pistas.
        readonly MenuButton[] slotEdit = new MenuButton[CustomTracks.Slots];
        readonly MenuButton[] slotPlay = new MenuButton[CustomTracks.Slots];
        readonly MenuButton[] slotDelete = new MenuButton[CustomTracks.Slots];
        readonly RawImage[] slotMap = new RawImage[CustomTracks.Slots];
        readonly Text[] slotName = new Text[CustomTracks.Slots];
        readonly Text[] slotInfo = new Text[CustomTracks.Slots];
        readonly Texture2D[] slotTex = new Texture2D[CustomTracks.Slots];

        // Taller.
        bool decorTab;
        int curveDir = 1;   // +1 izquierda, −1 derecha
        Transform piecesGroup, decorGroup;
        readonly List<MenuButton> pieceButtons = new List<MenuButton>();
        readonly List<MenuButton> decorButtons = new List<MenuButton>();
        readonly Dictionary<MenuButton, string> describe = new Dictionary<MenuButton, string>();
        MenuButton undoButton, saveButton, sceneryButton, clearButton, testButton, removeButton, clearDecorButton;
        Text workshopInfo;
        string workshopStatus = "";

        // Confirmar lo que no se puede deshacer: el botón pide una segunda pulsación durante 3 s.
        MenuButton confirmButton;
        string confirmText;
        float confirmUntil;

        const float ConfirmTime = 3f;

        // ------------------------------------------------------------------ Mis pistas

        void BuildCreatePage()
        {
            var p = NewPage(Page.Create);
            var list = pageButtons[Page.Create];
            const float gap = 30f;
            float cw = (Right - Left - gap * 2f) / CustomTracks.Slots;
            for (int i = 0; i < CustomTracks.Slots; i++)
            {
                int slot = i;
                float cx = Left + cw * 0.5f + i * (cw + gap);
                UiKit.Box("Hueco", p, new Vector2(cx, (ContentTop + ContentBottom) * 0.5f), new Vector2(cw, ContentTop - ContentBottom), UiKit.Card, 22f);
                UiKit.Box("FondoPlano", p, new Vector2(cx, ContentTop - 135f), new Vector2(cw - 28f, 245f), new Color(0f, 0f, 0f, 0.25f), 16f);
                slotMap[i] = UiKit.Rect("Plano", p, new Vector2(cx, ContentTop - 135f), new Vector2(cw - 50f, 225f)).gameObject.AddComponent<RawImage>();
                slotMap[i].raycastTarget = false;
                slotName[i] = UiKit.Label(p, "", UiKit.Title, 40, new Vector2(cx, ContentTop - 292f), new Vector2(cw - 40f, 50f), Color.white, TextAnchor.MiddleCenter);
                slotInfo[i] = UiKit.Label(p, "", UiKit.Body, 19, new Vector2(cx, ContentTop - 372f), new Vector2(cw - 40f, 100f), UiKit.Soft, TextAnchor.UpperCenter);
                slotEdit[i] = AddButton(list, p, "", new Vector2(cx, ContentBottom + 190f), new Vector2(cw - 40f, 62f), () => EditTrack?.Invoke(slot), Style.Normal, "crear");
                slotPlay[i] = AddButton(list, p, T("Correr  ›"), new Vector2(cx, ContentBottom + 115f), new Vector2(cw - 40f, 62f), () => PlaySlot(slot));
                slotDelete[i] = AddButton(list, p, T("Borrar"), new Vector2(cx, ContentBottom + 40f), new Vector2(cw - 40f, 52f), null);
                var del = slotDelete[i];
                del.onClick = () => Confirm(del, () => { CustomTracks.Delete(slot); TrackMaps.Forget(TrackChoice.Custom); RefreshCreate(); });
                del.label.fontSize = del.label.resizeTextMaxSize = 22;
            }
        }

        void RefreshCreate()
        {
            for (int i = 0; i < CustomTracks.Slots; i++)
            {
                bool has = CustomTracks.HasTrack(i);
                if (slotTex[i] != null) Destroy(slotTex[i]);
                slotTex[i] = null;
                if (has)
                {
                    var data = CustomTracks.Load(i);
                    var layout = CustomTracks.BuildLayout(i, data, out var check);
                    slotTex[i] = TrackMaps.Draw(layout, out float length, "RR_PlanoPropio" + (i + 1));
                    string id = layout.trackId;
                    Destroy(layout);
                    float best = PlayerPrefs.GetFloat("railrush_mejor_vuelta_" + id, -1f);
                    var medal = Medals.Earned(id);
                    slotName[i].text = CustomTracks.Name(i, data);
                    slotInfo[i].text = F("{0} piezas  ·  {1:0.0} m por vuelta", data.pieces.Count + 1 + check.closingPieces, length) + "\n"
                                       + F("{0} carriles  ·  {1} decorados", data.lanes, data.decor.Count) + "\n"
                                       + F("Récord {0}   ·   Medalla {1}", RaceController.FormatTime(best), medal == Medal.Ninguna ? "—" : MedalTag(medal))
                                       + (check.Ok ? "" : "\n<color=#FF5A4A>" + T("Se pisa consigo misma: revísala en el taller.") + "</color>");
                }
                else
                {
                    slotName[i].text = F("Hueco {0} libre", i + 1);
                    slotInfo[i].text = T("Monta una pista pieza a pieza sobre la mesa. Se cierra sola cuando quieras probarla.");
                }
                slotMap[i].texture = slotTex[i];
                slotMap[i].enabled = has;
                slotEdit[i].label.text = has ? T("Editar en el taller") : T("Crear pista");
                slotPlay[i].enabled = has;
                slotDelete[i].enabled = has;
                if (confirmButton == slotDelete[i]) confirmButton = null;
                slotDelete[i].label.text = T("Borrar");
            }
        }

        /// <summary>Corre la pista de un hueco: pasa a ser el circuito actual (se rehace el mundo) y se abre la carrera.</summary>
        void PlaySlot(int slot)
        {
            if (workshop != null) workshop.Save();
            CustomTracks.ActiveSlot = slot;
            TrackMaps.Forget(TrackChoice.Custom);
            track = TrackChoice.Custom;
            pendingPage = Page.Race;
            TrackChanged?.Invoke(track);
        }

        // ------------------------------------------------------------------ Taller

        void BuildWorkshopPage()
        {
            var p = NewPage(Page.Workshop);
            var list = pageButtons[Page.Workshop];
            if (workshop == null) return;
            workshop.Changed += OnWorkshopChanged;

            const float x0 = Left, x1 = 290f;
            float w = x1 - x0;
            var piecesTab = AddButton(list, p, T("PIEZAS DEL CIRCUITO"), new Vector2(x0 + w * 0.25f - 4f, ContentTop - 28f), new Vector2(w * 0.5f - 8f, 56f), () => SetWorkshopTab(false), Style.Toggle);
            piecesTab.selected = () => !decorTab;
            var decorTabButton = AddButton(list, p, T("DECORADOS"), new Vector2(x0 + w * 0.75f + 4f, ContentTop - 28f), new Vector2(w * 0.5f - 8f, 56f), () => SetWorkshopTab(true), Style.Toggle);
            decorTabButton.selected = () => decorTab;
            foreach (var tb in new[] { piecesTab, decorTabButton }) tb.label.fontSize = tb.label.resizeTextMaxSize = 22;

            piecesGroup = UiKit.Rect("Piezas", p, Vector2.zero, new Vector2(Width, Height));
            decorGroup = UiKit.Rect("Decorados", p, Vector2.zero, new Vector2(Width, Height));

            // Piezas: una fila o dos por grupo (básicas, técnicas y especiales), 4 por fila.
            const int cols = 4;
            const float cellW = 182f, cellH = 80f, cellGap = 6f;
            int row = 0, col = 0;
            KitGroup? lastGroup = null;
            foreach (var k in TrackKit.All)
            {
                var g = TrackKit.Group(k);
                if (lastGroup.HasValue && g != lastGroup.Value && col > 0) { row++; col = 0; }
                lastGroup = g;
                var piece = k;
                var pos = new Vector2(x0 + cellW * 0.5f + col * (cellW + cellGap), ContentTop - 108f - row * (cellH + cellGap));
                var b = PieceCard(list, piecesGroup, TrackKit.Name(k), TrackKit.Icon(k), pos, new Vector2(cellW, cellH), () => workshop.Add(piece, curveDir));
                describe[b] = $"<b>{TrackKit.Name(k)}</b>  ·  {TrackKit.Description(k)}" + (TrackKit.Turns(k) ? "  " + T("(gira hacia el lado elegido abajo)") : "");
                pieceButtons.Add(b);
                if (++col == cols) { row++; col = 0; }
            }
            float dirY = ContentTop - 108f - 4 * (cellH + cellGap) - cellH * 0.5f - 34f;
            var left = AddButton(list, piecesGroup, T("‹  Curvas a la izquierda"), new Vector2(x0 + w * 0.25f - 4f, dirY), new Vector2(w * 0.5f - 8f, 52f), () => curveDir = 1, Style.Toggle);
            left.selected = () => curveDir > 0;
            var right = AddButton(list, piecesGroup, T("Curvas a la derecha  ›"), new Vector2(x0 + w * 0.75f + 4f, dirY), new Vector2(w * 0.5f - 8f, 52f), () => curveDir = -1, Style.Toggle);
            right.selected = () => curveDir < 0;
            foreach (var b in new[] { left, right }) { b.label.fontSize = b.label.resizeTextMaxSize = 21; pieceButtons.Add(b); }
            describe[left] = describe[right] = T("Las curvas y los rizos que añadas girarán hacia este lado.");

            // Decorados: rejilla de 3 × 3.
            const float dW = 248f, dH = 112f, dGap = 8f;
            for (int i = 0; i < DecorCatalog.All.Length; i++)
            {
                var kind = DecorCatalog.All[i];
                var pos = new Vector2(x0 + dW * 0.5f + (i % 3) * (dW + dGap), ContentTop - 126f - (i / 3) * (dH + dGap));
                var b = PieceCard(list, decorGroup, DecorCatalog.Name(kind), DecorCatalog.Icon(kind), pos, new Vector2(dW, dH), () => workshop.StartPlacing(kind));
                b.selected = () => workshop.Placing == kind;
                describe[b] = $"<b>{DecorCatalog.Name(kind)}</b>  ·  {DecorCatalog.Description(kind)}  "
                              + T("Apunta a la mesa y aprieta el gatillo para colocarlo; el joystick lo gira.");
                decorButtons.Add(b);
            }
            float aw = (w - 3 * 8f) / 4f;
            var rotL = AddButton(list, decorGroup, T("‹  Girar"), new Vector2(x0 + aw * 0.5f, dirY), new Vector2(aw, 52f), () => workshop.Rotate(-1f));
            var rotR = AddButton(list, decorGroup, T("Girar  ›"), new Vector2(x0 + aw * 1.5f + 8f, dirY), new Vector2(aw, 52f), () => workshop.Rotate(1f));
            removeButton = AddButton(list, decorGroup, T("Quitar"), new Vector2(x0 + aw * 2.5f + 16f, dirY), new Vector2(aw, 52f), () => workshop.ToggleRemove(), Style.Toggle);
            removeButton.selected = () => workshop.Removing;
            clearDecorButton = AddButton(list, decorGroup, T("Quitar todos"), new Vector2(x0 + aw * 3.5f + 24f, dirY), new Vector2(aw, 52f), null);
            var cd = clearDecorButton;
            cd.onClick = () => Confirm(cd, workshop.ClearDecor);
            foreach (var b in new[] { rotL, rotR, removeButton, clearDecorButton }) { b.label.fontSize = b.label.resizeTextMaxSize = 21; decorButtons.Add(b); }
            describe[rotL] = describe[rotR] = T("Gira el decorado que vas a colocar (también con el joystick).");
            describe[removeButton] = T("Modo quitar: apunta a un decorado de la mesa y aprieta el gatillo.");
            describe[clearDecorButton] = T("Quita todos los decorados de la mesa (pulsa dos veces).");

            // Recuadro de información: lo que hace lo señalado y cómo va la pista.
            float infoTop = dirY - 34f;
            UiKit.Box("Info", p, Center(x0, x1, infoTop, ContentBottom), Size(x0, x1, infoTop, ContentBottom), UiKit.Card, 18f);
            workshopInfo = UiKit.Label(p, "", UiKit.Body, 18, Center(x0 + 20f, x1 - 20f, infoTop - 10f, ContentBottom + 10f),
                                       Size(x0 + 20f, x1 - 20f, infoTop - 10f, ContentBottom + 10f), UiKit.Soft, TextAnchor.UpperLeft);
            workshopInfo.supportRichText = true;

            // Columna de la derecha: acciones de la pista.
            const float rx0 = 320f;
            float rcx = (rx0 + Right) * 0.5f, rw = Right - rx0;
            float y = ContentTop - 30f;
            undoButton = AddButton(list, p, T("Quitar la última pieza"), new Vector2(rcx, y), new Vector2(rw, 58f), () => workshop.Undo());
            describe[undoButton] = T("Deshace la última pieza añadida.");
            y -= 70f;
            saveButton = AddButton(list, p, T("Guardar"), new Vector2(rcx, y), new Vector2(rw, 58f), () => workshop.Save());
            describe[saveButton] = T("Se guarda también al salir del taller o al probar la pista.");
            y -= 70f;
            var two = AddButton(list, p, T("2 carriles"), new Vector2(rx0 + rw * 0.25f - 4f, y), new Vector2(rw * 0.5f - 8f, 58f), () => workshop.SetLanes(2), Style.Toggle);
            two.selected = () => workshop.Data.lanes == 2;
            var four = AddButton(list, p, T("4 carriles"), new Vector2(rx0 + rw * 0.75f + 4f, y), new Vector2(rw * 0.5f - 8f, 58f), () => workshop.SetLanes(4), Style.Toggle);
            four.selected = () => workshop.Data.lanes == 4;
            foreach (var b in new[] { two, four }) b.label.fontSize = b.label.resizeTextMaxSize = 22;
            describe[two] = describe[four] = T("Pista de 2 carriles (un rival) o de 4 (tres rivales). Con 4 las curvas son más abiertas.");
            y -= 70f;
            sceneryButton = AddButton(list, p, "", new Vector2(rcx, y), new Vector2(rw, 58f), () => workshop.ToggleScenery());
            describe[sceneryButton] = T("Césped, grava, guardarraíles, gradas y árboles alrededor de la pista al correrla.");
            y -= 70f;
            clearButton = AddButton(list, p, T("Borrar todas las piezas"), new Vector2(rcx, y), new Vector2(rw, 58f), null);
            var cb = clearButton;
            cb.onClick = () => Confirm(cb, workshop.ClearPieces);
            describe[clearButton] = T("Empieza de cero (pulsa dos veces). Los decorados se quedan.");
            y -= 70f;
            var exit = AddButton(list, p, T("‹  Salir del taller"), new Vector2(rcx, y), new Vector2(rw, 58f), ExitWorkshop);
            describe[exit] = T("Guarda la pista y vuelve a Mis pistas.");
            testButton = AddButton(list, p, T("PROBAR"), new Vector2(rcx, ContentBottom + 62f), new Vector2(rw, 116f), () => PlaySlot(workshop.Slot), Style.Primary);
            describe[testButton] = T("Guarda, cierra la pista con las piezas que falten y te lleva a correrla.");
            foreach (var b in new[] { undoButton, saveButton, sceneryButton, clearButton, exit }) b.label.fontSize = b.label.resizeTextMaxSize = 22;

            OnWorkshopChanged();
        }

        /// <summary>Botón tarjeta con icono arriba y nombre debajo.</summary>
        MenuButton PieceCard(List<MenuButton> list, Transform parent, string name, string icon, Vector2 pos, Vector2 size, Action onClick)
        {
            var b = AddButton(list, parent, name, pos, size, onClick, Style.Card);
            b.icon = UiKit.IconImage(icon, b.rt, new Vector2(0f, size.y * 0.5f - 30f), Mathf.Min(40f, size.y * 0.45f), Color.white);
            b.label.rectTransform.anchoredPosition = new Vector2(0f, -size.y * 0.5f + 22f);
            b.label.rectTransform.sizeDelta = new Vector2(size.x - 16f, 30f);
            b.label.fontSize = b.label.resizeTextMaxSize = 18;
            return b;
        }

        /// <summary>En el taller solo se puede usar su página: el resto del carril y las pestañas quedan apagados.</summary>
        void LockToWorkshop()
        {
            foreach (var b in globalButtons)
                if (b != createRail) b.enabled = false;
            // El botón de correr de la barra inferior no pinta nada en el taller (se prueba con PROBAR).
            if (goButton != null) goButton.rt.gameObject.SetActive(false);
        }

        void SetWorkshopTab(bool decor)
        {
            if (workshop == null || decorTab == decor) return;
            decorTab = decor;
            if (!decor)
            {
                if (workshop.Placing.HasValue) workshop.StopPlacing();
                if (workshop.Removing) workshop.ToggleRemove();
            }
            RefreshWorkshop();
        }

        void ExitWorkshop()
        {
            if (workshop != null) workshop.Save();
            pendingPage = Page.Create;
            TrackChanged?.Invoke(track);
        }

        void OnWorkshopChanged()
        {
            if (workshop == null) return;
            workshopStatus = workshop.Status();
            if (page == Page.Workshop) RefreshWorkshop();
        }

        void RefreshWorkshop()
        {
            if (workshop == null || piecesGroup == null) return;
            piecesGroup.gameObject.SetActive(!decorTab);
            decorGroup.gameObject.SetActive(decorTab);
            bool any = workshop.Data.pieces.Count > 0;
            undoButton.enabled = any;
            testButton.enabled = any;
            clearButton.enabled = any;
            saveButton.enabled = workshop.Dirty;
            saveButton.label.text = workshop.Dirty ? T("Guardar") : T("Guardada");
            clearDecorButton.enabled = workshop.Data.decor.Count > 0;
            sceneryButton.label.text = workshop.Data.scenery ? T("Ambientación:  sí") : T("Ambientación:  no");
            if (confirmButton != null && !confirmButton.enabled) EndConfirm();

            // Solo los botones de la pestaña visible reciben el foco del joystick.
            var focused = focus >= 0 && focus < active.Count ? active[focus] : null;
            active.Clear();
            foreach (var b in pageButtons[Page.Workshop])
                if ((!pieceButtons.Contains(b) || !decorTab) && (!decorButtons.Contains(b) || decorTab)) active.Add(b);
            foreach (var b in globalButtons) if (b.rt.gameObject.activeSelf) active.Add(b);
            focus = focused != null ? active.IndexOf(focused) : -1;
            if (focus < 0 || !active[focus].enabled) focus = active.FindIndex(b => b.enabled);
        }

        /// <summary>Texto del recuadro de información (cada vez que se pinta el menú).</summary>
        void PaintWorkshop()
        {
            if (confirmButton != null && Time.unscaledTime > confirmUntil) EndConfirm();
            if (page != Page.Workshop || workshopInfo == null) return;
            var f = focus >= 0 && focus < active.Count ? active[focus] : null;
            string what = f != null && describe.TryGetValue(f, out var d) ? d
                : decorTab ? T("Elige un decorado y colócalo en la mesa apuntando con el mando.")
                : T("Cada pieza se añade al final de la pista, donde está la flecha ámbar.");
            if (workshop.Placing.HasValue && f == null) what = DecorCatalog.Description(workshop.Placing.Value);
            workshopInfo.text = what + "\n" + workshopStatus;
        }

        void Confirm(MenuButton b, Action action)
        {
            if (confirmButton == b && Time.unscaledTime <= confirmUntil)
            {
                EndConfirm();
                action();
                return;
            }
            EndConfirm();
            confirmButton = b;
            confirmText = b.label.text;
            confirmUntil = Time.unscaledTime + ConfirmTime;
            b.label.text = T("¿Seguro? Otra vez");
        }

        void EndConfirm()
        {
            if (confirmButton != null && confirmButton.label != null) confirmButton.label.text = confirmText;
            confirmButton = null;
        }

        void OnDestroyCreate()
        {
            if (workshop != null) workshop.Changed -= OnWorkshopChanged;
            for (int i = 0; i < slotTex.Length; i++)
                if (slotTex[i] != null) Destroy(slotTex[i]);
        }
    }
}
