using NUnit.Framework;

namespace Trunkd.Tests
{
    public sealed class GamepadSeatsTests
    {
        [Test]
        public void FirstPadGoesToPlayerTwo_SecondToPlayerOne()
        {
            var seats = new GamepadSeats();
            seats.Connect(10);
            seats.Connect(20);
            Assert.AreEqual(10, seats.DeviceOf(1));
            Assert.AreEqual(20, seats.DeviceOf(0));
        }

        [Test]
        public void ReconnectingOnePad_KeepsTheOtherPlayersPad()
        {
            var seats = new GamepadSeats();
            seats.Connect(10);
            seats.Connect(20);
            seats.Disconnect(10);
            Assert.AreEqual(GamepadSeats.None, seats.DeviceOf(1));
            Assert.AreEqual(20, seats.DeviceOf(0));
            seats.Connect(11);
            Assert.AreEqual(11, seats.DeviceOf(1));
            Assert.AreEqual(20, seats.DeviceOf(0));
        }

        [Test]
        public void ThirdPadAndDuplicatesAreIgnored()
        {
            var seats = new GamepadSeats();
            seats.Connect(10);
            Assert.IsFalse(seats.Connect(10));
            seats.Connect(20);
            Assert.IsFalse(seats.Connect(30));
        }
    }
}
