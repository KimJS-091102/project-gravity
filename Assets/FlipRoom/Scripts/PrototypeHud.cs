using UnityEngine;

namespace FlipRoom
{
    /// <summary>
    /// Bare-bones IMGUI HUD for the prototype: crosshair, flip counter, gravity direction,
    /// controls and the clear message. To be replaced by the real UI in M4.
    /// </summary>
    public class PrototypeHud : MonoBehaviour
    {
        [SerializeField] private LevelManager level;
        [SerializeField] private PlayerController player;
        [SerializeField] private GravityGun gun;
        [SerializeField] private GrabHandler grab;

        private static readonly Color Ready = new Color(0.35f, 0.7f, 1f);
        private static readonly Color Waiting = new Color(0.55f, 0.6f, 0.7f);
        private static readonly Color TooFar = new Color(1f, 0.45f, 0.35f);
        private static readonly Color GrabHint = new Color(1f, 0.7f, 0.3f);

        private GUIStyle crosshair;
        private GUIStyle text;
        private GUIStyle banner;
        private GUIStyle small;
        private Door[] doors;

        private void OnGUI()
        {
            EnsureStyles();
            float w = Screen.width, h = Screen.height;

            // Crosshair: blue when a flip is ready, grey-blue when aiming at a surface mid-air.
            bool tooFar = gun.OutOfRangeDistance > 0f;
            crosshair.normal.textColor = gun.Ready ? Ready : gun.Target != null ? Waiting : tooFar ? TooFar : Color.white;
            GUI.Label(new Rect(w / 2f - 20f, h / 2f - 20f, 40f, 40f), "+", crosshair);

            if (tooFar && !level.Completed)
            {
                small.normal.textColor = TooFar;
                GUI.Label(new Rect(w / 2f - 150f, h / 2f - 48f, 300f, 24f),
                    $"너무 멀어요  {gun.OutOfRangeDistance:0.0}m / 최대 {gun.Range:0}m", small);
                small.normal.textColor = GrabHint;
            }

            if (grab != null && !level.Completed)
            {
                string hint = grab.Held != null ? "E: 놓기" : grab.LookTarget != null ? "E: 잡기" : null;
                if (hint != null) GUI.Label(new Rect(w / 2f - 100f, h / 2f + 18f, 200f, 24f), hint, small);
            }

            string limit = level.HasFlipLimit ? $"  · 남은 전환 {level.FlipsLeft}회" : "";
            string info =
                $"레벨 {level.LevelNumber}/{Mathf.Max(level.LevelCount, level.LevelNumber)} · {level.LevelName}\n" +
                $"중력 전환: {level.Flips}회  (목표 {level.TargetFlips}회){limit}\n" +
                $"중력 방향: {GravityManager.Describe(GravityManager.Instance.Direction)}\n" +
                $"시간: {level.ElapsedTime:0.0}초";
            GUI.Box(new Rect(16f, 16f, 360f, 98f), GUIContent.none);
            GUI.Label(new Rect(28f, 22f, 340f, 92f), info, text);

            if (level.HasFlipLimit && level.FlipsLeft == 0 && !level.Completed)
            {
                small.normal.textColor = TooFar;
                GUI.Label(new Rect(w / 2f - 150f, h / 2f - 72f, 300f, 24f), "전환 횟수를 다 썼어요 · R로 다시 시작", small);
                small.normal.textColor = GrabHint;
            }

            doors ??= FindObjectsByType<Door>(FindObjectsSortMode.None);
            foreach (var door in doors)
            {
                if (door == null || !door.CountingDown) continue;
                GUI.Label(new Rect(0f, 120f, w, 30f), $"문이 닫히기까지 {door.TimeLeft:0.0}초", banner);
                break;
            }

            const string controls = "WASD 이동 · Space 점프 · 우클릭 중력 전환 · E 잡기/놓기 · R 다시 시작 · Esc 마우스 해제 · 빨간색 = 위험";
            GUI.Label(new Rect(16f, h - 36f, w - 32f, 24f), controls, text);

            if (Cursor.lockState != CursorLockMode.Locked && !level.Completed)
            {
                GUI.Label(new Rect(0f, h / 2f + 40f, w, 30f), "클릭해서 계속하기", banner);
            }

            if (level.Completed)
            {
                string stars = new string('★', level.Stars) + new string('☆', 3 - level.Stars);
                string next = level.HasNextLevel
                    ? "Enter: 다음 레벨 · R: 다시 하기"
                    : "모든 레벨 클리어!\nEnter: 처음부터 · R: 다시 하기";
                string message = $"클리어!  {stars}\n전환 {level.Flips}회 · {level.ElapsedTime:0.0}초\n{next}";
                float boxH = level.HasNextLevel ? 110f : 140f;
                GUI.Box(new Rect(w / 2f - 220f, h / 2f - 130f, 440f, boxH), GUIContent.none);
                GUI.Label(new Rect(w / 2f - 220f, h / 2f - 128f, 440f, boxH - 4f), message, banner);
            }
        }

        private void EnsureStyles()
        {
            if (crosshair != null) return;
            crosshair = new GUIStyle(GUI.skin.label) { fontSize = 28, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            text = new GUIStyle(GUI.skin.label) { fontSize = 15 };
            text.normal.textColor = Color.white;
            banner = new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            banner.normal.textColor = Color.white;
            small = new GUIStyle(GUI.skin.label) { fontSize = 15, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            small.normal.textColor = GrabHint;
        }
    }
}
