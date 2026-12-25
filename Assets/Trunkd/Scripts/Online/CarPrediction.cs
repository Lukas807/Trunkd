namespace Trunkd
{
    /// <summary>
    /// Der Gast fährt sofort los, ohne auf den Gastgeber zu warten. Diese Klasse merkt sich, wo ein Auto dabei war.
    /// Kommt später die Wahrheit vom Gastgeber, wird nur der Unterschied von damals ausgeglichen, sanft über mehrere Schritte.
    /// </summary>
    public sealed class CarPrediction
    {
        const int Length = 256;
        // Die Lage wird sanft geschoben, damit man es nicht sieht. Tempo und Drehung dürfen schneller stimmen.
        const float PlaceShare = 0.1f;
        const float SpeedShare = 0.25f;
        /// <summary>Ab so vielen Metern Abweichung springt das Auto sofort an die richtige Stelle.</summary>
        const float JumpDistance = 3f;

        readonly Motion[] past = new Motion[Length];
        int newest;
        int count;

        public void Clear() => count = 0;

        /// <param name="step">Fortlaufende Nummer des Physikschritts, jedes Mal eins mehr.</param>
        public void Record(int step, Motion motion)
        {
            past[step % Length] = motion;
            newest = step;
            if (count < Length) count++;
        }

        /// <summary>Vergleicht die Wahrheit mit der eigenen Vergangenheit und nennt die nötige Korrektur für jetzt.</summary>
        public bool TryCorrect(int step, Motion truth, out Motion correction)
        {
            correction = default;
            if (step > newest || step <= newest - count) return false;

            Motion error = truth - past[step % Length];
            correction = error.Position.magnitude > JumpDistance ? error : error.Scaled(PlaceShare, SpeedShare);
            // Auch die Vergangenheit verschieben, sonst würde derselbe Fehler mehrfach ausgeglichen.
            for (int i = step; i <= newest; i++) past[i % Length] += correction;
            return true;
        }
    }
}
