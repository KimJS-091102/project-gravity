using UnityEngine;

namespace FlipRoom
{
    /// <summary>
    /// Red danger zone (lava, laser wall). Touching it restarts the level.
    /// While the player is turning during a flip, the swinging capsule is ignored, so flipping
    /// right next to a fin is fair; if it still overlaps once the turn ends, it counts.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class Hazard : MonoBehaviour
    {
        private void Reset()
        {
            GetComponent<Collider>().isTrigger = true;
        }

        private void OnTriggerStay(Collider other)
        {
            var player = other.GetComponentInParent<PlayerController>();
            if (player == null || player.IsRotating) return;
            var level = LevelManager.Instance;
            if (level == null || level.Completed) return;
            Debug.Log("[FlipRoom] Touched a hazard. Restarting.");
            level.Restart();
        }
    }
}
