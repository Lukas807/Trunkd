using System;
using UnityEngine;

namespace Trunkd
{
    /// <summary>
    /// Kugel, die beim Rempeln wegrollt und in Löcher fällt. Online rechnet sie jeder selbst mit,
    /// verbindlich ist aber der Gastgeber, siehe <see cref="OnlineMatch"/>.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class RollingBall : MonoBehaviour
    {
        const float MinClackSpeed = 1.5f;
        const float ClackPause = 0.08f;

        [SerializeField] Renderer look;
        [Tooltip("Nach so vielen Sekunden kommt eine gefallene Kugel zurück. 0 = Sie bleibt für diese Runde weg.")]
        [SerializeField] float returnsAfter;

        Rigidbody body;
        Vector3 home;
        float goneFor;
        float lastClack;

        /// <summary>Mit diesem Tempo (m/s) gegen etwas gestoßen.</summary>
        public event Action<float> Clacked;

        public bool IsThere { get; private set; } = true;
        public Rigidbody Body => body;
        public BallState State => new BallState(IsThere, body.position, body.linearVelocity);
        public Motion Motion => new Motion(body.position, Quaternion.identity, body.linearVelocity, Vector3.zero);

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.maxAngularVelocity = 60f;
            home = transform.position;
        }

        /// <summary>Zurück an den Platz vom Rundenbeginn.</summary>
        public void Restore()
        {
            if (body == null) return;
            Show(true);
            transform.SetPositionAndRotation(home, Quaternion.identity);
            body.position = home;
            body.rotation = Quaternion.identity;
            body.linearVelocity = body.angularVelocity = Vector3.zero;
        }

        public void CheckFall(float depth)
        {
            if (IsThere)
            {
                if (body.position.y > -depth) return;
                Show(false);
                goneFor = 0f;
                return;
            }
            goneFor += Time.fixedDeltaTime;
            if (returnsAfter > 0f && goneFor >= returnsAfter) Restore();
        }

        /// <summary>Beim Gast: Liegt sie beim Gastgeber noch auf dem Feld?</summary>
        public void Follow(bool isThere)
        {
            if (isThere == IsThere) return;
            if (isThere) Restore();
            else Show(false);
        }

        public void Nudge(Motion change)
        {
            body.position += change.Position;
            body.linearVelocity += change.Velocity;
        }

        void Show(bool isThere)
        {
            IsThere = isThere;
            look.enabled = isThere;
            if (!isThere && !body.isKinematic) body.linearVelocity = body.angularVelocity = Vector3.zero;
            body.isKinematic = !isThere;
            body.detectCollisions = isThere;
        }

        void OnCollisionEnter(Collision collision)
        {
            // Bei zwei Kugeln meldet sich nur eine. Rollen auf dem Boden macht kein Geräusch.
            if (collision.rigidbody != null && collision.rigidbody.TryGetComponent(out RollingBall other) && other.transform.GetSiblingIndex() < transform.GetSiblingIndex()) return;
            if (Mathf.Abs(collision.GetContact(0).normal.y) > 0.8f) return;
            float speed = collision.relativeVelocity.magnitude;
            if (speed < MinClackSpeed || Time.time - lastClack < ClackPause) return;
            lastClack = Time.time;
            Clacked?.Invoke(speed);
        }
    }
}
