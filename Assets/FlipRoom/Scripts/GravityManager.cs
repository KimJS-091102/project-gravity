using System;
using UnityEngine;

namespace FlipRoom
{
    /// <summary>
    /// Owns the room's single gravity direction. Unity's built-in gravity is turned off;
    /// the player (and later, boxes) apply this gravity themselves.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GravityManager : MonoBehaviour
    {
        public static GravityManager Instance { get; private set; }

        [SerializeField, Tooltip("Gravity acceleration in m/s².")]
        private float strength = 20f;

        [SerializeField]
        private Vector3 initialDirection = Vector3.down;

        /// <summary>Unit vector along one of the six axes, pointing the way things fall.</summary>
        public Vector3 Direction { get; private set; }
        public Vector3 Up => -Direction;
        public float Strength => strength;

        /// <summary>Raised with the new direction whenever gravity changes.</summary>
        public event Action<Vector3> DirectionChanged;

        private void Awake()
        {
            Instance = this;
            Direction = SnapToAxis(initialDirection);
            Physics.gravity = Vector3.zero;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Sets gravity to the axis closest to <paramref name="direction"/>. Returns false if nothing changed.</summary>
        public bool SetDirection(Vector3 direction)
        {
            var snapped = SnapToAxis(direction);
            if (snapped == Direction) return false;
            Direction = snapped;
            DirectionChanged?.Invoke(snapped);
            return true;
        }

        public static Vector3 SnapToAxis(Vector3 v)
        {
            float ax = Mathf.Abs(v.x), ay = Mathf.Abs(v.y), az = Mathf.Abs(v.z);
            if (ax >= ay && ax >= az) return new Vector3(Mathf.Sign(v.x), 0f, 0f);
            if (ay >= az) return new Vector3(0f, Mathf.Sign(v.y), 0f);
            return new Vector3(0f, 0f, Mathf.Sign(v.z));
        }

        public static string Describe(Vector3 direction)
        {
            var d = SnapToAxis(direction);
            if (d == Vector3.down) return "아래 (-Y)";
            if (d == Vector3.up) return "위 (+Y)";
            if (d == Vector3.right) return "+X 벽";
            if (d == Vector3.left) return "-X 벽";
            if (d == Vector3.forward) return "+Z 벽";
            return "-Z 벽";
        }
    }
}
