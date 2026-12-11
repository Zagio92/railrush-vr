using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static RailRush.Util.Loc;

namespace RailRush.Progress
{
    public enum LeaderboardFilter
    {
        Amigos,
        Global,
    }

    /// <summary>Una fila de la clasificación: mejor vuelta de un piloto con un coche en un circuito.</summary>
    public struct LeaderboardEntry
    {
        public int rank;
        public string player;
        public string car;
        public float seconds;
        public bool isMe;
    }

    /// <summary>
    /// Clasificación de récords de vuelta por circuito. Hay dos implementaciones: la local (este visor, siempre
    /// disponible) y la de Meta (Leaderboards del Meta Platform SDK, con amigos y global), que se activa sola
    /// cuando la app tiene App ID y el usuario tiene la app (entitlement).
    /// </summary>
    public interface ILeaderboardService
    {
        /// <summary>True si los datos vienen de Meta (amigos y global de verdad).</summary>
        bool IsOnline { get; }
        /// <summary>Texto corto para el pie del tablón.</summary>
        string Status { get; }
        string PlayerName { get; }
        /// <summary>Apunta una vuelta (se queda la mejor de cada piloto y coche).</summary>
        void Submit(string trackId, float seconds, string car);
        void Fetch(string trackId, LeaderboardFilter filter, int count, Action<List<LeaderboardEntry>> done);
        /// <summary>Se dispara cuando cambia algo (vuelta apuntada, conexión lista) para refrescar el tablón.</summary>
        event Action Changed;
    }

    /// <summary>Punto de acceso: elige el servicio de Meta si está disponible y, si no, el local.</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class Leaderboards
    {
        static ILeaderboardService service;

        public static ILeaderboardService Service => service ??= new LocalLeaderboard();

        /// <summary>Nombre de la clasificación de Meta para un circuito (hay que crearla igual en el panel de Meta).</summary>
        public static string ApiName(string trackId) => "rr_" + trackId.Replace('-', '_');

        /// <summary>Arranca la conexión con Meta (si el SDK está y la app tiene App ID); mientras, sirve la local.</summary>
        public static void Init(GameObject host)
        {
#if RAILRUSH_META_PLATFORM
            if (service is MetaLeaderboard) return;
            if (host.GetComponent<MetaLeaderboard>() == null)
                service = host.AddComponent<MetaLeaderboard>();
#else
            _ = host;
            service ??= new LocalLeaderboard();
#endif
        }
    }

    /// <summary>Récords guardados en este visor (clasificacion.json). Sin amigos: los dos filtros muestran lo mismo.</summary>
    public class LocalLeaderboard : ILeaderboardService
    {
        [Serializable]
        class Row
        {
            public string track;
            public string player;
            public string car;
            public int ms;
        }

        [Serializable]
        class Store
        {
            public List<Row> rows = new List<Row>();
        }

        const string PrefName = "railrush_jugador";
        /// <summary>Carpeta de pruebas (null = persistentDataPath).</summary>
        public static string Folder;
        Store store;

        public bool IsOnline => false;
        public string Status => T("Sin conexión con Meta: récords de este visor");
        public string PlayerName => PlayerPrefs.GetString(PrefName, "Jugador");
        public event Action Changed;

        string FilePath => Path.Combine(Folder ?? Application.persistentDataPath, "clasificacion.json");

        Store Data
        {
            get
            {
                if (store != null) return store;
                try
                {
                    store = File.Exists(FilePath) ? JsonUtility.FromJson<Store>(File.ReadAllText(FilePath)) : null;
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[RailRush] No se pudo leer la clasificación local: " + e.Message);
                }
                return store ??= new Store();
            }
        }

        /// <summary>Guarda la vuelta si es la mejor de ese piloto con ese coche. Devuelve true si mejora.</summary>
        public bool Record(string trackId, string player, float seconds, string car)
        {
            if (seconds <= 0f || string.IsNullOrEmpty(trackId)) return false;
            int ms = Mathf.RoundToInt(seconds * 1000f);
            var row = Data.rows.Find(r => r.track == trackId && r.player == player && r.car == car);
            if (row != null && row.ms <= ms) return false;
            if (row == null) Data.rows.Add(row = new Row { track = trackId, player = player, car = car });
            row.ms = ms;
            try
            {
                File.WriteAllText(FilePath, JsonUtility.ToJson(Data));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RailRush] No se pudo guardar la clasificación local: " + e.Message);
            }
            return true;
        }

        public void Submit(string trackId, float seconds, string car)
        {
            if (Record(trackId, PlayerName, seconds, car)) Changed?.Invoke();
        }

        public List<LeaderboardEntry> Top(string trackId, int count, string me)
        {
            var rows = Data.rows.FindAll(r => r.track == trackId);
            rows.Sort((a, b) => a.ms.CompareTo(b.ms));
            var list = new List<LeaderboardEntry>();
            for (int i = 0; i < rows.Count && i < count; i++)
                list.Add(new LeaderboardEntry { rank = i + 1, player = rows[i].player, car = rows[i].car, seconds = rows[i].ms / 1000f, isMe = rows[i].player == me });
            return list;
        }

        public void Fetch(string trackId, LeaderboardFilter filter, int count, Action<List<LeaderboardEntry>> done) =>
            done?.Invoke(Top(trackId, count, PlayerName));
    }
}
