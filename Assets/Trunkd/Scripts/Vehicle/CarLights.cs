using UnityEngine;

namespace Trunkd
{
    /// <summary>Scheinwerfer für dunkle Spielfelder.</summary>
    public sealed class CarLights : MonoBehaviour
    {
        [SerializeField] Light[] beams;

        public void Set(bool on)
        {
            foreach (Light beam in beams) beam.enabled = on;
        }
    }
}
