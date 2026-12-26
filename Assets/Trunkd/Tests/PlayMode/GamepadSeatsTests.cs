using NUnit.Framework;

namespace Trunkd.Tests
{
    public sealed class GamepadSeatsTests
    {
        [Test]
        public void FirstPadGoesToPlayerTwo_SecondToPlayerOne()
        {
            var seats = new GamepadSeats(2);
            seats.Connect(10);
            seats.Connect(20);
            Assert.AreEqual(10, seats.DeviceOf(1));
            Assert.AreEqual(20, seats.DeviceOf(0));
        }

        [Test]
        public void ReconnectingOnePad_KeepsTheOtherPlayersPad()
        {
            var seats = new GamepadSeats(2);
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
            var seats = new GamepadSeats(2);
            seats.Connect(10);
            Assert.IsFalse(seats.Connect(10));
            seats.Connect(20);
            Assert.IsFalse(seats.Connect(30));
        }

        [Test]
        public void WithMorePlayers_TheOnesWithoutKeysComeFirst()
        {
            var three = new GamepadSeats(3);
            foreach (int pad in new[] { 10, 20, 30 }) three.Connect(pad);
            Assert.AreEqual(10, three.DeviceOf(2));
            Assert.AreEqual(20, three.DeviceOf(1));
            Assert.AreEqual(30, three.DeviceOf(0));

            var four = new GamepadSeats(4);
            foreach (int pad in new[] { 10, 20, 30, 40 }) Assert.IsTrue(four.Connect(pad));
            Assert.AreEqual(10, four.DeviceOf(2));
            Assert.AreEqual(20, four.DeviceOf(3));
            Assert.AreEqual(30, four.DeviceOf(1));
            Assert.AreEqual(40, four.DeviceOf(0));
        }
    }
}
