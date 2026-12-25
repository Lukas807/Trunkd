using UnityEngine;

namespace Trunkd
{
    /// <summary>
    /// Macht jeden Rempler sichtbar. Gestreift: der Kopf nickt. Satt: Ring staucht sich, Sterne, die Kamera ruckt.
    /// Den großen Auftritt beim Volltreffer übernimmt <see cref="HitSequence"/>.
    /// </summary>
    public sealed class ImpactEffects : MonoBehaviour
    {
        [SerializeField] HitDetector hits;
        [SerializeField] CarVisual[] cars;
        [SerializeField] ParticleSystem starBits;
        [SerializeField] PartyCamera view;

        void OnEnable() => hits.Impacted += OnImpact;
        void OnDisable() => hits.Impacted -= OnImpact;

        void OnImpact(Impact impact)
        {
            float force = Mathf.Clamp01(impact.Speed / 16f);
            float kick = impact.Grade == HitGrade.Graze ? 0.25f : Mathf.Lerp(0.6f, 1.3f, force);
            cars[impact.Attacker].Kick(-impact.Direction, kick * 0.7f);
            cars[1 - impact.Attacker].Kick(impact.Direction, kick);

            int stars = impact.Grade == HitGrade.Graze ? 2 : Mathf.RoundToInt(Mathf.Lerp(6f, 14f, force));
            for (int i = 0; i < stars; i++)
            {
                Vector3 away = Random.onUnitSphere;
                away.y = Mathf.Abs(away.y) + 0.5f;
                var bit = new ParticleSystem.EmitParams { position = impact.Point + Vector3.up * 0.5f, velocity = away * Random.Range(3f, 5f + 6f * force) };
                starBits.Emit(bit, 1);
            }
            if (impact.Grade != HitGrade.Graze) view.Shake(0.2f + 0.3f * force);
        }
    }
}
