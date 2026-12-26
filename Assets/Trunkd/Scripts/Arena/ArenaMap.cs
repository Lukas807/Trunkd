using System;
using UnityEngine;

namespace Trunkd
{
    /// <summary>Licht und Oberflächen eines Spielfelds.</summary>
    [Serializable]
    public sealed class MapLook
    {
        public Color sunColor = Color.white;
        public float sunIntensity = 1.5f;
        public Vector2 sunAngles = new Vector2(52f, -48f);
        public Color fillColor = Color.white;
        public float fillIntensity = 0.4f;
        public Color ambientTop = Color.gray;
        public Color ambientMiddle = Color.gray;
        public Color ambientGround = Color.gray;
        public Color background = Color.black;
        [Range(0f, 1f)] public float reflections = 1f;
        [Tooltip("Dunkel: Die Autos schalten ihre Scheinwerfer ein.")]
        public bool headlights;

        [Tooltip("Was beim Rutschen aufwirbelt.")]
        public Material dust;
        public Color skidColor = Color.black;
        [Tooltip("An: Jede Fahrt hinterlässt Spuren, nicht nur scharfe Kurven.")]
        public bool alwaysLeavesTracks;
        public float trackLifetime = 7f;
        public AudioClip skidSound;
    }

    /// <summary>
    /// Ein Spielfeld mit allem, was dazugehört. Alle liegen fertig in der Szene, aktiv ist immer nur eins,
    /// siehe <see cref="Maps"/>.
    /// </summary>
    public sealed class ArenaMap : MonoBehaviour
    {
        public string title;
        [Tooltip("Ein Satz, der die Besonderheit erklärt.")]
        public string tagline;
        public ArenaOutline outline = new ArenaOutline(16f, 16f, 16f);
        [Tooltip("An: Kein Rand. Wer herunterfällt, verliert die Runde. Erst beim Schrumpfen kommt eine Bande.")]
        public bool openEdge;
        public MapLook look = new MapLook();

        [Header("Teile")]
        public ArenaWall wall;
        public Bumper[] bumpers = Array.Empty<Bumper>();
        public WindupKey[] keys = Array.Empty<WindupKey>();
        public GroundPatch[] patches = Array.Empty<GroundPatch>();
        public FoamPuff[] foam = Array.Empty<FoamPuff>();
        public Drain drain;
        public SandField sand;
        [Tooltip("Startplätze, der Reihe nach vergeben. Die ersten beiden liegen sich gegenüber, es müssen mindestens vier sein.")]
        public Transform[] spawnPoints;
        [Tooltip("Wird beim Schrumpfen in der Breite skaliert: Bande und Startplätze.")]
        public Transform[] scaled = Array.Empty<Transform>();
        [Tooltip("Rückt beim Schrumpfen nach innen: Hindernisse, Pfützen und Schlüssel.")]
        public Transform[] moved = Array.Empty<Transform>();
        [Tooltip("An: Diese Teile werden dabei auch kleiner, damit zwischen ihnen Platz zum Fahren bleibt.")]
        public bool shrinksObstacles;

        Vector3[] fullPositions;

        /// <summary>Aktuelle Größe, 1 = volle Arena.</summary>
        public float Size { get; private set; } = 1f;
        public CarController[] Cars { get; set; } = Array.Empty<CarController>();

        void Awake()
        {
            fullPositions = Array.ConvertAll(moved, part => part.localPosition);
            if (openEdge) wall.gameObject.SetActive(false);
            ResetGround();
        }

        public void ResetGround()
        {
            if (sand != null) sand.Smooth();
            foreach (FoamPuff puff in foam) puff.Restore();
        }

        public void SetSize(float size)
        {
            if (Mathf.Approximately(size, Size)) return;
            Size = size;
            if (openEdge) wall.gameObject.SetActive(size < 1f);
            foreach (Transform part in scaled) part.localScale = new Vector3(size, 1f, size);
            for (int i = 0; i < moved.Length; i++)
            {
                moved[i].localPosition = Vector3.Scale(fullPositions[i], new Vector3(size, 1f, size));
                if (shrinksObstacles) moved[i].localScale = Vector3.one * size;
            }
        }

        /// <summary>Abstand zum Rand in seiner jetzigen Größe, innen negativ.</summary>
        public float DistanceToEdge(Vector3 position) => outline.Distance(new Vector2(position.x, position.z) / Size) * Size;

        /// <summary>Waagerecht vom Feld weg, quer zum nächsten Stück Rand.</summary>
        public Vector3 Outward(Vector3 position)
        {
            Vector2 outward = outline.Outward(new Vector2(position.x, position.z) / Size);
            return new Vector3(outward.x, 0f, outward.y);
        }

        public GroundFeel FeelAt(Vector3 position, Vector3 heading)
        {
            GroundFeel feel = GroundFeel.Firm;
            foreach (GroundPatch patch in patches)
                if (patch.Contains(position)) patch.Affect(ref feel);
            if (drain != null) feel.Flow = drain.FlowAt(position);
            if (sand != null) sand.Affect(ref feel, position + heading);
            return feel;
        }

        /// <summary>Ein Auto rollt gerade hier entlang.</summary>
        public void RollOver(Vector3 position, Vector3 heading)
        {
            if (sand != null) sand.Pack(position - heading * 2.4f);
        }
    }
}
