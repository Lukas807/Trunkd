using UnityEngine;

namespace Trunkd
{
    /// <summary>
    /// Hält das Spiel bei einem satten Rempler für einen Wimpernschlag an. Online nie, dort muss die Uhr bei beiden gleich laufen.
    /// Pause und Treffer-Szene beenden den Stopp zuerst, damit sie nicht das angehaltene Tempo für das normale halten.
    /// </summary>
    public sealed class HitStop : MonoBehaviour
    {
        const float Slowness = 0.04f;

        [SerializeField] RoundManager match;

        float normal;
        float stopped;
        float endsAt;
        bool isRunning;

        public void Begin(float seconds)
        {
            if (isRunning || match.IsOnline || match.IsPaused || match.Phase != RoundPhase.Playing) return;
            isRunning = true;
            normal = Time.timeScale;
            stopped = Time.timeScale = normal * Slowness;
            endsAt = Time.unscaledTime + seconds;
        }

        public void End()
        {
            if (!isRunning) return;
            isRunning = false;
            // Hat inzwischen jemand anders das Tempo gesetzt, gilt das.
            if (Mathf.Approximately(Time.timeScale, stopped)) Time.timeScale = normal;
        }

        void Update()
        {
            if (isRunning && Time.unscaledTime >= endsAt) End();
        }

        void OnDisable() => End();
    }
}
