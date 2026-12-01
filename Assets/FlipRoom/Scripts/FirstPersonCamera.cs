using UnityEngine;

namespace FlipRoom
{
    /// <summary>
    /// First-person view that follows the player. Keeps its own heading (whose up is
    /// the player's up) and pitch. When gravity changes it turns to the new up over the
    /// flip duration while keeping the player looking at the same spot.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class FirstPersonCamera : MonoBehaviour
    {
        [SerializeField] private PlayerController player;
        [SerializeField, Tooltip("Eye height above the capsule centre.")]
        private float eyeHeight = 0.7f;
        [SerializeField, Tooltip("Degrees per pixel of mouse movement.")]
        private float mouseSensitivity = 0.1f;
        [SerializeField, Tooltip("Degrees per second at full stick.")]
        private float stickSpeed = 160f;
        [SerializeField, Tooltip("Extra field of view at the middle of a flip.")]
        private float flipFovBoost = 8f;

        private Camera cam;
        private float baseFov;
        private Quaternion heading;
        private float pitch;

        private bool flipping;
        private float flipElapsed;
        private Quaternion headingFrom, headingTo;
        private float pitchFrom, pitchTo;

        /// <summary>Walking forward, flat in the player's current up frame.</summary>
        public Vector3 Forward => heading * Vector3.forward;
        public Vector3 Right => heading * Vector3.right;
        public bool IsFlipping => flipping;

        private void Start()
        {
            cam = GetComponent<Camera>();
            baseFov = cam.fieldOfView;

            var gravity = GravityManager.Instance;
            gravity.DirectionChanged += OnGravityChanged;

            Vector3 up = gravity.Up;
            heading = Quaternion.LookRotation(FlatForward(player.transform.forward, up, player.transform.up), up);
            pitch = 0f;
            Apply();
        }

        private void OnDestroy()
        {
            if (GravityManager.Instance != null) GravityManager.Instance.DirectionChanged -= OnGravityChanged;
        }

        private void LateUpdate()
        {
            if (flipping)
            {
                flipElapsed += Time.deltaTime;
                float t = Mathf.Clamp01(flipElapsed / player.FlipDuration);
                float s = Mathf.SmoothStep(0f, 1f, t);
                heading = Quaternion.Slerp(headingFrom, headingTo, s);
                pitch = Mathf.Lerp(pitchFrom, pitchTo, s);
                cam.fieldOfView = baseFov + flipFovBoost * Mathf.Sin(t * Mathf.PI);
                if (t >= 1f)
                {
                    flipping = false;
                    cam.fieldOfView = baseFov;
                }
            }
            else
            {
                Vector2 look = Vector2.zero;
                if (Cursor.lockState == CursorLockMode.Locked)
                {
                    look += player.Input.LookMouse.ReadValue<Vector2>() * mouseSensitivity;
                }
                look += player.Input.LookStick.ReadValue<Vector2>() * (stickSpeed * Time.deltaTime);

                heading = Quaternion.AngleAxis(look.x, heading * Vector3.up) * heading;
                pitch = Mathf.Clamp(pitch - look.y, -89f, 89f);
            }

            Apply();
        }

        private void Apply()
        {
            transform.SetPositionAndRotation(
                player.transform.position + heading * Vector3.up * eyeHeight,
                heading * Quaternion.Euler(pitch, 0f, 0f));
        }

        private void OnGravityChanged(Vector3 direction)
        {
            Vector3 newUp = -direction;
            Vector3 look = transform.forward;
            Vector3 flat = FlatForward(look, newUp, heading * Vector3.up, heading * Vector3.forward);

            headingFrom = heading;
            headingTo = Quaternion.LookRotation(flat, newUp);
            pitchFrom = pitch;
            pitchTo = Mathf.Clamp(Vector3.SignedAngle(flat, look, headingTo * Vector3.right), -89f, 89f);
            flipElapsed = 0f;
            flipping = true;
        }

        /// <summary>First candidate that is not parallel to <paramref name="up"/>, flattened onto the plane under it.</summary>
        private static Vector3 FlatForward(Vector3 primary, Vector3 up, params Vector3[] fallbacks)
        {
            Vector3 flat = Vector3.ProjectOnPlane(primary, up);
            if (flat.sqrMagnitude > 1e-4f) return flat.normalized;
            foreach (var candidate in fallbacks)
            {
                flat = Vector3.ProjectOnPlane(candidate, up);
                if (flat.sqrMagnitude > 1e-4f) return flat.normalized;
            }
            return Vector3.ProjectOnPlane(Vector3.forward, up).sqrMagnitude > 1e-4f
                ? Vector3.ProjectOnPlane(Vector3.forward, up).normalized
                : Vector3.ProjectOnPlane(Vector3.right, up).normalized;
        }
    }
}
