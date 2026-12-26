using UnityEngine;
using UnityEngine.Rendering;

namespace Trunkd
{
    /// <summary>
    /// Schräge Kamera von oben mit festem Blickwinkel. Sie fährt so weit zurück, dass immer alle Autos im Bild sind, die noch mitfahren.
    /// Dazu Nahaufnahme und Wackeln für den Treffer-Moment.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class PartyCamera : MonoBehaviour
    {
        [SerializeField] CarController[] cars;
        [SerializeField] Vector3 arenaCenter;
        [Tooltip("Weiter weg von der Mitte verfolgt die Kamera niemanden, z. B. beim Wegfliegen.")]
        [SerializeField] float arenaRadius = 17f;
        [Tooltip("0 = Kamera folgt nur den Autos, 1 = Kamera bleibt auf der Arenamitte.")]
        [Range(0f, 1f)] [SerializeField] float centerPull = 0.25f;
        [Tooltip("Freier Rand um die Autos in Metern.")]
        [SerializeField] float padding = 3.2f;
        [SerializeField] float minDistance = 18f;
        [SerializeField] float moveSmoothing = 0.22f;
        [SerializeField] float zoomSmoothing = 0.45f;

        [Header("Treffer-Moment")]
        [Tooltip("Blick in der Nahaufnahme so viele Grad nach unten.")]
        [SerializeField] float closeUpPitch = 11f;
        [Tooltip("Zusätzlicher Bildlook der Nahaufnahme, z. B. unscharfer Hintergrund.")]
        [SerializeField] Volume closeUpLook;
        [Tooltip("Stärkstes Wackeln in Metern und Grad.")]
        [SerializeField] float shakeOffset = 0.9f;
        [SerializeField] float shakeAngle = 3f;
        [Tooltip("So schnell klingt das Wackeln ab, pro Sekunde.")]
        [SerializeField] float shakeFade = 1.5f;
        [Tooltip("So viele Grad weitet sich das Bild, wenn jemand Nitro zündet.")]
        [SerializeField] float rushWidening = 5f;
        [Tooltip("Zusätzlicher Bildlook beim Nitro.")]
        [SerializeField] Volume rushLook;

        const float HardPadding = 2f;
        /// <summary>Ab drei Autos rückt das Bild so viele Meter nach unten, weil oben eine Reihe Anzeigen liegt.</summary>
        const float RoomForHud = 1.3f;
        const float ShakeSpeed = 24f;

        Camera view;
        Vector3 focus;
        Vector3 focusVelocity;
        float distance;
        float distanceVelocity;
        Quaternion viewAngle;
        Vector3 closeUpPoint;
        Quaternion closeUpAngle;
        float closeUpDistance;
        float closeUpTime;
        float shake;
        float normalFov;
        float rush;
        Trunkd.Wobble punch = new Trunkd.Wobble(4.5f, 0.3f);

        /// <summary>0 bis 1: Jemand fährt gerade mit Nitro.</summary>
        public float Rush { get; set; }

        public bool IsCloseUp { get; private set; }
        /// <summary>Waagerechte Blickrichtung der letzten Nahaufnahme.</summary>
        public Vector3 CloseUpDirection { get; private set; }

        void Awake()
        {
            view = GetComponent<Camera>();
            viewAngle = transform.rotation;
            normalFov = view.fieldOfView;
        }

        /// <summary>
        /// Schneidet auf eine flache Nahaufnahme quer zur Stoßrichtung um, bis <see cref="EndCloseUp"/> aufgerufen wird.
        /// Von den beiden Seiten nimmt sie die zur Arenamitte hin, damit keine Klötze davorstehen.
        /// </summary>
        public void StartCloseUp(Vector3 point, Vector3 pushDirection, float distanceToPoint)
        {
            Vector3 direction = Vector3.Cross(Vector3.up, pushDirection).normalized;
            if (Vector3.Dot(direction, point - arenaCenter) < 0f) direction = -direction;
            CloseUpDirection = direction;
            closeUpAngle = Quaternion.LookRotation(direction) * Quaternion.Euler(closeUpPitch, 0f, 0f);
            closeUpPoint = point;
            closeUpDistance = distanceToPoint;
            closeUpTime = 0f;
            IsCloseUp = true;
            closeUpLook.weight = 1f;
        }

        /// <summary>Schneidet zurück auf die ganze Arena.</summary>
        public void EndCloseUp()
        {
            if (!IsCloseUp) return;
            IsCloseUp = false;
            closeUpLook.weight = 0f;
            SnapToCars();
        }

        /// <param name="strength">0 bis 1. Mehrere Stöße addieren sich bis 1.</param>
        public void Shake(float strength) => shake = Mathf.Min(1f, shake + strength);

        /// <summary>Kurzer Ruck in eine Richtung der Welt, der zurückfedert.</summary>
        public void Punch(Vector3 direction) => punch.Kick(Vector3.ClampMagnitude(direction, 2f) * 9f);

        /// <param name="radius">So weit von der Mitte verfolgt die Kamera die Autos.</param>
        public void SetArena(float radius)
        {
            arenaRadius = radius;
            if (view != null) SnapToCars();
        }

        void Start() => SnapToCars();

        void SnapToCars()
        {
            focus = DesiredFocus();
            distance = Mathf.Max(minDistance, RequiredDistance(focus, padding));
            focusVelocity = Vector3.zero;
            distanceVelocity = 0f;
            Apply(viewAngle, focus, distance);
        }

        void LateUpdate()
        {
            // Echtzeit statt Spielzeit, damit die Kamera in der Zeitlupe nicht mit einschläft.
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (dt <= 0f) return;

            shake = Mathf.Max(0f, shake - shakeFade * dt);
            punch.Advance(Vector3.zero, dt);
            rush = Mathf.Lerp(rush, IsCloseUp ? 0f : Rush, 1f - Mathf.Exp(-(Rush > rush ? 14f : 5f) * dt));
            view.fieldOfView = normalFov + rushWidening * rush;
            rushLook.weight = rush;
            if (IsCloseUp)
            {
                // Langsam weiter heranfahren hält die Zeitlupe lebendig.
                closeUpTime += dt;
                Apply(closeUpAngle, closeUpPoint, closeUpDistance * (1f + 0.35f * Mathf.Exp(-closeUpTime * 9f) - 0.06f * closeUpTime));
                return;
            }

            focus = Vector3.SmoothDamp(focus, DesiredFocus(), ref focusVelocity, moveSmoothing, Mathf.Infinity, dt);
            float wanted = Mathf.Max(minDistance, RequiredDistance(focus, padding));
            distance = Mathf.SmoothDamp(distance, wanted, ref distanceVelocity, zoomSmoothing, Mathf.Infinity, dt);
            // Notbremse: Die Glättung darf nie dazu führen, dass ein Auto aus dem Bild rutscht.
            distance = Mathf.Max(distance, RequiredDistance(focus, HardPadding));
            Apply(viewAngle, focus, distance);
        }

        void Apply(Quaternion angle, Vector3 point, float away)
        {
            float strength = shake * shake;
            float time = Time.unscaledTime * ShakeSpeed;
            var wobble = new Vector3(Wobble(time, 0f), Wobble(time, 10f), Wobble(time, 20f)) * strength;
            transform.rotation = angle * Quaternion.Euler(wobble.x * shakeAngle, wobble.y * shakeAngle, wobble.z * shakeAngle);
            transform.position = point + (IsCloseUp ? Vector3.zero : punch.Value) - angle * Vector3.forward * away
                                 + angle * new Vector3(wobble.y, wobble.x, 0f) * shakeOffset;
        }

        static float Wobble(float time, float seed) => Mathf.PerlinNoise(time, seed) * 2f - 1f;

        Vector3 DesiredFocus()
        {
            Vector3 sum = Vector3.zero;
            int count = 0;
            foreach (CarController car in cars)
            {
                if (!IsWatched(car)) continue;
                sum += Tracked(car.transform);
                count++;
            }
            if (count == 0) return arenaCenter;
            Vector3 middle = Vector3.Lerp(sum / count, arenaCenter, centerPull);
            return count > 2 ? middle + Vector3.forward * RoomForHud : middle;
        }

        static bool IsWatched(CarController car) => car.gameObject.activeInHierarchy && !car.IsOut;

        /// <summary>Position eines Autos, begrenzt auf den Bereich, den die Kamera zeigen soll.</summary>
        Vector3 Tracked(Transform target)
        {
            Vector3 offset = target.position - arenaCenter;
            Vector3 flat = Vector3.ClampMagnitude(new Vector3(offset.x, 0f, offset.z), arenaRadius);
            return arenaCenter + flat + Vector3.up * Mathf.Clamp(offset.y, 0f, 4f);
        }

        float RequiredDistance(Vector3 around, float margin)
        {
            float required = 0f;
            foreach (CarController car in cars)
            {
                if (!IsWatched(car)) continue;
                Vector3 local = Quaternion.Inverse(viewAngle) * (Tracked(car.transform) - around);
                required = Mathf.Max(required, DistanceToFit(local, margin, normalFov, view.aspect));
            }
            return required;
        }

        /// <summary>
        /// Abstand der Kamera zum Blickpunkt, bei dem ein Punkt samt Rand gerade noch im Bild liegt.
        /// <paramref name="local"/> ist relativ zum Blickpunkt, ausgedrückt in den Achsen der Kamera.
        /// </summary>
        public static float DistanceToFit(Vector3 local, float margin, float verticalFov, float aspect)
        {
            float tanVertical = Mathf.Tan(verticalFov * 0.5f * Mathf.Deg2Rad);
            float forHeight = (Mathf.Abs(local.y) + margin) / tanVertical - local.z;
            float forWidth = (Mathf.Abs(local.x) + margin) / (tanVertical * aspect) - local.z;
            return Mathf.Max(forHeight, forWidth);
        }
    }
}
