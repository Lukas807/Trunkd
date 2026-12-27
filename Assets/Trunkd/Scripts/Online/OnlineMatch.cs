using System;
using Unity.Netcode;
using UnityEngine;

namespace Trunkd
{
    /// <summary>
    /// Verbindet die Spiele von zwei bis vier PCs. Der Gastgeber (Spieler 1) vergibt die Plätze und rechnet Physik, Treffer
    /// und Punkte verbindlich aus. Gäste schicken nur ihre Eingaben, fahren bei sich sofort los und gleichen Abweichungen aus.
    /// Entsteht beim Gastgeber, sobald der erste Gast da ist, und verschwindet mit der Verbindung.
    /// </summary>
    [DefaultExecutionOrder(-50)] // Eingaben müssen vor dem Physikschritt der Autos feststehen.
    public sealed class OnlineMatch : NetworkBehaviour
    {
        const int Host = 0;
        const int NoSeat = -1;
        const float SendInterval = 0.02f;
        /// <summary>Jede Nachricht wiederholt die letzten Eingaben, damit ein verlorenes Paket nicht auffällt.</summary>
        const int InputsPerMessage = 16;

        readonly NetworkVariable<Room> room = new NetworkVariable<Room>();
        /// <summary>Je Platz ein Puffer, der des Gastgebers bleibt leer.</summary>
        readonly InputBuffer[] guestInputs = NewForEveryone<InputBuffer>();
        readonly CarPrediction[] predictions = NewForEveryone<CarPrediction>();
        readonly DriveInput[] recentInputs = new DriveInput[InputsPerMessage];
        readonly CarState[] truth = new CarState[PlayerSet.Max];
        /// <summary>Kugeln des laufenden Spielfelds, wie sie beim Gastgeber liegen.</summary>
        BallState[] ballTruth = Array.Empty<BallState>();
        CarPrediction[] ballPredictions = Array.Empty<CarPrediction>();
        float truthClock;

        OnlineSession session;
        RoundManager match;
        PlayerInputHub input;
        CarController[] cars;
        CarShield[] shields;
        /// <summary>Nach dem Verlassen besteht die Leitung noch kurz weiter. Dann darf nichts mehr ins Spiel eingreifen.</summary>
        bool IsActive => IsSpawned && match.IsOnline;

        float nextSend;
        int messageNumber;
        int step;
        int truthStep;
        PlayerSet truthPlayers;
        bool hasNewTruth;
        int setup = -1;

        /// <summary>Wer gerade verbunden ist, der Gastgeber eingeschlossen.</summary>
        public PlayerSet Players => room.Value.Players;
        /// <summary>Eigener Platz oder -1, solange der Gastgeber noch keinen vergeben hat.</summary>
        public int Seat { get; private set; } = NoSeat;

        RollingBall[] Balls => match.Maps.Current.balls;

        static T[] NewForEveryone<T>() where T : new() => New<T>(PlayerSet.Max);

        static T[] New<T>(int count) where T : new()
        {
            var all = new T[count];
            for (int i = 0; i < all.Length; i++) all[i] = new T();
            return all;
        }

        public override void OnNetworkSpawn()
        {
            session = FindAnyObjectByType<OnlineSession>();
            match = session.Match;
            input = session.PlayerInput;
            cars = session.Cars;
            shields = Array.ConvertAll(cars, car => car.GetComponent<CarShield>());

            session.OnRoomOpened(this);
            if (IsServer)
            {
                Seat = Host;
                return;
            }
            match.ContinueRequested += AskHostToContinue;
            room.OnValueChanged += OnRoomChanged;
            LookForSeat();
        }

        public override void OnNetworkDespawn()
        {
            room.OnValueChanged -= OnRoomChanged;
            if (match != null) match.ContinueRequested -= AskHostToContinue;
        }

        void OnRoomChanged(Room _, Room __) => LookForSeat();

        /// <summary>Beim Gast: Hat er einen Platz und läuft das Match, steigt er ein.</summary>
        void LookForSeat()
        {
            Seat = room.Value.SeatOf(NetworkManager.LocalClientId);
            if (Seat != NoSeat && room.Value.HasStarted) session.OnMatchStarted(MatchRole.Guest, Seat, Players);
        }

        void FixedUpdate()
        {
            if (!IsActive) return;
            if (IsServer) DriveAsHost();
            else DriveAsGuest();
        }

        void Update()
        {
            if (!IsActive || Time.unscaledTime < nextSend) return;
            nextSend = Mathf.Max(nextSend + SendInterval, Time.unscaledTime);
            if (IsServer) ShowTruthRpc(messageNumber++, Array.ConvertAll(guestInputs, buffer => buffer.LastUsed), match.State, StatesOf(match.Alive), Array.ConvertAll(Balls, ball => ball.State));
            else if (step > 0) SteerRpc(step, InputsInOrder());
        }

        // ---------- Gastgeber ----------

        /// <summary>Gibt einem neuen Gast einen Platz.</summary>
        /// <returns>false, wenn alles voll ist.</returns>
        public bool Welcome(ulong client)
        {
            Room changed = room.Value;
            int seat = changed.FreeSeat;
            if (seat == NoSeat) return false;
            changed[seat] = client;
            guestInputs[seat] = new InputBuffer();
            room.Value = changed;
            if (changed.HasStarted) match.SetOnlinePlayers(Players);
            return true;
        }

        public void SayGoodbye(ulong client)
        {
            Room changed = room.Value;
            int seat = changed.SeatOf(client);
            if (seat == NoSeat) return;
            changed[seat] = 0;
            room.Value = changed;
            if (changed.HasStarted && Players.Count > 1) match.SetOnlinePlayers(Players);
        }

        /// <summary>Alle da: Das Match beginnt bei jedem.</summary>
        public void Begin()
        {
            Room changed = room.Value;
            changed.HasStarted = true;
            room.Value = changed;
            session.OnMatchStarted(MatchRole.Host, Host, Players);
        }

        void DriveAsHost()
        {
            Drive(Host, input.ReadAnyone());
            for (int seat = 1; seat < cars.Length; seat++)
            {
                if (!Players.Contains(seat)) continue;
                DriveInput guest = guestInputs[seat].Next();
                if (match.Alive.Contains(seat)) Drive(seat, match.Phase == RoundPhase.Playing ? guest : default);
            }
        }

        CarState[] StatesOf(PlayerSet players)
        {
            var states = new CarState[players.Count];
            for (int player = 0, i = 0; player < cars.Length; player++)
                if (players.Contains(player)) states[i++] = StateOf(player);
            return states;
        }

        CarState StateOf(int player) => new CarState
        {
            Motion = cars[player].Motion,
            StunLeft = cars[player].StunLeft,
            ShieldLeft = shields[player].TimeLeft,
            Nitro = cars[player].Nitro,
            Input = new DriveInput(cars[player].Throttle, cars[player].Steer, cars[player].WantsBoost)
        };

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone, Delivery = RpcDelivery.Unreliable)]
        void SteerRpc(int lastStep, DriveInput[] inputs, RpcParams info = default)
        {
            int seat = room.Value.SeatOf(info.Receive.SenderClientId);
            if (seat != NoSeat) guestInputs[seat].Add(lastStep, inputs);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        void ContinueRpc(int forSetup)
        {
            // Mehrere können gleichzeitig drücken: Eine Anfrage für die vorige Runde ist dann schon erledigt.
            if (IsActive && forSetup == match.State.Setup) match.Continue();
        }

        // ---------- Gast ----------

        void AskHostToContinue() => ContinueRpc(match.State.Setup);

        [Rpc(SendTo.NotServer, Delivery = RpcDelivery.Unreliable)]
        void ShowTruthRpc(int number, int[] usedSteps, MatchState state, CarState[] states, BallState[] balls)
        {
            if (!IsActive || Seat == NoSeat || number < messageNumber) return; // überholt von einer neueren Nachricht
            messageNumber = number + 1;

            match.Follow(state);
            if (setup != state.Setup)
            {
                setup = state.Setup;
                foreach (CarPrediction prediction in predictions) prediction.Clear();
                ballPredictions = New<CarPrediction>(Balls.Length);
            }
            for (int player = 0, i = 0; player < cars.Length; player++)
                if (state.Alive.Contains(player)) truth[player] = states[i++];
            ballTruth = balls;
            truthClock = state.MapClock;
            truthPlayers = state.Alive;
            truthStep = usedSteps[Seat];
            hasNewTruth = match.Phase == state.Phase;
        }

        void DriveAsGuest()
        {
            for (int i = 0; i < cars.Length; i++)
                if (match.Alive.Contains(i)) predictions[i].Record(step, cars[i].Motion, cars[i].StunLeft);
            for (int i = 0; i < ballPredictions.Length; i++) ballPredictions[i].Record(step, Balls[i].Motion);
            if (hasNewTruth && match.Phase is RoundPhase.Countdown or RoundPhase.Playing) MatchTruth();
            hasNewTruth = false;

            step++;
            DriveInput mine = input.ReadAnyone();
            recentInputs[step % InputsPerMessage] = mine;
            for (int i = 0; i < cars.Length; i++)
                if (match.Alive.Contains(i)) Drive(i, i == Seat ? mine : truth[i].Input);
        }

        void MatchTruth()
        {
            float age = (step - truthStep) * Time.fixedDeltaTime;
            for (int i = 0; i < cars.Length; i++)
            {
                if (!match.Alive.Contains(i) || !truthPlayers.Contains(i)) continue;
                if (!predictions[i].TryCorrect(truthStep, truth[i].Motion, out Motion correction)) continue;
                cars[i].Nudge(correction);
                if (predictions[i].TryCorrectStun(truthStep, truth[i].StunLeft, Time.fixedDeltaTime, out float stun)) cars[i].MatchStun(stun);
                shields[i].Match(truth[i].ShieldLeft - age);
                cars[i].MatchNitro(truth[i].Nitro);
            }
            match.MatchMapClock(truthClock + age);
            for (int i = 0; i < Mathf.Min(ballPredictions.Length, ballTruth.Length); i++)
            {
                Balls[i].Follow(ballTruth[i].IsThere);
                if (ballTruth[i].IsThere && ballPredictions[i].TryCorrect(truthStep, ballTruth[i].Motion, out Motion correction)) Balls[i].Nudge(correction);
            }
        }

        DriveInput[] InputsInOrder()
        {
            var inputs = new DriveInput[Mathf.Min(step, InputsPerMessage)];
            for (int i = 0; i < inputs.Length; i++)
                inputs[i] = recentInputs[(step - inputs.Length + 1 + i) % InputsPerMessage];
            return inputs;
        }

        void Drive(int player, DriveInput drive) => cars[player].SetInput(drive.Throttle, drive.Steer, drive.Boost);
    }
}
