using UnityEngine;

namespace Trunkd
{
    /// <summary>
    /// Pizza: In festen Abständen wird das nächste Stück erst gewackelt und dann mit dem Heber vom Brett gezogen.
    /// Es geht reihum, damit der Rest immer zusammenhängt. Ein Stück bleibt liegen.
    /// </summary>
    public sealed class PizzaTable : MapMachine
    {
        [Tooltip("Im Kreis der Reihe nach. Alle haben ihren Drehpunkt in der Pizzamitte.")]
        [SerializeField] Rigidbody[] slices;
        [Tooltip("Richtung der Mitte jedes Stücks, in Grad um die Hochachse.")]
        [SerializeField] float[] headings;
        [SerializeField] Transform server;
        [Tooltip("Richtung, in die der Heber im Modell zeigt.")]
        [SerializeField] float serverHeading;
        [SerializeField] float interval = 12f;
        [SerializeField] float warning = 2f;
        [SerializeField] float pullTime = 2.6f;
        [SerializeField] float pullDistance = 25f;
        [SerializeField] float sinkDepth = 5f;

        int first;
        int direction = 1;

        int SliceAt(int turn) => (first + direction * turn + slices.Length * slices.Length) % slices.Length;
        float PulledAt(int turn) => interval * (turn + 1);

        protected override void Prepare(int luck)
        {
            first = luck / 2 % slices.Length;
            direction = luck % 2 == 0 ? 1 : -1;
            foreach (Rigidbody slice in slices) Show(slice, true);
        }

        protected override void Move(bool jump)
        {
            Put(slices[SliceAt(slices.Length - 1)], Vector3.zero, Quaternion.identity, jump);
            for (int turn = 0; turn < slices.Length - 1; turn++)
            {
                int index = SliceAt(turn);
                float time = Clock - PulledAt(turn);
                Vector3 outward = Outward(index);
                float wobble = time > -warning && time < 0f ? (1f + time / warning) * Mathf.Sin(time * 26f) : 0f;
                Quaternion tilt = Quaternion.AngleAxis(1.5f * wobble, Vector3.Cross(outward, Vector3.up));
                Put(slices[index], outward * Distance(time) + Vector3.down * (sinkDepth * Mathf.SmoothStep(0f, 1f, time / pullTime * 1.4f - 0.4f)), tilt, jump);
                if (time > pullTime && slices[index].detectCollisions) Show(slices[index], false);
                if (Passed(PulledAt(turn) - warning)) Sound(Sfx.Blocks, 0.8f);
                if (Passed(PulledAt(turn))) Sound(Sfx.Graze, 1f);
            }
            MoveServer();
        }

        /// <summary>Der Heber wandert außen herum zum nächsten Stück, schiebt sich darunter und zieht es mit.</summary>
        void MoveServer()
        {
            int turn = Mathf.Clamp(Mathf.FloorToInt((Clock - pullTime) / interval), 0, slices.Length - 2);
            float time = Clock - PulledAt(turn);
            float from = turn == 0 ? serverHeading : headings[SliceAt(turn - 1)], to = headings[SliceAt(turn)];
            float around = Mathf.SmoothStep(0f, 1f, (time + interval - pullTime - 1f) / 4f);
            float waiting = pullDistance * 0.35f, returning = turn == 0 ? 0f : (pullDistance - waiting) * (1f - around);
            float away = Mathf.SmoothStep(waiting, 0f, (time + warning) / warning) + returning + Distance(Mathf.Min(time, pullTime));
            Quaternion turned = Quaternion.Euler(0f, Mathf.LerpAngle(from, to, around) - serverHeading, 0f);
            server.SetPositionAndRotation(turned * Quaternion.Euler(0f, serverHeading, 0f) * Vector3.forward * away, turned);
        }

        float Distance(float time) => time <= 0f ? 0f : pullDistance * Mathf.Pow(Mathf.Min(1f, time / pullTime), 2f);

        Vector3 Outward(int index) => Quaternion.Euler(0f, headings[index], 0f) * Vector3.forward;

        /// <summary>Wer auf einem Stück steht, das gerade gezogen wird, fährt mit.</summary>
        public override void Affect(ref GroundFeel feel, Vector3 position)
        {
            if (!IsRunning) return;
            for (int turn = 0; turn < slices.Length - 1; turn++)
            {
                float time = Clock - PulledAt(turn);
                if (time < 0f || time > pullTime) continue;
                Vector3 outward = Outward(SliceAt(turn)), offset = position - outward * Distance(time);
                offset.y = 0f;
                if (Vector3.Angle(offset, outward) < 180f / slices.Length) feel.Flow += outward * (2f * pullDistance * time / (pullTime * pullTime));
            }
        }

        static void Show(Rigidbody slice, bool isThere)
        {
            slice.detectCollisions = isThere;
            foreach (Renderer look in slice.GetComponentsInChildren<Renderer>()) look.enabled = isThere;
        }
    }
}
