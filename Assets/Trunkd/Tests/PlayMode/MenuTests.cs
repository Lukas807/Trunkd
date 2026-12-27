using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Trunkd.Tests
{
    /// <summary>Bedient Startmenü und Pause mit simulierter Tastatur und simuliertem Gamepad.</summary>
    public sealed class MenuTests : InputTestFixture
    {
        Keyboard keyboard;
        Gamepad pad;
        RoundManager match;
        GameMenu menu;
        float volume;
        int savedVolume;

        IEnumerator Load()
        {
            volume = AudioListener.volume;
            savedVolume = PlayerPrefs.GetInt("Volume", -1);
            keyboard = InputSystem.AddDevice<Keyboard>();
            pad = InputSystem.AddDevice<Gamepad>();
            yield return SceneManager.LoadSceneAsync("Game");
            match = Object.FindAnyObjectByType<RoundManager>();
            menu = Object.FindAnyObjectByType<GameMenu>();
            yield return null;
            yield return null;
        }

        public override void TearDown()
        {
            Time.timeScale = 1f;
            AudioListener.volume = volume;
            if (savedVolume < 0) PlayerPrefs.DeleteKey("Volume");
            else PlayerPrefs.SetInt("Volume", savedVolume);
            base.TearDown();
        }

        IEnumerator Tap(Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }

        IEnumerator Tap(GamepadButton button)
        {
            InputSystem.QueueStateEvent(pad, new GamepadState(button));
            yield return null;
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return null;
        }

        bool MenuVisible => !menu.Root.ClassListContains("hidden");
        string Row(int i) => menu.Root.Query<Label>(className: "menu__row").ToList()[i].text;

        [UnityTest]
        public IEnumerator PlayerPage_NothingCoversTheRows()
        {
            yield return Load();
            // Wie auf einem Bildschirm im Format 16:9, egal wie groß das Testfenster ist.
            menu.Root.style.width = 1920;
            menu.Root.style.height = 1080;
            yield return Tap(Key.Enter);
            for (int row = 0; row < 4; row++)
            {
                yield return new WaitForSecondsRealtime(0.25f);
                Rect help = menu.Root.Q("help").worldBound;
                var rows = menu.Root.Query<Label>(className: "menu__row").Where(label => !label.ClassListContains("hidden")).ToList();
                Assert.AreEqual(4, rows.Count);
                Debug.Log($"[Messung] Spielerzahl, Zeile {row}: {help.yMin - rows[3].worldBound.yMax:F0} Punkte Luft über den Karten, Bild {menu.Root.worldBound.size}, Karten {help.size}");
                Assert.Greater(help.yMin, rows[3].worldBound.yMax + 8f, "Die Karten liegen über \"Zurück\".");
                Assert.Greater(menu.Root.Q("status").worldBound.yMin, menu.Root.Q("slogan").worldBound.yMax);
                yield return Tap(Key.DownArrow);
            }
        }

        [UnityTest]
        public IEnumerator Game_WaitsInTheMenu_UntilSomeoneStarts([Values(false, true)] bool withGamepad)
        {
            yield return Load();
            Assert.AreEqual(RoundPhase.Menu, match.Phase);
            Assert.IsTrue(MenuVisible);
            Assert.AreEqual("AN EINEM PC SPIELEN", Row(0));
            var hud = Object.FindAnyObjectByType<MatchHud>();
            Assert.IsTrue(hud.Root.ClassListContains("hidden"), "Punktestand gehört nicht ins Startmenü.");
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(RoundPhase.Menu, match.Phase);

            // Erst kommen Spielerzahl und Spielfeld, dann geht es los.
            for (int i = 0; i < 3; i++)
            {
                Assert.AreEqual(RoundPhase.Menu, match.Phase);
                if (withGamepad) yield return Tap(GamepadButton.South);
                else yield return Tap(Key.Enter);
            }
            Assert.AreEqual(RoundPhase.Countdown, match.Phase);
            Assert.IsFalse(MenuVisible);
            Assert.IsFalse(hud.Root.ClassListContains("hidden"));
        }

        [UnityTest]
        public IEnumerator PlayersPage_ShowsWhoNeedsAGamepad_AndStartsWithThatManyCars()
        {
            yield return Load();
            var hub = Object.FindAnyObjectByType<PlayerInputHub>();
            string Status() => menu.Root.Q<Label>("status").text;
            int Cards() => menu.Root.Query(className: "card").ToList().FindAll(card => !card.ClassListContains("hidden")).Count;
            yield return Tap(Key.Enter);
            Assert.AreEqual("ZU ZWEIT", Row(0));
            Assert.AreEqual(2, Cards());
            yield return Tap(Key.DownArrow);
            Assert.AreEqual(3, Cards());
            StringAssert.Contains("bereit", Status(), "Ein Gamepad reicht zu dritt.");
            yield return Tap(Key.DownArrow);
            Assert.AreEqual(4, Cards());
            StringAssert.Contains("zwei Gamepads", Status());
            yield return Tap(Key.Enter);
            yield return Tap(Key.Enter);
            Assert.AreEqual(RoundPhase.Countdown, match.Phase);
            Assert.AreEqual(4, match.Players.Count);

            // Das einzige Gamepad gehört dem Frosch, Boller und Frieda bleiben an der Tastatur.
            InputSystem.QueueStateEvent(pad, new GamepadState { rightTrigger = 1f });
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
            yield return null;
            Time.timeScale = 10f;
            while (match.Phase != RoundPhase.Playing) yield return null;
            Time.timeScale = 1f;
            CarController[] cars = Object.FindAnyObjectByType<OnlineSession>().Cars;
            yield return new WaitForSeconds(0.4f);
            Assert.Greater(cars[0].ForwardSpeed, 3f);
            Assert.Less(Mathf.Abs(cars[1].ForwardSpeed), 1f);
            Assert.Greater(cars[2].ForwardSpeed, 3f);
            Assert.Less(Mathf.Abs(cars[3].ForwardSpeed), 1f);
        }

        [UnityTest]
        public IEnumerator VolumeRow_StepsThroughLevels()
        {
            yield return Load();
            yield return Tap(Key.DownArrow);
            yield return Tap(Key.DownArrow);
            for (int i = 0; i < 5 && Row(2) != "TON: AUS"; i++) yield return Tap(Key.Space);
            Assert.AreEqual("TON: AUS", Row(2));
            Assert.AreEqual(0f, AudioListener.volume);
            yield return Tap(Key.Space);
            Assert.AreEqual("TON: LEISE", Row(2));
            Assert.Greater(AudioListener.volume, 0f);
            Assert.AreEqual(RoundPhase.Menu, match.Phase);
        }

        [UnityTest]
        public IEnumerator Pause_StopsTime_AndLeadsBackToTheGameOrTheMenu([Values(false, true)] bool withGamepad)
        {
            yield return Load();
            for (int i = 0; i < 3; i++) yield return Tap(Key.Enter);
            Assert.AreEqual(RoundPhase.Countdown, match.Phase);
            IEnumerator PauseKey() => withGamepad ? Tap(GamepadButton.Start) : Tap(Key.Escape);

            yield return PauseKey();
            Assert.IsTrue(match.IsPaused && MenuVisible);
            Assert.AreEqual(0f, Time.timeScale);
            Assert.AreEqual("WEITER", Row(0));
            yield return PauseKey();
            Assert.IsFalse(match.IsPaused || MenuVisible);
            Assert.AreEqual(1f, Time.timeScale);

            yield return PauseKey();
            yield return Tap(Key.W); // eine Zeile hoch springt ans Ende
            yield return Tap(Key.Enter);
            Assert.AreEqual(RoundPhase.Menu, match.Phase);
            Assert.IsTrue(MenuVisible);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.AreEqual("AN EINEM PC SPIELEN", Row(0));
        }

        [UnityTest]
        public IEnumerator SkippingTheHitMoment_WithStart_DoesNotPause()
        {
            yield return Load();
            match.StartMatch();
            Time.timeScale = 10f;
            while (match.Phase != RoundPhase.Playing) yield return null;
            Time.timeScale = 1f;
            match.ReportHit(0, 1);
            while (match.Phase == RoundPhase.Playing) yield return null;
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Tap(GamepadButton.Start);
            Assert.AreEqual(RoundPhase.RoundOver, match.Phase);
            Assert.IsFalse(match.IsPaused);
        }

        [UnityTest]
        public IEnumerator ResumingAfterTheMatch_DoesNotStartARematch()
        {
            yield return Load();
            match.StartMatch();
            Time.timeScale = 10f;
            for (int round = 0; round < match.Rules.roundsToWin; round++)
            {
                while (match.Phase != RoundPhase.Playing) yield return null;
                match.ReportHit(0, 1);
                while (match.Phase is RoundPhase.Playing or RoundPhase.HitMoment) yield return null;
            }
            Assert.AreEqual(RoundPhase.MatchOver, match.Phase);
            yield return new WaitForSeconds(2f);
            yield return Tap(Key.Escape);
            Assert.IsTrue(match.IsPaused);
            yield return Tap(Key.Enter);
            Assert.IsFalse(match.IsPaused);
            Assert.AreEqual(RoundPhase.MatchOver, match.Phase, "Enter im Menü darf nicht auch die Revanche starten.");
            yield return Tap(GamepadButton.Start);
            Assert.AreEqual(RoundPhase.Countdown, match.Phase, "Start am Gamepad startet die Revanche.");
            Assert.IsFalse(match.IsPaused);
        }

        [UnityTest]
        public IEnumerator OnlinePages_LeadToTheCodeField_AndBack()
        {
            yield return Load();
            yield return Tap(Key.DownArrow);
            yield return Tap(Key.Enter);
            Assert.AreEqual("SPIEL ERSTELLEN", Row(0));
            Assert.AreEqual("MIT CODE BEITRETEN", Row(1));
            yield return Tap(Key.DownArrow);
            yield return Tap(Key.Enter);
            var field = menu.Root.Q<TextField>("code-field");
            Assert.IsFalse(field.ClassListContains("hidden"));
            field.value = "ab 3-x";
            Assert.AreEqual("AB3X", field.value, "Codes sind groß geschrieben und ohne Leerzeichen.");
            yield return Tap(Key.S);
            Assert.IsTrue(menu.Root.Query<Label>(className: "menu__row").ToList()[0].ClassListContains("menu__row--selected"),
                "S ist im Textfeld ein Buchstabe und darf nicht das Menü bewegen.");
            yield return Tap(Key.Escape);
            Assert.AreEqual("SPIEL ERSTELLEN", Row(0));
            Assert.IsTrue(field.ClassListContains("hidden"));
            Assert.AreEqual(RoundPhase.Menu, match.Phase);
        }

        [UnityTest]
        public IEnumerator OnlinePause_KeepsTheGameRunning_AndReleasesTheCar()
        {
            yield return Load();
            match.StartOnlineMatch(MatchRole.Host, 0, PlayerSet.FirstOnes(2));
            var hub = Object.FindAnyObjectByType<PlayerInputHub>();
            Time.timeScale = 10f;
            while (match.Phase != RoundPhase.Playing) yield return null;
            Time.timeScale = 1f;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.UpArrow));
            yield return null;
            Assert.AreEqual(1f, hub.ReadAnyone().Throttle, "Online steuern auch die Pfeiltasten das eigene Auto.");

            yield return Tap(Key.Escape);
            Assert.IsTrue(match.IsPaused && MenuVisible);
            Assert.AreEqual(1f, Time.timeScale, "Der andere spielt weiter.");
            Assert.AreEqual("SPIEL VERLASSEN", Row(2));
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.UpArrow));
            yield return null;
            Assert.AreEqual(0f, hub.ReadAnyone().Throttle);
            float before = match.RoundTime;
            yield return new WaitForSeconds(0.2f);
            Assert.Greater(match.RoundTime, before);

            match.EndOnlineMatch();
            Assert.AreEqual(RoundPhase.Menu, match.Phase);
            Assert.IsFalse(match.IsPaused || match.IsOnline);
        }
    }
}
