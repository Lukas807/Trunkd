using System;
using UnityEngine;

namespace Trunkd
{
    /// <summary>
    /// Meldet, wenn ein Auto das andere seitlich im hinteren Bereich rammt, vorwärts mit der Front oder rückwärts mit dem Heck.
    /// Es zählt das Tempo beim Auftreffen. Wer zu langsam war, muss neu ansetzen statt nur weiterzuschieben.
    /// </summary>
    public sealed class HitDetector : MonoBehaviour
    {
        const float LowestHeight = -1f;
        const float NewContactAfter = 0.1f;

        [SerializeField] MatchRules rules;
        [SerializeField] CarController[] cars = new CarController[2];

        readonly float[] lastContact = new float[2];
        TargetZone[] zones;
        CarShield[] shields;

        /// <summary>Nennt den Spieler (0 oder 1), der den Treffer gelandet hat.</summary>
        public event Action<int> Hit;

        void Awake()
        {
            zones = Array.ConvertAll(cars, car => car.GetComponent<TargetZone>());
            shields = Array.ConvertAll(cars, car => car.GetComponent<CarShield>());
        }

        void OnEnable()
        {
            Array.Fill(lastContact, float.NegativeInfinity);
            foreach (CarController car in cars) car.TouchingCar += OnTouchingCar;
        }

        void OnDisable()
        {
            foreach (CarController car in cars) car.TouchingCar -= OnTouchingCar;
        }

        void OnTouchingCar(CarController driver, Collision collision)
        {
            int attacker = Array.IndexOf(cars, driver);
            float forwardSpeed = Vector3.Dot(driver.VelocityBeforeStep, driver.transform.forward);
            bool reversing = forwardSpeed < 0f;
            if (reversing && !rules.reverseHitsCount) return;
            if (!TouchesTarget(attacker, reversing, collision)) return;

            bool isNewContact = Time.fixedTime - lastContact[attacker] > NewContactAfter;
            lastContact[attacker] = Time.fixedTime;
            if (!isNewContact || shields[1 - attacker].IsProtected) return;
            if (cars[1 - attacker].transform.position.y < LowestHeight) return;

            if (Mathf.Abs(forwardSpeed) >= rules.minHitSpeed) Hit?.Invoke(attacker);
        }

        bool TouchesTarget(int attacker, bool reversing, Collision collision)
        {
            Vector3 heading = cars[attacker].transform.forward * (reversing ? -1f : 1f);
            for (int i = 0; i < collision.contactCount; i++)
            {
                Vector3 point = collision.GetContact(i).point;
                bool leadingEnd = reversing ? zones[attacker].IsTail(point) : zones[attacker].IsFront(point);
                if (leadingEnd
                    && zones[1 - attacker].IsRearSide(point, out Vector3 inward)
                    && Vector3.Angle(heading, inward) <= rules.maxHitAngle)
                    return true;
            }
            return false;
        }
    }
}
