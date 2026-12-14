using System;
using System.Collections.Generic;
using System.IO;
using RailRush.Cars;
using RailRush.Input;
using UnityEngine;
using static RailRush.Util.Loc;

namespace RailRush.Progress
{
    /// <summary>Mejoras del garaje para cada coche.</summary>
    public enum Upgrade
    {
        Motor = 0,   // más velocidad punta y más aceleración
        Agarre = 1,  // imán más fuerte: más velocidad en curva
        Peso = 2,    // carrocería aligerada: acelera y frena antes
    }

    /// <summary>
    /// Piezas de un coche: hasta qué fase se ha comprado cada mejora (motor, grip, weight: 0 = de serie, 1-3 = fases)
    /// y qué fase lleva montada (se puede montar cualquiera de las compradas, también la de serie).
    /// </summary>
    [Serializable]
    public class CarUpgrades
    {
        public int car;
        public int motor, grip, weight;
        /// <summary>Fase montada de cada mejora; -1 = la más alta comprada (partidas guardadas antes de poder elegir).</summary>
        public int motorOn = -1, gripOn = -1, weightOn = -1;

        /// <summary>Fase más alta comprada.</summary>
        public int Level(Upgrade u) => u switch { Upgrade.Motor => motor, Upgrade.Agarre => grip, _ => weight };

        /// <summary>Fase montada (0 = pieza de serie).</summary>
        public int Equipped(Upgrade u)
        {
            int on = u switch { Upgrade.Motor => motorOn, Upgrade.Agarre => gripOn, _ => weightOn };
            int owned = Level(u);
            return on < 0 ? owned : Mathf.Min(on, owned);
        }

        public void Equip(Upgrade u, int level)
        {
            level = Mathf.Clamp(level, 0, Level(u));
            switch (u)
            {
                case Upgrade.Motor: motorOn = level; break;
                case Upgrade.Agarre: gripOn = level; break;
                default: weightOn = level; break;
            }
        }

        public void Set(Upgrade u, int level)
        {
            switch (u)
            {
                case Upgrade.Motor: motor = level; break;
                case Upgrade.Agarre: grip = level; break;
                default: weight = level; break;
            }
        }
    }

    /// <summary>Lo que el jugador ha ganado. Se guarda en JSON en la carpeta de datos del juego.</summary>
    [Serializable]
    public class PlayerProgress
    {
        public int coins;
        public int totalCoins;
        public int racesWon;
        public List<CarUpgrades> upgrades = new List<CarUpgrades>();
        /// <summary>Retos superados ("circuito:reto").</summary>
        public List<string> challenges = new List<string>();

        public CarUpgrades For(CarModelChoice car)
        {
            foreach (var u in upgrades)
                if (u.car == (int)car) return u;
            var n = new CarUpgrades { car = (int)car };
            upgrades.Add(n);
            return n;
        }

        public bool HasChallenge(string trackId, Challenge c) => challenges.Contains(trackId + ":" + c);
    }

    /// <summary>Retos de cada circuito (los mismos tres en todos).</summary>
    public enum Challenge
    {
        /// <summary>Contrarreloj: 5 vueltas seguidas sin salirte.</summary>
        CincoLimpias = 0,
        /// <summary>Contra la IA: gana en dificultad Difícil o Experto.</summary>
        GanarEnDificil = 1,
        /// <summary>Contra la IA: gana sin salirte ni una vez (al menos 5 vueltas).</summary>
        GanarSinSalirse = 2,
        /// <summary>Rally: medalla de plata (o mejor) contra el crono.</summary>
        RallyPlata = 3,
        /// <summary>Rally: medalla de oro contra el crono.</summary>
        RallyOro = 4,
    }

    /// <summary>
    /// Economía del juego: monedas por carreras, medallas, récords y retos; mejoras del garaje y su efecto.
    /// Lo que se gana jugando mejora los coches del juego base; los coches y circuitos nuevos serán de pago.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class Progression
    {
        public const int MaxLevel = 3;
        public static readonly Upgrade[] Upgrades = { Upgrade.Motor, Upgrade.Agarre, Upgrade.Peso };
        public static readonly Challenge[] Challenges = { Challenge.CincoLimpias, Challenge.GanarEnDificil, Challenge.GanarSinSalirse };
        /// <summary>Retos de los rallies (solo contra el crono).</summary>
        public static readonly Challenge[] RallyChallenges = { Challenge.CincoLimpias, Challenge.RallyPlata, Challenge.RallyOro };

        public static Challenge[] ChallengesFor(Track.TrackChoice c) => Track.TrackLibrary.IsRally(c) ? RallyChallenges : Challenges;

        /// <summary>Se ha ganado o gastado dinero (para refrescar el menú).</summary>
        public static event Action Changed;

        static PlayerProgress data;
        /// <summary>Carpeta del archivo (las pruebas usan una temporal).</summary>
        public static string Folder;

        public static PlayerProgress Data
        {
            get
            {
                if (data == null) Load();
                return data;
            }
        }

        static string FilePath => System.IO.Path.Combine(Folder ?? Application.persistentDataPath, "progreso.json");

        public static void Load()
        {
            data = null;
            try
            {
                if (File.Exists(FilePath)) data = JsonUtility.FromJson<PlayerProgress>(File.ReadAllText(FilePath));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RailRush] No se pudo leer el progreso: " + e.Message);
            }
            data ??= new PlayerProgress();
        }

        public static void Save()
        {
            try
            {
                File.WriteAllText(FilePath, JsonUtility.ToJson(Data, true));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RailRush] No se pudo guardar el progreso: " + e.Message);
            }
            Changed?.Invoke();
        }

        /// <summary>Borra todo el progreso (para pruebas).</summary>
        public static void Reset()
        {
            data = new PlayerProgress();
            Save();
        }

        public static void AddCoins(int amount)
        {
            if (amount <= 0) return;
            Data.coins += amount;
            Data.totalCoins += amount;
            Save();
        }

        // ------------------------------------------------------------------ premios

        /// <summary>
        /// Monedas por una carrera contra la IA: solo si la ganas (decidido por Sergio: las monedas se ganan ganando
        /// carreras o cumpliendo retos; ni puestos, ni medallas, ni récords dan monedas).
        /// </summary>
        public static int RaceReward(int position, int racers, AIDifficulty difficulty, int laps, int deslots)
        {
            if (position != 1 || racers < 2) return 0;
            const int baseCoins = 100;
            float diff = difficulty switch
            {
                AIDifficulty.Facil => 0.6f,
                AIDifficulty.Dificil => 1.4f,
                AIDifficulty.Experto => 1.8f,
                _ => 1f,
            };
            float length = Mathf.Clamp(laps / 5f, 0.6f, 2.5f);
            int coins = Mathf.RoundToInt(baseCoins * diff * length / 5f) * 5;
            if (deslots == 0 && laps >= 3) coins += 25; // carrera limpia
            return coins;
        }

        public static int ChallengeReward(Challenge c) => c switch
        {
            Challenge.GanarEnDificil => 200,
            Challenge.GanarSinSalirse => 150,
            Challenge.RallyPlata => 150,
            Challenge.RallyOro => 250,
            _ => 100,
        };

        public static string Describe(Challenge c) => c switch
        {
            Challenge.GanarEnDificil => T("Gana una carrera contra la IA en Difícil o Experto"),
            Challenge.GanarSinSalirse => T("Gana contra la IA sin salirte (5 vueltas o más)"),
            Challenge.RallyPlata => T("Rally: medalla de plata contra el crono"),
            Challenge.RallyOro => T("Rally: medalla de oro contra el crono"),
            _ => T("Contrarreloj: 5 vueltas seguidas sin salirte"),
        };

        /// <summary>Marca un reto como superado y da su premio. Devuelve las monedas (0 si ya lo tenía).</summary>
        public static int CompleteChallenge(string trackId, Challenge c)
        {
            if (Data.HasChallenge(trackId, c)) return 0;
            Data.challenges.Add(trackId + ":" + c);
            int coins = ChallengeReward(c);
            AddCoins(coins);
            return coins;
        }

        // ------------------------------------------------------------------ garaje

        public static string Name(Upgrade u) => u switch
        {
            Upgrade.Motor => T("Motor"),
            Upgrade.Agarre => T("Imán"),
            _ => T("Aligerado"),
        };

        public static string Effect(Upgrade u) => u switch
        {
            Upgrade.Motor => T("Más velocidad punta y aceleración"),
            Upgrade.Agarre => T("Más velocidad en curva antes de derrapar"),
            _ => T("Carrocería 2,5 g más ligera: acelera, frena y agarra más"),
        };

        /// <summary>Nombre de la pieza de cada fase (0 = de serie).</summary>
        public static string PartName(Upgrade u, int level)
        {
            level = Mathf.Clamp(level, 0, MaxLevel);
            string[] names = u switch
            {
                Upgrade.Motor => new[] { "De serie", "Fase 1 · Sport", "Fase 2 · Competición", "Fase 3 · Bobinado a mano" },
                Upgrade.Agarre => new[] { "De serie", "Fase 1 · Ferrita", "Fase 2 · Neodimio", "Fase 3 · Neodimio doble" },
                _ => new[] { "De serie", "Fase 1 · −2,5 g", "Fase 2 · −5 g", "Fase 3 · −7,5 g" },
            };
            return T(names[level]);
        }

        /// <summary>Qué cambia una fase respecto a la pieza de serie (texto para el menú).</summary>
        public static string PartEffect(Upgrade u, int level)
        {
            if (level <= 0)
                return u switch
                {
                    Upgrade.Motor => T("Motor de serie del coche."),
                    Upgrade.Agarre => T("Imán de serie del coche."),
                    _ => T("Carrocería de serie, sin aligerar."),
                };
            return u switch
            {
                Upgrade.Motor => F("+{0} % de velocidad punta y +{1} % de aceleración.", 4 * level, 6 * level),
                Upgrade.Agarre => F("Imán +{0} % más fuerte: entra más rápido en las curvas antes de derrapar.", 6 * level),
                _ => F("Carrocería {0:0.#} g más ligera: acelera, frena y agarra más.", WeightPerLevelGrams * level),
            };
        }

        /// <summary>Monta una fase ya comprada (o la de serie). False si no está comprada.</summary>
        public static bool Equip(CarModelChoice car, Upgrade u, int level)
        {
            var up = Data.For(car);
            if (level < 0 || level > up.Level(u)) return false;
            up.Equip(u, level);
            Save();
            return true;
        }

        /// <summary>Precio del siguiente nivel (nivel actual 0, 1 o 2), o -1 si ya está al máximo.</summary>
        public static int Price(Upgrade u, int currentLevel)
        {
            if (currentLevel >= MaxLevel) return -1;
            int[] prices = { 150, 300, 600 };
            return prices[currentLevel] + (u == Upgrade.Agarre ? 50 : 0);
        }

        /// <summary>Compra el siguiente nivel. False si no hay dinero o ya está al máximo.</summary>
        public static bool Buy(CarModelChoice car, Upgrade u)
        {
            var up = Data.For(car);
            int level = up.Level(u);
            int price = Price(u, level);
            if (price < 0) return false;
            if (!DevFlags.UnlockAll)
            {
                // Con el interruptor de desarrollo las mejoras salen gratis.
                if (Data.coins < price) return false;
                Data.coins -= price;
            }
            up.Set(u, level + 1);
            up.Equip(u, level + 1);   // la pieza recién comprada se monta (se puede volver a otra en el garaje)
            Save();
            return true;
        }

        /// <summary>Aplica las mejoras compradas a la física del coche (sobre una copia: no tocar el del Inspector).</summary>
        public static void ApplyUpgrades(CarSpec spec, CarModelChoice car) => ApplyUpgrades(spec, Data.For(car));

        /// <summary>Gramos que quita a la carrocería cada nivel de la mejora de peso.</summary>
        public const float WeightPerLevelGrams = 2.5f;

        public static void ApplyUpgrades(CarSpec spec, CarUpgrades up)
        {
            // Cada nivel: motor +4 % de punta y +6 % de aceleración; agarre +6 % de imán; peso: carrocería 2,5 g
            // más ligera (aligerada por dentro), que con la física del peso da más aceleración, freno e imán.
            // Cuenta la fase montada, no la más alta comprada.
            int m = Mathf.Clamp(up.Equipped(Upgrade.Motor), 0, MaxLevel), g = Mathf.Clamp(up.Equipped(Upgrade.Agarre), 0, MaxLevel),
                w = Mathf.Clamp(up.Equipped(Upgrade.Peso), 0, MaxLevel);
            spec.maxSpeed *= 1f + 0.04f * m;
            spec.accelRate *= 1f + 0.06f * m;
            spec.magnetGrip *= 1f + 0.06f * g;
            spec.bodyGrams = Mathf.Max(CarSpec.MinBodyGrams, spec.bodyGrams - WeightPerLevelGrams * w);
        }
    }
}
