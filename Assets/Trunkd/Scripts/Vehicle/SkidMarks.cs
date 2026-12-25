using UnityEngine;
using UnityEngine.Rendering;

namespace Trunkd
{
    /// <summary>Dunkle Reifenspuren auf dem Teppich, alle in einem Netz. Alte Stücke verblassen und werden wiederverwendet.</summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class SkidMarks : MonoBehaviour
    {
        public const int None = -1;
        const int Capacity = 2000;
        const float StepLength = 0.14f;
        const float Break = 2f;
        const float Height = 0.06f;

        [SerializeField] float width = 0.36f;
        [SerializeField] float lifetime = 7f;
        [SerializeField] Color color = new Color(0.12f, 0.06f, 0.04f, 0.95f);

        readonly Vector3[] vertices = new Vector3[Capacity * 4];
        readonly Color[] colors = new Color[Capacity * 4];
        readonly float[] born = new float[Capacity];
        readonly float[] strength = new float[Capacity];
        readonly Vector3[] ends = new Vector3[Capacity];
        Mesh mesh;
        int next;

        void Awake()
        {
            var triangles = new int[Capacity * 6];
            for (int i = 0; i < Capacity; i++)
            {
                int v = i * 4, t = i * 6;
                triangles[t] = v;
                triangles[t + 1] = triangles[t + 4] = v + 2;
                triangles[t + 2] = triangles[t + 3] = v + 1;
                triangles[t + 5] = v + 3;
                born[i] = float.NegativeInfinity;
            }
            mesh = new Mesh { name = "Skid Marks", indexFormat = IndexFormat.UInt32 };
            mesh.MarkDynamic();
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(60f, 2f, 60f));
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        void OnDestroy() => Destroy(mesh);

        /// <summary>Neues Spielfeld: andere Farbe und keine alten Spuren mehr.</summary>
        public void SetLook(Color newColor, float seconds)
        {
            color = newColor;
            lifetime = seconds;
            Clear();
        }

        public void Clear()
        {
            for (int i = 0; i < Capacity; i++) born[i] = float.NegativeInfinity;
        }

        /// <summary>Verlängert eine Spur bis zu diesem Punkt.</summary>
        /// <param name="previous">Rückgabe des letzten Aufrufs oder <see cref="None"/> für eine neue Spur</param>
        public int Add(Vector3 point, float intensity, int previous)
        {
            point.y = Height;
            if (previous == None) return Begin(point);

            Vector3 along = point - ends[previous];
            float length = along.magnitude;
            if (length > Break) return Begin(point);
            if (length < StepLength) return previous;

            int index = Take(point);
            Vector3 side = Vector3.Cross(Vector3.up, along / length) * (width * 0.5f);
            int v = index * 4, p = previous * 4;
            bool continues = strength[previous] > 0f;
            vertices[v] = continues ? vertices[p + 2] : ends[previous] - side;
            vertices[v + 1] = continues ? vertices[p + 3] : ends[previous] + side;
            vertices[v + 2] = point - side;
            vertices[v + 3] = point + side;
            strength[index] = Mathf.Clamp01(0.55f + intensity);
            return index;
        }

        int Begin(Vector3 point)
        {
            int index = Take(point);
            for (int k = 0; k < 4; k++) vertices[index * 4 + k] = point;
            strength[index] = 0f;
            return index;
        }

        int Take(Vector3 point)
        {
            int index = next;
            next = (next + 1) % Capacity;
            born[index] = Time.time;
            ends[index] = point;
            return index;
        }

        void LateUpdate()
        {
            for (int i = 0; i < Capacity; i++)
            {
                float age = (Time.time - born[i]) / lifetime;
                Color faded = color;
                faded.a *= strength[i] * Mathf.Clamp01(2f - 2f * age);
                for (int k = 0; k < 4; k++) colors[i * 4 + k] = faded;
            }
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
        }
    }
}
