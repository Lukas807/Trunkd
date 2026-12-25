using UnityEngine;

namespace Trunkd
{
    /// <summary>
    /// Die Plüschfigur am Steuer: fuchtelt mit den Armen, blinzelt und reißt bei einem Treffer alles hoch.
    /// Reine Optik, <see cref="CarVisual"/> sagt ihr, was das Auto gerade macht.
    /// </summary>
    public sealed class Driver : MonoBehaviour
    {
        [Tooltip("Arme links und rechts, Drehpunkt an der Schulter. Ungedreht zeigen sie nach oben.")]
        [SerializeField] Transform[] arms;
        [Tooltip("Haltung beim Fahren in Grad.")]
        [SerializeField] Vector3[] restPose;
        [Tooltip("So weit wedelt der Arm beim Fahren, in Grad.")]
        [SerializeField] float[] wave;
        [Tooltip("Augenlider links und rechts.")]
        [SerializeField] Transform[] lids;
        [Tooltip("Lidstellung im Ruhezustand. 0 = halb zu, negativ = weiter offen.")]
        [SerializeField] float[] lidRest;

        static readonly Vector3[] Panic = { new Vector3(-8f, 0f, 24f), new Vector3(-8f, 0f, -24f) };
        const float Open = -88f, Shut = 62f;

        Wobble swing = new Wobble(3.2f, 0.18f);
        float panic;
        float phase;
        float lidOffset;

        /// <summary>Stoß in Autorichtung, die Arme schlenkern mit.</summary>
        public void Kick(Vector3 localDirection, float strength) =>
            swing.Kick(new Vector3(-localDirection.z, 0f, localDirection.x) * (520f * strength));

        /// <param name="pace">0 = steht, 1 = Höchsttempo</param>
        /// <param name="excited">Nitro, Treffer oder Sieg: Arme hoch</param>
        public void Move(float pace, float steer, bool excited, bool surprised, bool blinking, float dt)
        {
            phase += dt * Mathf.Lerp(3.2f, 13f, excited || surprised ? 1f : pace * 0.7f);
            panic = Mathf.Lerp(panic, excited || surprised ? 1f : 0f, 1f - Mathf.Exp(-(surprised ? 26f : 11f) * dt));
            swing.Advance(new Vector3(0f, 0f, steer * -10f), dt);
            Quaternion loose = Quaternion.Euler(Vector3.ClampMagnitude(swing.Value, 45f));
            for (int i = 0; i < arms.Length; i++)
            {
                float beat = Mathf.Sin(phase + i * 2.1f);
                Quaternion rest = Quaternion.Euler(restPose[i]) * Quaternion.Euler(beat * wave[i] * 0.5f, 0f, beat * wave[i]);
                Quaternion up = Quaternion.Euler(Panic[i] + new Vector3(0f, 0f, beat * 16f));
                arms[i].localRotation = loose * Quaternion.Slerp(rest, up, panic);
            }
            lidOffset = Mathf.Lerp(lidOffset, surprised ? -1f : blinking ? 1f : 0f, 1f - Mathf.Exp(-30f * dt));
            for (int i = 0; i < lids.Length; i++)
            {
                float angle = lidOffset < 0f ? Mathf.Lerp(lidRest[i], Open, -lidOffset) : Mathf.Lerp(lidRest[i], Shut, lidOffset);
                lids[i].localRotation = Quaternion.Euler(angle, 0f, 0f);
            }
        }
    }
}
