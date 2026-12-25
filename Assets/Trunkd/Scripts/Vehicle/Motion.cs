using UnityEngine;

namespace Trunkd
{
    /// <summary>Lage und Bewegung eines Autos in einem Moment, oder der Unterschied zwischen zwei solchen Momenten.</summary>
    public readonly struct Motion
    {
        public readonly Vector3 Position;
        public readonly Quaternion Rotation;
        public readonly Vector3 Velocity;
        public readonly Vector3 Spin;

        public Motion(Vector3 position, Quaternion rotation, Vector3 velocity, Vector3 spin)
        {
            Position = position;
            Rotation = rotation;
            Velocity = velocity;
            Spin = spin;
        }

        public static Motion operator +(Motion start, Motion change) => new Motion(
            start.Position + change.Position,
            (change.Rotation * start.Rotation).normalized,
            start.Velocity + change.Velocity,
            start.Spin + change.Spin);

        public static Motion operator -(Motion end, Motion start) => new Motion(
            end.Position - start.Position,
            end.Rotation * Quaternion.Inverse(start.Rotation),
            end.Velocity - start.Velocity,
            end.Spin - start.Spin);

        /// <summary>Anteil von Lage und Bewegung, 0 = nichts, 1 = die ganze Änderung.</summary>
        public Motion Scaled(float place, float speed) => new Motion(
            Position * place, Quaternion.Slerp(Quaternion.identity, Rotation, place), Velocity * speed, Spin * speed);
    }
}
