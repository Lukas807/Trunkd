using UnityEngine;

namespace Trunkd
{
    public enum PatchKind { Water, Syrup }

    /// <summary>Pfütze auf dem Boden. Wasser ist glatt, Sirup klebt.</summary>
    public sealed class GroundPatch : MonoBehaviour
    {
        public PatchKind kind;
        [Tooltip("Abstand des Rands von der Mitte, gleichmäßig einmal im Kreis, beginnend bei +z im Uhrzeigersinn.")]
        public float[] radii;

        public bool Contains(Vector3 worldPoint)
        {
            Vector3 local = transform.InverseTransformPoint(worldPoint);
            float place = Mathf.Repeat(Mathf.Atan2(local.x, local.z) / (2f * Mathf.PI), 1f) * radii.Length;
            int index = (int)place % radii.Length;
            float edge = Mathf.Lerp(radii[index], radii[(index + 1) % radii.Length], place - (int)place);
            return local.x * local.x + local.z * local.z < edge * edge;
        }

        public void Affect(ref GroundFeel feel)
        {
            if (kind == PatchKind.Water)
            {
                feel.IsWet = true;
                feel.Grip *= 0.16f;
                feel.Push *= 0.5f;
            }
            else feel.Speed *= 0.5f;
        }
    }
}
