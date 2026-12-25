using UnityEngine;

namespace Trunkd
{
    /// <summary>Holt abgestürzte Autos nach kurzer Pause auf den Startplatz zurück, der am weitesten vom Gegner liegt.</summary>
    public sealed class CarRespawner : MonoBehaviour
    {
        [SerializeField] CarController[] cars = new CarController[2];
        [Tooltip("Mögliche Startplätze. Die ersten beiden gelten zu Rundenbeginn für Spieler 1 und 2.")]
        [SerializeField] Transform[] spawnPoints;
        [Tooltip("Unterhalb dieser Höhe gilt ein Auto als abgestürzt.")]
        [SerializeField] float fallHeight = -3f;
        [SerializeField] float respawnDelay = 1.5f;

        float[] waiting;

        void Awake() => waiting = new float[cars.Length];

        void Start()
        {
            for (int i = 0; i < cars.Length; i++) Place(cars[i], spawnPoints[i]);
        }

        void FixedUpdate()
        {
            for (int i = 0; i < cars.Length; i++)
            {
                if (cars[i].transform.position.y > fallHeight)
                {
                    waiting[i] = 0f;
                    continue;
                }

                waiting[i] += Time.fixedDeltaTime;
                if (waiting[i] < respawnDelay) continue;
                waiting[i] = 0f;
                Place(cars[i], FarthestFrom(cars[1 - i].transform.position));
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
