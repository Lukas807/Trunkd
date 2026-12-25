using UnityEngine;

namespace Trunkd
{
    /// <summary>Misst, wie stark das Auto rutscht, und zeigt es: Reifenspuren, Qualmwolken und Auspuffwölkchen.</summary>
    public sealed class SkidEffects : MonoBehaviour
    {
        [SerializeField] CarController car;
        [SerializeField] SkidMarks marks;
        [SerializeField] ParticleSystem smoke;
        [SerializeField] ParticleSystem exhaust;
        [Tooltip("Stellen unter dem Ring, die Spuren ziehen.")]
        [SerializeField] Transform[] contacts;
        [Tooltip("Seitliches Rutschen in m/s, ab dem es quietscht, und bei dem es am lautesten ist.")]
        [SerializeField] Vector2 slideSpeed = new Vector2(2.2f, 7f);
        [SerializeField] float smokePerSecond = 46f;
        [SerializeField] float exhaustPerSecond = 9f;

        const float MarkFrom = 0.12f;

        readonly int[] trails = { SkidMarks.None, SkidMarks.None };
        float smokeDue;
        float exhaustDue;

        /// <summary>0 = rollt sauber, 1 = voller Drift.</summary>
        public float Intensity { get; private set; }

        void Update()
        {
            float dt = Time.deltaTime;
            float target = Slide();
            Intensity = Mathf.MoveTowards(Intensity, target, dt * (target > Intensity ? 9f : 5f));

            smokeDue += Intensity * smokePerSecond * dt;
            for (; smokeDue >= 1f; smokeDue--)
                Puff(smoke, contacts[Random.Range(0, contacts.Length)].position, car.Body.linearVelocity * 0.25f);

            bool pushing = car.enabled && car.Throttle != 0f;
            exhaustDue += pushing ? exhaustPerSecond * dt : 0f;
            for (; exhaustDue >= 1f; exhaustDue--)
                Puff(exhaust, exhaust.transform.position, transform.forward * -2f);
        }

        void LateUpdate()
        {
            for (int i = 0; i < contacts.Length; i++)
                trails[i] = Intensity > MarkFrom && car.IsGrounded && car.enabled
                    ? marks.Add(contacts[i].position, Intensity, trails[i])
                    : SkidMarks.None;
        }

        float Slide()
        {
            if (!car.enabled || !car.IsGrounded) return 0f;
            float forward = car.ForwardSpeed;
            float sideways = Mathf.InverseLerp(slideSpeed.x, slideSpeed.y, Mathf.Abs(car.SidewaysSpeed));
            // Vollbremsung und Kavalierstart quietschen auch.
            bool braking = car.Throttle * forward < 0f && Mathf.Abs(forward) > 3f;
            bool burnout = Mathf.Abs(car.Throttle) > 0.6f && Mathf.Abs(forward) < 5f && Mathf.Abs(forward) > 0.3f;
            return Mathf.Max(sideways, braking ? 0.85f : burnout ? 0.4f : 0f);
        }

        static void Puff(ParticleSystem system, Vector3 position, Vector3 velocity)
        {
            var puff = new ParticleSystem.EmitParams
            {
                position = position + Random.insideUnitSphere * 0.18f + Vector3.up * 0.1f,
                velocity = velocity + Random.insideUnitSphere * 0.9f + Vector3.up * 1.1f
            };
            system.Emit(puff, 1);
        }
    }
}
