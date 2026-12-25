using UnityEngine;

namespace Trunkd
{
    /// <summary>
    /// Die sichtbare Bande aus einzelnen Teilen. Sie rückt mit dem schrumpfenden Rand nach innen und hüpft, wo jemand dagegenfährt.
    /// Wird es zu eng, schrumpft jedes zweite Teil, damit alle nebeneinander passen.
    /// </summary>
    public sealed class BlockRing : MonoBehaviour
    {
        const float HopTime = 0.45f;

        [SerializeField] ArenaMap map;
        [SerializeField] Transform[] blocks;
        [Tooltip("So weit liegt die Mitte der Teile hinter dem Rand.")]
        [SerializeField] float offset = 0.85f;
        [SerializeField] float hopReach = 5f;
        [Tooltip("An: Die Teile erscheinen erst, wenn die Arena schrumpft.")]
        [SerializeField] bool onlyWhenShrinking;

        Vector3[] places;
        Vector3[] outwards;
        Quaternion[] turns;
        float[] hopLeft;
        float[] hopHeight;

        void Awake()
        {
            places = new Vector3[blocks.Length];
            outwards = new Vector3[blocks.Length];
            for (int i = 0; i < blocks.Length; i++)
            {
                Vector2 point = map.outline.PointAt((float)i / blocks.Length, out Vector2 outward);
                places[i] = new Vector3(point.x, 0f, point.y);
                outwards[i] = new Vector3(outward.x, 0f, outward.y);
            }
            turns = System.Array.ConvertAll(blocks, block => block.localRotation);
            hopLeft = new float[blocks.Length];
            hopHeight = new float[blocks.Length];
        }

        void OnEnable() => map.wall.Hit += OnWallHit;
        void OnDisable() => map.wall.Hit -= OnWallHit;

        void OnWallHit(CarController _, Vector3 point, float speed)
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
            float squeezed = Mathf.Clamp01(2f * map.Size - 1f);
            float arrived = onlyWhenShrinking ? Mathf.Clamp01((1f - map.Size) * 60f) : 1f;
            for (int i = 0; i < blocks.Length; i++)
            {
                hopLeft[i] = Mathf.Max(0f, hopLeft[i] - Time.deltaTime);
                float p = 1f - hopLeft[i] / HopTime;
                float hop = hopHeight[i] * Mathf.Sin(p * Mathf.PI) + (1f - arrived) * 6f;
                blocks[i].localPosition = places[i] * map.Size + outwards[i] * offset + Vector3.up * hop;
                blocks[i].localRotation = turns[i] * Quaternion.Euler(-14f * hop, 0f, 0f);
                blocks[i].localScale = Vector3.one * ((i % 2 == 0 ? 1f : squeezed) * arrived);
            }
        }
    }
}
