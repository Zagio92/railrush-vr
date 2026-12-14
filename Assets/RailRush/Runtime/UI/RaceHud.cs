using RailRush.Cars;
using RailRush.Modes;
using RailRush.Player;
using RailRush.Race;
using UnityEngine;
using UnityEngine.UI;
using static RailRush.Util.Loc;

namespace RailRush.UI
{
    /// <summary>
    /// Pantallita de la caja de conexiones (ver <see cref="ConnectionBox"/>), fija en el borde de la mesa junto a la
    /// toma del mando, como en un circuito real. Muestra avisos, gatillo y la barra de "tensión" del agarre
    /// (vueltas y tiempos van en el tablón). Pedido de Sergio: nada de paneles flotantes que sigan la cabeza.
    /// Usa uGUI en el mundo con la fuente integrada para no depender de TextMeshPro.
    /// </summary>
    public class RaceHud : MonoBehaviour
    {
        RaceController race;
        PlayerRig rig;

        Text centerText, footerText;
        RectTransform throttleFill, gripFill;
        Image gripImage;
        string message;
        float messageTimer;

        // 600 × 300 px a 0,33 mm por px: 20 × 10 cm, lo que cabe en la cara inclinada de la caja.
        const float Width = 600f, Height = 300f, Scale = 0.00033f;
        const float BarWidth = 420f;

        ConnectionBox box;
        SlotHandset handset;

        /// <summary>Monta la caja de conexiones en el borde de la mesa con su pantalla; devuelve la pantalla.</summary>
        public static RaceHud Build(RaceController race, PlayerRig rig, IPlayArea area)
        {
            var box = ConnectionBox.Build(area, rig);
            var go = new GameObject("Marcador", typeof(RectTransform));
            go.transform.SetParent(box.Screen, false);
            var hud = go.AddComponent<RaceHud>();
            hud.race = race;
            hud.rig = rig;
            hud.box = box;
            hud.BuildInternal();
            race.Message += hud.ShowMessage;
            return hud;
        }

        void OnEnable() => Application.onBeforeRender += RefreshHandset;
        void OnDisable() => Application.onBeforeRender -= RefreshHandset;
        void RefreshHandset() { if (handset != null) handset.Refresh(); }


        void OnDestroy()
        {
            if (race != null) race.Message -= ShowMessage;
            if (handset != null) Destroy(handset.gameObject);
            if (box != null) Destroy(box.gameObject);
        }

        void BuildInternal()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = rig.Camera;
            var rt = (RectTransform)transform;
            rt.sizeDelta = new Vector2(Width, Height);
            rt.localScale = Vector3.one * Scale;

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var bg = NewRect("Fondo", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            bg.gameObject.AddComponent<Image>().color = new Color(0.078f, 0.094f, 0.141f, 0.85f); // #141824 (RailRush VR Look)

            // Logotipo oficial (PNG sin fondo) arriba a la izquierda; si no está, el recorte de la portada.
            var logoTex = Resources.Load<Texture2D>("RailRush/Logo");
            var portada = logoTex == null ? Resources.Load<Texture2D>("RailRush/Portada") : null;
            if (logoTex != null || portada != null)
            {
                var logo = NewRect("Logo", transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(10f, -8f), new Vector2(150f, 69f));
                logo.pivot = new Vector2(0f, 1f);
                var raw = logo.gameObject.AddComponent<RawImage>();
                raw.texture = logoTex != null ? logoTex : portada;
                // Zona central de la portada, donde está el logotipo.
                if (logoTex == null) raw.uvRect = new Rect(0.24f, 0.42f, 0.52f, 0.36f);
            }

            centerText = NewText("Mensaje", font, 46, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(80f, -8f), new Vector2(420f, 96f));
            centerText.color = new Color(1f, 0.702f, 0.102f); // #FFB31A
            centerText.supportRichText = true;
            footerText = NewText("Ayuda", font, 20, TextAnchor.LowerLeft, new Vector2(0f, 0f), new Vector2(14f, 8f), new Vector2(572f, 60f));
            footerText.color = new Color(0.7f, 0.75f, 0.85f);

            // Barras: gatillo y tensión del agarre.
            throttleFill = NewBar("Gatillo", new Vector2(160f, -132f), new Color(0.161f, 0.659f, 1f), out _); // #29A8FF
            gripFill = NewBar("Agarre", new Vector2(160f, -184f), new Color(0.3f, 1f, 0.4f), out gripImage);
            var tl = NewText("EtiquetaGatillo", font, 28, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(16f, -112f), new Vector2(140f, 40f));
            tl.text = T("Gatillo");
            var gl = NewText("EtiquetaAgarre", font, 28, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(16f, -164f), new Vector2(140f, 40f));
            gl.text = T("Agarre");
        }

        /// <summary>Sin avisos: puesto (contra la IA) y, en resistencia, la gasolina o el repostaje.</summary>
        string Status(Racer p)
        {
            if (race.TimeTrial || race.Racers.Count < 2) return "";
            string pos = F("P{0}/{1}", race.PositionOf(p), race.Racers.Count);
            if (!race.Endurance) return pos;
            if (p.Refuelling) return F("Repostando {0:0} %", p.Fuel * 100f);
            if (p.Car.InPitLane) return T("En boxes: para con el gatillo suelto");
            string fuel = F("Gasolina {0:0} %", p.Fuel * 100f);
            if (p.Fuel < FuelSystem.LowFuel) fuel = "<color=#FF5544>" + fuel + "</color>";
            return pos + "  ·  " + fuel;
        }

        static RectTransform NewRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        Text NewText(string name, Font font, int size, TextAnchor align, Vector2 anchor, Vector2 pos, Vector2 box)
        {
            var rt = NewRect(name, transform, anchor, anchor, pos, box);
            rt.pivot = anchor;
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.alignment = align;
            t.color = Color.white;
            // Nunca se sale de su caja: ajusta el tamaño de letra si el texto no cabe.
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 14;
            t.resizeTextMaxSize = size;
            t.raycastTarget = false;
            return t;
        }

        RectTransform NewBar(string name, Vector2 pos, Color color, out Image fillImage)
        {
            var back = NewRect(name, transform, new Vector2(0f, 1f), new Vector2(0f, 1f), pos, new Vector2(BarWidth, 32f));
            back.pivot = new Vector2(0f, 0.5f);
            back.gameObject.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.12f);
            var fill = NewRect("Relleno", back, new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(0f, 0f));
            fill.pivot = new Vector2(0f, 0.5f);
            fillImage = fill.gameObject.AddComponent<Image>();
            fillImage.color = color;
            fillImage.raycastTarget = false;
            return fill;
        }

        void ShowMessage(string text, float seconds)
        {
            message = text;
            messageTimer = seconds;
        }

        void LateUpdate()
        {
            var p = race.Player;
            if (p == null) return;
            var car = p.Car;
            // El mando de slot con su cable a la toma de la caja.
            if (handset == null && box != null && p.Input is RailRush.Input.PlayerRacerInput pin)
                handset = SlotHandset.Build(box, rig, pin);
            RefreshHandset();

            // Vueltas, tiempos y salidas se ven en el tablón de tiempos del circuito.

            // Barras.
            throttleFill.sizeDelta = new Vector2(BarWidth * car.Throttle, 0f);
            float grip = car.State == CarState.OnTrack ? Mathf.Clamp01(car.GripRatio / (1f + car.Spec.slideMargin)) : 1f;
            gripFill.sizeDelta = new Vector2(BarWidth * grip, 0f);
            gripImage.color = car.GripRatio < 0.85f ? new Color(0.3f, 1f, 0.4f)
                : car.GripRatio < 1f ? new Color(1f, 0.702f, 0.102f) : new Color(1f, 0.25f, 0.2f);

            // Mensaje central.
            if (race.Phase == RacePhase.Countdown)
            {
                // Cuenta atrás y, debajo, el aviso de salida (medallas a batir o rivales).
                messageTimer -= Time.unscaledDeltaTime;
                string count = race.LightStage >= 1 && race.LightStage <= 3 ? (4 - race.LightStage).ToString() : "";
                centerText.text = messageTimer > 0f && !string.IsNullOrEmpty(message)
                    ? count + "\n<size=30>" + message + "</size>"
                    : count;
            }
            else if (race.Phase == RacePhase.Finished && messageTimer <= 0f)
            {
                centerText.text = F("Total {0}", RaceController.FormatTime(p.TotalTime));
            }
            else
            {
                messageTimer -= Time.unscaledDeltaTime;
                centerText.text = messageTimer > 0f ? message : car.LaneChangeArmed ? T("Cambio de carril preparado") : Status(p);
            }

            footerText.text = race.Phase == RacePhase.Finished
                ? T("A / X o Intro: correr otra vez   ·   Menú o Esc: menú principal")
                : T("Gatillo: acelerar   ·   B / Y: cambio de carril\nJoystick: lado de la mesa y altura   ·   Menú: menú");
        }
    }
}
