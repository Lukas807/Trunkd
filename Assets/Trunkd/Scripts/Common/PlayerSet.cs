using System;

namespace Trunkd
{
    /// <summary>Eine Menge von Spielern, ein Bit je Spieler. Spieler zählen ab 0.</summary>
    public readonly struct PlayerSet : IEquatable<PlayerSet>
    {
        public const int Max = 4;

        public readonly byte Bits;

        public PlayerSet(int bits) => Bits = (byte)(bits & (1 << Max) - 1);

        /// <summary>Die ersten <paramref name="count"/> Spieler.</summary>
        public static PlayerSet FirstOnes(int count) => new PlayerSet((1 << count) - 1);

        public bool Contains(int player) => player >= 0 && (Bits & 1 << player) != 0;
        public PlayerSet With(int player) => new PlayerSet(Bits | 1 << player);
        public PlayerSet Without(int player) => new PlayerSet(Bits & ~(1 << player));
        public PlayerSet Without(PlayerSet others) => new PlayerSet(Bits & ~others.Bits);
        public bool IsEmpty => Bits == 0;

        public int Count
        {
            get
            {
                int count = 0;
                for (int player = 0; player < Max; player++) if (Contains(player)) count++;
                return count;
            }
        }

        /// <summary>Kleinste Spielernummer oder -1.</summary>
        public int First
        {
            get
            {
                for (int player = 0; player < Max; player++) if (Contains(player)) return player;
                return -1;
            }
        }

        public bool Equals(PlayerSet other) => Bits == other.Bits;
        public override bool Equals(object other) => other is PlayerSet set && Equals(set);
        public override int GetHashCode() => Bits;
        public override string ToString() => Convert.ToString(Bits, 2).PadLeft(Max, '0');
    }
}
