using System;
using UnityEngine;

namespace Trunkd
{
    /// <summary>Nitro sichtbar machen: Flammen aus den Auspuffrohren, Feuerschein und Leuchtspuren hinter dem Auto.</summary>
    public sealed class NitroEffects : MonoBehaviour
    {
        [SerializeField] CarController car;
        [SerializeField] CarVisual look;
        [SerializeField] Transform[] flames;
        [SerializeField] Light glow;
        [SerializeField] TrailRenderer[] trails;
        [SerializeField] float glowIntensity = 14f;

        bool wasBoosting;

        /// <summary>0 = aus, 1 = volle Flamme.</summary>
        public float Power { get; private set; }

        /// <summary>Das Nitro hat gerade gezündet.</summary>
        public event Action<CarController> Ignited;

        void Awake() => Show();

        void Update()
        {
            bool boosting = car.IsBoosting;
            if (boosting && !wasBoosting)
            {
                Power = 1.6f; // Stichflamme beim Zünden
                look.Kick(-transform.forward, 0.45f);
                Ignited?.Invoke(car);
            }
            wasBoosting = boosting;
            Power = Mathf.MoveTowards(Power, boosting ? 1f : 0f, Time.deltaTime * (boosting ? 3f : 6f));
            Show();
        }

        void Show()
        {
            for (int i = 0; i < flames.Length; i++)
            {
                float flicker = 0.8f + 0.4f * Mathf.PerlinNoise(Time.time * 26f, i * 7f + transform.position.y);
                float width = Mathf.Min(1.2f, Power) * (1.15f - 0.25f * flicker);
                flames[i].gameObject.SetActive(Power > 0.02f);
                flames[i].localScale = new Vector3(width, width, Power * flicker) * 1.35f;
            }
            glow.enabled = Power > 0.02f;
            glow.intensity = glowIntensity * Power;
            foreach (TrailRenderer trail in trails) trail.emitting = car.IsBoosting && car.enabled;
        }
    }
}
