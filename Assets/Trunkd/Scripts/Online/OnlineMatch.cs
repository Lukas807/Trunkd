using System;
using Unity.Netcode;
using UnityEngine;

namespace Trunkd
{
    /// <summary>
    /// Verbindet die Spiele zweier PCs. Der Gastgeber (Spieler 1) rechnet Physik, Treffer und Punkte verbindlich aus.
    /// Der Gast (Spieler 2) schickt nur seine Eingaben, fährt bei sich sofort los und gleicht Abweichungen aus.
    /// Entsteht beim Gastgeber, sobald der Gast da ist, und verschwindet mit der Verbindung.
    /// </summary>
    [DefaultExecutionOrder(-50)] // Eingaben müssen vor dem Physikschritt der Autos feststehen.
    public sealed class OnlineMatch : NetworkBehaviour
    {
        const int Host = 0;
        const int Guest = 1;
        const float SendInterval = 0.02f;
        /// <summary>Jede Nachricht wiederholt die letzten Eingaben, damit ein verlorenes Paket nicht auffällt.</summary>
        const int InputsPerMessage = 16;

        readonly InputBuffer guestInputs = new InputBuffer();
        readonly CarPrediction[] predictions = { new CarPrediction(), new CarPrediction() };
        readonly DriveInput[] recentInputs = new DriveInput[InputsPerMessage];
        readonly CarState[] truth = new CarState[2];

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
        bool hasNewTruth;
        int setup = -1;

        public override void OnNetworkSpawn()
        {
            var session = FindAnyObjectByType<OnlineSession>();
            match = session.Match;
            input = session.PlayerInput;
            cars = session.Cars;
            shields = Array.ConvertAll(cars, car => car.GetComponent<CarShield>());

            if (!IsServer) match.ContinueRequested += AskHostToContinue;
            session.OnMatchConnected(IsServer);
        }

        public override void OnNetworkDespawn()
        {
            if (match != null) match.ContinueRequested -= AskHostToContinue;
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
            if (IsServer) ShowTruthRpc(messageNumber++, guestInputs.LastUsed, match.State, StateOf(Host), StateOf(Guest));
            else if (step > 0) SteerRpc(step, InputsInOrder());
        }

        // ---------- Gastgeber ----------

        void DriveAsHost()
        {
            Drive(Host, input.ReadAnyone());
            DriveInput guest = guestInputs.Next();
            Drive(Guest, match.Phase == RoundPhase.Playing ? guest : default);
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
        void SteerRpc(int lastStep, DriveInput[] inputs) => guestInputs.Add(lastStep, inputs);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        void ContinueRpc(int forSetup)
        {
            // Beide können gleichzeitig drücken: Eine Anfrage für die vorige Runde ist dann schon erledigt.
            if (IsActive && forSetup == match.State.Setup) match.Continue();
        }

        // ---------- Gast ----------

        void AskHostToContinue() => ContinueRpc(match.State.Setup);

        [Rpc(SendTo.NotServer, Delivery = RpcDelivery.Unreliable)]
        void ShowTruthRpc(int number, int usedStep, MatchState state, CarState host, CarState guest)
        {
            if (!IsActive || number < messageNumber) return; // überholt von einer neueren Nachricht
            messageNumber = number + 1;

            match.Follow(state);
            if (setup != state.Setup)
            {
                setup = state.Setup;
                foreach (CarPrediction prediction in predictions) prediction.Clear();
            }
            truth[Host] = host;
            truth[Guest] = guest;
            truthStep = usedStep;
            hasNewTruth = match.Phase == state.Phase;
        }

        void DriveAsGuest()
        {
            for (int i = 0; i < cars.Length; i++) predictions[i].Record(step, cars[i].Motion);
            if (hasNewTruth && match.Phase is RoundPhase.Countdown or RoundPhase.Playing) MatchTruth();
            hasNewTruth = false;

            step++;
            DriveInput mine = input.ReadAnyone();
            recentInputs[step % InputsPerMessage] = mine;
            Drive(Guest, mine);
            Drive(Host, truth[Host].Input);
        }

        void MatchTruth()
        {
            float age = (step - truthStep) * Time.fixedDeltaTime;
            for (int i = 0; i < cars.Length; i++)
            {
                if (!predictions[i].TryCorrect(truthStep, truth[i].Motion, out Motion correction)) continue;
                cars[i].Nudge(correction);
                cars[i].MatchStun(truth[i].StunLeft - age);
                shields[i].Match(truth[i].ShieldLeft - age);
                cars[i].MatchNitro(truth[i].Nitro);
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
