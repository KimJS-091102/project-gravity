using UnityEngine;

namespace FlipRoom
{
    /// <summary>
    /// Clears the level when the player walks into its trigger. With requireUpright on,
    /// it only opens when the player's up matches the door's up (the door's bottom is the floor).
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class ExitDoor : MonoBehaviour
    {
        [SerializeField] private bool requireUpright = true;
        [SerializeField, Range(0f, 1f)] private float alignment = 0.9f;

        public bool IsOpenFor(Vector3 up) => !requireUpright || Vector3.Dot(up, transform.up) >= alignment;

        private void Reset()
        {
            GetComponent<Collider>().isTrigger = true;
        }

        private void OnTriggerStay(Collider other)
        {
            if (other.GetComponentInParent<PlayerController>() == null) return;
            if (!IsOpenFor(GravityManager.Instance.Up)) return;
            LevelManager.Instance.CompleteLevel();
        }
    }
}
