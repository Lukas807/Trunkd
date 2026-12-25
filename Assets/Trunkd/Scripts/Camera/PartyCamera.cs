using UnityEngine;

namespace Trunkd
{
    /// <summary>
    /// Schräge Kamera von oben mit festem Blickwinkel. Sie fährt so weit zurück, dass immer beide Autos im Bild sind.
    /// Dazu Nahaufnahme und Wackeln für den Treffer-Moment.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class PartyCamera : MonoBehaviour
    {
        [SerializeField] Transform[] targets;
        [SerializeField] Vector3 arenaCenter;
        [Tooltip("Weiter weg von der Mitte verfolgt die Kamera niemanden, z. B. beim Wegfliegen.")]
        [SerializeField] float arenaRadius = 17f;
        [Tooltip("0 = Kamera folgt nur den Autos, 1 = Kamera bleibt auf der Arenamitte.")]
        [Range(0f, 1f)] [SerializeField] float centerPull = 0.25f;
        [Tooltip("Freier Rand um die Autos in Metern.")]
        [SerializeField] float padding = 4f;
        [SerializeField] float minDistance = 24f;
        [SerializeField] float moveSmoothing = 0.22f;
        [SerializeField] float zoomSmoothing = 0.45f;

        [Header("Treffer-Moment")]
        [SerializeField] float closeUpSmoothing = 0.16f;
        [Tooltip("Stärkstes Wackeln in Metern und Grad.")]
        [SerializeField] float shakeOffset = 0.9f;
        [SerializeField] float shakeAngle = 3f;
        [Tooltip("So schnell klingt das Wackeln ab, pro Sekunde.")]
        [SerializeField] float shakeFade = 1.5f;

        const float HardPadding = 2f;
        const float ShakeSpeed = 24f;

        Camera view;
        Vector3 focus;
        Vector3 focusVelocity;
        float distance;
        float distanceVelocity;
        Quaternion viewAngle;
        Transform closeUpA;
        Transform closeUpB;
        float closeUpDistance;
        float shake;
        float returnTime;

        bool IsCloseUp => closeUpA != null;

        void Awake()
        {
            view = GetComponent<Camera>();
            viewAngle = transform.rotation;
        }

        /// <summary>Fährt an zwei Autos heran, bis <see cref="EndCloseUp"/> aufgerufen wird.</summary>
        public void StartCloseUp(Transform a, Transform b, float distanceToCars)
        {
            closeUpA = a;
            closeUpB = b;
            closeUpDistance = distanceToCars;
        }

        public void EndCloseUp()
        {
            if (!IsCloseUp) return;
            closeUpA = closeUpB = null;
            returnTime = 1.2f;
        }

        /// <param name="strength">0 bis 1. Mehrere Stöße addieren sich bis 1.</param>
        public void Shake(float strength) => shake = Mathf.Min(1f, shake + strength);

        void Start()
        {
            focus = DesiredFocus();
            distance = Mathf.Max(minDistance, RequiredDistance(focus, padding));
            Apply();
        }

        void LateUpdate()
        {
            // Echtzeit statt Spielzeit, damit die Kamera in der Zeitlupe nicht mit einschläft.
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (dt <= 0f) return;

            shake = Mathf.Max(0f, shake - shakeFade * dt);
            float smoothing = IsCloseUp ? closeUpSmoothing : moveSmoothing;
            focus = Vector3.SmoothDamp(focus, DesiredFocus(), ref focusVelocity, smoothing, Mathf.Infinity, dt);

            float wanted = IsCloseUp ? closeUpDistance : Mathf.Max(minDistance, RequiredDistance(focus, padding));
            distance = Mathf.SmoothDamp(distance, wanted, ref distanceVelocity,
                IsCloseUp ? closeUpSmoothing : zoomSmoothing, Mathf.Infinity, dt);
            // Notbremse: Die Glättung darf nie dazu führen, dass ein Auto aus dem Bild rutscht.
            if (!IsCloseUp && !IsReturning(dt)) distance = Mathf.Max(distance, RequiredDistance(focus, HardPadding));
            Apply();
        }

        /// <summary>Nach einer Nahaufnahme kurz ohne Notbremse zurückfahren, sonst springt das Bild.</summary>
        bool IsReturning(float dt)
        {
            returnTime = Mathf.Max(0f, returnTime - dt);
            return returnTime > 0f;
        }

        void Apply()
        {
            float strength = shake * shake;
            float time = Time.unscaledTime * ShakeSpeed;
            var wobble = new Vector3(Wobble(time, 0f), Wobble(time, 10f), Wobble(time, 20f)) * strength;
            transform.rotation = viewAngle * Quaternion.Euler(wobble.x * shakeAngle, wobble.y * shakeAngle, wobble.z * shakeAngle);
            transform.position = focus - viewAngle * Vector3.forward * distance
                                 + viewAngle * new Vector3(wobble.y, wobble.x, 0f) * shakeOffset;
        }

        static float Wobble(float time, float seed) => Mathf.PerlinNoise(time, seed) * 2f - 1f;

        Vector3 DesiredFocus()
        {
            if (IsCloseUp) return (closeUpA.position + closeUpB.position) * 0.5f + Vector3.up;

            Vector3 sum = Vector3.zero;
            foreach (Transform target in targets) sum += Tracked(target);
            return Vector3.Lerp(sum / targets.Length, arenaCenter, centerPull);
        }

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
            foreach (Transform target in targets)
            {
                Vector3 local = Quaternion.Inverse(viewAngle) * (Tracked(target) - around);
                required = Mathf.Max(required, DistanceToFit(local, margin, view.fieldOfView, view.aspect));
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
