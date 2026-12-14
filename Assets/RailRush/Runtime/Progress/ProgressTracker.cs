using RailRush.Input;
using RailRush.Race;
using UnityEngine;
using static RailRush.Util.Loc;

namespace RailRush.Progress
{
    /// <summary>
    /// Mira una carrera y reparte monedas: puesto final contra la IA, medallas nuevas, récords de vuelta
    /// y retos del circuito. Avisa en el marcador de lo ganado.
    /// </summary>
    public class ProgressTracker : MonoBehaviour
    {
        RaceController race;
        bool timeTrial;
        AIDifficulty difficulty;
        int cleanStreak;
        int lastDeslots;

        bool rally;

        public static ProgressTracker Attach(RaceController race, bool timeTrial, AIDifficulty difficulty, bool rally = false)
        {
            var t = race.gameObject.AddComponent<ProgressTracker>();
            t.race = race;
            t.timeTrial = timeTrial;
            t.difficulty = difficulty;
            t.rally = rally;
            race.LapCompleted += t.OnLap;
            race.RaceFinished += t.OnFinished;
            race.MedalWon += t.OnMedal;
            return t;
        }

        void OnDestroy()
        {
            if (race == null) return;
            race.LapCompleted -= OnLap;
            race.RaceFinished -= OnFinished;
            race.MedalWon -= OnMedal;
        }

        /// <summary>Rally: las medallas contra el crono cumplen sus retos (las medallas no dan monedas por sí solas).</summary>
        void OnMedal(Medal m)
        {
            if (!rally) return;
            if (m >= Medal.Plata) Complete(Challenge.RallyPlata);
            if (m >= Medal.Oro) Complete(Challenge.RallyOro);
        }

        void OnLap(Racer r)
        {
            if (!r.IsPlayer) return;
            // Vueltas seguidas sin salirse (la cuenta empieza de nuevo al salirse o al reiniciar la carrera).
            if (r.LapsCompleted <= 1) { cleanStreak = 0; lastDeslots = 0; }
            cleanStreak = r.Deslots == lastDeslots ? cleanStreak + 1 : 0;
            lastDeslots = r.Deslots;
            if (timeTrial && cleanStreak >= 5) Complete(Challenge.CincoLimpias);
        }

        void OnFinished()
        {
            var p = race.Player;
            if (p == null) return;
            // Puesto final con la clasificación de la carrera (vueltas y orden de llegada; vale también para resistencia).
            int position = race.PositionOf(p), n = race.Racers.Count;
            if (timeTrial || n < 2) return;
            // En resistencia no hay vueltas fijadas: cuentan las que ha dado el jugador.
            int laps = race.totalLaps > 0 ? race.totalLaps : p.LapsCompleted;

            // Las monedas solo se ganan ganando la carrera (y con los retos).
            int coins = Progression.RaceReward(position, n, difficulty, laps, p.Deslots);
            Progression.AddCoins(coins);
            if (position == 1)
            {
                Progression.Data.racesWon++;
                Progression.Save();
                if (difficulty >= AIDifficulty.Dificil) coins += Complete(Challenge.GanarEnDificil, false);
                if (p.Deslots == 0 && laps >= 5) coins += Complete(Challenge.GanarSinSalirse, false);
            }
            Say(coins > 0 ? F("¡Bandera a cuadros!  {0}º  ·  +{1} monedas", position, coins) : F("¡Bandera a cuadros!  {0}º  ·  Gana para llevarte monedas", position), 4f);
        }

        string pending;
        float pendingTime;

        /// <summary>Los avisos de premios salen al final del frame, encima de los de la carrera.</summary>
        void Say(string text, float seconds)
        {
            pending = text;
            pendingTime = seconds;
        }

        void LateUpdate()
        {
            if (pending == null) return;
            race.Announce(pending, pendingTime);
            pending = null;
        }

        int Complete(Challenge c, bool announce = true)
        {
            int coins = Progression.CompleteChallenge(race.TrackId, c);
            if (coins > 0 && announce) Say(F("¡Reto superado!  +{0} monedas", coins), 2.5f);
            return coins;
        }
    }
}
