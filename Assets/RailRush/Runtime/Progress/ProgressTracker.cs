using RailRush.Input;
using RailRush.Race;
using UnityEngine;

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

        public static ProgressTracker Attach(RaceController race, bool timeTrial, AIDifficulty difficulty)
        {
            var t = race.gameObject.AddComponent<ProgressTracker>();
            t.race = race;
            t.timeTrial = timeTrial;
            t.difficulty = difficulty;
            race.LapCompleted += t.OnLap;
            race.MedalWon += t.OnMedal;
            race.NewRecord += t.OnRecord;
            race.RaceFinished += t.OnFinished;
            return t;
        }

        void OnDestroy()
        {
            if (race == null) return;
            race.LapCompleted -= OnLap;
            race.MedalWon -= OnMedal;
            race.NewRecord -= OnRecord;
            race.RaceFinished -= OnFinished;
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

        void OnMedal(Medal m)
        {
            int coins = Progression.MedalReward(m);
            Progression.AddCoins(coins);
            // El aviso de la medalla ya lo da la carrera; se añade el premio.
            Say($"¡Medalla de {Medals.Name(m)}!  +{coins} monedas", 2.5f);
        }

        void OnRecord(float lap)
        {
            Progression.AddCoins(Progression.RecordReward);
            Say($"¡Récord del circuito! {RaceController.FormatTime(lap)}  +{Progression.RecordReward} monedas", 2f);
        }

        void OnFinished()
        {
            var p = race.Player;
            if (p == null) return;
            int position = 1, n = race.Racers.Count;
            foreach (var r in race.Racers)
                if (!r.IsPlayer && r.Finished) position++;
            if (timeTrial || n < 2) return;

            int coins = Progression.RaceReward(position, n, difficulty, race.totalLaps, p.Deslots);
            Progression.AddCoins(coins);
            if (position == 1)
            {
                Progression.Data.racesWon++;
                Progression.Save();
                if (difficulty >= AIDifficulty.Dificil) coins += Complete(Challenge.GanarEnDificil, false);
                if (p.Deslots == 0 && race.totalLaps >= 5) coins += Complete(Challenge.GanarSinSalirse, false);
            }
            Say($"¡Bandera a cuadros!  {position}º  ·  +{coins} monedas", 4f);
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
            if (coins > 0 && announce) Say($"¡Reto superado!  +{coins} monedas", 2.5f);
            return coins;
        }
    }
}
