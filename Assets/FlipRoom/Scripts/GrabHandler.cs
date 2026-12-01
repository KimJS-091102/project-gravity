using UnityEngine;

namespace FlipRoom
{
    /// <summary>
    /// Picks up and drops one <see cref="Grabbable"/> at a time. The held box is pulled toward
    /// a point in front of the camera every physics step, so it follows the player through
    /// gravity flips and is dropped automatically if it gets snagged too far away.
    /// </summary>
    public class GrabHandler : MonoBehaviour
    {
        [SerializeField] private PlayerController player;
        [SerializeField] private FirstPersonCamera view;
        [SerializeField] private float reach = 3f;
        [SerializeField] private float holdDistance = 1.8f;
        [SerializeField] private float maxCarrySpeed = 15f;
        [SerializeField] private float breakDistance = 3f;

        /// <summary>The box being carried, or null.</summary>
        public Grabbable Held { get; private set; }
        /// <summary>The box under the crosshair within reach (only while not carrying).</summary>
        public Grabbable LookTarget { get; private set; }

        private Collider playerCollider;

        private void Awake()
        {
            playerCollider = player.GetComponent<Collider>();
        }

        private void Update()
        {
            LookTarget = Held == null ? FindTarget() : null;

            if (!player.Input.Grab.WasPressedThisFrame()) return;
            if (Held != null) Drop();
            else if (LookTarget != null) Pick(LookTarget);
        }

        private void FixedUpdate()
        {
            if (Held == null) return;

            Vector3 eye = view.transform.position;
            Vector3 forward = view.transform.forward;

            // Keep the box out of walls: stop short of whatever is in front of the camera.
            float distance = holdDistance;
            if (Physics.Raycast(eye, forward, out RaycastHit hit, holdDistance + 0.6f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                distance = Mathf.Max(0.8f, hit.distance - 0.6f);
            }
            Vector3 target = eye + forward * distance;

            var body = Held.Body;
            Vector3 offset = target - body.position;
            if (offset.magnitude > breakDistance)
            {
                Drop();
                return;
            }

            body.linearVelocity = Vector3.ClampMagnitude(offset / Time.fixedDeltaTime, maxCarrySpeed);
            body.angularVelocity = Vector3.zero;
            body.MoveRotation(Quaternion.Slerp(body.rotation, player.transform.rotation, 0.2f));
        }

        private Grabbable FindTarget()
        {
            var ray = new Ray(view.transform.position, view.transform.forward);
            if (!Physics.Raycast(ray, out RaycastHit hit, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                return null;
            }
            return hit.collider.GetComponentInParent<Grabbable>();
        }

        private void Pick(Grabbable box)
        {
            Held = box;
            box.Pick(playerCollider);
        }

        public void Drop()
        {
            if (Held == null) return;
            Held.Drop();
            Held = null;
        }

        private void OnDisable()
        {
            Drop();
        }
    }
}
