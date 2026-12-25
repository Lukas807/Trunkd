using UnityEngine;

namespace Trunkd
{
    /// <summary>Goldener Aufziehschlüssel zum Einsammeln. Zeigt nur an, ob er da ist, das Einsammeln regelt <see cref="KeyField"/>.</summary>
    public sealed class WindupKey : MonoBehaviour
    {
        [SerializeField] Transform key;
        [SerializeField] Transform halo;

        float size = 1f;

        public bool IsThere { get; private set; } = true;
        /// <summary>So viele Sekunden dauert es noch, bis er wiederkommt.</summary>
        public float ReturnsIn { get; set; }

        public void Set(bool isThere)
        {
            IsThere = isThere;
            ReturnsIn = 0f;
        }

        void Update()
        {
            float time = Time.time + transform.position.x;
            size = Mathf.MoveTowards(size, IsThere ? 1f : 0f, Time.deltaTime * (IsThere ? 3f : 9f));
            key.localPosition = Vector3.up * (1.35f + 0.18f * Mathf.Sin(time * 2.6f));
            key.localRotation = Quaternion.Euler(-32f, time * 130f, 0f);
            key.localScale = Vector3.one * Mathf.Max(0.001f, size);
            halo.localScale = Vector3.one * Mathf.Max(0.001f, size * (1f + 0.07f * Mathf.Sin(time * 5f)));
        }
    }
}
