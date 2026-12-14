using RailRush.Cars;
using RailRush.Input;
using UnityEngine;

namespace RailRush.Race
{
    /// <summary>Un participante de la carrera: su coche, su piloto y sus tiempos.</summary>
    public class Racer
    {
        public string Name;
        public SlotCar Car;
        public IRacerInput Input;
        public bool IsPlayer;

        public int LapsCompleted { get; private set; }
        public float CurrentLapTime { get; private set; }
        public float LastLapTime { get; private set; } = -1f;
        public float BestLapTime { get; private set; } = -1f;
        public float TotalTime { get; private set; }
        public int Deslots { get; private set; }
        public bool Finished { get; private set; }
        public bool NewBestThisLap { get; private set; }

        public Racer(string name, SlotCar car, IRacerInput input, bool isPlayer)
        {
            Name = name;
            Car = car;
            Input = input;
            IsPlayer = isPlayer;
            car.Deslotted += _ => Deslots++;
        }

        public void ResetTimes()
        {
            LapsCompleted = 0;
            CurrentLapTime = 0f;
            LastLapTime = -1f;
            TotalTime = 0f;
            Deslots = 0;
            Finished = false;
            NewBestThisLap = false;
        }

        /// <summary>Actualiza cronómetros. Devuelve true si acaba de completar una vuelta.</summary>
        public bool Tick(float dt, int totalLaps)
        {
            if (Finished) return false;
            CurrentLapTime += dt;
            TotalTime += dt;

            int laps = Mathf.FloorToInt(Car.TotalDistance / Car.Path.Length);
            if (laps <= LapsCompleted) return false;

            LapsCompleted = laps;
            LastLapTime = CurrentLapTime;
            NewBestThisLap = BestLapTime < 0f || LastLapTime < BestLapTime;
            if (NewBestThisLap) BestLapTime = LastLapTime;
            CurrentLapTime = 0f;
            if (totalLaps > 0 && LapsCompleted >= totalLaps) Finished = true;
            return true;
        }

        /// <summary>Carga un récord guardado (vuelta rápida de sesiones anteriores).</summary>
        public void SeedBest(float best)
        {
            if (best > 0f && (BestLapTime < 0f || best < BestLapTime)) BestLapTime = best;
        }
    }
}
