using System;
using UnityEngine;

namespace Trunkd
{
    /// <summary>
    /// Meldet, wenn ein Auto regelgerecht in den Kofferraum des anderen fährt.
    /// Geprüft wird nur der Moment, in dem die Nase eintaucht. Wer zu langsam war, muss erst wieder heraus.
    /// </summary>
    [DefaultExecutionOrder(-10)] // vor CarController, solange dort noch das Tempo vor dem Aufprall steht
    public sealed class TrunkHitDetector : MonoBehaviour
    {
        const float LowestHeight = -1f;

        [SerializeField] MatchRules rules;
        [SerializeField] CarController[] cars = new CarController[2];

        readonly bool[] noseInside = new bool[2];
        TrunkZone[] zones;
        CarShield[] shields;

        /// <summary>Nennt den Spieler (0 oder 1), der hineingefahren ist.</summary>
        public event Action<int> TrunkHit;

        void Awake()
        {
            zones = Array.ConvertAll(cars, car => car.GetComponent<TrunkZone>());
            shields = Array.ConvertAll(cars, car => car.GetComponent<CarShield>());
        }

        void OnEnable() => Array.Clear(noseInside, 0, noseInside.Length);

        void FixedUpdate()
        {
            for (int attacker = 0; attacker < cars.Length; attacker++)
            {
                bool inside = zones[1 - attacker].Contains(zones[attacker].NosePosition);
                bool justEntered = inside && !noseInside[attacker];
                noseInside[attacker] = inside;
                if (justEntered && IsValidHit(attacker)) TrunkHit?.Invoke(attacker);
            }
        }

        bool IsValidHit(int attacker)
        {
            CarController driver = cars[attacker];
            CarController victim = cars[1 - attacker];
            if (shields[1 - attacker].IsProtected) return false;
            if (driver.transform.position.y < LowestHeight || victim.transform.position.y < LowestHeight) return false;
            if (Vector3.Angle(driver.transform.forward, victim.transform.forward) > rules.maxHitAngle) return false;

            float speedBeforeImpact = Vector3.Dot(driver.VelocityBeforeStep, driver.transform.forward);
            return Mathf.Max(driver.ForwardSpeed, speedBeforeImpact) >= rules.minHitSpeed;
        }
    }
}
