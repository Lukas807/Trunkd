using System;

namespace Trunkd
{
    /// <summary>Punktestand eines Matches.</summary>
    public sealed class MatchScore
    {
        const int Bits = 4;

        readonly int[] rounds = new int[PlayerSet.Max];
        readonly int roundsToWin;

        public MatchScore(int roundsToWin) => this.roundsToWin = roundsToWin;

        public int RoundsOf(int player) => rounds[player];
        public bool IsDecided => Winner >= 0;
        public int Winner => Array.FindIndex(rounds, won => won >= roundsToWin);

        /// <summary>Jemand steht nur noch eine Runde vor dem Sieg.</summary>
        public bool IsMatchPoint => !IsDecided && Array.Exists(rounds, won => won == roundsToWin - 1);

        /// <summary>Alle Punkte in einer Zahl, so schickt sie der Gastgeber.</summary>
        public ushort Packed
        {
            get => Pack(rounds);
            set
            {
                for (int player = 0; player < rounds.Length; player++) rounds[player] = value >> player * Bits & (1 << Bits) - 1;
            }
        }

        public static ushort Pack(params int[] rounds)
        {
            int packed = 0;
            for (int player = 0; player < rounds.Length; player++) packed |= rounds[player] << player * Bits;
            return (ushort)packed;
        }

        public void AddRound(int player)
        {
            if (!IsDecided) rounds[player]++;
        }

        /// <summary>Ein neuer Mitspieler auf diesem Platz fängt bei null an.</summary>
        public void Clear(int player) => rounds[player] = 0;
    }
}
