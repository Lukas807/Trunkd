using UnityEngine;

namespace Trunkd
{
    /// <summary>
    /// Loser Sand bremst, festgefahrener nicht. Rund um die Burg liegt schon eine feste Spur,
    /// und jedes Auto walzt hinter sich eine neue. Zu Rundenbeginn ist alles wieder glatt gezogen.
    /// </summary>
    public sealed class SandField : MonoBehaviour
    {
        const int Cells = 72;
        const float CellSize = 0.75f;

        [Tooltip("Höchsttempo im losen Sand als Anteil.")]
        [Range(0.3f, 1f)] [SerializeField] float looseSpeed = 0.7f;
        [Tooltip("Halbachsen der fertigen Spur um die Burg.")]
        [SerializeField] Vector2 lane = new Vector2(16.5f, 10.75f);
        [SerializeField] float laneHalfWidth = 2.1f;
        [Tooltip("Wie fest der Sand nach einmal Drüberfahren ist.")]
        [Range(0f, 1f)] [SerializeField] float packedPerPass = 0.8f;

        readonly float[] packed = new float[Cells * Cells];

        public void Smooth()
        {
            for (int i = 0; i < packed.Length; i++)
            {
                var point = new Vector2(i % Cells - Cells / 2 + 0.5f, i / Cells - Cells / 2 + 0.5f) * CellSize;
                var scaled = new Vector2(point.x / lane.x, point.y / lane.y);
                float size = scaled.magnitude;
                bool onLane = size > 0.01f && point.magnitude * Mathf.Abs(1f - 1f / size) < laneHalfWidth;
                packed[i] = onLane ? 1f : 0f;
            }
        }

        public float PackedAt(Vector3 point) => TryIndex(point, out int index) ? packed[index] : 0f;

        /// <summary>Walzt die Stelle hinter einem fahrenden Auto fest.</summary>
        public void Pack(Vector3 behindCar)
        {
            for (int x = -1; x <= 1; x++)
                for (int z = -1; z <= 1; z++)
                    if (TryIndex(behindCar + new Vector3(x, 0f, z) * CellSize, out int index)) packed[index] = Mathf.Max(packed[index], packedPerPass);
        }

        public void Affect(ref GroundFeel feel, Vector3 point)
        {
            float firm = PackedAt(point);
            feel.Speed *= Mathf.Lerp(looseSpeed, 1f, firm);
            feel.Grip *= Mathf.Lerp(0.75f, 1f, firm);
            feel.IsLoose = firm < 0.5f;
        }

        static bool TryIndex(Vector3 point, out int index)
        {
            int x = Mathf.FloorToInt(point.x / CellSize) + Cells / 2, z = Mathf.FloorToInt(point.z / CellSize) + Cells / 2;
            index = z * Cells + x;
            return x >= 0 && z >= 0 && x < Cells && z < Cells;
        }
    }
}
