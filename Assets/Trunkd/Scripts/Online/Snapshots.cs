using Unity.Netcode;
using UnityEngine;

namespace Trunkd
{
    /// <summary>Wer im Warteraum oder im Match auf welchem Platz sitzt. Platz 0 gehört immer dem Gastgeber.</summary>
    public struct Room : INetworkSerializable, System.IEquatable<Room>
    {
        // Verbindungsnummern der Gäste. 0 heißt frei, denn diese Nummer hat der Gastgeber selbst.
        ulong two;
        ulong three;
        ulong four;
        public bool HasStarted;

        public ulong this[int seat]
        {
            get => seat switch { 1 => two, 2 => three, 3 => four, _ => 0 };
            set
            {
                if (seat == 1) two = value;
                else if (seat == 2) three = value;
                else if (seat == 3) four = value;
            }
        }

        public PlayerSet Players
        {
            get
            {
                PlayerSet players = PlayerSet.FirstOnes(1);
                for (int seat = 1; seat < PlayerSet.Max; seat++)
                    if (this[seat] != 0) players = players.With(seat);
                return players;
            }
        }

        /// <summary>Platz dieses Gasts oder -1.</summary>
        public int SeatOf(ulong client)
        {
            for (int seat = 1; seat < PlayerSet.Max; seat++)
                if (client != 0 && this[seat] == client) return seat;
            return -1;
        }

        /// <summary>Erster freier Platz oder -1.</summary>
        public int FreeSeat
        {
            get
            {
                for (int seat = 1; seat < PlayerSet.Max; seat++)
                    if (this[seat] == 0) return seat;
                return -1;
            }
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref two);
            serializer.SerializeValue(ref three);
            serializer.SerializeValue(ref four);
            serializer.SerializeValue(ref HasStarted);
        }

        public bool Equals(Room other) => two == other.two && three == other.three && four == other.four && HasStarted == other.HasStarted;
    }

    /// <summary>Spielstand, den der Gastgeber laufend an alle Gäste schickt. Immer vollständig, damit verlorene Pakete nicht schaden.</summary>
    public struct MatchState : INetworkSerializable
    {
        /// <summary>Zählt bei jeder neu aufgestellten Runde hoch, auch bei Wiederholung und Revanche.</summary>
        public int Setup;
        public RoundPhase Phase;
        public float PhaseTime;
        public float RoundTime;
        public byte RoundNumber;
        public sbyte RoundWinner;
        public sbyte Attacker;
        public sbyte Victim;
        /// <summary>Wer in dieser Runde mitspielt.</summary>
        public PlayerSet Players;
        /// <summary>Wer noch nicht ausgeschieden ist.</summary>
        public PlayerSet Alive;
        /// <summary>Punkte aller Spieler, siehe <see cref="MatchScore.Packed"/>.</summary>
        public ushort Scores;
        public bool Replay;
        public byte Map;
        /// <summary>Losnummer der Runde für Startplätze und Karte.</summary>
        public ushort Luck;
        /// <summary>Uhr der beweglichen Kartenteile in Sekunden.</summary>
        public float MapClock;
        /// <summary>Ein Bit je Schlüssel, gesetzt = liegt bereit.</summary>
        public byte Keys;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Setup);
            serializer.SerializeValue(ref Phase);
            serializer.SerializeValue(ref PhaseTime);
            serializer.SerializeValue(ref RoundTime);
            serializer.SerializeValue(ref RoundNumber);
            serializer.SerializeValue(ref RoundWinner);
            serializer.SerializeValue(ref Attacker);
            serializer.SerializeValue(ref Victim);
            byte players = Players.Bits, alive = Alive.Bits;
            serializer.SerializeValue(ref players);
            serializer.SerializeValue(ref alive);
            Players = new PlayerSet(players);
            Alive = new PlayerSet(alive);
            serializer.SerializeValue(ref Scores);
            serializer.SerializeValue(ref Replay);
            serializer.SerializeValue(ref Map);
            serializer.SerializeValue(ref Luck);
            serializer.SerializeValue(ref MapClock);
            serializer.SerializeValue(ref Keys);
        }
    }

    /// <summary>Gas und Lenkung, platzsparend von -100 bis 100, und die Nitrotaste.</summary>
    public struct DriveInput : INetworkSerializable
    {
        sbyte throttle;
        sbyte steer;
        bool boost;

        public DriveInput(float throttle, float steer, bool boost = false)
        {
            this.boost = boost;
            this.throttle = (sbyte)Mathf.RoundToInt(Mathf.Clamp(throttle, -1f, 1f) * 100f);
            this.steer = (sbyte)Mathf.RoundToInt(Mathf.Clamp(steer, -1f, 1f) * 100f);
        }

        public float Throttle => throttle / 100f;
        public float Steer => steer / 100f;
        public bool Boost => boost;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref throttle);
            serializer.SerializeValue(ref steer);
            serializer.SerializeValue(ref boost);
        }
    }

    /// <summary>Lage und Tempo einer Kugel auf dem Spielfeld, in Zentimetern.</summary>
    public struct BallState : INetworkSerializable
    {
        short x, y, z, speedX, speedY, speedZ;
        public bool IsThere;

        public BallState(bool isThere, Vector3 position, Vector3 velocity)
        {
            IsThere = isThere;
            (x, y, z) = (Pack(position.x), Pack(position.y), Pack(position.z));
            (speedX, speedY, speedZ) = (Pack(velocity.x), Pack(velocity.y), Pack(velocity.z));
        }

        static short Pack(float meters) => (short)Mathf.Clamp(Mathf.RoundToInt(meters * 100f), short.MinValue, short.MaxValue);

        /// <summary>Wie die Kugel gedreht ist, sieht man kaum. Darum wird es nicht verschickt.</summary>
        public Motion Motion => new Motion(new Vector3(x, y, z) / 100f, Quaternion.identity, new Vector3(speedX, speedY, speedZ) / 100f, Vector3.zero);

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref IsThere);
            if (!IsThere) return;
            serializer.SerializeValue(ref x);
            serializer.SerializeValue(ref y);
            serializer.SerializeValue(ref z);
            serializer.SerializeValue(ref speedX);
            serializer.SerializeValue(ref speedY);
            serializer.SerializeValue(ref speedZ);
        }
    }

    public struct CarState : INetworkSerializable
    {
        Vector3 position;
        Quaternion rotation;
        Vector3 velocity;
        Vector3 spin;
        public float StunLeft;
        public float ShieldLeft;
        public float Nitro;
        public DriveInput Input;

        public Motion Motion
        {
            get => new Motion(position, rotation, velocity, spin);
            set
            {
                position = value.Position;
                rotation = value.Rotation;
                velocity = value.Velocity;
                spin = value.Spin;
            }
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref position);
            serializer.SerializeValue(ref rotation);
            serializer.SerializeValue(ref velocity);
            serializer.SerializeValue(ref spin);
            serializer.SerializeValue(ref StunLeft);
            serializer.SerializeValue(ref ShieldLeft);
            serializer.SerializeValue(ref Nitro);
            serializer.SerializeValue(ref Input);
        }
    }
}
