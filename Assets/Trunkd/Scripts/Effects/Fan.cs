using UnityEngine;

namespace Trunkd
{
    /// <summary>Plüschfigur am Rand, die zuschaut: wippt, wedelt mit den Armen und hüpft vor Freude, wenn es kracht. Fährt sie selbst mit, ist ihr Platz leer.</summary>
    public sealed class Fan : MonoBehaviour
    {
        [SerializeField] RoundManager match;
        [SerializeField] Transform look;
        [SerializeField] Transform[] arms;
        [SerializeField] float tempo = 1f;
        [Tooltip("Als dieser Spieler fährt die Figur selbst mit.")]
        [SerializeField] int player = -1;

        float joy;
        float phase;

        void Awake() => phase = transform.position.x * 1.7f + transform.position.z;

        void Update()
        {
            bool drives = match != null && match.Players.Contains(player);
            if (look.gameObject.activeSelf == drives) look.gameObject.SetActive(!drives);
            if (drives) return;
            bool party = match != null && match.Phase is RoundPhase.HitMoment or RoundPhase.RoundOver or RoundPhase.MatchOver;
            joy = Mathf.MoveTowards(joy, party ? 1f : 0f, Time.deltaTime * 3f);
            phase += Time.deltaTime * tempo * Mathf.Lerp(3.4f, 11f, joy);
            float beat = Mathf.Sin(phase), hop = Mathf.Abs(beat);
            look.localPosition = Vector3.up * (hop * Mathf.Lerp(0.02f, 0.55f, joy));
            // Unten staucht sich das Plüsch, oben streckt es sich.
            float squash = Mathf.Lerp(0.02f, 0.09f, joy) * (hop * 2f - 1f);
            look.localScale = new Vector3(1f - squash * 0.6f, 1f + squash, 1f - squash * 0.6f);
            look.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(phase * 0.5f) * 5f);
            for (int i = 0; i < arms.Length; i++)
                arms[i].localRotation = Quaternion.Euler(0f, 0f, (i == 0 ? 1f : -1f) * Mathf.Lerp(i == 0 ? 130f : 48f, 26f, joy) + Mathf.Sin(phase + i) * Mathf.Lerp(8f, 22f, joy));
        }
    }
}
