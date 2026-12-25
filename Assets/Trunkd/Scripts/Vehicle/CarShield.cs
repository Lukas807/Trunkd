using UnityEngine;

namespace Trunkd
{
    /// <summary>Kurzer Schutz nach dem Wiedererscheinen. Solange er wirkt, blinkt das Auto.</summary>
    public sealed class CarShield : MonoBehaviour
    {
        const float BlinksPerSecond = 7f;

        [SerializeField] GameObject visual;

        float timeLeft;

        public bool IsProtected => timeLeft > 0f;
        public float TimeLeft => timeLeft;

        public void Protect(float seconds) => SetTime(seconds);
        public void Clear() => SetTime(0f);

        /// <summary>Übernimmt die Schutzzeit vom Gastgeber, wenn sie spürbar abweicht.</summary>
        public void Match(float seconds)
        {
            if (Mathf.Abs(timeLeft - Mathf.Max(0f, seconds)) > 0.1f) SetTime(seconds);
        }

        void Update()
        {
            if (IsProtected) SetTime(timeLeft - Time.deltaTime);
        }

        void SetTime(float seconds)
        {
            timeLeft = Mathf.Max(0f, seconds);
            visual.SetActive(!IsProtected || Mathf.Repeat(timeLeft * BlinksPerSecond, 1f) < 0.6f);
        }
    }
}
