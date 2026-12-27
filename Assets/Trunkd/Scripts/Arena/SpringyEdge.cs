using UnityEngine;

namespace Trunkd
{
    /// <summary>Fester Rand, der nicht zur Bande gehört, etwa Teigrand oder Billardkissen. Er federt genauso.</summary>
    public sealed class SpringyEdge : MonoBehaviour
    {
        [SerializeField] ArenaWall wall;

        void OnCollisionEnter(Collision collision) => wall.Touch(collision);
    }
}
