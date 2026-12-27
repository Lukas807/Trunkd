using UnityEngine;

namespace Trunkd
{
    /// <summary>Modelleisenbahn: Der Zug fährt immer im Kreis und schiebt alles weg. Kurz bevor er aus dem Tunnel kommt, pfeift er.</summary>
    public sealed class TrainLine : MapMachine
    {
        const int Pieces = 256;

        [Tooltip("Lok zuerst, dann die Wagen.")]
        [SerializeField] Rigidbody[] train;
        [Tooltip("So weit fährt jeder Teil hinter der Lok, in Metern.")]
        [SerializeField] float[] behind;
        [SerializeField] Transform[] gates;
        [Tooltip("Winkel jeder Schranke, wenn sie offen steht.")]
        [SerializeField] float[] openAngles;
        [SerializeField] Vector3 middle;
        [Tooltip("Halbe Länge und halbe Breite der ovalen Strecke.")]
        [SerializeField] Vector2 radii;
        [Tooltip("Stelle der Lok beim Start und des Tunnelausgangs, in Grad gegen den Uhrzeigersinn ab rechts.")]
        [SerializeField] float startAngle = -62f;
        [SerializeField] float tunnelExit = 194f;
        [SerializeField] float gatesOpenAgain = 60f;
        [SerializeField] float speed = 8f;
        [SerializeField] float fastSpeed = 14f;
        [Tooltip("So viele Sekunden vor dem Tunnelausgang pfeift der Zug.")]
        [SerializeField] float warning = 1f;

        /// <summary>Strecke vom Punkt ganz rechts bis zu jedem Stück, damit der Zug überall gleich schnell fährt.</summary>
        float[] lengths;
        float gatesClosed;

        float Lap => lengths[Pieces];

        void Awake() => Measure();

        void Measure()
        {
            lengths = new float[Pieces + 1];
            for (int i = 1; i <= Pieces; i++)
                lengths[i] = lengths[i - 1] + Vector3.Distance(PointAt(Mathf.PI * 2f * (i - 1) / Pieces), PointAt(Mathf.PI * 2f * i / Pieces));
        }

        Vector3 PointAt(float angle) => middle + new Vector3(Mathf.Cos(angle) * radii.x, 0f, Mathf.Sin(angle) * radii.y);

        /// <summary>Kleinster waagerechter Abstand zum Gleis.</summary>
        public float DistanceToTrack(Vector3 position)
        {
            float least = float.PositiveInfinity;
            for (int i = 0; i < Pieces; i++)
            {
                Vector3 offset = PointAt(Mathf.PI * 2f * i / Pieces) - position;
                least = Mathf.Min(least, new Vector2(offset.x, offset.z).magnitude);
            }
            return least;
        }

        /// <summary>Winkel auf dem Oval nach so vielen Metern.</summary>
        float AngleAt(float distance)
        {
            distance = Mathf.Repeat(distance, Lap);
            int next = System.Array.BinarySearch(lengths, distance);
            if (next < 0) next = ~next;
            next = Mathf.Clamp(next, 1, Pieces);
            return Mathf.PI * 2f * (next - 1 + Mathf.InverseLerp(lengths[next - 1], lengths[next], distance)) / Pieces;
        }

        float DistanceAt(float degrees)
        {
            float place = Mathf.Repeat(degrees / 360f, 1f) * Pieces;
            int piece = Mathf.Min((int)place, Pieces - 1);
            return Mathf.Lerp(lengths[piece], lengths[piece + 1], place - piece);
        }

        protected override void Move(bool jump)
        {
            if (lengths == null) Measure();
            float head = DistanceAt(startAngle) + Travelled(speed, fastSpeed);
            for (int i = 0; i < train.Length; i++)
            {
                float angle = AngleAt(head - behind[i]);
                var along = new Vector3(-Mathf.Sin(angle) * radii.x, 0f, Mathf.Cos(angle) * radii.y);
                Put(train[i], PointAt(angle), Quaternion.LookRotation(along), jump);
            }

            // Ab hier zählt, wie weit die Lok seit dem Pfiff gekommen ist.
            float sinceWhistle = Mathf.Repeat(head - DistanceAt(tunnelExit) + warning * Mathf.Lerp(speed, fastSpeed, Rush), Lap);
            bool closed = sinceWhistle < Mathf.Repeat(DistanceAt(gatesOpenAgain) - DistanceAt(tunnelExit), Lap) + behind[behind.Length - 1];
            if (closed && !wasClosed && IsRunning) Sound(Sfx.Toot, 0.9f);
            wasClosed = closed;
            gatesClosed = jump ? (closed ? 1f : 0f) : Mathf.MoveTowards(gatesClosed, closed ? 1f : 0f, Time.fixedDeltaTime * 2f);
            for (int i = 0; i < gates.Length; i++)
                gates[i].localRotation = Quaternion.Euler(Mathf.LerpAngle(openAngles[i], 0f, Mathf.SmoothStep(0f, 1f, gatesClosed)), 0f, 0f);
        }

        bool wasClosed;
    }
}
