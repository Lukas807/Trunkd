using System;
using UnityEngine;

namespace Trunkd
{
    /// <summary>
    /// Wer über einen goldenen Schlüssel fährt, wird aufgezogen: volles Nitro. Danach kommt der Schlüssel nach einer Weile wieder.
    /// Online entscheidet das nur der Gastgeber, der Gast übernimmt mit <see cref="Follow"/>.
    /// </summary>
    public sealed class KeyField : MonoBehaviour
    {
        const float Height = 2.5f;

        [SerializeField] RoundManager match;
        [SerializeField] Maps maps;
        [SerializeField] CarController[] cars;
        [SerializeField] MatchRules rules;
        [SerializeField] float reach = 2.3f;

        /// <summary>Dieser Schlüssel wurde von diesem Spieler eingesammelt.</summary>
        public event Action<WindupKey, int> Taken;

        /// <summary>Ein Bit je Schlüssel, gesetzt = liegt bereit.</summary>
        public byte Mask
        {
            get
            {
                int mask = 0;
                WindupKey[] keys = maps.Current.keys;
                for (int i = 0; i < keys.Length; i++)
                    if (keys[i].IsThere) mask |= 1 << i;
                return (byte)mask;
            }
        }

        public void Restore()
        {
            foreach (WindupKey key in maps.Current.keys) key.Set(true);
        }

        void FixedUpdate()
        {
            if (match.Phase != RoundPhase.Playing || match.Role == MatchRole.Guest) return;
            foreach (WindupKey key in maps.Current.keys)
            {
                if (key.IsThere) TryTake(key);
                else if ((key.ReturnsIn -= Time.fixedDeltaTime) <= 0f) key.Set(true);
            }
        }

        void TryTake(WindupKey key)
        {
            int player = Nearest(key, out float distance);
            if (distance > reach || !cars[player].IsDriving) return;
            Take(key, player);
            cars[player].FillNitro();
        }

        void Take(WindupKey key, int player)
        {
            key.Set(false);
            key.ReturnsIn = rules.keyReturnTime;
            Taken?.Invoke(key, player);
        }

        public void Follow(byte mask)
        {
            WindupKey[] keys = maps.Current.keys;
            for (int i = 0; i < keys.Length; i++)
            {
                bool there = (mask & 1 << i) != 0;
                if (there == keys[i].IsThere) continue;
                if (there) keys[i].Set(true);
                else Take(keys[i], Nearest(keys[i], out _));
            }
        }

        int Nearest(WindupKey key, out float distance)
        {
            int nearest = 0;
            distance = float.PositiveInfinity;
            for (int i = 0; i < cars.Length; i++)
            {
                if (!cars[i].IsDriving) continue;
                Vector3 offset = cars[i].transform.position - key.transform.position;
                float away = Mathf.Abs(offset.y) > Height ? float.PositiveInfinity : new Vector2(offset.x, offset.z).magnitude;
                if (away >= distance) continue;
                distance = away;
                nearest = i;
            }
            return nearest;
        }
    }
}
