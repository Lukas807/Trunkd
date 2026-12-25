using UnityEngine;

namespace Trunkd
{
    /// <summary>Kirmeslicht: Die Lichterketten laufen, bunte Scheinwerfer wandern über die Fahrfläche. Beim Treffer dreht alles auf.</summary>
    public sealed class LightShow : MonoBehaviour
    {
        [SerializeField] RoundManager match;
        [Tooltip("Zwei Gruppen von Lampen, die abwechselnd leuchten.")]
        [SerializeField] Renderer[] evenBulbs;
        [SerializeField] Renderer[] oddBulbs;
        [SerializeField] Material bulbOn;
        [SerializeField] Material bulbOff;
        [SerializeField] Light[] spots;
        [SerializeField] float blinksPerSecond = 1.6f;
        [SerializeField] float partyBlinksPerSecond = 9f;
        [SerializeField] float spotSpeed = 0.5f;

        float blink;
        float sweep;
        bool evenLit;

        void Start() => Show(true);

        void Update()
        {
            bool isParty = match.Phase == RoundPhase.MatchOver || match.IsExploding;
            blink += Time.deltaTime * (isParty ? partyBlinksPerSecond : blinksPerSecond);
            bool even = Mathf.Repeat(blink, 2f) < 1f;
            if (even != evenLit) Show(even);

            sweep += Time.deltaTime * spotSpeed * (isParty ? 4f : 1f);
            for (int i = 0; i < spots.Length; i++)
            {
                float turn = sweep + i * Mathf.PI * 2f / spots.Length;
                var target = new Vector3(Mathf.Sin(turn) * 8f, 0f, Mathf.Sin(turn * 2f + i) * 7f);
                spots[i].transform.LookAt(target);
            }
        }

        void Show(bool even)
        {
            evenLit = even;
            foreach (Renderer bulbs in evenBulbs) bulbs.sharedMaterial = even ? bulbOn : bulbOff;
            foreach (Renderer bulbs in oddBulbs) bulbs.sharedMaterial = even ? bulbOff : bulbOn;
        }
    }
}
