using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Trunkd.Tests
{
    /// <summary>Drückt simulierte Tasten und prüft, welches Auto reagiert.</summary>
    public sealed class InputTests : InputTestFixture
    {
        CarController one;
        CarController two;
        Keyboard keyboard;

        IEnumerator StartGame()
        {
            keyboard = InputSystem.AddDevice<Keyboard>();
            yield return SceneManager.LoadSceneAsync("Game");
            one = GameObject.Find("Car Player 1").GetComponent<CarController>();
            two = GameObject.Find("Car Player 2").GetComponent<CarController>();
            Object.FindAnyObjectByType<RoundManager>().enabled = false; // kein Countdown
            yield return new WaitForSeconds(0.3f);
            Object.FindAnyObjectByType<PlayerInputHub>().DrivingEnabled = true;
        }

        /// <summary>Meldet wie eine echte Tastatur den ganzen Tastenzustand. Press() würde benachbarte Tasten löschen.</summary>
        void Hold(params Key[] keys) => InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));

        [UnityTest]
        public IEnumerator BothPlayersOnOneKeyboard_DriveAtTheSameTime()
        {
            yield return StartGame();
            Hold(Key.W, Key.D, Key.UpArrow, Key.LeftArrow);
            yield return new WaitForSeconds(0.25f);
            Assert.Greater(one.ForwardSpeed, 4f);
            Assert.Greater(two.ForwardSpeed, 4f);
            Assert.AreEqual(1f, one.Steer, 0.01f);
            Assert.AreEqual(-1f, two.Steer, 0.01f);
        }

        [UnityTest]
        public IEnumerator Wasd_DrivesOnlyPlayerOne()
        {
            yield return StartGame();
            Hold(Key.W, Key.D);
            yield return new WaitForSeconds(0.25f);
            Assert.Greater(one.ForwardSpeed, 4f);
            Assert.AreEqual(1f, one.Steer, 0.01f);
            Assert.Less(Mathf.Abs(two.ForwardSpeed), 0.2f);
        }

        [UnityTest]
        public IEnumerator Arrows_DriveOnlyPlayerTwo()
        {
            yield return StartGame();
            Hold(Key.UpArrow, Key.LeftArrow);
            yield return new WaitForSeconds(0.25f);
            Assert.Greater(two.ForwardSpeed, 4f);
            Assert.AreEqual(-1f, two.Steer, 0.01f);
            Assert.Less(Mathf.Abs(one.ForwardSpeed), 0.2f);
        }

        [UnityTest]
        public IEnumerator SingleGamepad_DrivesPlayerTwo_EvenWhenPluggedInLate()
        {
            yield return StartGame();
            Gamepad pad = InputSystem.AddDevice<Gamepad>();
            yield return null;
            Set(pad.rightTrigger, 1f);
            Set(pad.leftStick, new Vector2(1f, 0f));
            yield return new WaitForSeconds(0.25f);
            Assert.Greater(two.ForwardSpeed, 4f);
            Assert.Greater(two.Steer, 0.9f);
            Assert.Less(Mathf.Abs(one.ForwardSpeed), 0.2f);
        }

        [UnityTest]
        public IEnumerator TwoGamepads_DriveOneCarEach()
        {
            Gamepad first = InputSystem.AddDevice<Gamepad>();
            Gamepad second = InputSystem.AddDevice<Gamepad>();
            yield return StartGame();
            Set(first.rightTrigger, 1f);
            Press(second.buttonEast);
            yield return new WaitForSeconds(0.25f);
            Assert.Greater(two.ForwardSpeed, 4f);
            Assert.Less(one.ForwardSpeed, -3f);
        }
    }
}
