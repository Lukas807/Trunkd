using UnityEngine;

namespace Trunkd
{
    /// <summary>
    /// Sammelt beim Gastgeber die Eingaben des Gasts und gibt pro Physikschritt genau eine heraus.
    /// Fehlt Nachschub, gilt die letzte weiter. Staut es sich, wird aufgeholt.
    /// </summary>
    public sealed class InputBuffer
    {
        const int Length = 64;
        const int MaxWaiting = 14;
        const int WaitingAfterCatchUp = 4;
        /// <summary>So viele Schritte lang wird beobachtet, ob der Vorrat größer ist als nötig.</summary>
        const int WatchSteps = 50;
        const int Reserve = 2;

        readonly DriveInput[] inputs = new DriveInput[Length];
        int newest = -1;
        int watched;
        int leastWaiting = int.MaxValue;

        /// <summary>Nummer der zuletzt gefahrenen Eingabe oder -1.</summary>
        public int LastUsed { get; private set; } = -1;

        /// <param name="lastStep">Nummer der letzten Eingabe in <paramref name="batch"/>, davor liegen die älteren.</param>
        public void Add(int lastStep, DriveInput[] batch)
        {
            if (lastStep <= newest || batch.Length == 0 || batch.Length > Length) return;
            for (int step = Mathf.Max(newest + 1, lastStep - Length + 1, 0); step <= lastStep; step++)
                inputs[step % Length] = batch[Mathf.Max(0, batch.Length - 1 - (lastStep - step))];
            newest = lastStep;
        }

        public DriveInput Next()
        {
            if (newest < 0) return default;
            if (newest - LastUsed > MaxWaiting) LastUsed = newest - WaitingAfterCatchUp;
            else if (HasTooMuchReserve()) LastUsed++;
            if (LastUsed < newest) LastUsed++;
            return inputs[LastUsed % Length];
        }

        /// <summary>Lag nie weniger als die Reserve bereit, kostet der Vorrat nur Reaktionszeit.</summary>
        bool HasTooMuchReserve()
        {
            leastWaiting = Mathf.Min(leastWaiting, newest - LastUsed);
            if (++watched < WatchSteps) return false;
            bool tooMuch = leastWaiting > Reserve;
            watched = 0;
            leastWaiting = int.MaxValue;
            return tooMuch;
        }
    }
}
