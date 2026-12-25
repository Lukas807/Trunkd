using Unity.Netcode;
using UnityEngine;

namespace Trunkd
{
    /// <summary>Spielstand, den der Gastgeber laufend an den Gast schickt. Immer vollständig, damit verlorene Pakete nicht schaden.</summary>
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
        public byte ScoreOne;
        public byte ScoreTwo;
        public bool Replay;
        public byte Map;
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
            serializer.SerializeValue(ref ScoreOne);
            serializer.SerializeValue(ref ScoreTwo);
            serializer.SerializeValue(ref Replay);
            serializer.SerializeValue(ref Map);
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
