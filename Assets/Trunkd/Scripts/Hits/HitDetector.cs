using System;
using UnityEngine;

namespace Trunkd
{
    /// <summary>Gestreift und Satt sind nur Rempler. Allein der Volltreffer entscheidet die Runde.</summary>
    public enum HitGrade { Graze, Solid, Full }

    /// <summary>Ein Zusammenstoß zweier Autos.</summary>
    public readonly struct Impact
    {
        /// <summary>Wer schneller auf den anderen zugefahren ist.</summary>
        public readonly int Attacker;
        public readonly int Victim;
        public readonly HitGrade Grade;
        public readonly Vector3 Point;
        /// <summary>Waagerecht vom Angreifer zum anderen.</summary>
        public readonly Vector3 Direction;
        /// <summary>Tempo in m/s, mit dem sich beide aufeinander zubewegt haben.</summary>
        public readonly float Speed;

        public Impact(int attacker, int victim, HitGrade grade, Vector3 point, Vector3 direction, float speed)
        {
            Attacker = attacker;
            Victim = victim;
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
        [SerializeField] CarController[] cars;

        TargetZone[] zones;
        CarShield[] shields;
        // Je Paar ein Eintrag, der kleinere Spieler zuerst.
        readonly float[,] lastContact = new float[PlayerSet.Max, PlayerSet.Max];
        readonly float[,] lastReport = new float[PlayerSet.Max, PlayerSet.Max];

        /// <summary>Jeder neue Zusammenstoß, einmal.</summary>
        public event Action<Impact> Impacted;

        /// <summary>Volltreffer: wer ihn gelandet hat und wer getroffen wurde.</summary>
        public event Action<int, int> Hit;

        void Awake()
        {
            zones = Array.ConvertAll(cars, car => car.GetComponent<TargetZone>());
            shields = Array.ConvertAll(cars, car => car.GetComponent<CarShield>());
        }

        void OnEnable()
        {
            for (int one = 0; one < PlayerSet.Max; one++)
                for (int two = 0; two < PlayerSet.Max; two++) lastContact[one, two] = lastReport[one, two] = float.NegativeInfinity;
            foreach (CarController car in cars) car.TouchingCar += OnTouchingCar;
        }

        void OnDisable()
        {
            foreach (CarController car in cars) car.TouchingCar -= OnTouchingCar;
        }

        void OnTouchingCar(CarController car, Collision collision)
        {
            int one = Array.IndexOf(cars, car), two = Array.FindIndex(cars, other => other.Body == collision.rigidbody);
            if (one < 0 || two < 0) return;
            if (one > two) (one, two) = (two, one);

            // Beide Autos melden dieselbe Berührung, darum zählt nur die erste Meldung je Schritt.
            float sinceLast = Time.fixedTime - lastContact[one, two];
            lastContact[one, two] = Time.fixedTime;
            if (sinceLast <= NewContactAfter || collision.contactCount == 0) return;

            bool fullOne = IsFullHit(one, two, collision);
            bool fullTwo = IsFullHit(two, one, collision);
            Report(one, two, collision.GetContact(0).point, fullOne, fullTwo);
            if (fullOne) Hit?.Invoke(one, two);
            if (fullTwo) Hit?.Invoke(two, one);
        }

        void Report(int one, int two, Vector3 point, bool fullOne, bool fullTwo)
        {
            Vector3 fromOneToTwo = Flat(cars[two].transform.position - cars[one].transform.position).normalized;
            float speedOne = Vector3.Dot(cars[one].VelocityBeforeStep, fromOneToTwo);
            float speedTwo = Vector3.Dot(cars[two].VelocityBeforeStep, -fromOneToTwo);
            float closing = speedOne + speedTwo;
            float rubbing = Flat(cars[one].VelocityBeforeStep - cars[two].VelocityBeforeStep).magnitude;
            if (rubbing < FaintestTouch) return;

            bool oneAttacks = fullOne != fullTwo ? fullOne : speedOne >= speedTwo;
            HitGrade grade = fullOne || fullTwo ? HitGrade.Full : closing >= rules.solidHitSpeed ? HitGrade.Solid : HitGrade.Graze;
            if (grade == HitGrade.Graze && Time.fixedTime - lastReport[one, two] < GrazeAgainAfter) return;
            lastReport[one, two] = Time.fixedTime;
            Impacted?.Invoke(oneAttacks
                ? new Impact(one, two, grade, point, fromOneToTwo, closing)
                : new Impact(two, one, grade, point, -fromOneToTwo, closing));
        }

        bool IsFullHit(int attacker, int victim, Collision collision)
        {
            if (shields[victim].IsProtected) return false;
            CarController car = cars[attacker];
            Vector3 velocity = Flat(car.VelocityBeforeStep);
            bool reversing = Vector3.Dot(velocity, car.transform.forward) < 0f;
            if (reversing && !rules.reverseHitsCount) return false;

            if (!zones[victim].IsAimedAtSide(car.Body.position, velocity, out Vector3 inward)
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
