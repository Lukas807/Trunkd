using UnityEngine;

namespace Trunkd
{
    /// <summary>
    /// Die Bauklötze rund um den Teppich. Sie rücken mit der schrumpfenden Bande nach innen und hüpfen, wo jemand dagegenfährt.
    /// Wird der Kreis zu eng, schrumpft jeder zweite Klotz, damit alle nebeneinander passen.
    /// </summary>
    public sealed class BlockRing : MonoBehaviour
    {
        const float HopTime = 0.45f;

        [SerializeField] ArenaShrinker arena;
        [SerializeField] ArenaWall wall;
        [SerializeField] Transform[] blocks;
        [Tooltip("Abstand der Klötze von der Mitte bei voller Arena.")]
        [SerializeField] float radius = 16.85f;
        [SerializeField] float hopReach = 5f;

        Vector3[] directions;
        Quaternion[] turns;
        float[] hopLeft;
        float[] hopHeight;

        void Awake()
        {
            directions = System.Array.ConvertAll(blocks, block => block.localPosition.normalized);
            turns = System.Array.ConvertAll(blocks, block => block.localRotation);
            hopLeft = new float[blocks.Length];
            hopHeight = new float[blocks.Length];
        }

        void OnEnable() => wall.Hit += OnWallHit;
        void OnDisable() => wall.Hit -= OnWallHit;

        void OnWallHit(Vector3 point, float speed)
        {
            for (int i = 0; i < blocks.Length; i++)
            {
                float near = 1f - Vector3.Distance(blocks[i].position, point) / hopReach;
                if (near <= 0f) continue;
                hopLeft[i] = HopTime;
                hopHeight[i] = near * Mathf.Lerp(0.2f, 1f, speed / 15f);
            }
        }

        void LateUpdate()
        {
            // Der Rand liegt innen an den Klötzen, darum bleibt ihre halbe Breite beim Schrumpfen gleich.
            float edge = radius - 0.85f;
            float squeezed = Mathf.Clamp01(2f * arena.Size - 1f);
            for (int i = 0; i < blocks.Length; i++)
            {
                hopLeft[i] = Mathf.Max(0f, hopLeft[i] - Time.deltaTime);
                float p = 1f - hopLeft[i] / HopTime;
                float hop = hopHeight[i] * Mathf.Sin(p * Mathf.PI);
                blocks[i].localPosition = directions[i] * (edge * arena.Size + 0.85f) + Vector3.up * hop;
                blocks[i].localRotation = turns[i] * Quaternion.Euler(-14f * hop, 0f, 0f);
                blocks[i].localScale = Vector3.one * (i % 2 == 0 ? 1f : squeezed);
            }
        }
    }
}
