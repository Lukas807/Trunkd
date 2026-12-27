using System;
using UnityEngine;

namespace Trunkd
{
    /// <summary>Bande rund um die Arena. Wer dagegenfährt, prallt weich ab.</summary>
    public sealed class ArenaWall : MonoBehaviour
    {
        const float MinSpeed = 4f;
        const float Cooldown = 0.25f;

        [SerializeField] ArenaMap map;
        [Tooltip("Anteil des Aufpralltempos, mit dem das Auto zurückfedert.")]
        [Range(0f, 1f)] [SerializeField] float bounce = 0.35f;

        float lastHit = float.NegativeInfinity;

        /// <summary>Ein Auto ist an dieser Stelle mit dem genannten Tempo (m/s) dagegengefahren.</summary>
        public event Action<CarController, Vector3, float> Hit;

        void OnCollisionEnter(Collision collision) => Touch(collision);

        /// <summary>Lässt ein Auto abprallen, das gerade gegen die Bande oder einen <see cref="SpringyEdge"/> gestoßen ist.</summary>
        public void Touch(Collision collision)
        {
            if (collision.rigidbody == null || !collision.rigidbody.TryGetComponent(out CarController car)) return;
            if (Time.time - lastHit < Cooldown) return;

            // Eigene Zäune folgen nicht dem Umriss, dort zählt die getroffene Wand.
            Vector3 inward = map.fixedSize ? AwayFromWall(collision, car.transform.position) : -map.Outward(car.transform.position);
            float speed = -Vector3.Dot(car.VelocityBeforeStep, inward);
            if (speed < MinSpeed) return;

            lastHit = Time.time;
            car.Knock(inward * (speed * bounce));
            Hit?.Invoke(car, car.transform.position - inward * 1.5f, speed);
        }

        static Vector3 AwayFromWall(Collision collision, Vector3 car)
        {
            // Berührt das Auto zugleich den Boden, zählt die steilste Fläche.
            ContactPoint steepest = collision.GetContact(0);
            for (int i = 1; i < collision.contactCount; i++)
                if (Mathf.Abs(collision.GetContact(i).normal.y) < Mathf.Abs(steepest.normal.y)) steepest = collision.GetContact(i);
            Vector3 normal = Vector3.ProjectOnPlane(steepest.normal, Vector3.up);
            if (normal.magnitude < 0.5f) return Vector3.zero;
            normal.Normalize();
            return Vector3.Dot(normal, car - steepest.point) < 0f ? -normal : normal;
        }
    }
}
