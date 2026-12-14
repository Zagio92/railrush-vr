using System.Collections.Generic;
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
        /// <summary>Dorsal (el del jugador es el 25).</summary>
        public int Number;
        /// <summary>Color del piloto en las pantallas (Race TV).</summary>
        public Color Color = Color.white;
        /// <summary>Metros por detrás de la línea de meta en los que sale (parrilla con varias filas).</summary>
        public float GridBack;
        /// <summary>Puesto en la parrilla (1 = pole).</summary>
        public int GridPosition;

        public int LapsCompleted { get; private set; }
        public float CurrentLapTime { get; private set; }
        public float LastLapTime { get; private set; } = -1f;
        public float BestLapTime { get; private set; } = -1f;
        /// <summary>Tiempo de carrera desde el verde (se para al terminar).</summary>
        public float TotalTime { get; private set; }
        public int Deslots { get; private set; }
        public bool Finished { get; private set; }
        public bool NewBestThisLap { get; private set; }

        // Resistencia: gasolina y paradas en boxes (ver FuelSystem).
        /// <summary>Depósito, de 0 (vacío) a 1 (lleno).</summary>
        public float Fuel = 1f;
        public int PitStops;
        /// <summary>Está parado en boxes repostando.</summary>
        public bool Refuelling;
        /// <summary>Gasolina gastada en la última vuelta completa (para saber cuándo parar).</summary>
        public float LastLapFuel = -1f;

        readonly List<float> lapStamps = new List<float>();
        float fuelAtLapStart = 1f;

        /// <summary>Distancia recorrida desde la línea de meta (sin contar el trozo de parrilla): ordena la carrera.</summary>
        public float Progress => Car != null ? Car.TotalDistance - GridBack : 0f;

        /// <summary>Tiempo de carrera en el que completó la vuelta n (1 = primera); -1 si aún no.</summary>
        public float LapStamp(int lap) => lap >= 1 && lap <= lapStamps.Count ? lapStamps[lap - 1] : -1f;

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
            lapStamps.Clear();
            Fuel = 1f;
            fuelAtLapStart = 1f;
            PitStops = 0;
            Refuelling = false;
            LastLapFuel = -1f;
        }

        /// <summary>Actualiza cronómetros. Devuelve true si acaba de completar una vuelta.</summary>
        /// <param name="totalLaps">Vueltas de la carrera (0 = sin límite).</param>
        /// <param name="lastLap">Carrera por tiempo ya cumplido: la vuelta que se complete ahora es la última.</param>
        public bool Tick(float dt, int totalLaps, bool lastLap = false)
        {
            if (Finished) return false;
            CurrentLapTime += dt;
            TotalTime += dt;

            int laps = LapsFor(Car.TotalDistance, GridBack, Car.Path.Length);
            if (laps <= LapsCompleted) return false;

            LapsCompleted = laps;
            LastLapTime = CurrentLapTime;
            NewBestThisLap = BestLapTime < 0f || LastLapTime < BestLapTime;
            if (NewBestThisLap) BestLapTime = LastLapTime;
            CurrentLapTime = 0f;
            while (lapStamps.Count < LapsCompleted) lapStamps.Add(TotalTime);
            // Gasolina de la vuelta (si ha repostado en medio, no vale como referencia).
            float used = fuelAtLapStart - Fuel;
            if (used > 0f) LastLapFuel = used;
            fuelAtLapStart = Fuel;
            if ((totalLaps > 0 && LapsCompleted >= totalLaps) || lastLap) Finished = true;
            return true;
        }

        /// <summary>Tras repostar, la vuelta en curso empieza a contar la gasolina desde aquí.</summary>
        public void NoteRefuel() => fuelAtLapStart = Fuel;

        /// <summary>Vueltas completas: la primera se cuenta desde la parrilla (gridBack metros antes de la meta).</summary>
        public static int LapsFor(float totalDistance, float gridBack, float lapLength)
        {
            if (lapLength <= 0f) return 0;
            return Mathf.Max(0, Mathf.FloorToInt((totalDistance - gridBack) / lapLength));
        }

        /// <summary>Carga un récord guardado (vuelta rápida de sesiones anteriores).</summary>
        public void SeedBest(float best)
        {
            if (best > 0f && (BestLapTime < 0f || best < BestLapTime)) BestLapTime = best;
        }
    }
}
