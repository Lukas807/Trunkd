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

        void OnCollisionEnter(Collision collision)
        {
            if (collision.rigidbody == null || !collision.rigidbody.TryGetComponent(out CarController car)) return;
            if (Time.time - lastHit < Cooldown) return;

            Vector3 inward = -map.Outward(car.transform.position);
            float speed = -Vector3.Dot(car.VelocityBeforeStep, inward);
            if (speed < MinSpeed) return;

            lastHit = Time.time;
            car.Knock(inward * (speed * bounce));
            Hit?.Invoke(car, car.transform.position - inward * 1.5f, speed);
        }
    }
}
