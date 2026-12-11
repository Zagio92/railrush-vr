using UnityEngine;
using static RailRush.Util.Loc;

namespace RailRush.Input
{
    /// <summary>Carácter del piloto de IA.</summary>
    public enum AIProfile
    {
        /// <summary>Frena antes, casi no se sale y solo cruza de carril con hueco de sobra.</summary>
        Prudente = 0,
        /// <summary>Apura las curvas, adelanta siempre que puede y te cierra en los cambios de carril. Se sale más.</summary>
        Agresiva = 1,
        /// <summary>Unas vueltas va rapidísimo y otras se dormita; comete errores sin aviso.</summary>
        Inconsistente = 2,
    }

    /// <summary>Nivel de los rivales: cuánto se acercan al límite y cuánto fallan.</summary>
    public enum AIDifficulty
    {
        Facil = 0,
        Normal = 1,
        Dificil = 2,
        Experto = 3,
    }

    /// <summary>Qué perfiles llevan los rivales de una carrera.</summary>
    public enum RivalMix
    {
        /// <summary>Uno de cada (con un solo rival, al azar).</summary>
        Variados = 0,
        Prudentes = 1,
        Agresivos = 2,
        Inconsistentes = 3,
    }

    /// <summary>Parámetros de conducción que salen de un perfil y una dificultad.</summary>
    public struct AITuning
    {
        /// <summary>Fracción del límite de cada curva a la que entra (1 = justo en el límite).</summary>
        public float skill;
        /// <summary>Probabilidad de entrar pasado en una curva (derrape o salida).</summary>
        public float mistakeChance;
        /// <summary>Variación de ritmo dentro de la vuelta (±).</summary>
        public float inconsistency;
        /// <summary>Variación de ritmo de una vuelta a otra (±), "días buenos y malos".</summary>
        public float lapForm;
        /// <summary>Probabilidad de intentar el adelantamiento por el cambio de carril.</summary>
        public float overtakeChance;
        /// <summary>Probabilidad de cerrarte cruzando a tu carril cuando le vas pegado.</summary>
        public float blockChance;
        /// <summary>Distancia mínima (m) al otro coche para cruzar de carril sin chocar.</summary>
        public float crossingGap;
    }

    /// <summary>
    /// Tabla de perfiles de IA. La dificultad fija el ritmo base y el perfil lo modifica, para que una
    /// IA agresiva en "Fácil" siga siendo más lenta que una prudente en "Experto".
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class AIProfiles
    {
        public static readonly AIProfile[] All = { AIProfile.Prudente, AIProfile.Agresiva, AIProfile.Inconsistente };
        public static readonly AIDifficulty[] Levels = { AIDifficulty.Facil, AIDifficulty.Normal, AIDifficulty.Dificil, AIDifficulty.Experto };

        public static string Name(AIProfile p) => p switch
        {
            AIProfile.Agresiva => T("Agresiva"),
            AIProfile.Inconsistente => T("Inconsistente"),
            _ => T("Prudente"),
        };

        public static readonly RivalMix[] Mixes = { RivalMix.Variados, RivalMix.Prudentes, RivalMix.Agresivos, RivalMix.Inconsistentes };

        public static string Name(RivalMix m) => m switch
        {
            RivalMix.Prudentes => T("Prudentes"),
            RivalMix.Agresivos => T("Agresivos"),
            RivalMix.Inconsistentes => T("Inconsistentes"),
            _ => T("Variados"),
        };

        /// <summary>Perfil del rival número "index" (0, 1, 2...) de una carrera con "count" rivales.</summary>
        public static AIProfile ProfileFor(RivalMix mix, int index, int count)
        {
            switch (mix)
            {
                case RivalMix.Prudentes: return AIProfile.Prudente;
                case RivalMix.Agresivos: return AIProfile.Agresiva;
                case RivalMix.Inconsistentes: return AIProfile.Inconsistente;
            }
            if (count <= 1) return All[Random.Range(0, All.Length)];
            return All[index % All.Length];
        }

        public static string Name(AIDifficulty d) => d switch
        {
            AIDifficulty.Facil => T("Fácil"),
            AIDifficulty.Dificil => T("Difícil"),
            AIDifficulty.Experto => T("Experto"),
            _ => T("Normal"),
        };

        public static AITuning Tuning(AIProfile profile, AIDifficulty difficulty)
        {
            // Ritmo base y errores según la dificultad.
            float skill, mistakes;
            switch (difficulty)
            {
                case AIDifficulty.Facil: skill = 0.78f; mistakes = 1.5f; break;
                case AIDifficulty.Dificil: skill = 0.93f; mistakes = 0.7f; break;
                case AIDifficulty.Experto: skill = 0.98f; mistakes = 0.45f; break;
                default: skill = 0.87f; mistakes = 1f; break;
            }

            var t = new AITuning { skill = skill };
            switch (profile)
            {
                case AIProfile.Agresiva:
                    t.skill += 0.03f;
                    t.mistakeChance = 0.11f * mistakes;
                    t.inconsistency = 0.03f;
                    t.lapForm = 0.01f;
                    t.overtakeChance = 0.95f;
                    t.blockChance = 0.6f;
                    t.crossingGap = 0.22f;
                    break;
                case AIProfile.Inconsistente:
                    t.mistakeChance = 0.09f * mistakes;
                    t.inconsistency = 0.08f;
                    t.lapForm = 0.06f;
                    t.overtakeChance = 0.6f;
                    t.blockChance = 0.15f;
                    t.crossingGap = 0.35f;
                    break;
                default: // Prudente
                    t.skill -= 0.04f;
                    t.mistakeChance = 0.025f * mistakes;
                    t.inconsistency = 0.02f;
                    t.lapForm = 0.01f;
                    t.overtakeChance = 0.45f;
                    t.blockChance = 0f;
                    t.crossingGap = 0.5f;
                    break;
            }
            t.skill = Mathf.Clamp(t.skill, 0.5f, 1.02f);
            t.mistakeChance = Mathf.Clamp(t.mistakeChance, 0f, 0.5f);
            return t;
        }
    }
}
