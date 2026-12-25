using UnityEngine;

namespace Trunkd
{
    /// <summary>Bewegt nur das Aussehen des Autos für den Freudentanz: Größe, Hüpfhöhe und Drehung. Rührt keine Physik an.</summary>
    public sealed class CarPose : MonoBehaviour
    {
        [SerializeField] Transform visual;

        public Vector3 Scale => visual.localScale;

        /// <param name="height">Meter über der Straße</param>
        /// <param name="turn">Drehung um die Hochachse in Grad</param>
        /// <param name="squash">0 = normal, 0,3 = 30 % platter und breiter</param>
        public void Set(float height, float turn, float squash)
        {
            visual.localPosition = Vector3.up * height;
            visual.localRotation = Quaternion.Euler(0f, turn, 0f);
            visual.localScale = new Vector3(1f + squash * 0.5f, 1f - squash, 1f + squash * 0.5f);
        }

        public void Restore() => Set(0f, 0f, 0f);
    }
}
