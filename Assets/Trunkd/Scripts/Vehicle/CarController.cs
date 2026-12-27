using System;
using UnityEngine;

namespace Trunkd
{
    /// <summary>
    /// Arcade-Fahrphysik auf einem Rigidbody: vier gefederte Strahlen statt Rädern,
    /// Tempo und Seitenhalt werden direkt gesetzt. Kennt weder Eingabegeräte noch Spielregeln.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class CarController : MonoBehaviour
    {
        const float MinBumpSpeed = 1.5f;
        const float BumpCooldown = 0.12f;
        const float TiltedDot = 0.4f;
        /// <summary>Seitliches Rutschen in m/s, ab dem Driften Nitro bringt, und bei dem es am meisten bringt.</summary>
        static readonly Vector2 DriftSpeed = new Vector2(2.2f, 7f);

        [SerializeField] CarTuning tuning;
        [Tooltip("Vier Stützpunkte unter dem Auto. Der Abstand zum Fahrzeugboden ist die Federlänge.")]
        [SerializeField] Transform[] wheelMounts;
        [SerializeField] LayerMask groundMask = 1;

        Rigidbody body;
        Vector3 velocityBeforeStep;
        float throttle;
        float steer;
        bool wantsBoost;
        /// <summary>Tank leergebrannt: Erst loslassen, dann neu zünden. Sonst stottert das Nitro beim Festhalten.</summary>
        bool burnedOut;
        float stunLeft;
        float bumpCooldownLeft;
        float tiltedTime;
        int groundedWheels;

        /// <summary>In jedem Physikschritt, in dem dieses Auto ein anderes berührt. Erster Wert ist dieses Auto.</summary>
        public event Action<CarController, Collision> TouchingCar;

        /// <summary>Steht auf dem Feld und fährt. Falsch bei leeren Plätzen und nach dem Ausscheiden.</summary>
        public bool IsDriving => isActiveAndEnabled;
        /// <summary>Ausgeschieden, während die anderen weiterspielen: Die Kamera folgt ihm nicht mehr.</summary>
        public bool IsOut { get; private set; }

        public CarTuning Tuning => tuning;
        public Rigidbody Body => body;
        public float Throttle => throttle;
        public float Steer => steer;
        public bool WantsBoost => wantsBoost;
        /// <summary>Füllung des Nitrotanks, 0 bis 1.</summary>
        public float Nitro { get; private set; }
        /// <summary>Nitro brennt gerade.</summary>
        public bool IsBoosting { get; private set; }
        /// <summary>Spielfeld, auf dem das Auto fährt. Es bestimmt, wie glatt oder tief der Boden ist.</summary>
        public ArenaMap Map { get; set; }
        /// <summary>Boden unter dem Auto im letzten Physikschritt.</summary>
        public GroundFeel Ground { get; private set; } = GroundFeel.Firm;
        /// <summary>So viele Sekunden fehlen nach einem Rempler noch Grip und Antrieb.</summary>
        public float StunLeft => stunLeft;
        public Motion Motion => new Motion(body.position, body.rotation, body.linearVelocity, body.angularVelocity);
        public bool IsGrounded => groundedWheels > 0;
        /// <summary>Tempo gegenüber dem Boden, auch wenn der sich selbst bewegt.</summary>
        public float ForwardSpeed => Vector3.Dot(body.linearVelocity - Ground.Flow, transform.forward);
        public float SidewaysSpeed => Vector3.Dot(body.linearVelocity - Ground.Flow, transform.right);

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
        /// <param name="boost">Nitrotaste gedrückt</param>
        public void SetInput(float throttleInput, float steerInput, bool boost = false)
        {
            wantsBoost = boost;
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

        public void FillNitro() => Nitro = 1f;

        /// <summary>Übernimmt den Tank vom Gastgeber, wenn er spürbar abweicht.</summary>
        public void MatchNitro(float amount)
        {
            if (Mathf.Abs(Nitro - amount) > 0.15f) Nitro = amount;
        }

        /// <summary>Setzt das Auto stehend und ohne Restschwung an eine neue Stelle.</summary>
        public void ResetTo(Vector3 position, Quaternion rotation)
        {
            enabled = true;
            IsOut = false;
            body.detectCollisions = true;
            transform.SetPositionAndRotation(position, rotation);
            body.position = position;
            body.rotation = rotation;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            velocityBeforeStep = Vector3.zero;
            stunLeft = bumpCooldownLeft = tiltedTime = 0f;
            throttle = steer = 0f;
            wantsBoost = IsBoosting = burnedOut = false;
            Nitro = tuning.nitroAtStart;
        }

        /// <summary>Schleudert das Auto taumelnd und ohne Kollision weg. Es fährt erst nach <see cref="ResetTo"/> wieder.</summary>
        public void LaunchAway(Vector3 velocity)
        {
            enabled = false;
            IsBoosting = false;
            body.detectCollisions = false;
            body.linearVelocity = velocity;
            body.angularVelocity = Vector3.Cross(Vector3.up, velocity).normalized * 7f + Vector3.up * 4f;
        }

        /// <summary>Scheidet aus der laufenden Runde aus.</summary>
        public void DropOut()
        {
            enabled = false;
            IsOut = true;
            IsBoosting = false;
            throttle = steer = 0f;
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            stunLeft = Mathf.Max(0f, stunLeft - dt);
            bumpCooldownLeft = Mathf.Max(0f, bumpCooldownLeft - dt);

            Vector3 groundNormal = ApplySuspension();
            Ground = Map != null && IsGrounded ? Map.FeelAt(body.position, transform.forward) : GroundFeel.Firm;
            BurnOrFillNitro(dt);
            if (IsGrounded) Drive(groundNormal, dt);
            else Upright();
            RecoverFromTilt(dt);

            velocityBeforeStep = body.linearVelocity;
        }

        void BurnOrFillNitro(float dt)
        {
            burnedOut = wantsBoost && (burnedOut || IsBoosting && Nitro <= 0f);
            bool hasEnough = Nitro > (IsBoosting ? 0f : tuning.nitroToIgnite);
            IsBoosting = wantsBoost && !burnedOut && hasEnough && stunLeft <= 0f;
            float drift = IsGrounded ? Mathf.InverseLerp(DriftSpeed.x, DriftSpeed.y, Mathf.Abs(SidewaysSpeed)) : 0f;
            float change = IsBoosting ? -1f / tuning.nitroDuration : 1f / tuning.nitroRefill + drift / tuning.nitroDriftRefill;
            Nitro = Mathf.Clamp01(Nitro + change * dt);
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
            // Zieht der Boden, etwa am Abfluss, zählt nur das Tempo gegenüber dem Boden.
            Vector3 velocity = body.linearVelocity - Ground.Flow;
            float forwardSpeed = Vector3.Dot(velocity, forward);
            float sideSpeed = Vector3.Dot(velocity, right);

            float targetSpeed = TargetSpeed();
            float newForwardSpeed =
                Mathf.MoveTowards(forwardSpeed, targetSpeed, SpeedChangeRate(forwardSpeed, targetSpeed) * control * dt);

            float cornering = Mathf.Abs(steer) * Mathf.Clamp01(Mathf.Abs(forwardSpeed) / tuning.maxSpeed);
            float grip = Mathf.Lerp(tuning.grip, tuning.driftGrip, cornering) * Ground.Grip * control;
            float newSideSpeed = sideSpeed * Mathf.Exp(-grip * dt);

            body.linearVelocity = body.linearVelocity
                                  + forward * (newForwardSpeed - forwardSpeed)
                                  + right * (newSideSpeed - sideSpeed);

            float steerAuthority = Mathf.Clamp(forwardSpeed / tuning.fullSteerSpeed, -1f, 1f);
            if (Map != null && Mathf.Abs(forwardSpeed) > 1f) Map.RollOver(body.position, forward * Mathf.Sign(forwardSpeed));
            TurnTowards(steer * steerAuthority * tuning.turnRate + Ground.Turn, tuning.turnResponse * control, dt);
        }

        float TargetSpeed()
        {
            // Nitro schiebt auch ohne Gas und pflügt durch Sand und Sirup besser hindurch.
            if (IsBoosting) return (throttle < -0.1f ? -1f : 1f) * tuning.nitroSpeed * Mathf.Lerp(1f, Ground.Speed, 0.5f);
            return throttle * (throttle >= 0f ? tuning.maxSpeed : tuning.reverseSpeed) * Ground.Speed;
        }

        float SpeedChangeRate(float forwardSpeed, float targetSpeed)
        {
            if (IsBoosting) return tuning.nitroAcceleration * Ground.Push;
            // Schneller als erlaubt, zum Beispiel nach dem Nitro: Schwung langsam ausrollen lassen, zäher Boden bremst mehr.
            bool tooFast = forwardSpeed * targetSpeed >= 0f && Mathf.Abs(forwardSpeed) > Mathf.Abs(targetSpeed);
            if (tooFast || Mathf.Approximately(throttle, 0f)) return (tuning.coasting + 60f * (1f - Ground.Speed)) * Ground.Push;
            return (throttle * forwardSpeed < 0f ? tuning.braking : tuning.acceleration) * Ground.Push;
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
