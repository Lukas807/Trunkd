using System;

namespace Trunkd
{
    /// <summary>Punktestand eines Matches.</summary>
    public sealed class MatchScore
    {
        readonly int[] rounds = new int[2];
        readonly int roundsToWin;

        public MatchScore(int roundsToWin) => this.roundsToWin = roundsToWin;

        public int RoundsOf(int player) => rounds[player];
        public bool IsDecided => Winner >= 0;
        public int Winner => Array.FindIndex(rounds, won => won >= roundsToWin);

        public void AddRound(int player)
        {
            if (!IsDecided) rounds[player]++;
        }
    }
}
