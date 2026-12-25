using System;
using UnityEngine;

namespace Trunkd
{
    /// <summary>Hindernis, das Autos wegschleudert. Verhindert, dass jemand seine Seite daran versteckt.</summary>
    public sealed class Bumper : MonoBehaviour
    {
        [Tooltip("Tempo in m/s, mit dem ein Auto weggeschleudert wird.")]
        [SerializeField] float launchSpeed = 9f;
        [SerializeField] float launchLift = 2f;
        [SerializeField] Transform visual;
        [SerializeField] float popScale = 0.3f;
        [SerializeField] Sfx sound = Sfx.Boing;

        /// <summary>Ein Auto ist an dieser Stelle abgeprallt.</summary>
        public event Action<Bumper, Vector3> Popped;

        public Sfx Sound => sound;

        Vector3 restScale;
        float pop;

        void Awake() => restScale = visual.localScale;

        void Update()
        {
            if (pop <= 0f) return;
            pop = Mathf.Max(0f, pop - Time.deltaTime * 4f);
            float swell = 1f + popScale * pop * pop;
            visual.localScale = new Vector3(restScale.x * swell, restScale.y * (2f - swell), restScale.z * swell);
        }

        void OnCollisionEnter(Collision collision)
        {
            if (collision.rigidbody == null || !collision.rigidbody.TryGetComponent(out CarController car)) return;

            ContactPoint contact = collision.GetContact(0);
            Vector3 fromMiddle = Vector3.ProjectOnPlane(car.Body.worldCenterOfMass - transform.position, Vector3.up).normalized;
            // Quer zur getroffenen Fläche wegschleudern. Wer obendrauf landet, rutscht von der Mitte weg.
            Vector3 away = Vector3.ProjectOnPlane(contact.normal, Vector3.up);
            if (Vector3.Dot(away, car.Body.worldCenterOfMass - contact.point) < 0f) away = -away;
            away = away.sqrMagnitude > 0.1f ? away.normalized : fromMiddle;

            float alreadyLeaving = Mathf.Max(0f, Vector3.Dot(car.Body.linearVelocity, away));
            car.Knock(away * Mathf.Max(0f, launchSpeed - alreadyLeaving) + Vector3.up * launchLift);
            pop = 1f;
            Popped?.Invoke(this, contact.point);
        }
    }
}
