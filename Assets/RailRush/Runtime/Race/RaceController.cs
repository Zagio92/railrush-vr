using System;
using System.Collections.Generic;
using RailRush.Cars;
using RailRush.Input;
using UnityEngine;
using static RailRush.Util.Loc;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace RailRush.Race
{
    public enum RacePhase
    {
        Countdown,
        Racing,
        Finished,
    }

    /// <summary>
    /// Flujo de la carrera: semáforo, vueltas, fin de carrera y reinicio.
    /// Se ejecuta antes que los coches para que lean el mando de este mismo frame.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class RaceController : MonoBehaviour
    {
        /// <summary>Vueltas de la carrera; 0 = sin límite (contrarreloj).</summary>
        public int totalLaps = 10;
        public float lightInterval = 0.8f;

        public RacePhase Phase { get; private set; }
        public IReadOnlyList<Racer> Racers => racers;
        public Racer Player { get; private set; }
        /// <summary>Etapa del semáforo: 0 apagado, 1-3 rojas, 4 verde.</summary>
        public int LightStage { get; private set; }
        public string TrackId { get; set; } = "pista";
        /// <summary>Contrarreloj: da medallas por la mejor vuelta.</summary>
        public bool TimeTrial { get; set; }
        /// <summary>Tiempos de las medallas de este circuito (solo en contrarreloj).</summary>
        public MedalTimes MedalTargets { get; set; }

        /// <summary>Carrera de resistencia: duración en segundos (0 = carrera por vueltas).</summary>
        public float RaceDuration { get; set; }
        public bool Endurance => RaceDuration > 0f;
        /// <summary>Segundos desde el verde.</summary>
        public float RaceTime { get; private set; }
        /// <summary>Resistencia: tiempo que queda (0 al cumplirse; entonces cada coche termina al cruzar la meta).</summary>
        public float TimeLeft => Endurance ? Mathf.Max(0f, RaceDuration - RaceTime) : 0f;
        /// <summary>Resistencia: se ha cumplido el tiempo y se corre la última vuelta.</summary>
        public bool TimeUp { get; private set; }

        /// <summary>Mensaje temporal para el marcador ("¡Vuelta rápida!", "Fuera de pista"...).</summary>
        public event Action<string, float> Message;
        public event Action<Racer> LapCompleted;
        /// <summary>El jugador ha conseguido una medalla mejor que la que tenía en este circuito.</summary>
        public event Action<Medal> MedalWon;
        /// <summary>El jugador ha batido su récord de vuelta del circuito (no la primera vuelta registrada).</summary>
        public event Action<float> NewRecord;
        /// <summary>El jugador ha cruzado la meta en la última vuelta.</summary>
        public event Action RaceFinished;

        readonly List<Racer> racers = new List<Racer>();
        readonly List<int> gridLanes = new List<int>();
        readonly List<Racer> standings = new List<Racer>();
        int standingsFrame = -1;
        StartLights lights;
        float timer;
        float greenDelay;
        int lastStage = -1;
        float slowMoTimer;
        /// <summary>Cámara lenta al salirse el jugador (solo modos de un jugador; el multijugador la desactiva).</summary>
        public bool SlowMotion = true;
        /// <summary>Jugadores humanos en la carrera (con más de uno no hay cámara lenta).</summary>
        public int HumanPlayers = 1;
        float baseFixedDelta;

        string BestKey => "railrush_mejor_vuelta_" + TrackId;

        public void Setup(StartLights startLights, int laps)
        {
            lights = startLights;
            totalLaps = laps;
            baseFixedDelta = Time.fixedDeltaTime;
        }

        /// <param name="gridBack">Metros por detrás de la meta en los que sale (filas de la parrilla).</param>
        public Racer AddRacer(string name, SlotCar car, IRacerInput input, bool isPlayer, int lane, float gridBack = 0f)
        {
            var r = new Racer(name, car, input, isPlayer)
            {
                GridBack = Mathf.Max(0f, gridBack),
                GridPosition = racers.Count + 1,
                Number = isPlayer ? 25 : 7 + 4 * racers.Count,
            };
            racers.Add(r);
            gridLanes.Add(lane);
            if (isPlayer)
            {
                Player = r;
                r.SeedBest(PlayerPrefs.GetFloat(BestKey, -1f));
                car.Deslotted += OnPlayerDeslotted;
                car.LaneChanged += _ => Message?.Invoke(T("Cambio de carril"), 0.8f);
            }
            return r;
        }

        /// <summary>Pilotos en el orden de la carrera (se calcula una vez por frame).</summary>
        public IReadOnlyList<Racer> Standings
        {
            get
            {
                if (standingsFrame != Time.frameCount || standings.Count != racers.Count)
                {
                    standingsFrame = Time.frameCount;
                    RaceStandings.Sort(racers, standings);
                }
                return standings;
            }
        }

        /// <summary>Puesto actual de un piloto (1 = primero).</summary>
        public int PositionOf(Racer r) => RaceStandings.PositionOf(racers, r);

        /// <summary>Muestra un mensaje en el marcador.</summary>
        public void Announce(string text, float seconds) => Message?.Invoke(text, seconds);

        public void StartRace()
        {
            for (int i = 0; i < racers.Count; i++)
            {
                racers[i].Car.ResetTo(-racers[i].GridBack, gridLanes[i]);
                racers[i].Car.PowerLimit = 1f;
                racers[i].ResetTimes();
            }
            Phase = RacePhase.Countdown;
            timer = 0f;
            RaceTime = 0f;
            TimeUp = false;
            greenDelay = UnityEngine.Random.Range(0.3f, 1.1f);
            LightStage = 0;
            lastStage = -1;
            lights?.Show(0);
            RestoreTime();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            foreach (var r in racers) r.Input?.Tick(dt);

            UpdateSlowMo();

            switch (Phase)
            {
                case RacePhase.Countdown: UpdateCountdown(dt); break;
                case RacePhase.Racing: UpdateRacing(dt); break;
                case RacePhase.Finished:
                    if (RestartPressed(true)) StartRace();
                    break;
            }

            if (Phase != RacePhase.Finished && RestartPressed(false)) StartRace();
        }

        void UpdateCountdown(float dt)
        {
            timer += dt;
            int stage = Mathf.Min(3, Mathf.FloorToInt(timer / lightInterval) + 1);
            if (timer >= lightInterval * 3f + greenDelay) stage = 4;
            if (stage != lastStage)
            {
                lastStage = stage;
                LightStage = stage;
                lights?.Show(stage);
                lights?.Beep(stage == 4);
            }
            if (stage == 4)
            {
                Phase = RacePhase.Racing;
                foreach (var r in racers) r.Car.Frozen = false;
                Message?.Invoke(T("¡YA!"), 0.8f);
            }
        }

        void UpdateRacing(float dt)
        {
            if (LightStage == 4 && timer > lightInterval * 3f + greenDelay + 2f)
            {
                LightStage = 0;
                lights?.Show(0);
            }
            timer += dt;
            RaceTime += dt;
            if (Endurance && !TimeUp && RaceTime >= RaceDuration)
            {
                TimeUp = true;
                Message?.Invoke(T("¡Tiempo! Última vuelta"), 2f);
            }

            foreach (var r in racers)
            {
                if (!r.Tick(dt, totalLaps, TimeUp)) continue;
                LapCompleted?.Invoke(r);
                if (r.IsPlayer)
                {
                    // Medalla por la vuelta recién hecha (solo en contrarreloj; se guarda la mejor conseguida).
                    var medal = TimeTrial ? MedalTargets.For(r.LastLapTime) : Medal.Ninguna;
                    bool newMedal = medal != Medal.Ninguna && Medals.Award(TrackId, medal);
                    if (r.NewBestThisLap)
                    {
                        bool hadRecord = PlayerPrefs.HasKey(BestKey);
                        PlayerPrefs.SetFloat(BestKey, r.BestLapTime);
                        PlayerPrefs.Save();
                        if (hadRecord) NewRecord?.Invoke(r.BestLapTime);
                    }
                    if (newMedal)
                        Message?.Invoke(F("¡Medalla de {0}! {1}", Medals.Name(medal), FormatTime(r.LastLapTime)), 2.5f);
                    else if (r.NewBestThisLap)
                        Message?.Invoke(T("¡Vuelta rápida! ") + FormatTime(r.BestLapTime), 1.5f);
                    else if (r.BestLapTime > 0f && r.LastLapTime > 0f)
                        // Diferencia con la mejor vuelta (la del fantasma).
                        Message?.Invoke("+" + (r.LastLapTime - r.BestLapTime).ToString("0.000"), 1.2f);
                    // Después del aviso de la carrera, para que el premio se vea encima.
                    if (newMedal) MedalWon?.Invoke(medal);
                    if (r.Finished)
                    {
                        Phase = RacePhase.Finished;
                        foreach (var other in racers) other.Car.InputEnabled = false;
                        Message?.Invoke(T("¡Bandera a cuadros!"), 2f);
                        RaceFinished?.Invoke();
                    }
                }
                else if (r.Finished)
                {
                    // Vuelta de enfriamiento a medio gas: parado en la pista estorbaría a los que comparten su carril.
                    r.Car.PowerLimit = 0.5f;
                }
            }
        }

        void OnPlayerDeslotted(SlotCar car)
        {
            Message?.Invoke(T("¡Fuera de pista!"), 1.2f);
            // Cámara lenta breve: el momento más divertido de un Scalextric. Solo con un único jugador humano
            // (contrarreloj o contra la IA): con varios jugadores frenaría la carrera de los demás.
            if (!SlowMotion || HumanPlayers > 1) return;
            slowMoTimer = 0.45f;
            Time.timeScale = 0.35f;
            Time.fixedDeltaTime = baseFixedDelta * Time.timeScale;
        }

        void UpdateSlowMo()
        {
            if (slowMoTimer <= 0f) return;
            slowMoTimer -= Time.unscaledDeltaTime;
            if (slowMoTimer <= 0f) RestoreTime();
        }

        void RestoreTime()
        {
            slowMoTimer = 0f;
            Time.timeScale = 1f;
            if (baseFixedDelta > 0f) Time.fixedDeltaTime = baseFixedDelta;
        }

        /// <summary>Al terminar, A/X; en cualquier momento, Intro o Start del mando de consola. (El botón Menú abre el menú principal.)</summary>
        bool RestartPressed(bool finished)
        {
            XRControllers.Update();
            var l = XRControllers.Left;
            var r = XRControllers.Right;
            bool pressed = false;
            if (finished) pressed |= l.primaryDown || r.primaryDown;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null) pressed |= kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;
            var gp = Gamepad.current;
            if (gp != null) pressed |= gp.startButton.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            pressed |= UnityEngine.Input.GetKeyDown(KeyCode.Return);
#endif
            return pressed;
        }

        void OnDestroy() => RestoreTime();

        public static string FormatTime(float seconds)
        {
            if (seconds < 0f) return "--.---";
            int m = Mathf.FloorToInt(seconds / 60f);
            float s = seconds - m * 60f;
            return m > 0 ? $"{m}:{s:00.000}" : $"{s:0.000}";
        }
    }
}
