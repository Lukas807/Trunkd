using System;
using UnityEngine;

namespace Trunkd
{
    /// <summary>
    /// Bewegliche Teile eines Spielfelds. Ihre Stellung hängt nur von der Uhr der Runde ab, nie von Zufall oder Physik.
    /// Deshalb stehen sie online überall gleich, ohne dass jemand ihre Lage verschickt.
    /// </summary>
    public abstract class MapMachine : MonoBehaviour
    {
        [SerializeField] MatchRules rules;

        float lastClock;

        /// <summary>Geräusch und Lautstärke.</summary>
        public event Action<Sfx, float> Sounded;

        /// <summary>Sekunden seit dem Startsignal.</summary>
        protected float Clock { get; private set; }
        protected bool IsRunning { get; private set; }
        /// <summary>0 bis zum Ende der normalen Spielzeit, dann langsam bis 1: Alles wird schneller und schlimmer.</summary>
        protected float Rush => Mathf.Clamp01((Clock - rules.shrinkAfter) / rules.shrinkDuration);

        public void Restart(int luck)
        {
            Clock = lastClock = 0f;
            IsRunning = false;
            Prepare(luck);
            Move(true);
        }

        public void Run(float clock, bool running)
        {
            IsRunning = running;
            lastClock = Clock;
            Clock = clock;
            Move(false);
        }

        /// <summary>Was der Boden an dieser Stelle mit einem Auto macht.</summary>
        public virtual void Affect(ref GroundFeel feel, Vector3 position) { }

        /// <param name="luck">Losnummer der Runde, online bei allen gleich.</param>
        protected virtual void Prepare(int luck) { }

        /// <summary>Bringt alle Teile dahin, wo sie zur jetzigen Zeit hingehören.</summary>
        /// <param name="jump">An: sofort hinsetzen, nichts unterwegs anschieben.</param>
        protected abstract void Move(bool jump);

        protected static void Put(Rigidbody part, Vector3 position, Quaternion rotation, bool jump)
        {
            if (jump)
            {
                part.transform.SetPositionAndRotation(position, rotation);
                part.position = position;
                part.rotation = rotation;
                return;
            }
            part.MovePosition(position);
            part.MoveRotation(rotation);
        }

        /// <summary>Wahr in genau dem Schritt, in dem die Uhr diese Zeit überschreitet.</summary>
        protected bool Passed(float moment) => IsRunning && lastClock < moment && Clock >= moment;

        protected void Sound(Sfx sound, float loudness) => Sounded?.Invoke(sound, loudness);

        /// <summary>Zurückgelegter Weg, wenn das Tempo mit <see cref="Rush"/> von normal auf schnell steigt.</summary>
        protected float Travelled(float normal, float fast)
        {
            float rising = Mathf.Clamp(Clock - rules.shrinkAfter, 0f, rules.shrinkDuration);
            float full = Mathf.Max(0f, Clock - rules.shrinkAfter - rules.shrinkDuration);
            return normal * Clock + (fast - normal) * (rising * rising / (2f * rules.shrinkDuration) + full);
        }

        protected float SpeedNow(float normal, float fast) => IsRunning ? Mathf.Lerp(normal, fast, Rush) : 0f;
    }
}
