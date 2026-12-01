using UnityEngine;

namespace FlipRoom
{
    /// <summary>
    /// Rigidbody-based walking and jumping that works for any gravity direction.
    /// The capsule turns to stand on the new floor when gravity changes; the view
    /// (yaw and pitch) lives in <see cref="FirstPersonCamera"/>.
    /// </summary>
    [RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
    public class PlayerController : MonoBehaviour
    {
        [SerializeField] private FirstPersonCamera view;
        [SerializeField] private float moveSpeed = 5f;
        [SerializeField] private float jumpHeight = 1.2f;
        [SerializeField] private float maxFallSpeed = 25f;
        [SerializeField] private float airAcceleration = 25f;
        [SerializeField] private float flipDuration = 0.4f;
        [SerializeField] private float groundCheckSlack = 0.12f;

        public FlipInput Input { get; private set; }
        public bool IsGrounded { get; private set; }
        public bool IsRotating { get; private set; }
        public float FlipDuration => flipDuration;
        public bool CanFlip => IsGrounded && !IsRotating;

        private Rigidbody body;
        private CapsuleCollider capsule;
        private bool jumpQueued;
        private Quaternion rotateFrom;
        private Quaternion rotateTo;
        private float rotateElapsed;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            capsule = GetComponent<CapsuleCollider>();

            body.useGravity = false;
            body.freezeRotation = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            // No friction, so the player never sticks to walls while falling past them.
            capsule.material = new PhysicsMaterial("PlayerNoFriction")
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounceCombine = PhysicsMaterialCombine.Minimum,
            };

            Input = new FlipInput();
            Input.Enable();
        }

        private void Start()
        {
            var gravity = GravityManager.Instance;
            gravity.DirectionChanged += OnGravityChanged;
            body.rotation = Quaternion.FromToRotation(body.rotation * Vector3.up, gravity.Up) * body.rotation;
        }

        private void OnDestroy()
        {
            if (GravityManager.Instance != null) GravityManager.Instance.DirectionChanged -= OnGravityChanged;
            Input?.Dispose();
        }

        private void Update()
        {
            if (Input.Jump.WasPressedThisFrame()) jumpQueued = true;
        }

        private void FixedUpdate()
        {
            var gravity = GravityManager.Instance;
            Vector3 up = gravity.Up;
            float dt = Time.fixedDeltaTime;

            if (IsRotating)
            {
                rotateElapsed += dt;
                float t = Mathf.Clamp01(rotateElapsed / flipDuration);
                body.MoveRotation(Quaternion.Slerp(rotateFrom, rotateTo, Mathf.SmoothStep(0f, 1f, t)));
                if (t >= 1f) IsRotating = false;
            }

            IsGrounded = CheckGround(up);

            Vector3 velocity = body.linearVelocity;
            float vertical = Vector3.Dot(velocity, up);
            Vector3 horizontal = velocity - up * vertical;

            Vector2 move = Vector2.ClampMagnitude(Input.Move.ReadValue<Vector2>(), 1f);
            Vector3 desired = view.Forward * move.y + view.Right * move.x;
            desired = Vector3.ProjectOnPlane(desired, up) * moveSpeed;

            horizontal = IsGrounded
                ? desired
                : Vector3.MoveTowards(horizontal, desired, airAcceleration * dt);

            if (IsGrounded && vertical <= 0f)
            {
                vertical = -1f; // small push that keeps the capsule on the floor
            }
            else
            {
                vertical = Mathf.Max(vertical - gravity.Strength * dt, -maxFallSpeed);
            }

            if (jumpQueued)
            {
                if (IsGrounded && !IsRotating) vertical = Mathf.Sqrt(2f * gravity.Strength * jumpHeight);
                jumpQueued = false;
            }

            body.linearVelocity = horizontal + up * vertical;
        }

        private bool CheckGround(Vector3 up)
        {
            Vector3 center = body.position + body.rotation * capsule.center;
            float radius = capsule.radius * 0.9f;
            float distance = capsule.height * 0.5f - radius + groundCheckSlack;
            if (!Physics.SphereCast(center, radius, -up, out RaycastHit hit, distance,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                return false;
            }
            return Vector3.Dot(hit.normal, up) > 0.6f;
        }

        private void OnGravityChanged(Vector3 direction)
        {
            Vector3 currentUp = body.rotation * Vector3.up;
            Vector3 newUp = -direction;

            rotateFrom = body.rotation;
            rotateTo = Vector3.Dot(currentUp, newUp) < -0.99f
                ? Quaternion.AngleAxis(180f, body.rotation * Vector3.right) * body.rotation
                : Quaternion.FromToRotation(currentUp, newUp) * body.rotation;
            rotateElapsed = 0f;
            IsRotating = true;
            IsGrounded = false;

            // Drop straight toward the new floor.
            body.linearVelocity = Vector3.zero;
        }
    }
}
