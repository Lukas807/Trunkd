using UnityEngine;

namespace Trunkd
{
    /// <summary>Stapelturm auf dem Teppich, der Autos wegschleudert. Verhindert, dass jemand seine Seite daran versteckt.</summary>
    public sealed class Bumper : MonoBehaviour
    {
        [Tooltip("Tempo in m/s, mit dem ein Auto weggeschleudert wird.")]
        [SerializeField] float launchSpeed = 9f;
        [SerializeField] float launchLift = 2f;
        [SerializeField] Transform visual;
        [SerializeField] float popScale = 0.3f;

        /// <summary>Ein Auto ist abgeprallt.</summary>
        public event System.Action Popped;

        Vector3 restScale;
        float pop;

        void Awake() => restScale = visual.localScale;

        void Update()
        {
            if (pop <= 0f) return;
            pop = Mathf.Max(0f, pop - Time.deltaTime * 4f);
            float swell = 1f + popScale * pop * pop;
            visual.localScale = new Vector3(restScale.x * swell, restScale.y, restScale.z * swell);
        }

        void OnCollisionEnter(Collision collision)
        {
            if (collision.rigidbody == null || !collision.rigidbody.TryGetComponent(out CarController car)) return;

            Vector3 away = Vector3.ProjectOnPlane(car.Body.worldCenterOfMass - transform.position, Vector3.up)
                .normalized;
            float alreadyLeaving = Mathf.Max(0f, Vector3.Dot(car.Body.linearVelocity, away));
            car.Knock(away * Mathf.Max(0f, launchSpeed - alreadyLeaving) + Vector3.up * launchLift);
            pop = 1f;
            Popped?.Invoke();
        }
    }
}
