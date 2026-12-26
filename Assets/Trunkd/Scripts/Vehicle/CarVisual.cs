using UnityEngine;

namespace Trunkd
{
    /// <summary>
    /// Reine Optik, alles aus der Fahrt abgeleitet: Der Kopf wackelt auf seiner Feder, der Luftring staucht sich,
    /// der Aufziehschlüssel dreht sich mit dem Tempo und die Scheinwerfer gucken mit.
    /// </summary>
    public sealed class CarVisual : MonoBehaviour
    {
        const float NeckLength = 0.24f;
        const float HeadTurn = 28f;
        /// So weit schaut der Kopf nach oben, damit man von der Kamera aus das Gesicht sieht.
        const float LookUp = 15f;

        [SerializeField] CarController car;
        [SerializeField] Transform bodyRoot;
        [SerializeField] Transform ring;
        [SerializeField] Transform neck;
        [SerializeField] Transform head;
        [SerializeField] Transform key;
        [Tooltip("Lider der Scheinwerfer, links und rechts.")]
        [SerializeField] Transform[] lids;
        [SerializeField] Driver driver;

        [Header("Neigung der Karosserie")]
        [SerializeField] float rollPerSideSpeed = 1.5f;
        [SerializeField] float pitchPerAcceleration = 0.12f;
        [SerializeField] float maxLean = 11f;

        [Header("Kopf")]
        [Tooltip("Grad, die der Kopf je m/s² Beschleunigung nach hinten oder außen kippt.")]
        [SerializeField] float headTiltPerAcceleration = 0.55f;
        [SerializeField] float maxHeadTilt = 38f;

        Wobble headTilt = new Wobble(2.6f, 0.16f);
        Wobble headStretch = new Wobble(4f, 0.14f);
        Wobble ringSquash = new Wobble(5f, 0.22f);
        Vector3 lastVelocity;
        Vector3 acceleration;
        Vector2 lean;
        float headYaw;
        float keyTurn;
        float lidAngle;
        float nextBlink;
        float surprisedFor;
        Vector3? lookDirection;
        float airTime;
        float fallSpeed;

        /// <summary>Nach einem Sprung wieder am Boden. Stärke 0 bis 1 nach Fallhöhe.</summary>
        public event System.Action<CarVisual, float> Landed;

        /// <summary>Stoß aus einer Richtung: Kopf schwingt mit, Ring wird gestaucht.</summary>
        /// <param name="strength">0 = nichts, 1 = kräftiger Rempler, 2 = Volltreffer</param>
        public void Kick(Vector3 worldDirection, float strength)
        {
            Vector3 local = transform.InverseTransformDirection(worldDirection);
            headTilt.Kick(new Vector3(-local.z, 0f, local.x) * (420f * strength));
            headStretch.Kick(Vector3.up * (16f * strength));
            ringSquash.Kick(new Vector3(Mathf.Abs(local.x), 0f, Mathf.Abs(local.z)) * (-7f * strength));
            if (driver != null) driver.Kick(local, strength);
            if (strength > 0.5f) surprisedFor = 0.4f + 0.3f * strength;
        }

        /// <summary>Lässt den Kopf in eine feste Richtung der Welt schauen, zum Beispiel in die Kamera. null = wieder nach vorn.</summary>
        public void LookTowards(Vector3? worldDirection) => lookDirection = worldDirection;

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            Vector3 velocity = car.Body.linearVelocity;
            Vector3 local = transform.InverseTransformDirection((velocity - lastVelocity) / dt);
            lastVelocity = velocity;
            // Aufstellen und Stöße ergeben riesige Werte, die der Kopf nicht mitmachen soll. Dafür gibt es Kick.
            acceleration = Vector3.Lerp(acceleration, Vector3.ClampMagnitude(local, 70f), 1f - Mathf.Exp(-14f * dt));

            LeanBody(dt);
            MoveHead(dt);
            SquashRing(dt);
            MoveLids(dt);
            NoticeLanding(velocity, dt);

            float windUp = car.IsBoosting ? 900f : 0f;
            keyTurn = Mathf.Repeat(keyTurn + (60f + Mathf.Abs(car.ForwardSpeed) * 55f + windUp) * dt, 360f);
            key.localRotation = Quaternion.Euler(0f, 0f, keyTurn);
        }

        void NoticeLanding(Vector3 velocity, float dt)
        {
            if (car.enabled && !car.IsGrounded)
            {
                airTime += dt;
                fallSpeed = Mathf.Max(fallSpeed, -velocity.y);
                return;
            }
            if (car.enabled && airTime > 0.12f && fallSpeed > 2f)
            {
                float strength = Mathf.InverseLerp(2f, 12f, fallSpeed);
                headStretch.Kick(Vector3.down * (6f + 10f * strength));
                ringSquash.Kick(new Vector3(1f, 0f, 1f) * (3f + 4f * strength));
                Landed?.Invoke(this, strength);
            }
            airTime = fallSpeed = 0f;
        }

        void LeanBody(float dt)
        {
            var target = new Vector2(
                Mathf.Clamp(-acceleration.z * pitchPerAcceleration, -maxLean, maxLean),
                Mathf.Clamp(car.SidewaysSpeed * rollPerSideSpeed, -maxLean, maxLean));
            lean = Vector2.Lerp(lean, car.IsGrounded ? target : Vector2.zero, 1f - Mathf.Exp(-12f * dt));
            bodyRoot.localRotation = Quaternion.Euler(lean.x, 0f, lean.y);
        }

        void MoveHead(float dt)
        {
            var target = new Vector3(-acceleration.z, 0f, acceleration.x) * headTiltPerAcceleration;
            headTilt.Advance(Vector3.ClampMagnitude(target, maxHeadTilt), dt);
            headStretch.Advance(Vector3.zero, dt);
            // Der Blick in die Kamera soll auch in der Zeitlupe sofort sitzen.
            if (lookDirection is Vector3 look)
                headYaw = Vector3.SignedAngle(Vector3.forward, Vector3.ProjectOnPlane(bodyRoot.InverseTransformDirection(look), Vector3.up), Vector3.up);
            else
                headYaw = Mathf.LerpAngle(headYaw, car.Steer * HeadTurn, 1f - Mathf.Exp(-10f * dt));

            Quaternion tilt = Quaternion.Euler(Vector3.ClampMagnitude(headTilt.Value, 70f));
            float length = NeckLength * Mathf.Clamp(1f + headStretch.Value.y, 0.55f, 3.2f);
            neck.localRotation = Quaternion.Slerp(Quaternion.identity, tilt, 0.7f);
            neck.localScale = new Vector3(1f, length, 1f);
            head.localPosition = neck.localPosition + neck.localRotation * Vector3.up * (length - 0.04f);
            head.localRotation = tilt * Quaternion.Euler(0f, headYaw, 0f) * Quaternion.Euler(-LookUp, 0f, 0f);
        }

        void SquashRing(float dt)
        {
            ringSquash.Advance(Vector3.zero, dt);
            float x = Mathf.Clamp(ringSquash.Value.x, -0.22f, 0.22f), z = Mathf.Clamp(ringSquash.Value.z, -0.22f, 0.22f);
            ring.localScale = new Vector3(1f + x - z * 0.4f, 1f - (x + z) * 0.8f, 1f + z - x * 0.4f);
        }

        /// <summary>Je schneller, desto grimmiger. Bei einem Treffer weit aufgerissen, zwischendurch blinzeln.</summary>
        void MoveLids(float dt)
        {
            surprisedFor = Mathf.Max(0f, surprisedFor - dt);
            if (Time.time > nextBlink + 0.13f) nextBlink = Time.time + Random.Range(1.5f, 4.5f);
            bool blinking = Time.time > nextBlink;
            float pace = Mathf.Clamp01(Mathf.Abs(car.ForwardSpeed) / car.Tuning.maxSpeed);
            float target = surprisedFor > 0f ? -62f : blinking ? 48f : Mathf.Lerp(-22f, 6f, pace);
            lidAngle = Mathf.Lerp(lidAngle, target, 1f - Mathf.Exp(-28f * dt));
            for (int i = 0; i < lids.Length; i++)
                lids[i].localRotation = Quaternion.Euler(lidAngle, 0f, i == 0 ? -8f : 8f);
            if (driver != null) driver.Move(pace, car.Steer, car.IsBoosting || lookDirection != null, surprisedFor > 0f, blinking, dt);
        }
    }
}
