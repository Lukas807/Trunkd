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
        bool alwaysLeavesTracks;
        float exhaustDue;

        /// <summary>0 = rollt sauber, 1 = voller Drift.</summary>
        public float Intensity { get; private set; }

        /// <summary>Passt Staub und Spuren an das Spielfeld an.</summary>
        public void SetGround(MapLook look)
        {
            smoke.GetComponent<ParticleSystemRenderer>().sharedMaterial = look.dust;
            alwaysLeavesTracks = look.alwaysLeavesTracks;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            float target = Slide();
            Intensity = Mathf.MoveTowards(Intensity, target, dt * (target > Intensity ? 9f : 5f));

            // Auch ohne Rutschen wirbelt es: loser Sand, Pfützen und der Schub vom Nitro.
            float pace = car.IsGrounded && car.enabled ? Mathf.Clamp01(Mathf.Abs(car.ForwardSpeed) / car.Tuning.maxSpeed) : 0f;
            float stirred = car.Ground.IsLoose || car.Ground.IsWet ? 0.55f * pace : car.IsBoosting ? 0.35f : 0f;
            smokeDue += Mathf.Max(Intensity, stirred) * smokePerSecond * dt;
            for (; smokeDue >= 1f; smokeDue--)
                Puff(smoke, contacts[Random.Range(0, contacts.Length)].position, car.Body.linearVelocity * 0.25f);

            bool pushing = car.enabled && car.Throttle != 0f;
            exhaustDue += pushing ? exhaustPerSecond * dt : 0f;
            for (; exhaustDue >= 1f; exhaustDue--)
                Puff(exhaust, exhaust.transform.position, transform.forward * -2f);
        }

        void LateUpdate()
        {
            bool rolling = alwaysLeavesTracks && Mathf.Abs(car.ForwardSpeed) > 1f;
            bool leavesMarks = Intensity > MarkFrom || car.IsBoosting || rolling;
            float strength = Mathf.Max(Intensity, rolling || car.IsBoosting ? 0.35f : 0f);
            for (int i = 0; i < contacts.Length; i++)
                trails[i] = leavesMarks && car.IsGrounded && car.enabled
                    ? marks.Add(contacts[i].position, strength, trails[i])
                    : SkidMarks.None;
        }

        /// <summary>Rauchfahne hinter einem weggeflogenen Auto.</summary>
        public void TrailSmoke() => Puff(smoke, transform.position, Vector3.zero);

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
