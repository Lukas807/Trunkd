using UnityEngine;

namespace Trunkd
{
    /// <summary>Lässt die Toastscheiben hüpfen: ab und zu von allein und immer, wenn jemand gegen den Toaster fährt.</summary>
    public sealed class Toaster : MonoBehaviour
    {
        [SerializeField] Bumper bumper;
        [SerializeField] Transform[] slices;
        [SerializeField] float height = 5f;
        [SerializeField] float airTime = 0.9f;
        [SerializeField] float everySeconds = 6f;

        Vector3[] rest;
        float time;

        void Awake() => rest = System.Array.ConvertAll(slices, slice => slice.localPosition);
        void OnEnable() => bumper.Popped += OnPopped;
        void OnDisable() => bumper.Popped -= OnPopped;
        void OnPopped(Bumper _, Vector3 __) => time = 0f;

        void Update()
        {
            time += Time.deltaTime;
            if (time > everySeconds) time = 0f;
            for (int i = 0; i < slices.Length; i++)
            {
                // Die zweite Scheibe springt etwas später und niedriger.
                float p = Mathf.Clamp01((time - 0.09f * i) / airTime);
                float hop = 4f * p * (1f - p) * height * (i == 0 ? 1f : 0.72f);
                slices[i].localPosition = rest[i] + Vector3.up * hop;
                slices[i].localRotation = Quaternion.Euler(0f, 0f, (i == 0 ? 14f : -20f) * Mathf.Sin(p * Mathf.PI * 2f));
            }
        }
    }
}
