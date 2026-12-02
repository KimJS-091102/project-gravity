using UnityEngine;

namespace FlipRoom
{
    /// <summary>
    /// Makes a Rigidbody (a box, for example) fall along the room's current gravity
    /// instead of Unity's built-in gravity, which is switched off.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class GravityBody : MonoBehaviour
    {
        [SerializeField] private float maxFallSpeed = 25f;
        [SerializeField, Tooltip("Ignore the room's gravity and always fall toward anchorDirection (purple boxes).")]
        private bool anchored;
        [SerializeField] private Vector3 anchorDirection = Vector3.down;

        public bool Anchored => anchored;

        /// <summary>While true, gravity is not applied (e.g. while the player carries it).</summary>
        public bool Suspended { get; set; }

        public Rigidbody Body { get; private set; }

        private void Awake()
        {
            Body = GetComponent<Rigidbody>();
            Body.useGravity = false;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Body.interpolation = RigidbodyInterpolation.Interpolate;
        }

        private void FixedUpdate()
        {
            var gravity = GravityManager.Instance;
            if (Suspended || gravity == null) return;

            Vector3 direction = anchored ? GravityManager.SnapToAxis(anchorDirection) : gravity.Direction;
            Vector3 velocity = Body.linearVelocity + direction * (gravity.Strength * Time.fixedDeltaTime);

            // Cap the speed along gravity so fast boxes do not tunnel through thin walls.
            float fall = Vector3.Dot(velocity, direction);
            if (fall > maxFallSpeed) velocity -= direction * (fall - maxFallSpeed);

            Body.linearVelocity = velocity;
        }
    }
}
