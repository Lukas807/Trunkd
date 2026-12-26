using UnityEngine;

namespace Trunkd
{
    /// <summary>
    /// Stellt Autos zu Rundenbeginn auf. Als Sicherheitsnetz holt es ein Auto zurück, das doch hinter die Bande gerät,
    /// auf den Startplatz, der am weitesten von allen Gegnern entfernt ist.
    /// </summary>
    public sealed class CarRespawner : MonoBehaviour
    {
        [SerializeField] MatchRules rules;
        [SerializeField] CarController[] cars;
        [SerializeField] Maps maps;
        [SerializeField] ArenaShrinker arena;

        float[] waiting;
        CarShield[] shields;

        void Awake()
        {
            waiting = new float[cars.Length];
            shields = System.Array.ConvertAll(cars, car => car.GetComponent<CarShield>());
        }

        /// <summary>Stellt diese Spieler der Reihe nach auf, alle anderen Autos verschwinden.</summary>
        public void PlaceAtStart(PlayerSet players)
        {
            int place = 0;
            for (int i = 0; i < cars.Length; i++)
            {
                waiting[i] = 0f;
                cars[i].gameObject.SetActive(players.Contains(i));
                if (!players.Contains(i)) continue;
                Place(cars[i], maps.Current.spawnPoints[place]);
                cars[i].GetComponent<CarPose>().DropIn(0.12f * place);
                shields[i].Clear();
                place++;
            }
        }

        void FixedUpdate()
        {
            for (int i = 0; i < cars.Length; i++)
            {
                if (!cars[i].IsDriving || !arena.IsOutside(cars[i].transform.position))
                {
                    waiting[i] = 0f;
                    continue;
                }

                waiting[i] += Time.fixedDeltaTime;
                if (waiting[i] < rules.respawnDelay) continue;
                waiting[i] = 0f;
                Place(cars[i], FarthestFromOthers(i));
                shields[i].Protect(rules.protectionTime);
            }
        }

        Transform FarthestFromOthers(int player)
        {
            Transform best = null;
            float most = -1f;
            foreach (Transform point in maps.Current.spawnPoints)
            {
                float nearest = float.PositiveInfinity;
                for (int i = 0; i < cars.Length; i++)
                    if (i != player && cars[i].IsDriving) nearest = Mathf.Min(nearest, (point.position - cars[i].transform.position).sqrMagnitude);
                if (nearest <= most) continue;
                most = nearest;
                best = point;
            }
            return best;
        }

        static void Place(CarController car, Transform point) => car.ResetTo(point.position, point.rotation);
    }
}
