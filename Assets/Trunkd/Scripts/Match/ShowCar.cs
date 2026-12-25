using UnityEngine;

namespace Trunkd
{
    /// <summary>Scooter samt Figur auf der Menübühne: federt vor sich hin, ab und zu wird gejubelt.</summary>
    public sealed class ShowCar : MonoBehaviour
    {
        [SerializeField] Transform body;
        [SerializeField] Transform ring;
        [SerializeField] Transform head;
        [SerializeField] Transform key;
        [SerializeField] Driver driver;
        [SerializeField] float offset;

        float joy;

        void Update()
        {
            float time = Time.time + offset, dt = Time.deltaTime;
            bool cheering = Mathf.Repeat(time, 5.2f) > 3.7f;
            joy = Mathf.MoveTowards(joy, cheering ? 1f : 0f, dt * 4f);
            float beat = Mathf.Sin(time * Mathf.Lerp(2.6f, 11f, joy)), hop = Mathf.Abs(beat) * Mathf.Lerp(0.04f, 0.2f, joy);
            body.localPosition = Vector3.up * hop;
            body.localRotation = Quaternion.Euler(beat * 1.5f, 0f, Mathf.Sin(time * 1.7f) * Mathf.Lerp(1.5f, 4f, joy));
            ring.localScale = new Vector3(1f + hop * 0.12f, 1f - hop * 0.25f, 1f + hop * 0.12f);
            head.localRotation = Quaternion.Euler(-9f + Mathf.Sin(time * 2.1f) * 4f, Mathf.Sin(time * 0.9f) * 14f, Mathf.Sin(time * 1.3f) * 7f);
            key.localRotation = Quaternion.Euler(0f, 0f, time * Mathf.Lerp(60f, 420f, joy));
            bool blinking = Mathf.Repeat(time * 0.37f, 1f) > 0.955f;
            driver.Move(0.35f, Mathf.Sin(time * 0.8f) * 0.5f, cheering, false, blinking, dt);
        }
    }
}
