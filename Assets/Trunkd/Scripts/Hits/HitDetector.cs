using System;
using UnityEngine;

namespace Trunkd
{
    /// <summary>
    /// Meldet, wenn ein Auto das andere mit der Front seitlich im hinteren Bereich rammt.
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
            if (!TouchesTarget(attacker, collision)) return;

            bool isNewContact = Time.fixedTime - lastContact[attacker] > NewContactAfter;
            lastContact[attacker] = Time.fixedTime;
            if (!isNewContact || shields[1 - attacker].IsProtected) return;
            if (cars[1 - attacker].transform.position.y < LowestHeight) return;

            float impactSpeed = Vector3.Dot(driver.VelocityBeforeStep, driver.transform.forward);
            if (impactSpeed >= rules.minHitSpeed) Hit?.Invoke(attacker);
        }

        bool TouchesTarget(int attacker, Collision collision)
        {
            Vector3 heading = cars[attacker].transform.forward;
            for (int i = 0; i < collision.contactCount; i++)
            {
                Vector3 point = collision.GetContact(i).point;
                if (zones[attacker].IsFront(point)
                    && zones[1 - attacker].IsRearSide(point, out Vector3 inward)
                    && Vector3.Angle(heading, inward) <= rules.maxHitAngle)
                    return true;
            }
            return false;
        }
    }
}
