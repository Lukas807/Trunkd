using System;
using System.Threading;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace Trunkd
{
    public enum OnlineStatus { Offline, Connecting, InRoom, Playing }

    /// <summary>
    /// Spiel erstellen, per Code beitreten, im Warteraum auf Freunde warten, verlassen. Die Daten laufen über Unitys Vermittlungsserver,
    /// darum muss niemand etwas am Router einstellen. Angemeldet wird anonym, ohne Konto.
    /// </summary>
    public sealed class OnlineSession : MonoBehaviour
    {
        /// <summary>Erhöhen, wenn sich Fahrwerte, Regeln oder Nachrichten ändern: Verschiedene Versionen verbinden sich dann nicht.</summary>
        public const ushort ProtocolVersion = 5;

        [SerializeField] RoundManager match;
        [SerializeField] PlayerInputHub input;
        [SerializeField] CarController[] cars;
        [SerializeField] NetworkManager network;
        [SerializeField] NetworkObject matchPrefab;

        ISession session;
        CancellationTokenSource connecting;
        Task closing = Task.CompletedTask;

        public RoundManager Match => match;
        public PlayerInputHub PlayerInput => input;
        public CarController[] Cars => cars;

        /// <summary>Warteraum und Match, sobald mindestens zwei verbunden sind, sonst null.</summary>
        public OnlineMatch Room { get; private set; }
        public bool IsHost => network.IsServer;
        public bool CanStart => Status == OnlineStatus.InRoom && IsHost && Room != null && Room.Players.Count > 1;

        public OnlineStatus Status { get; private set; }
        /// <summary>Damit treten die Mitspieler bei, auch noch während des Matches.</summary>
        public string Code { get; private set; } = "";
        /// <summary>Warum die letzte Verbindung nicht klappte oder endete, sonst leer.</summary>
        public string Message { get; private set; } = "";

        void OnEnable()
        {
            network.OnClientConnectedCallback += OnConnected;
            network.OnClientDisconnectCallback += OnDisconnected;
            network.OnTransportFailure += OnConnectionLost;
        }

        void OnDisable()
        {
            connecting?.Cancel();
            if (network == null) return;
            network.OnClientConnectedCallback -= OnConnected;
            network.OnClientDisconnectCallback -= OnDisconnected;
            network.OnTransportFailure -= OnConnectionLost;
        }

        // Unity nimmt dieses Objekt aus der Szene heraus, es muss trotzdem mit ihr verschwinden.
        void OnDestroy()
        {
            if (network != null) Destroy(network.gameObject);
        }

        public void CreateGame() => Connect(async token =>
        {
            SessionOptions options = new SessionOptions { Name = "Trunkd", MaxPlayers = PlayerSet.Max, IsPrivate = true }.WithRelayNetwork();
            return await MultiplayerService.Instance.CreateSessionAsync(options, token);
        });

        public void JoinGame(string code) => Connect(token =>
            MultiplayerService.Instance.JoinSessionByCodeAsync(code, new JoinSessionOptions(), token));

        public void Leave() => End("");

        async void Connect(Func<CancellationToken, Task<ISession>> open)
        {
            if (Status != OnlineStatus.Offline) return;
            SetStatus(OnlineStatus.Connecting);
            Message = "";
            Code = "";
            var attempt = connecting = new CancellationTokenSource();
            try
            {
                await closing;
                if (UnityServices.State != ServicesInitializationState.Initialized) await UnityServices.InitializeAsync();
                if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
                attempt.Token.ThrowIfCancellationRequested();

                ISession opened = await open(attempt.Token);
                if (attempt.IsCancellationRequested)
                {
                    closing = Close(opened);
                    return;
                }
                session = opened;
                session.RemovedFromSession += OnConnectionLost;
                Code = session.Code;
                if (Status == OnlineStatus.Connecting && session.IsHost) SetStatus(OnlineStatus.InRoom);
            }
            catch (Exception error)
            {
                if (attempt.IsCancellationRequested) return;
                Debug.Log($"Online-Verbindung fehlgeschlagen: {error.Message}");
                End(Explain(error));
            }
        }

        static string Explain(Exception error) => error switch
        {
            SessionException { Error: SessionError.SessionNotFound or SessionError.InvalidParameter or SessionError.InvalidSessionIdentifier }
                => "Zu diesem Code gibt es kein offenes Spiel.",
            SessionException full when full.Message.Contains("full", StringComparison.OrdinalIgnoreCase) => "Das Spiel ist schon voll.",
            SessionException { Error: SessionError.NetworkSetupFailed or SessionError.NetworkManagerStartFailed }
                => "Verbindung fehlgeschlagen. Habt ihr alle dieselbe Version?",
            SessionException { Error: SessionError.RateLimitExceeded } => "Zu viele Versuche. Warte kurz.",
            _ => "Keine Verbindung. Ist das Internet an und der Code richtig?"
        };

        void OnConnected(ulong client)
        {
            if (!network.IsServer || client == NetworkManager.ServerClientId || Status == OnlineStatus.Offline) return;
            if (Room == null) Instantiate(matchPrefab).Spawn();
            if (!Room.Welcome(client)) network.DisconnectClient(client);
        }

        /// <summary>Der Warteraum steht, beim Gast ist er damit beigetreten.</summary>
        public void OnRoomOpened(OnlineMatch room)
        {
            Room = room;
            if (Status == OnlineStatus.Connecting) SetStatus(OnlineStatus.InRoom);
        }

        /// <summary>Der Gastgeber startet das Match für alle im Warteraum.</summary>
        public void StartMatch()
        {
            if (CanStart) Room.Begin();
        }

        public void OnMatchStarted(MatchRole role, int seat, PlayerSet players)
        {
            if (Status != OnlineStatus.InRoom) return;
            SetStatus(OnlineStatus.Playing);
            match.StartOnlineMatch(role, seat, players);
        }

        void OnDisconnected(ulong client)
        {
            if (Status == OnlineStatus.Offline) return;
            if (!network.IsServer)
            {
                // Beim Gast heißt das: Der Gastgeber ist weg.
                if (Status != OnlineStatus.Connecting || session != null) End("Der Gastgeber ist nicht mehr da.");
                return;
            }
            if (Room == null || client == NetworkManager.ServerClientId) return;
            Room.SayGoodbye(client);
            if (Status == OnlineStatus.Playing && Room.Players.Count < 2) End("Deine Mitspieler sind nicht mehr da.");
        }

        void OnConnectionLost()
        {
            if (Status is OnlineStatus.Playing or OnlineStatus.InRoom) End("Die Verbindung ist abgerissen.");
        }

        void End(string reason)
        {
            if (Status == OnlineStatus.Offline) return;
            bool wasPlaying = Status == OnlineStatus.Playing;
            SetStatus(OnlineStatus.Offline);
            connecting?.Cancel();
            Message = reason;
            Room = null;
            if (wasPlaying) match.EndOnlineMatch();

            ISession old = session;
            session = null;
            closing = Close(old);
        }

        async Task Close(ISession old)
        {
            try
            {
                if (old != null)
                {
                    old.RemovedFromSession -= OnConnectionLost;
                    if (old.State != SessionState.Connected) return;
                    if (old.IsHost) await old.AsHost().DeleteAsync();
                    else await old.LeaveAsync();
                }
            }
            catch (Exception error)
            {
                // Der Dienst räumt verlassene Spiele selbst auf, hier ist nichts mehr zu retten.
                Debug.Log($"Online-Spiel ließ sich nicht sauber schließen: {error.Message}");
            }
            finally
            {
                if (network != null && network.IsListening) network.Shutdown();
                while (network != null && network.ShutdownInProgress) await Task.Yield();
            }
        }

        void SetStatus(OnlineStatus status)
        {
            Status = status;
            // Online muss es auch weiterlaufen, während jemand z. B. den Code in einen Chat kopiert.
            Application.runInBackground = status != OnlineStatus.Offline;
        }
    }
}
