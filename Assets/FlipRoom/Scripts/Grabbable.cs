using UnityEngine;

namespace FlipRoom
{
    /// <summary>
    /// A box the player can pick up with Grab. While held it floats in front of the camera,
    /// ignores gravity, does not collide with the player and is invisible to raycasts
    /// (so it never blocks the gravity gun or counts as ground under the player).
    /// </summary>
    [RequireComponent(typeof(GravityBody))]
    public class Grabbable : MonoBehaviour
    {
        private const int IgnoreRaycastLayer = 2;

        public bool IsHeld { get; private set; }
        public GravityBody Gravity { get; private set; }
        public Rigidbody Body => Gravity.Body;

        private Collider[] colliders;
        private int originalLayer;
        private Collider playerCollider;

        private void Awake()
        {
            Gravity = GetComponent<GravityBody>();
            colliders = GetComponentsInChildren<Collider>();
            originalLayer = gameObject.layer;
        }

        public void Pick(Collider player)
        {
            IsHeld = true;
            playerCollider = player;
            Gravity.Suspended = true;
            SetLayer(IgnoreRaycastLayer);
            foreach (var c in colliders) Physics.IgnoreCollision(c, player, true);
        }

        public void Drop()
        {
            if (!IsHeld) return;
            IsHeld = false;
            Gravity.Suspended = false;
            SetLayer(originalLayer);
            if (playerCollider != null)
            {
                foreach (var c in colliders) Physics.IgnoreCollision(c, playerCollider, false);
            }
            playerCollider = null;
            Body.linearVelocity = Vector3.ClampMagnitude(Body.linearVelocity, 5f);
        }

        private void SetLayer(int layer)
        {
            foreach (var t in GetComponentsInChildren<Transform>()) t.gameObject.layer = layer;
        }
    }
}
