namespace Trunkd
{
    /// <summary>
    /// Merkt sich, welches Gamepad zu welchem Spieler gehört. Wer eins hat, behält es, bis es getrennt wird.
    /// Das erste Gamepad bekommt Spieler 2, damit Spieler 1 allein an der Tastatur sitzt.
    /// </summary>
    public sealed class GamepadSeats
    {
        public const int None = -1;
        static readonly int[] JoinOrder = { 1, 0 };

        readonly int[] deviceOfPlayer = { None, None };

        public int DeviceOf(int player) => deviceOfPlayer[player];

        /// <returns>true, wenn sich eine Zuordnung geändert hat.</returns>
        public bool Connect(int deviceId)
        {
            foreach (int owned in deviceOfPlayer)
                if (owned == deviceId) return false;

            foreach (int player in JoinOrder)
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
            for (int player = 0; player < deviceOfPlayer.Length; player++)
            {
                if (deviceOfPlayer[player] != deviceId) continue;
                deviceOfPlayer[player] = None;
                return true;
            }
            return false;
        }
    }
}
