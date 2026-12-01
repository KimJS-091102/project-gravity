using System;
using UnityEngine;

namespace FlipRoom
{
    /// <summary>
    /// Aims from the centre of the screen. A flippable surface within range lights up,
    /// and pressing Flip makes it the new floor (only while standing on the ground).
    /// </summary>
    public class GravityGun : MonoBehaviour
    {
        [SerializeField] private PlayerController player;
        [SerializeField] private FirstPersonCamera view;
        [SerializeField] private float range = 15f;

        /// <summary>The surface under the crosshair that would change gravity, or null.</summary>
        public FlipSurface Target { get; private set; }
        public bool Ready => Target != null && player.CanFlip && !view.IsFlipping;

        /// <summary>Raised after each successful gravity change.</summary>
        public event Action Flipped;

        private Vector3 targetGravity;

        private void Update()
        {
            UpdateTarget();

            if (player.Input.Flip.WasPressedThisFrame() && Ready
                && GravityManager.Instance.SetDirection(targetGravity))
            {
                Flipped?.Invoke();
                SetTarget(null);
            }
        }

        private void UpdateTarget()
        {
            FlipSurface found = null;
            var ray = new Ray(view.transform.position, view.transform.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                var surface = hit.collider.GetComponentInParent<FlipSurface>();
                if (surface != null && surface.Flippable)
                {
                    Vector3 gravity = -GravityManager.SnapToAxis(hit.normal);
                    if (gravity != GravityManager.Instance.Direction)
                    {
                        found = surface;
                        targetGravity = gravity;
                    }
                }
            }
            SetTarget(found);
        }

        private void SetTarget(FlipSurface surface)
        {
            if (surface == Target) return;
            if (Target != null) Target.SetHighlighted(false);
            Target = surface;
            if (Target != null) Target.SetHighlighted(true);
        }
    }
}
