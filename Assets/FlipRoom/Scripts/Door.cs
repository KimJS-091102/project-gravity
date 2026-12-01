using UnityEngine;

namespace FlipRoom
{
    /// <summary>
    /// Slides between its closed position and closed + <see cref="openOffset"/> depending on
    /// its switches. Used for doors (slide out of the way) and bridges (slide into place).
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Door : MonoBehaviour
    {
        [SerializeField] private PressureSwitch[] switches = new PressureSwitch[0];
        [SerializeField, Tooltip("On: every switch must be pressed. Off: any one is enough.")]
        private bool requireAll = true;
        [SerializeField] private Vector3 openOffset = new Vector3(0f, 3f, 0f);
        [SerializeField] private float speed = 6f;

        public bool IsOpen { get; private set; }

        private Rigidbody body;
        private Vector3 closedPosition;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            closedPosition = transform.position;
        }

        private void FixedUpdate()
        {
            IsOpen = Evaluate();
            Vector3 target = IsOpen ? closedPosition + openOffset : closedPosition;
            body.MovePosition(Vector3.MoveTowards(body.position, target, speed * Time.fixedDeltaTime));
        }

        private bool Evaluate()
        {
            if (switches.Length == 0) return false;
            foreach (var s in switches)
            {
                bool pressed = s != null && s.IsPressed;
                if (requireAll && !pressed) return false;
                if (!requireAll && pressed) return true;
            }
            return requireAll;
        }
    }
}
