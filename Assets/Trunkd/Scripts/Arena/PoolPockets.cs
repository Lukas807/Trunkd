using UnityEngine;

namespace Trunkd
{
    /// <summary>Billardtisch: Gegen Ende der Runde ziehen die Löcher alles an, was in ihre Nähe kommt.</summary>
    public sealed class PoolPockets : MapMachine
    {
        [SerializeField] Vector3[] pockets;
        [Tooltip("Stärkster Sog in m/s, kurz vor dem Loch.")]
        [SerializeField] float pull = 9f;
        [SerializeField] float reach = 13f;

        protected override void Move(bool jump) { }

        public override void Affect(ref GroundFeel feel, Vector3 position)
        {
            if (!IsRunning || Rush <= 0f) return;
            foreach (Vector3 pocket in pockets)
            {
                Vector3 towards = pocket - position;
                towards.y = 0f;
                float distance = towards.magnitude;
                if (distance < reach) feel.Flow += towards / Mathf.Max(distance, 0.5f) * (pull * Rush * (1f - distance / reach));
            }
        }
    }
}
