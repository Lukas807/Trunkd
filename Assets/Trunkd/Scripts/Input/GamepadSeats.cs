using System;

namespace Trunkd
{
    /// <summary>
    /// Merkt sich, welches Gamepad zu welchem Spieler gehört. Wer eins hat, behält es, bis es getrennt wird.
    /// Zuerst sind Spieler 3 und 4 dran, weil sie keine Tasten haben, dann Spieler 2.
    /// Spieler 1 kommt zuletzt, damit er möglichst allein an der Tastatur sitzt.
    /// </summary>
    public sealed class GamepadSeats
    {
        public const int None = -1;

        readonly int[] deviceOfPlayer = new int[PlayerSet.Max];
        readonly int[] joinOrder;

        /// <param name="players">So viele spielen mit, 2 bis 4.</param>
        public GamepadSeats(int players)
        {
            joinOrder = players switch { 2 => new[] { 1, 0 }, 3 => new[] { 2, 1, 0 }, _ => new[] { 2, 3, 1, 0 } };
            Array.Fill(deviceOfPlayer, None);
        }

        public int Players => joinOrder.Length;
        public int DeviceOf(int player) => deviceOfPlayer[player];

        /// <returns>true, wenn sich eine Zuordnung geändert hat.</returns>
        public bool Connect(int deviceId)
        {
            if (Array.IndexOf(deviceOfPlayer, deviceId) >= 0) return false;
            foreach (int player in joinOrder)
            {
                if (deviceOfPlayer[player] != None) continue;
                deviceOfPlayer[player] = deviceId;
                return true;
            }
            return false;
        }

        /// <returns>true, wenn sich eine Zuordnung geändert hat.</returns>
        public bool Disconnect(int deviceId)
        {
            int player = Array.IndexOf(deviceOfPlayer, deviceId);
            if (player < 0) return false;
            deviceOfPlayer[player] = None;
            return true;
        }
    }
}
