using UnityEngine;

namespace Trunkd
{
    /// <summary>
    /// Bewegt nur das Aussehen des Autos: Größe, Hüpfhöhe und Drehung beim Freudentanz und das Hereinplumpsen zu Rundenbeginn.
    /// Rührt keine Physik an.
    /// </summary>
    public sealed class CarPose : MonoBehaviour
    {
        const float DropHeight = 9f;
        const float FallTime = 0.32f;
        const float SettleTime = 0.42f;

        [SerializeField] Transform visual;

        /// <summary>Sekunden seit Beginn des Hereinplumpsens, negativ = wartet noch in der Luft.</summary>
        float dropTime = float.PositiveInfinity;

        public Vector3 Scale => visual.localScale;

        /// <summary>Ist gerade auf dem Boden angekommen.</summary>
        public event System.Action<CarPose> Dropped;

        /// <param name="height">Meter über der Straße</param>
        /// <param name="turn">Drehung um die Hochachse in Grad</param>
        /// <param name="squash">0 = normal, 0,3 = 30 % platter und breiter</param>
        public void Set(float height, float turn, float squash)
        {
            dropTime = float.PositiveInfinity;
            Apply(height, turn, squash);
        }

        void Apply(float height, float turn, float squash)
        {
            visual.localPosition = Vector3.up * height;
            visual.localRotation = Quaternion.Euler(0f, turn, 0f);
            visual.localScale = new Vector3(1f + squash * 0.5f, 1f - squash, 1f + squash * 0.5f);
        }

        public void Restore() => Set(0f, 0f, 0f);

        public void DropIn(float delay)
        {
            dropTime = -delay;
            Apply(DropHeight, 0f, 0f);
        }

        void Update()
        {
            if (dropTime > FallTime + SettleTime) return;
            float before = dropTime;
            dropTime += Time.deltaTime;
            if (dropTime <= FallTime)
            {
                float fall = Mathf.Clamp01(dropTime / FallTime);
                Apply(DropHeight * (1f - fall * fall), 0f, -0.12f * fall);
                return;
            }
            if (before <= FallTime) Dropped?.Invoke(this);
            float p = Mathf.Clamp01((dropTime - FallTime) / SettleTime);
            if (p >= 1f) Restore();
            else Apply(0f, 0f, 0.42f * Mathf.Cos(p * Mathf.PI * 3f) * (1f - p) * (1f - p));
        }
    }
}
