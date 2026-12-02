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
        [SerializeField, Tooltip("Surfaces farther than this cannot be flipped to.")]
        private float range = 15f;
        [SerializeField, Tooltip("How far to look for surfaces, so the HUD can say one is out of range.")]
        private float aimDistance = 60f;

        public float Range => range;

        /// <summary>The surface under the crosshair that would change gravity, or null.</summary>
        public FlipSurface Target { get; private set; }

        /// <summary>Distance to a flippable surface under the crosshair that is out of range, otherwise 0.</summary>
        public float OutOfRangeDistance { get; private set; }
        public bool Ready => Target != null && player.CanFlip && !view.IsFlipping && HasFlipsLeft;

        private static bool HasFlipsLeft => LevelManager.Instance == null || LevelManager.Instance.CanFlipMore;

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
            OutOfRangeDistance = 0f;
            var ray = new Ray(view.transform.position, view.transform.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, aimDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                var surface = hit.collider.GetComponentInParent<FlipSurface>();
                if (surface != null && surface.Flippable)
                {
                    Vector3 gravity = -GravityManager.SnapToAxis(hit.normal);
                    if (gravity != GravityManager.Instance.Direction)
                    {
                        if (hit.distance <= range)
                        {
                            found = surface;
                            targetGravity = gravity;
                        }
                        else
                        {
                            OutOfRangeDistance = hit.distance;
                        }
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
