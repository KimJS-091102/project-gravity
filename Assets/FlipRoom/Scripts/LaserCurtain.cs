using UnityEngine;

namespace FlipRoom
{
    /// <summary>
    /// A wall of red laser beams that restarts the level on touch. It switches off while a
    /// box rests on any of its emitters (box-only pressure switches) and comes back on as
    /// soon as the box leaves, for example when gravity changes.
    /// Boxes and raycasts pass through the beams; only the player is hurt.
    /// </summary>
    public class LaserCurtain : MonoBehaviour
    {
        [SerializeField] private PressureSwitch[] emitters = new PressureSwitch[0];
        [SerializeField, Tooltip("Child holding the beam visuals and the hazard trigger.")]
        private GameObject beams;

        public bool IsOn { get; private set; } = true;

        private void FixedUpdate()
        {
            bool covered = false;
            foreach (var emitter in emitters)
            {
                if (emitter != null && emitter.IsPressed)
                {
                    covered = true;
                    break;
                }
            }

            bool on = !covered;
            if (on == IsOn) return;
            IsOn = on;
            if (beams != null) beams.SetActive(on);
        }
    }
}
