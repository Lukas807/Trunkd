using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Trunkd
{
    /// <summary>
    /// Lässt Fell wachsen: legt beim Start Schalen über alle Flächen mit dem Shader "Trunkd/Fluff".
    /// Gleiche Modelle teilen sich dasselbe Fell. Schwache Grafikkarten bekommen weniger Schalen.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class Fluff : MonoBehaviour
    {
        public const string ShaderName = "Trunkd/Fluff";

        [Tooltip("Mehr Schalen = dichteres Fell, kostet Grafikleistung.")]
        [Range(2, 24)] [SerializeField] int shells = 14;

        static readonly Dictionary<(Mesh, int, Vector3), Mesh> Grown = new Dictionary<(Mesh, int, Vector3), Mesh>();

        static readonly List<Fluff> Living = new List<Fluff>();

        /// <summary>Halb so viele Schalen, für schwache Grafikkarten.</summary>
        public static bool IsThin { get; private set; }

        Mesh bald;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget()
        {
            Grown.Clear();
            Living.Clear();
            IsThin = SystemInfo.graphicsMemorySize < 3000;
        }

        /// <summary>Dünnt alles Fell aus, auch das schon gewachsene.</summary>
        public static void Thin()
        {
            if (IsThin) return;
            IsThin = true;
            var old = new List<Mesh>(Grown.Values);
            Grown.Clear();
            foreach (Fluff fluff in Living) fluff.GrowNow();
            foreach (Mesh mesh in old) Destroy(mesh);
        }

        void Awake()
        {
            bald = GetComponent<MeshFilter>().sharedMesh;
            Living.Add(this);
            GrowNow();
        }

        void OnDestroy() => Living.Remove(this);

        void GrowNow()
        {
            Material[] materials = GetComponent<MeshRenderer>().sharedMaterials;
            int count = IsThin ? Mathf.Max(3, shells / 2) : shells;
            // Die Faserdichte gilt in Metern, auch wenn das Teil gestreckt ist.
            Vector3 scale = transform.lossyScale;
            if (scale.x * scale.y * scale.z == 0f) scale = Vector3.one;     // wächst erst noch, z. B. Schaum beim Schrumpfen
            var key = (bald, count, scale);
            if (!Grown.TryGetValue(key, out Mesh mesh) || mesh == null) Grown[key] = mesh = Grow(bald, materials, count, scale);
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        static Mesh Grow(Mesh source, Material[] materials, int count, Vector3 scale)
        {
            int size = source.vertexCount;
            var positions = new List<Vector3>(size * (count + 1));
            var normals = new List<Vector3>(positions.Capacity);
            var colors = new List<Color>(positions.Capacity);
            var roots = new List<Vector4>(positions.Capacity);
            Vector3[] points = source.vertices, directions = source.normals;
            Color[] tints = source.colors;
            for (int shell = 0; shell <= count; shell++)
                for (int i = 0; i < size; i++)
                {
                    positions.Add(points[i]);
                    normals.Add(directions[i]);
                    colors.Add(tints.Length > 0 ? tints[i] : Color.white);
                    Vector3 root = Vector3.Scale(points[i], scale);
                    roots.Add(new Vector4(root.x, root.y, root.z, (float)shell / count));
                }

            var mesh = new Mesh { name = source.name + " Fluff", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, Repeated(source.uv, count + 1));
            mesh.SetUVs(1, roots);
            mesh.subMeshCount = source.subMeshCount;
            float longest = 0f;
            for (int part = 0; part < source.subMeshCount; part++)
            {
                int[] once = source.GetTriangles(part);
                Material material = materials[Mathf.Min(part, materials.Length - 1)];
                bool furry = material != null && material.shader.name == ShaderName;
                if (!furry)
                {
                    mesh.SetTriangles(once, part, false);
                    continue;
                }
                longest = Mathf.Max(longest, material.GetFloat("_Length"));
                // Von außen nach innen, damit verdeckte Schalen gar nicht erst gemalt werden.
                var all = new List<int>(once.Length * (count + 1));
                for (int shell = count; shell >= 0; shell--)
                    foreach (int index in once) all.Add(index + shell * size);
                mesh.SetTriangles(all, part, false);
            }
            Bounds bounds = source.bounds;
            bounds.Expand(longest * 2f);
            mesh.bounds = bounds;
            mesh.UploadMeshData(true);
            return mesh;
        }

        static List<Vector2> Repeated(Vector2[] uv, int times)
        {
            var all = new List<Vector2>(uv.Length * times);
            for (int i = 0; i < times; i++) all.AddRange(uv);
            return all;
        }
    }
}
