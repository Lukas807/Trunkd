using UnityEngine;

namespace Trunkd
{
    /// <summary>Reine Optik: Räder drehen und lenken, die Karosserie lehnt sich in Kurven und beim Gasgeben.</summary>
    public sealed class CarVisual : MonoBehaviour
    {
        [SerializeField] CarController car;
        [SerializeField] Transform bodyRoot;
        [SerializeField] Transform[] frontWheels;
        [SerializeField] Transform[] rearWheels;
        [SerializeField] float wheelRadius = 0.17f;
        [SerializeField] float maxWheelAngle = 32f;
        [SerializeField] float rollPerSideSpeed = 1.6f;
        [SerializeField] float pitchPerAcceleration = 0.12f;
        [SerializeField] float maxLean = 10f;

        float wheelSpin;
        float wheelAngle;
        float lastForwardSpeed;
        float acceleration;
        Vector2 lean;

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            float forwardSpeed = car.ForwardSpeed;
            float blend = 1f - Mathf.Exp(-12f * dt);

            acceleration = Mathf.Lerp(acceleration, (forwardSpeed - lastForwardSpeed) / dt, blend);
            lastForwardSpeed = forwardSpeed;

            wheelSpin = Mathf.Repeat(wheelSpin + forwardSpeed / wheelRadius * Mathf.Rad2Deg * dt, 360f);
            wheelAngle = Mathf.Lerp(wheelAngle, car.Steer * maxWheelAngle, blend);
            foreach (Transform wheel in frontWheels) wheel.localRotation = Quaternion.Euler(wheelSpin, wheelAngle, 0f);
            foreach (Transform wheel in rearWheels) wheel.localRotation = Quaternion.Euler(wheelSpin, 0f, 0f);

            var targetLean = new Vector2(
                Mathf.Clamp(-acceleration * pitchPerAcceleration, -maxLean, maxLean),
                Mathf.Clamp(car.SidewaysSpeed * rollPerSideSpeed, -maxLean, maxLean));
            lean = Vector2.Lerp(lean, car.IsGrounded ? targetLean : Vector2.zero, blend);
            bodyRoot.localRotation = Quaternion.Euler(lean.x, 0f, lean.y);
        }
    }
}
