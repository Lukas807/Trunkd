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
    public enum OnlineStatus { Offline, Connecting, WaitingForGuest, Playing }

    /// <summary>
    /// Spiel erstellen, per Code beitreten, verlassen. Die Daten laufen über Unitys Vermittlungsserver,
    /// darum muss niemand etwas am Router einstellen. Angemeldet wird anonym, ohne Konto.
    /// </summary>
    public sealed class OnlineSession : MonoBehaviour
    {
        /// <summary>Erhöhen, wenn sich Fahrwerte, Regeln oder Nachrichten ändern: Verschiedene Versionen verbinden sich dann nicht.</summary>
        public const ushort ProtocolVersion = 3;

        [SerializeField] RoundManager match;
        [SerializeField] PlayerInputHub input;
        [SerializeField] CarController[] cars = new CarController[2];
        [SerializeField] NetworkManager network;
        [SerializeField] NetworkObject matchPrefab;

        ISession session;
        CancellationTokenSource connecting;
        Task closing = Task.CompletedTask;

        public RoundManager Match => match;
        public PlayerInputHub PlayerInput => input;
        public CarController[] Cars => cars;

        public OnlineStatus Status { get; private set; }
        /// <summary>Damit tritt der Mitspieler bei.</summary>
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
            SessionOptions options = new SessionOptions { Name = "Trunkd", MaxPlayers = 2, IsPrivate = true }.WithRelayNetwork();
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
                if (Status == OnlineStatus.Connecting && session.IsHost) SetStatus(OnlineStatus.WaitingForGuest);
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
            SessionException { Error: SessionError.NetworkSetupFailed or SessionError.NetworkManagerStartFailed }
                => "Verbindung fehlgeschlagen. Habt ihr beide dieselbe Version?",
            SessionException { Error: SessionError.RateLimitExceeded } => "Zu viele Versuche. Warte kurz.",
            _ => "Keine Verbindung. Ist das Internet an und der Code richtig?"
        };

        void OnConnected(ulong client)
        {
            if (!network.IsServer || client == NetworkManager.ServerClientId || Status == OnlineStatus.Playing) return;
            Instantiate(matchPrefab).Spawn();
        }

        /// <summary>Beide Spiele sind verbunden, das Match kann beginnen.</summary>
        public void OnMatchConnected(bool isHost)
        {
            SetStatus(OnlineStatus.Playing);
            match.StartOnlineMatch(isHost ? MatchRole.Host : MatchRole.Guest);
        }

        void OnDisconnected(ulong client)
        {
            // Beim Gastgeber meldet sich hier der Gast ab, beim Gast er selbst, weil der Gastgeber weg ist.
            bool joining = Status == OnlineStatus.Connecting && session != null;
            if (Status == OnlineStatus.Playing || joining) End("Dein Mitspieler ist nicht mehr da.");
        }

        void OnConnectionLost()
        {
            if (Status is OnlineStatus.Playing or OnlineStatus.WaitingForGuest) End("Die Verbindung ist abgerissen.");
        }

        void End(string reason)
        {
            if (Status == OnlineStatus.Offline) return;
            bool wasPlaying = Status == OnlineStatus.Playing;
            SetStatus(OnlineStatus.Offline);
            connecting?.Cancel();
            Message = reason;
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
