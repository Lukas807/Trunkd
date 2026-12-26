using UnityEngine;

namespace Trunkd
{
    /// <summary>
    /// Antwortet auf alles, was in der Arena passiert, mit Sternen, Staub, Stoßringen, Kamera und Vibration.
    /// Je heftiger, desto mehr. Den großen Auftritt beim Volltreffer übernimmt <see cref="HitSequence"/>.
    /// </summary>
    public sealed class ImpactEffects : MonoBehaviour
    {
        [SerializeField] HitDetector hits;
        [SerializeField] RoundManager match;
        [SerializeField] PlayerInputHub input;
        [SerializeField] Maps maps;
        [SerializeField] KeyField keys;
        [SerializeField] HitStop hitStop;
        [SerializeField] CarVisual[] cars;
        [SerializeField] ParticleSystem confetti;
        [SerializeField] ParticleSystem starBits;
        [SerializeField] ParticleSystem rings;
        [SerializeField] ParticleSystem dust;
        [SerializeField] PartyCamera view;

        RoundPhase lastPhase;

        void OnEnable()
        {
            hits.Impacted += OnImpact;
            keys.Taken += OnKeyTaken;
            match.KnockedOut += OnKnockedOut;
            foreach (ArenaMap map in maps.All)
            {
                map.wall.Hit += OnWallHit;
                foreach (Bumper bumper in map.bumpers) bumper.Popped += OnBumperPopped;
                foreach (FoamPuff puff in map.foam) puff.Popped += OnFoamPopped;
            }
            foreach (CarVisual car in cars)
            {
                car.Landed += OnLanded;
                car.GetComponent<NitroEffects>().Ignited += OnIgnited;
                car.GetComponent<CarPose>().Dropped += OnDropped;
            }
        }

        void OnDisable()
        {
            hits.Impacted -= OnImpact;
            keys.Taken -= OnKeyTaken;
            match.KnockedOut -= OnKnockedOut;
            foreach (ArenaMap map in maps.All)
            {
                map.wall.Hit -= OnWallHit;
                foreach (Bumper bumper in map.bumpers) bumper.Popped -= OnBumperPopped;
                foreach (FoamPuff puff in map.foam) puff.Popped -= OnFoamPopped;
            }
            foreach (CarVisual car in cars)
            {
                if (car == null) continue;
                car.Landed -= OnLanded;
                car.GetComponent<NitroEffects>().Ignited -= OnIgnited;
                car.GetComponent<CarPose>().Dropped -= OnDropped;
            }
        }

        void Update()
        {
            float rush = 0f;
            foreach (CarVisual car in cars) rush = Mathf.Max(rush, car.GetComponent<NitroEffects>().Power);
            view.Rush = Mathf.Clamp01(rush);

            if (match.Phase == lastPhase) return;
            lastPhase = match.Phase;
            if (lastPhase == RoundPhase.HitMoment)
                for (int player = 0; player < cars.Length; player++) input.Rumble(player, 1f, 1f, 0.55f);
        }

        /// <summary>Jemand scheidet aus, ohne dass die große Treffer-Szene läuft.</summary>
        void OnKnockedOut(int player, bool fell)
        {
            view.Shake(0.45f);
            input.Rumble(player, 0.9f, 0.6f, 0.5f);
            if (fell) return;
            Vector3 place = cars[player].transform.position;
            cars[player].Kick(Vector3.up, 2f);
            Stars(place + Vector3.up, 22, 13f);
            Ring(place, 7f);
            confetti.transform.position = place + Vector3.up;
            confetti.Play();
        }

        void OnImpact(Impact impact)
        {
            bool graze = impact.Grade == HitGrade.Graze;
            float force = Mathf.Clamp01(impact.Speed / 16f);
            float kick = graze ? 0.25f : Mathf.Lerp(0.6f, 1.3f, force);
            cars[impact.Attacker].Kick(-impact.Direction, kick * 0.7f);
            cars[impact.Victim].Kick(impact.Direction, kick);
            Stars(impact.Point + Vector3.up * 0.5f, graze ? 2 : Mathf.RoundToInt(Mathf.Lerp(6f, 14f, force)), 5f + 6f * force);
            if (graze) return;

            Ring(impact.Point, Mathf.Lerp(3f, 6f, force));
            Dust(impact.Point, Mathf.RoundToInt(Mathf.Lerp(4f, 10f, force)), 4f);
            view.Shake(0.2f + 0.3f * force);
            view.Punch(impact.Direction * (0.5f + force));
            hitStop.Begin(Mathf.Lerp(0.04f, 0.09f, force));
            input.Rumble(impact.Attacker, 0.7f * force, 0.5f * force, 0.18f);
            input.Rumble(impact.Victim, 0.7f * force, 0.5f * force, 0.18f);
        }

        void OnWallHit(CarController car, Vector3 point, float speed)
        {
            float force = Mathf.InverseLerp(4f, 20f, speed);
            Vector3 outward = maps.Current.Outward(point);
            car.GetComponent<CarVisual>().Kick(-outward, 0.3f + 0.6f * force);
            Dust(point, 3 + Mathf.RoundToInt(8f * force), 4f);
            Stars(point + Vector3.up * 0.4f, Mathf.RoundToInt(5f * force), 6f);
            view.Shake(0.12f + 0.25f * force);
            view.Punch(outward * (0.3f + force));
            input.Rumble(PlayerOf(car), 0.5f * force, 0.3f, 0.15f);
        }

        void OnBumperPopped(Bumper bumper, Vector3 point)
        {
            Ring(point, 3.6f);
            Stars(point + Vector3.up * 0.6f, 5, 7f);
            Dust(point, 4, 3f);
            view.Shake(0.18f);
        }

        void OnFoamPopped(Vector3 place)
        {
            for (int i = 0; i < 3; i++) Dust(place + Random.insideUnitSphere, 6, 6f);
        }

        void OnKeyTaken(WindupKey key, int player)
        {
            Vector3 place = key.transform.position + Vector3.up;
            Stars(place, 12, 8f);
            Ring(key.transform.position, 4.5f);
            cars[player].Kick(Vector3.up, 0.6f);
            input.Rumble(player, 0.1f, 0.6f, 0.2f);
        }

        void OnIgnited(CarController car)
        {
            Vector3 tail = car.transform.position - car.transform.forward * 1.6f;
            Ring(tail, 3.4f);
            Dust(tail, 8, 5f);
            view.Shake(0.22f);
            view.Punch(car.transform.forward * -0.5f);
            input.Rumble(PlayerOf(car), 0.35f, 0.8f, 0.35f);
        }

        void OnLanded(CarVisual car, float strength)
        {
            Ring(car.transform.position, 1.5f + 2.5f * strength);
            Dust(car.transform.position, 3 + Mathf.RoundToInt(7f * strength), 4f);
            view.Shake(0.22f * strength);
        }

        void OnDropped(CarPose car)
        {
            car.GetComponent<CarVisual>().Kick(Vector3.up, 0.7f);
            Ring(car.transform.position, 4f);
            Dust(car.transform.position, 10, 5f);
            if (match.Phase != RoundPhase.Menu) view.Shake(0.2f);
        }

        int PlayerOf(CarController car) => System.Array.FindIndex(cars, other => other.gameObject == car.gameObject);

        void Stars(Vector3 point, int count, float speed)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 away = Random.onUnitSphere;
                away.y = Mathf.Abs(away.y) + 0.5f;
                starBits.Emit(new ParticleSystem.EmitParams { position = point, velocity = away * Random.Range(3f, speed) }, 1);
            }
        }

        /// <summary>Flacher Ring, der am Boden auseinanderläuft.</summary>
        void Ring(Vector3 point, float radius)
        {
            point.y = Mathf.Max(point.y - 0.3f, 0.12f);
            rings.Emit(new ParticleSystem.EmitParams { position = point, startSize = radius, velocity = Vector3.zero }, 1);
        }

        /// <summary>Wölkchen im Material des Bodens, die flach nach außen rollen.</summary>
        void Dust(Vector3 point, int count, float speed)
        {
            dust.GetComponent<ParticleSystemRenderer>().sharedMaterial = maps.Current.look.dust;
            for (int i = 0; i < count; i++)
            {
                float angle = Random.value * Mathf.PI * 2f;
                Vector3 away = new Vector3(Mathf.Cos(angle), Random.Range(0.15f, 0.7f), Mathf.Sin(angle));
                dust.Emit(new ParticleSystem.EmitParams { position = point + away * 0.6f, velocity = away * Random.Range(0.4f, 1f) * speed }, 1);
            }
        }
    }
}
