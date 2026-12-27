using UnityEngine;

namespace Trunkd
{
    /// <summary>Wie sich der Boden unter einem Auto anfühlt. Alles sind Faktoren auf die Fahrwerte, 1 = normal.</summary>
    public struct GroundFeel
    {
        public float Speed;
        public float Grip;
        public float Push;
        /// <summary>So schnell zieht der Boden das Auto mit, in m/s.</summary>
        public Vector3 Flow;
        /// <summary>So schnell dreht der Boden das Auto mit, in Grad pro Sekunde im Uhrzeigersinn.</summary>
        public float Turn;
        public bool IsWet;
        /// <summary>Loser Sand, der beim Durchfahren spritzt.</summary>
        public bool IsLoose;

        public static GroundFeel Firm => new GroundFeel { Speed = 1f, Grip = 1f, Push = 1f };
    }
}
