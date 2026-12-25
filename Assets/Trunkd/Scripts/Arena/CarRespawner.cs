using UnityEngine;

namespace Trunkd
{
    /// <summary>
    /// Stellt Autos zu Rundenbeginn auf. Als Sicherheitsnetz holt es ein Auto zurück, das doch hinter die Bande gerät,
    /// auf den Startplatz, der am weitesten vom Gegner entfernt ist.
    /// </summary>
    public sealed class CarRespawner : MonoBehaviour
    {
        [SerializeField] MatchRules rules;
        [SerializeField] CarController[] cars = new CarController[2];
        [Tooltip("Mögliche Startplätze. Die ersten beiden gelten zu Rundenbeginn für Spieler 1 und 2.")]
        [SerializeField] Transform[] spawnPoints;
        [SerializeField] ArenaShrinker arena;

        float[] waiting;
        CarShield[] shields;

        void Awake()
        {
            waiting = new float[cars.Length];
            shields = System.Array.ConvertAll(cars, car => car.GetComponent<CarShield>());
        }

        public void PlaceAtStart()
        {
            for (int i = 0; i < cars.Length; i++)
            {
                waiting[i] = 0f;
                Place(cars[i], spawnPoints[i]);
                shields[i].Clear();
            }
        }

        void FixedUpdate()
        {
            for (int i = 0; i < cars.Length; i++)
            {
                if (!arena.IsOutside(cars[i].transform.position))
                {
                    waiting[i] = 0f;
                    continue;
                }

                waiting[i] += Time.fixedDeltaTime;
                if (waiting[i] < rules.respawnDelay) continue;
                waiting[i] = 0f;
                Place(cars[i], FarthestFrom(cars[1 - i].transform.position));
                shields[i].Protect(rules.protectionTime);
            }
        }

        Transform FarthestFrom(Vector3 opponent)
        {
            Transform best = spawnPoints[0];
            foreach (Transform point in spawnPoints)
                if ((point.position - opponent).sqrMagnitude > (best.position - opponent).sqrMagnitude) best = point;
            return best;
        }

        static void Place(CarController car, Transform point) => car.ResetTo(point.position, point.rotation);
    }
}
