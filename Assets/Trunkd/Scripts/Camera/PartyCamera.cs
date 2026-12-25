using UnityEngine;

namespace Trunkd
{
    /// <summary>
    /// Schräge Kamera von oben mit festem Blickwinkel. Sie fährt so weit zurück, dass immer beide Autos im Bild sind.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class PartyCamera : MonoBehaviour
    {
        [SerializeField] Transform[] targets;
        [SerializeField] Vector3 arenaCenter;
        [Tooltip("Weiter weg von der Mitte verfolgt die Kamera niemanden, z. B. beim Absturz.")]
        [SerializeField] float arenaRadius = 18f;
        [Tooltip("0 = Kamera folgt nur den Autos, 1 = Kamera bleibt auf der Arenamitte.")]
        [Range(0f, 1f)] [SerializeField] float centerPull = 0.25f;
        [Tooltip("Freier Rand um die Autos in Metern.")]
        [SerializeField] float padding = 4f;
        [SerializeField] float minDistance = 24f;
        [SerializeField] float moveSmoothing = 0.22f;
        [SerializeField] float zoomSmoothing = 0.45f;

        const float HardPadding = 2f;

        Camera view;
        Vector3 focus;
        Vector3 focusVelocity;
        float distance;
        float distanceVelocity;

        void Awake() => view = GetComponent<Camera>();

        void Start()
        {
            focus = DesiredFocus();
            distance = Mathf.Max(minDistance, RequiredDistance(focus, padding));
            Apply();
        }

        void LateUpdate()
        {
            if (Time.deltaTime <= 0f) return;

            focus = Vector3.SmoothDamp(focus, DesiredFocus(), ref focusVelocity, moveSmoothing);
            float wanted = Mathf.Max(minDistance, RequiredDistance(focus, padding));
            distance = Mathf.SmoothDamp(distance, wanted, ref distanceVelocity, zoomSmoothing);
            // Notbremse: Die Glättung darf nie dazu führen, dass ein Auto aus dem Bild rutscht.
            distance = Mathf.Max(distance, RequiredDistance(focus, HardPadding));
            Apply();
        }

        void Apply() => transform.position = focus - transform.forward * distance;

        Vector3 DesiredFocus()
        {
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
                Vector3 local = Quaternion.Inverse(transform.rotation) * (Tracked(target) - around);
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
