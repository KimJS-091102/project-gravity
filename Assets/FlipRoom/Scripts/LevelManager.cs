using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace FlipRoom
{
    /// <summary>
    /// Counts flips, handles restart and falling out of the room, and records the clear.
    /// </summary>
    public class LevelManager : MonoBehaviour
    {
        public static LevelManager Instance { get; private set; }

        [SerializeField] private PlayerController player;
        [SerializeField] private GravityGun gun;
        [SerializeField] private string levelName = "";
        [SerializeField, Tooltip("Flips allowed for three stars.")]
        private int targetFlips = 2;
        [SerializeField, Tooltip("The room's inside. Leaving it by more than the margin restarts the level.")]
        private Bounds playArea = new Bounds(Vector3.zero, new Vector3(8f, 8f, 30f));
        [SerializeField] private float outOfBoundsMargin = 4f;
        [SerializeField, Tooltip("Hard limit on flips for this level (0 = no limit).")]
        private int maxFlips;

        public int Flips { get; private set; }
        public int TargetFlips => targetFlips;
        public bool Completed { get; private set; }
        public float ElapsedTime => (Completed ? clearTime : Time.time) - startTime;

        public int Stars => Flips <= targetFlips ? 3 : Flips <= targetFlips + 2 ? 2 : 1;

        public string LevelName => levelName;
        public int MaxFlips => maxFlips;
        public bool HasFlipLimit => maxFlips > 0;
        public int FlipsLeft => HasFlipLimit ? Mathf.Max(0, maxFlips - Flips) : int.MaxValue;
        public bool CanFlipMore => !HasFlipLimit || Flips < maxFlips;
        /// <summary>1-based position in Build Settings.</summary>
        public int LevelNumber => SceneManager.GetActiveScene().buildIndex + 1;
        /// <summary>Number of Flip Room levels at the start of Build Settings.</summary>
        public int LevelCount { get; private set; }
        public bool HasNextLevel => LevelNumber < LevelCount;

        private float startTime;
        private float clearTime;

        private void Awake()
        {
            Instance = this;
            int count = 0;
            while (count < SceneManager.sceneCountInBuildSettings
                   && SceneUtility.GetScenePathByBuildIndex(count).Contains("/FlipRoom/Scenes/")) count++;
            LevelCount = count;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            startTime = Time.time;
            gun.Flipped += OnFlipped;
            LockCursor(true);
        }

        private void Update()
        {
            if (player.Input.Restart.WasPressedThisFrame())
            {
                Restart();
                return;
            }

            if (Completed && player.Input.Next.WasPressedThisFrame())
            {
                // After the last level, start over from level 1.
                SceneManager.LoadScene(HasNextLevel ? LevelNumber : 0);
                return;
            }

            var bounds = playArea;
            bounds.Expand(outOfBoundsMargin * 2f);
            if (!bounds.Contains(player.transform.position))
            {
                Restart();
                return;
            }

            if (player.Input.ReleaseCursor.WasPressedThisFrame()) LockCursor(false);
            else if (Cursor.lockState != CursorLockMode.Locked
                     && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) LockCursor(true);
        }

        private void OnFlipped()
        {
            if (!Completed) Flips++;
        }

        public void CompleteLevel()
        {
            if (Completed) return;
            Completed = true;
            clearTime = Time.time;
            Debug.Log($"[FlipRoom] Level cleared: {Flips} flips, {ElapsedTime:0.0}s, {Stars} stars");
        }

        private bool restarting;

        public void Restart()
        {
            if (restarting) return;
            restarting = true;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private static void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
