using System;
using System.Collections.Generic;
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

    /// <summary>Freie Stelle, an der eine Runde beginnen kann, mit Platz nach vorn.</summary>
    [Serializable]
    public struct StartPlace
    {
        public Vector3 position;
        public float heading;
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
        [Tooltip("So viele Meter unter der Fahrbahn ist man raus. 0 = Hier kann niemand herunterfallen.")]
        public float fallDepth;
        [Tooltip("Steht nach dem Namen, z. B. \"ist vom Tisch gefallen\".")]
        public string fallText = "ist heruntergefallen";
        [Tooltip("An: Das Feld bleibt groß. Statt zu schrumpfen, drehen am Ende die beweglichen Teile auf.")]
        public bool fixedSize;
        [Tooltip("Steht oben, sobald das Ende der Runde beginnt.")]
        public string alarm = "ARENA SCHRUMPFT!";
        public MapLook look = new MapLook();

        [Header("Teile")]
        public ArenaWall wall;
        public Bumper[] bumpers = Array.Empty<Bumper>();
        public WindupKey[] keys = Array.Empty<WindupKey>();
        public GroundPatch[] patches = Array.Empty<GroundPatch>();
        public FoamPuff[] foam = Array.Empty<FoamPuff>();
        public Drain drain;
        public SandField sand;
        public MapMachine machine;
        public RollingBall[] balls = Array.Empty<RollingBall>();
        [Tooltip("Alle freien Stellen (sucht Tools/BuildScene.cs). Jede Runde werden daraus zufällige ausgelost.")]
        public StartPlace[] startPlaces = Array.Empty<StartPlace>();
        [Tooltip("Wird beim Schrumpfen in der Breite skaliert.")]
        public Transform[] scaled = Array.Empty<Transform>();
        [Tooltip("Rückt beim Schrumpfen nach innen: Hindernisse, Pfützen und Schlüssel.")]
        public Transform[] moved = Array.Empty<Transform>();
        [Tooltip("An: Diese Teile werden dabei auch kleiner, damit zwischen ihnen Platz zum Fahren bleibt.")]
        public bool shrinksObstacles;

        /// <summary>So viele Grad darf ein Auto am Start zufällig nach links oder rechts gedreht sein.</summary>
        public const float StartTurn = 20f;

        Vector3[] fullPositions;

        /// <summary>Aktuelle Größe, 1 = volle Arena.</summary>
        public float Size { get; private set; } = 1f;
        public bool CanFallOut => fallDepth > 0f;
        public CarController[] Cars { get; set; } = Array.Empty<CarController>();

        void Awake()
        {
            fullPositions = Array.ConvertAll(moved, part => part.localPosition);
            if (openEdge) wall.gameObject.SetActive(false);
            ResetGround();
        }

        /// <param name="luck">Losnummer der Runde: Manche Karten laufen jedes Mal etwas anders ab, online bei allen gleich.</param>
        public void ResetGround(int luck = 0)
        {
            if (machine != null) machine.Restart(luck);
            foreach (RollingBall ball in balls) ball.Restore();
            if (sand != null) sand.Smooth();
            foreach (FoamPuff puff in foam) puff.Restore();
        }

        /// <summary>Lost Startplätze mit gutem Abstand zueinander aus. Dieselbe Losnummer ergibt überall dieselben Plätze.</summary>
        public List<StartPlace> DrawStarts(int count, int luck)
        {
            var random = new System.Random(luck);
            var order = new List<StartPlace>(startPlaces);
            for (int i = order.Count - 1; i > 0; i--)
            {
                int other = random.Next(i + 1);
                (order[i], order[other]) = (order[other], order[i]);
            }

            var drawn = new List<StartPlace>();
            // Erst weit auseinander versuchen. Passen so nicht alle hin, dürfen sie Stück für Stück näher zusammen.
            for (float gap = outline.Reach * (count > 2 ? 0.8f : 1f); drawn.Count < count; gap *= 0.9f)
            {
                drawn.Clear();
                foreach (StartPlace place in order)
                {
                    if (drawn.Count == count) break;
                    if (drawn.TrueForAll(taken => Vector3.Distance(taken.position, place.position) >= gap)) drawn.Add(place);
                }
            }
            for (int i = 0; i < count; i++)
            {
                StartPlace place = drawn[i];
                place.heading += StartTurn * ((float)random.NextDouble() * 2f - 1f);
                drawn[i] = place;
            }
            return drawn;
        }

        /// <summary>Ein Physikschritt der beweglichen Teile.</summary>
        /// <param name="clock">Sekunden seit dem Startsignal.</param>
        /// <param name="decides">Nur wer das Spiel ausrechnet, nimmt gefallene Kugeln vom Tisch. Gäste warten auf ihn.</param>
        public void Run(float clock, bool running, bool decides)
        {
            if (machine != null) machine.Run(clock, running);
            if (!decides) return;
            foreach (RollingBall ball in balls) ball.CheckFall(fallDepth);
        }

        public void SetSize(float size)
        {
            if (fixedSize || Mathf.Approximately(size, Size)) return;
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
            if (machine != null) machine.Affect(ref feel, position);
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
