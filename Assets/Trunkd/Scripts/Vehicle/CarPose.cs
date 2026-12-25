using UnityEngine;

namespace Trunkd
{
    /// <summary>Verformt das Auto für die Treffer-Szene: Größe, Quetschung und Kofferraumklappe. Rührt keine Physik an.</summary>
    public sealed class CarPose : MonoBehaviour
    {
        [SerializeField] Transform visual;
        [SerializeField] Transform lid;
        [Tooltip("Ort im Kofferraum, an dem das kleine Auto landet.")]
        [SerializeField] Transform trunkSpot;
        [SerializeField] float openAngle = 68f;

        public Vector3 TrunkPosition => trunkSpot.position;

        public Vector3 Scale
        {
            get => visual.localScale;
            set => visual.localScale = value;
        }

        /// <param name="open">0 = zu, 1 = normal offen, darüber = aufgesprengt</param>
        public void SetLid(float open) => lid.localRotation = Quaternion.Euler(openAngle * open, 0f, 0f);

        public void Restore()
        {
            Scale = Vector3.one;
            SetLid(1f);
        }
    }
}
