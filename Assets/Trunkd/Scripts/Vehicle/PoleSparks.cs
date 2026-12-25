using UnityEngine;

namespace Trunkd
{
    /// <summary>Funken an der Stromstange: ab und zu beim Fahren, viele beim Rempler.</summary>
    public sealed class PoleSparks : MonoBehaviour
    {
        [SerializeField] CarController car;
        [SerializeField] ParticleSystem sparks;
        [Tooltip("Knistern pro Sekunde bei voller Fahrt.")]
        [SerializeField] float cracklesPerSecond = 1.4f;

        void OnEnable() => car.Bumped += OnBumped;
        void OnDisable() => car.Bumped -= OnBumped;

        void OnBumped(float speed) => sparks.Emit(Mathf.RoundToInt(Mathf.Lerp(6f, 26f, speed / 15f)));

        void Update()
        {
            if (!car.enabled) return;
            float pace = Mathf.Abs(car.ForwardSpeed) / car.Tuning.maxSpeed;
            if (Random.value < pace * cracklesPerSecond * Time.deltaTime) sparks.Emit(Random.Range(3, 7));
        }
    }
}
