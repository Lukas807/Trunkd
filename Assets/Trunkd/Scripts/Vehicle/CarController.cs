using System;
using UnityEngine;

namespace Trunkd
{
    /// <summary>
    /// Arcade-Fahrphysik auf einem Rigidbody: vier gefederte Strahlen statt WheelCollidern,
    /// Tempo und Seitenhalt werden direkt gesetzt. Kennt weder Eingabegeräte noch Spielregeln.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class CarController : MonoBehaviour
    {
        const float MinBumpSpeed = 1.5f;
        const float BumpCooldown = 0.12f;
        const float TiltedDot = 0.4f;

        [SerializeField] CarTuning tuning;
        [Tooltip("Aufhängungspunkte der vier Räder. Der Abstand zum Fahrzeugboden ist die Federlänge.")]
        [SerializeField] Transform[] wheelMounts;
        [SerializeField] LayerMask groundMask = 1;

        Rigidbody body;
        Vector3 velocityBeforeStep;
        float throttle;
        float steer;
        float stunLeft;
        float bumpCooldownLeft;
        float tiltedTime;
        int groundedWheels;

        /// <summary>In jedem Physikschritt, in dem dieses Auto ein anderes berührt. Erster Wert ist dieses Auto.</summary>
        public event Action<CarController, Collision> TouchingCar;

        /// <summary>Dieses Auto wurde mit dem genannten Tempo (m/s) angerempelt.</summary>
        public event Action<float> Bumped;

        public CarTuning Tuning => tuning;
        public Rigidbody Body => body;
        public float Throttle => throttle;
        public float Steer => steer;
        /// <summary>So viele Sekunden fehlen nach einem Rempler noch Grip und Antrieb.</summary>
        public float StunLeft => stunLeft;
        public Motion Motion => new Motion(body.position, body.rotation, body.linearVelocity, body.angularVelocity);
        public bool IsGrounded => groundedWheels > 0;
        public float ForwardSpeed => Vector3.Dot(body.linearVelocity, transform.forward);
        public float SidewaysSpeed => Vector3.Dot(body.linearVelocity, transform.right);

        /// <summary>Tempo vor dem letzten Physikschritt, also vor einem gerade gemeldeten Aufprall.</summary>
        public Vector3 VelocityBeforeStep => velocityBeforeStep;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.centerOfMass = new Vector3(0f, 0.25f, 0f);
            body.maxAngularVelocity = 20f;
        }

        /// <param name="throttleInput">-1 (bremsen/rückwärts) bis 1 (Vollgas)</param>
        /// <param name="steerInput">-1 (links) bis 1 (rechts)</param>
        public void SetInput(float throttleInput, float steerInput)
        {
            throttle = Mathf.Clamp(throttleInput, -1f, 1f);
            steer = Mathf.Clamp(steerInput, -1f, 1f);
        }

        /// <summary>Schubst das Auto und nimmt ihm kurz Grip und Antrieb.</summary>
        public void Knock(Vector3 velocityChange)
        {
            body.AddForce(velocityChange, ForceMode.VelocityChange);
            stunLeft = tuning.bumpStun;
        }

        /// <summary>Verschiebt Lage und Bewegung um einen Unterschied, ohne das Fahren zu unterbrechen.</summary>
        public void Nudge(Motion change)
        {
            Motion corrected = Motion + change;
            body.position = corrected.Position;
            body.rotation = corrected.Rotation;
            body.linearVelocity = corrected.Velocity;
            body.angularVelocity = corrected.Spin;
        }

        /// <summary>Übernimmt die Rempler-Zeit vom Gastgeber, wenn sie spürbar abweicht.</summary>
        public void MatchStun(float seconds)
        {
            if (Mathf.Abs(stunLeft - Mathf.Max(0f, seconds)) > 0.05f) stunLeft = Mathf.Max(0f, seconds);
        }

        /// <summary>Setzt das Auto stehend und ohne Restschwung an eine neue Stelle.</summary>
        public void ResetTo(Vector3 position, Quaternion rotation)
        {
            SetFrozen(false);
            transform.SetPositionAndRotation(position, rotation);
            body.position = position;
            body.rotation = rotation;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            velocityBeforeStep = Vector3.zero;
            stunLeft = bumpCooldownLeft = tiltedTime = 0f;
            throttle = steer = 0f;
        }

        /// <summary>Eingefroren: keine Physik und keine Kollision, damit eine Animation das Auto frei bewegen kann.</summary>
        public void SetFrozen(bool frozen)
        {
            if (frozen && !body.isKinematic) body.linearVelocity = body.angularVelocity = Vector3.zero;
            // Ohne das Ausschalten würde die Interpolation gegen die Animation arbeiten.
            body.interpolation = frozen ? RigidbodyInterpolation.None : RigidbodyInterpolation.Interpolate;
            body.isKinematic = frozen;
            body.detectCollisions = !frozen;
            enabled = !frozen;
        }

        /// <summary>Schleudert das Auto taumelnd und ohne Kollision weg. Es fährt erst nach <see cref="ResetTo"/> wieder.</summary>
        public void LaunchAway(Vector3 velocity)
        {
            SetFrozen(false);
            enabled = false;
            body.detectCollisions = false;
            body.position = transform.position;
            body.rotation = transform.rotation;
            body.linearVelocity = velocity;
            body.angularVelocity = Vector3.Cross(Vector3.up, velocity).normalized * 9f + Vector3.up * 5f;
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            stunLeft = Mathf.Max(0f, stunLeft - dt);
            bumpCooldownLeft = Mathf.Max(0f, bumpCooldownLeft - dt);

            Vector3 groundNormal = ApplySuspension();
            if (IsGrounded) Drive(groundNormal, dt);
            else Upright();
            RecoverFromTilt(dt);

            velocityBeforeStep = body.linearVelocity;
        }

        Vector3 ApplySuspension()
        {
            groundedWheels = 0;
            Vector3 normalSum = Vector3.zero;
            Vector3 up = transform.up;

            foreach (Transform mount in wheelMounts)
            {
                float restLength = mount.localPosition.y;
                if (!Physics.Raycast(mount.position, -up, out RaycastHit hit, restLength + 0.1f, groundMask,
                        QueryTriggerInteraction.Ignore))
                    continue;

                groundedWheels++;
                normalSum += hit.normal;
                float compression = restLength - hit.distance;
                float speedAlongUp = Vector3.Dot(body.GetPointVelocity(mount.position), up);
                float push = compression * tuning.springStrength - speedAlongUp * tuning.springDamping;
                if (push > 0f)
                    body.AddForceAtPosition(up * (push * body.mass / wheelMounts.Length), mount.position);
            }

            return groundedWheels > 0 ? normalSum.normalized : Vector3.up;
        }

        void Drive(Vector3 groundNormal, float dt)
        {
            float control = stunLeft > 0f ? tuning.stunControl : 1f;
            Vector3 forward = Vector3.ProjectOnPlane(transform.forward, groundNormal).normalized;
            Vector3 right = Vector3.Cross(groundNormal, forward);
            Vector3 velocity = body.linearVelocity;
            float forwardSpeed = Vector3.Dot(velocity, forward);
            float sideSpeed = Vector3.Dot(velocity, right);

            float targetSpeed = throttle >= 0f ? throttle * tuning.maxSpeed : throttle * tuning.reverseSpeed;
            float newForwardSpeed =
                Mathf.MoveTowards(forwardSpeed, targetSpeed, SpeedChangeRate(forwardSpeed) * control * dt);

            float cornering = Mathf.Abs(steer) * Mathf.Clamp01(Mathf.Abs(forwardSpeed) / tuning.maxSpeed);
            float grip = Mathf.Lerp(tuning.grip, tuning.driftGrip, cornering) * control;
            float newSideSpeed = sideSpeed * Mathf.Exp(-grip * dt);

            body.linearVelocity = velocity
                                  + forward * (newForwardSpeed - forwardSpeed)
                                  + right * (newSideSpeed - sideSpeed);

            float steerAuthority = Mathf.Clamp(forwardSpeed / tuning.fullSteerSpeed, -1f, 1f);
            TurnTowards(steer * steerAuthority * tuning.turnRate, tuning.turnResponse * control, dt);
        }

        float SpeedChangeRate(float forwardSpeed)
        {
            if (Mathf.Approximately(throttle, 0f)) return tuning.coasting;
            return throttle * forwardSpeed < 0f ? tuning.braking : tuning.acceleration;
        }

        void TurnTowards(float degreesPerSecond, float response, float dt)
        {
            Vector3 up = transform.up;
            float current = Vector3.Dot(body.angularVelocity, up);
            float next = Mathf.MoveTowards(current, degreesPerSecond * Mathf.Deg2Rad, response * Mathf.Deg2Rad * dt);
            body.angularVelocity += up * (next - current);
        }

        void Upright()
        {
            Vector3 up = transform.up;
            Vector3 axis = Vector3.Cross(up, Vector3.up);
            // Genau auf dem Dach ist die Achse null: dann über die Längsachse abrollen.
            if (axis.sqrMagnitude < 0.0001f && up.y < 0f) axis = transform.forward;
            float angle = Vector3.Angle(up, Vector3.up) * Mathf.Deg2Rad;

            Vector3 spin = body.angularVelocity;
            Vector3 tumble = spin - up * Vector3.Dot(spin, up);
            body.AddTorque(axis.normalized * (angle * tuning.uprightStrength) - tumble * tuning.uprightDamping,
                ForceMode.Acceleration);
        }

        void RecoverFromTilt(float dt)
        {
            bool stuck = transform.up.y < TiltedDot && Mathf.Abs(body.linearVelocity.y) < 1f;
            tiltedTime = stuck ? tiltedTime + dt : 0f;
            if (tiltedTime < tuning.flipDelay) return;

            tiltedTime = 0f;
            body.AddForce(Vector3.up * tuning.flipHop, ForceMode.VelocityChange);
        }

        void OnCollisionEnter(Collision collision)
        {
            if (!TryGetCar(collision, out CarController other)) return;
            TouchingCar?.Invoke(this, collision);
            if (bumpCooldownLeft > 0f) return;

            // Jedes Auto verarbeitet nur den Schub, den das andere mitbringt. So gewinnt, wer schneller ankommt.
            Vector3 away = Vector3.ProjectOnPlane(body.worldCenterOfMass - other.body.worldCenterOfMass, Vector3.up)
                .normalized;
            float incomingSpeed = Vector3.Dot(other.velocityBeforeStep, away);
            if (incomingSpeed < MinBumpSpeed) return;

            bumpCooldownLeft = BumpCooldown;
            Knock(away * (incomingSpeed * tuning.bumpForce) + Vector3.up * (incomingSpeed * tuning.bumpLift));
            Bumped?.Invoke(incomingSpeed);
        }

        void OnCollisionStay(Collision collision)
        {
            if (TryGetCar(collision, out _)) TouchingCar?.Invoke(this, collision);
        }

        static bool TryGetCar(Collision collision, out CarController car)
        {
            car = null;
            return collision.rigidbody != null && collision.rigidbody.TryGetComponent(out car);
        }
    }
}
