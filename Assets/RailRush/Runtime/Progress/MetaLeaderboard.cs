using static RailRush.Util.Loc;
#if RAILRUSH_META_PLATFORM
using System;
using System.Collections.Generic;
using System.Text;
using Oculus.Platform;
using UnityEngine;

namespace RailRush.Progress
{
    /// <summary>
    /// Clasificación con los Leaderboards del Meta Platform SDK: filtro de amigos y global de verdad.
    /// Necesita la app dada de alta en el panel de desarrolladores de Meta (App ID puesto en
    /// Meta > Platform > Edit Settings), el usuario con la app en su biblioteca y, en el panel, una clasificación
    /// por circuito con el nombre de <see cref="Leaderboards.ApiName"/> y orden "menor es mejor".
    /// Si algo falla, sigue con los récords locales y lo dice en el pie del tablón.
    /// Cada vuelta se guarda también en local, así que no se pierde nada sin conexión.
    /// </summary>
    public class MetaLeaderboard : MonoBehaviour, ILeaderboardService
    {
        readonly LocalLeaderboard local = new LocalLeaderboard();
        bool ready;
        string userName;
        string status = "Conectando con Meta…";

        public bool IsOnline => ready;
        public string Status => ready ? T("Clasificación de Meta") : T(status);
        public string PlayerName => ready && !string.IsNullOrEmpty(userName) ? userName : local.PlayerName;
        public event Action Changed;

        void Start()
        {
            try
            {
                Oculus.Platform.Core.AsyncInitialize().OnComplete(init =>
                {
                    if (init.IsError) { Fail("Meta no ha arrancado (¿falta el App ID?)", init.GetError().Message); return; }
                    Oculus.Platform.Entitlements.IsUserEntitledToApplication().OnComplete(ent =>
                    {
                        if (ent.IsError) { Fail("Esta cuenta no tiene la app (entitlement)", ent.GetError().Message); return; }
                        Oculus.Platform.Users.GetLoggedInUser().OnComplete(user =>
                        {
                            if (!user.IsError && user.Data != null)
                                userName = !string.IsNullOrEmpty(user.Data.DisplayName) ? user.Data.DisplayName : user.Data.OculusID;
                            ready = true;
                            Debug.Log("[RailRush] Clasificación de Meta lista para " + userName);
                            Changed?.Invoke();
                        });
                    });
                });
            }
            catch (Exception e)
            {
                Fail("Meta no ha arrancado (¿falta el App ID?)", e.Message);
            }
        }

        void Update()
        {
            // Entrega las respuestas del SDK (no pasa nada si además hay un CallbackRunner en la escena).
            try { Oculus.Platform.Request.RunCallbacks(); } catch (Exception) { }
        }

        void Fail(string text, string detail)
        {
            ready = false;
            status = T(text) + T(": récords de este visor");
            Debug.LogWarning("[RailRush] Clasificación de Meta no disponible. " + text + ". " + detail);
            Changed?.Invoke();
        }

        public void Submit(string trackId, float seconds, string car)
        {
            bool better = local.Record(trackId, PlayerName, seconds, car);
            if (better && ready)
            {
                long ms = (long)Mathf.RoundToInt(seconds * 1000f);
                Oculus.Platform.Leaderboards.WriteEntry(RailRush.Progress.Leaderboards.ApiName(trackId), ms, Encoding.UTF8.GetBytes(car ?? ""))
                    .OnComplete(m =>
                    {
                        if (m.IsError) Debug.LogWarning("[RailRush] No se pudo subir el récord a Meta: " + m.GetError().Message);
                        Changed?.Invoke();
                    });
            }
            if (better) Changed?.Invoke();
        }

        public void Fetch(string trackId, LeaderboardFilter filter, int count, Action<List<LeaderboardEntry>> done)
        {
            if (!ready) { local.Fetch(trackId, filter, count, done); return; }
            var type = filter == LeaderboardFilter.Amigos ? LeaderboardFilterType.Friends : LeaderboardFilterType.None;
            Oculus.Platform.Leaderboards.GetEntries(RailRush.Progress.Leaderboards.ApiName(trackId), count, type, LeaderboardStartAt.Top).OnComplete(m =>
            {
                if (m.IsError || m.Data == null)
                {
                    Debug.LogWarning("[RailRush] No se pudo leer la clasificación de Meta (" + RailRush.Progress.Leaderboards.ApiName(trackId) + "): " +
                                     (m.IsError ? m.GetError().Message : "vacía"));
                    local.Fetch(trackId, filter, count, done);
                    return;
                }
                var list = new List<LeaderboardEntry>();
                foreach (var e in m.Data)
                {
                    string name = e.User != null ? (!string.IsNullOrEmpty(e.User.DisplayName) ? e.User.DisplayName : e.User.OculusID) : "?";
                    string car = e.ExtraData != null && e.ExtraData.Length > 0 ? Encoding.UTF8.GetString(e.ExtraData) : "";
                    list.Add(new LeaderboardEntry { rank = e.Rank, player = name, car = car, seconds = e.Score / 1000f, isMe = name == userName });
                }
                done?.Invoke(list);
            });
        }
    }
}
#endif
