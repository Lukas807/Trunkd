using UnityEngine;

namespace Trunkd
{
    /// <summary>Das Publikum wippt mit und springt beim Treffer und beim Punkt für den eigenen Spieler.</summary>
    public sealed class Crowd : MonoBehaviour
    {
        [SerializeField] RoundManager match;
        [Tooltip("Hüpfgruppen der Fans von Spieler 1.")]
        [SerializeField] Transform[] fansOne;
        [Tooltip("Hüpfgruppen der Fans von Spieler 2.")]
        [SerializeField] Transform[] fansTwo;
        [SerializeField] float calmHeight = 0.07f;
        [SerializeField] float cheerHeight = 0.7f;
        [SerializeField] float cheerSpeed = 9f;

        readonly float[] excitement = new float[2];
        float beat;

        void Update()
        {
            beat += Time.deltaTime * cheerSpeed;
            Animate(fansOne, 0);
            Animate(fansTwo, 1);
        }

        void Animate(Transform[] groups, int player)
        {
            excitement[player] = Mathf.MoveTowards(excitement[player], IsCheering(player) ? 1f : 0f, Time.deltaTime * 2.5f);
            float height = Mathf.Lerp(calmHeight, cheerHeight, excitement[player]);
            for (int i = 0; i < groups.Length; i++)
                groups[i].localPosition = Vector3.up * (height * Mathf.Abs(Mathf.Sin(beat * 0.5f + i * 1.1f + player * 0.6f)));
        }

        bool IsCheering(int player) => match.Phase switch
        {
            RoundPhase.HitMoment => match.IsExploding,
            RoundPhase.RoundOver or RoundPhase.MatchOver => match.RoundWinner == player,
            _ => false
        };
    }
}
