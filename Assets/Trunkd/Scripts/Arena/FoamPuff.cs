using System;
using UnityEngine;

namespace Trunkd
{
    /// <summary>Schaumberg ohne Kollision. Wer hindurchfährt, lässt ihn platzen, danach wächst er nach.</summary>
    public sealed class FoamPuff : MonoBehaviour
    {
        [SerializeField] ArenaMap map;
        [SerializeField] float radius = 2.4f;
        [SerializeField] float regrowAfter = 5f;

        float gone;
        float size = 1f;

        public event Action<Vector3> Popped;

        public void Restore()
        {
            gone = 0f;
            size = 1f;
            transform.localScale = Vector3.one;
        }

        void Update()
        {
            gone = Mathf.Max(0f, gone - Time.deltaTime);
            size = Mathf.MoveTowards(size, gone > 0f ? 0f : 1f, Time.deltaTime * (gone > 0f ? 9f : 1.2f));
            float breath = 1f + 0.03f * Mathf.Sin(Time.time * 2f + transform.position.x);
            transform.localScale = Vector3.one * (Mathf.Max(0.001f, size) * breath);
            if (gone > 0f || size < 0.8f) return;

            foreach (CarController car in map.Cars)
            {
                Vector3 offset = car.transform.position - transform.position;
                offset.y = 0f;
                if (offset.sqrMagnitude > radius * radius) continue;
                gone = regrowAfter;
                Popped?.Invoke(transform.position);
                return;
            }
        }
    }
}
