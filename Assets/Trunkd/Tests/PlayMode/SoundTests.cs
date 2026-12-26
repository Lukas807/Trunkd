using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Trunkd.Tests
{
    /// <summary>Prüft, ob zu jedem Ereignis das richtige Geräusch in der richtigen Tonhöhe läuft. Ob es gut klingt, hört nur ein Mensch.</summary>
    public sealed class SoundTests
    {
        RoundManager match;
        GameSounds sounds;
        CarController[] cars;

        IEnumerator Load(int players)
        {
            yield return SceneManager.LoadSceneAsync("Game");
            match = Object.FindAnyObjectByType<RoundManager>();
            sounds = Object.FindAnyObjectByType<GameSounds>();
            cars = Object.FindAnyObjectByType<OnlineSession>().Cars;
            Object.FindAnyObjectByType<PlayerInputHub>().enabled = false;
            yield return null;
            yield return null;
            match.SetLocalPlayers(players);
        }

        [TearDown]
        public void RestoreTime() => Time.timeScale = 1f;

        static AudioSource Playing(Component owner, string clip) =>
            owner.GetComponents<AudioSource>().FirstOrDefault(source => source.isPlaying && source.clip != null && source.clip.name.StartsWith(clip));

        static IEnumerator WaitFor(System.Func<bool> done, float seconds)
        {
            for (float t = 0f; !done() && t < seconds; t += Time.unscaledDeltaTime) yield return null;
        }

        [UnityTest]
        public IEnumerator EverySound_HasARecording_AndTakesDoNotRepeat()
        {
            yield return Load(2);
            Assert.IsNotNull(Playing(sounds, "Logo"), "Das Menü begrüßt mit dem Logo-Klang.");
            foreach (Sfx sound in System.Enum.GetValues(typeof(Sfx)))
            {
                sounds.StopAll();
                sounds.Play(sound);
                Assert.IsNotNull(Playing(sounds, sound.ToString()), sound.ToString());
            }

            string before = "";
            var heard = new HashSet<string>();
            for (int i = 0; i < 20; i++)
            {
                sounds.StopAll();
                sounds.Play(Sfx.Thud);
                string now = Playing(sounds, "Thud").clip.name;
                Assert.AreNotEqual(before, now);
                heard.Add(before = now);
            }
            Assert.AreEqual(3, heard.Count);
        }

        [UnityTest]
        public IEnumerator SoundsKeepTheirPitch_WhenOthersStart()
        {
            yield return Load(2);
            sounds.StopAll();
            sounds.Play(Sfx.Victory);
            for (int i = 0; i < 8; i++) sounds.Play(Sfx.Select, 1f, 1.5f);
            Assert.AreEqual(1f, Playing(sounds, "Victory").pitch);
        }

        [UnityTest]
        public IEnumerator Countdown_ClimbsToTheHorn()
        {
            yield return Load(2);
            match.StartMatch();
            var tones = new List<int>();
            int last = 0;
            for (float t = 0f; match.Phase != RoundPhase.Playing && t < 20f; t += Time.unscaledDeltaTime)
            {
                yield return null;
                if (match.CountdownNumber == last || match.CountdownNumber <= 0) continue;
                last = match.CountdownNumber;
                yield return null; // GameSounds kann im selben Bild erst danach dran sein.
                float highest = sounds.GetComponents<AudioSource>().Where(source => source.isPlaying && source.clip.name == "Beep").Max(source => source.pitch);
                tones.Add(Mathf.RoundToInt(12f * Mathf.Log(highest, 2f)));
            }
            CollectionAssert.AreEqual(new[] { 0, 2, 4 }, tones);
            yield return WaitFor(() => Playing(sounds, "Go") != null, 0.5f);
            Assert.IsNotNull(Playing(sounds, "Go"));
        }

        [UnityTest]
        public IEnumerator EveryCharacter_HasItsOwnVoice_AndTheHitPlaysDonkHonk()
        {
            yield return Load(4);
            match.StartMatch();
            Time.timeScale = 10f;
            yield return WaitFor(() => match.Phase == RoundPhase.Playing, 20f);
            Time.timeScale = 1f;
            for (int player = 0; player < 4; player++)
            {
                cars[player].GetComponent<CarSounds>().Ouch();
                Assert.IsNotNull(Playing(cars[player], "Ouch" + player));
                cars[player].GetComponent<CarSounds>().Laugh();
                Assert.IsNotNull(Playing(cars[player], "Laugh" + player));
            }

            match.ReportHit(3, 0);
            yield return WaitFor(() => match.Alive.Count == 3, 2f);
            Assert.IsNotNull(Playing(cars[0], "Ouch0"), "Wer rausfliegt, erschrickt.");
            match.ReportHit(3, 1);
            yield return WaitFor(() => match.Alive.Count == 2, 2f);
            sounds.StopAll();

            match.ReportHit(3, 2);
            yield return WaitFor(() => match.Phase == RoundPhase.HitMoment, 2f);
            Assert.IsNotNull(Playing(sounds, "Crash"), "DONK beim Knall");
            Assert.IsNotNull(Playing(cars[2], "Ouch2"));
            Assert.IsNull(Playing(sounds, "Fly"));
            yield return WaitFor(() => Playing(sounds, "Fly") != null, 3f);
            Assert.IsNotNull(Playing(sounds, "Fly"), "HÖNK beim Abflug");
            yield return WaitFor(() => Playing(cars[3], "Laugh3") != null, 2f);
            Assert.IsNotNull(Playing(cars[3], "Laugh3"), "Der Sieger lacht.");
            yield return WaitFor(() => match.Phase == RoundPhase.RoundOver, 4f);
            yield return null;
            Assert.IsNotNull(Playing(sounds, "Point"));
        }
    }
}
