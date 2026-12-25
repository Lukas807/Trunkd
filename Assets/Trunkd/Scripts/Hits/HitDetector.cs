using System;
using UnityEngine;

namespace Trunkd
{
    /// <summary>Gestreift und Satt sind nur Rempler. Allein der Volltreffer entscheidet die Runde.</summary>
    public enum HitGrade { Graze, Solid, Full }

    /// <summary>Ein Zusammenstoß der beiden Autos.</summary>
    public readonly struct Impact
    {
        /// <summary>Wer schneller auf den anderen zugefahren ist.</summary>
        public readonly int Attacker;
        public readonly HitGrade Grade;
        public readonly Vector3 Point;
        /// <summary>Waagerecht vom Angreifer zum anderen.</summary>
        public readonly Vector3 Direction;
        /// <summary>Tempo in m/s, mit dem sich beide aufeinander zubewegt haben.</summary>
        public readonly float Speed;

        public Impact(int attacker, HitGrade grade, Vector3 point, Vector3 direction, float speed)
        {
            Attacker = attacker;
            Grade = grade;
            Point = point;
            Direction = direction;
            Speed = speed;
        }
    }

    /// <summary>
    /// Bewertet jeden Zusammenstoß im ersten Moment der Berührung. Ein Volltreffer ist es nur,
    /// wenn ein Auto mit Schwung und ziemlich gerade in die Seite des anderen fährt. Heck und Nase zählen nie.
    /// Wer zu langsam war, muss neu ansetzen statt weiterzuschieben.
    /// </summary>
    public sealed class HitDetector : MonoBehaviour
    {
        const float NewContactAfter = 0.1f;
        const float FaintestTouch = 1.5f;
        /// <summary>Aneinander entlangrutschen soll nicht dauernd neu als gestreift zählen.</summary>
        const float GrazeAgainAfter = 0.5f;

        [SerializeField] MatchRules rules;
        [SerializeField] CarController[] cars = new CarController[2];

        TargetZone[] zones;
        CarShield[] shields;
        float lastContact;
        float lastReport;

        /// <summary>Jeder neue Zusammenstoß, einmal.</summary>
        public event Action<Impact> Impacted;

        /// <summary>Volltreffer. Nennt den Spieler (0 oder 1), der ihn gelandet hat.</summary>
        public event Action<int> Hit;

        void Awake()
        {
            zones = Array.ConvertAll(cars, car => car.GetComponent<TargetZone>());
            shields = Array.ConvertAll(cars, car => car.GetComponent<CarShield>());
        }

        void OnEnable()
        {
            lastContact = lastReport = float.NegativeInfinity;
            foreach (CarController car in cars) car.TouchingCar += OnTouchingCar;
        }

        void OnDisable()
        {
            foreach (CarController car in cars) car.TouchingCar -= OnTouchingCar;
        }

        void OnTouchingCar(CarController _, Collision collision)
        {
            // Beide Autos melden dieselbe Berührung, darum zählt nur die erste Meldung je Schritt.
            float sinceLast = Time.fixedTime - lastContact;
            lastContact = Time.fixedTime;
            if (sinceLast <= NewContactAfter || collision.contactCount == 0) return;

            bool fullOne = IsFullHit(0, collision);
            bool fullTwo = IsFullHit(1, collision);
            Report(collision.GetContact(0).point, fullOne, fullTwo);
            if (fullOne) Hit?.Invoke(0);
            if (fullTwo) Hit?.Invoke(1);
        }

        void Report(Vector3 point, bool fullOne, bool fullTwo)
        {
            Vector3 fromOneToTwo = Flat(cars[1].transform.position - cars[0].transform.position).normalized;
            float speedOne = Vector3.Dot(cars[0].VelocityBeforeStep, fromOneToTwo);
            float speedTwo = Vector3.Dot(cars[1].VelocityBeforeStep, -fromOneToTwo);
            float closing = speedOne + speedTwo;
            float rubbing = Flat(cars[0].VelocityBeforeStep - cars[1].VelocityBeforeStep).magnitude;
            if (rubbing < FaintestTouch) return;

            int attacker = fullOne != fullTwo ? (fullOne ? 0 : 1) : speedOne >= speedTwo ? 0 : 1;
            HitGrade grade = fullOne || fullTwo ? HitGrade.Full : closing >= rules.solidHitSpeed ? HitGrade.Solid : HitGrade.Graze;
            if (grade == HitGrade.Graze && Time.fixedTime - lastReport < GrazeAgainAfter) return;
            lastReport = Time.fixedTime;
            Impacted?.Invoke(new Impact(attacker, grade, point, attacker == 0 ? fromOneToTwo : -fromOneToTwo, closing));
        }

        bool IsFullHit(int attacker, Collision collision)
        {
            if (shields[1 - attacker].IsProtected) return false;
            CarController car = cars[attacker];
            Vector3 velocity = Flat(car.VelocityBeforeStep);
            bool reversing = Vector3.Dot(velocity, car.transform.forward) < 0f;
            if (reversing && !rules.reverseHitsCount) return false;

            if (!zones[1 - attacker].IsAimedAtSide(car.Body.position, velocity, out Vector3 inward)
                || Vector3.Angle(velocity, inward) > rules.maxHitAngle
                || Vector3.Dot(velocity, inward) < rules.minHitSpeed)
                return false;

            for (int i = 0; i < collision.contactCount; i++)
            {
                Vector3 point = collision.GetContact(i).point;
                if (reversing ? zones[attacker].IsTail(point) : zones[attacker].IsFront(point)) return true;
            }
            return false;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
