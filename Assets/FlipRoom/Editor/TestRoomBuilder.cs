using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace FlipRoom.EditorTools
{
    /// <summary>
    /// Builds all levels automatically when any of them is missing, so Play works
    /// without going through the menu. Waits until play mode has been exited.
    /// </summary>
    [InitializeOnLoad]
    internal static class TestRoomAutoSetup
    {
        static TestRoomAutoSetup()
        {
            EditorApplication.delayCall += TryBuild;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode) EditorApplication.delayCall += TryBuild;
            };
        }

        private static void TryBuild()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            if (LevelBuilder.AllLevelsExist && LevelBuilder.LayoutsUpToDate) return;
            LevelBuilder.BuildAll();
        }
    }

    /// <summary>
    /// Menu: Flip Room > Build All Levels.
    /// Builds every prototype level as its own scene and puts them, in order, at the
    /// start of Build Settings so "next level" can load them by index.
    /// White = flippable, grey = not flippable, red = hazard (restarts), green = exit.
    /// </summary>
    public static partial class LevelBuilder
    {
        private const string Root = "Assets/FlipRoom";
        private const string SceneDir = Root + "/Scenes";
        private const string MaterialDir = Root + "/Materials";
        private const string OldTestRoomPath = SceneDir + "/M1_TestRoom.unity";

        private const int IgnoreRaycastLayer = 2;

        /// <summary>How far the gravity gun reaches. Level layouts are spaced around this.</summary>
        private const float FlipRange = 15f;

        /// <summary>Bump when layouts change, so existing scenes are rebuilt automatically.</summary>
        private const int LayoutVersion = 3;
        private static string LayoutVersionKey => "FlipRoom.LayoutVersion." + Application.dataPath;

        internal static bool LayoutsUpToDate => EditorPrefs.GetInt(LayoutVersionKey, 0) == LayoutVersion;

        private sealed class LevelDef
        {
            public string File;
            public string Name;
            public int TargetFlips;
            public System.Action<Room> Layout;
            /// <summary>Hard flip limit (0 = none).</summary>
            public int MaxFlips;
        }

        private static LevelDef[] allLevels;
        private static LevelDef[] Levels => allLevels ??= BaseLevels.Concat(ExtraLevels).ToArray();

        private static readonly LevelDef[] BaseLevels =
        {
            new LevelDef { File = "Level01_WallClimb", Name = "벽 오르기", TargetFlips = 1, Layout = WallClimb },
            new LevelDef { File = "Level02_Pit", Name = "구덩이 건너기", TargetFlips = 2, Layout = Pit },
            new LevelDef { File = "Level03_CeilingBridge", Name = "천장 다리", TargetFlips = 2, Layout = CeilingBridge },
            new LevelDef { File = "Level04_LongHall", Name = "긴 복도", TargetFlips = 3, Layout = LongHall },
            new LevelDef { File = "Level05_Tower", Name = "탑", TargetFlips = 2, Layout = Tower },
            new LevelDef { File = "Level06_HangingExit", Name = "매달린 출구", TargetFlips = 2, Layout = HangingExit },
            new LevelDef { File = "Level07_Zigzag", Name = "지그재그", TargetFlips = 3, Layout = Zigzag },
            new LevelDef { File = "Level08_FinalTest", Name = "마지막 시험", TargetFlips = 4, Layout = FinalTest },
            // World 2: boxes and pressure switches.
            new LevelDef { File = "Level09_BoxAndDoor", Name = "상자와 문", TargetFlips = 2, Layout = BoxAndDoor },
            new LevelDef { File = "Level10_CeilingSwitch", Name = "천장 스위치", TargetFlips = 1, Layout = CeilingSwitch },
            new LevelDef { File = "Level11_Bridge", Name = "다리 놓기", TargetFlips = 2, Layout = Bridge },
            // World 3: lasers and latching switches.
            new LevelDef { File = "Level12_LaserCurtain", Name = "레이저 커튼", TargetFlips = 2, Layout = LaserCurtainLevel },
            new LevelDef { File = "Level13_LatchDoor", Name = "잠기는 스위치", TargetFlips = 2, Layout = LatchDoor },
            new LevelDef { File = "Level14_Chimney", Name = "높은 굴뚝", TargetFlips = 3, Layout = Chimney },
            new LevelDef { File = "Level15_TwoBoxes", Name = "상자 두 개", TargetFlips = 4, Layout = TwoBoxes },
            new LevelDef { File = "Level16_WallLaser", Name = "벽의 레이저", TargetFlips = 2, Layout = WallLaser },
            // World 4: everything combined.
            new LevelDef { File = "Level17_DecoyBridge", Name = "함정 다리", TargetFlips = 2, Layout = DecoyBridge },
            new LevelDef { File = "Level18_ThreeKeys", Name = "세 개의 열쇠", TargetFlips = 4, Layout = ThreeKeys },
            new LevelDef { File = "Level19_CrossedSwitches", Name = "엇갈린 스위치", TargetFlips = 4, Layout = CrossedSwitches },
            new LevelDef { File = "Level20_TwoRooms", Name = "두 개의 방", TargetFlips = 4, Layout = TwoRooms },
            new LevelDef { File = "Level21_FinalExperiment", Name = "최종 실험", TargetFlips = 5, Layout = FinalExperiment },
        };

        private static string PathOf(LevelDef level) => $"{SceneDir}/{level.File}.unity";

        internal static bool AllLevelsExist =>
            Levels.All(l => AssetDatabase.LoadAssetAtPath<SceneAsset>(PathOf(l)) != null);

        [MenuItem("Flip Room/Build All Levels")]
        public static void BuildAll()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            EnsureFolder(Root, "Scenes");
            EnsureFolder(Root, "Materials");

            var materials = new Palette
            {
                White = GetOrCreateMaterial("Flippable", new Color(0.92f, 0.92f, 0.9f)),
                Grey = GetOrCreateMaterial("Locked", new Color(0.28f, 0.29f, 0.32f)),
                Green = GetOrCreateMaterial("Exit", new Color(0.2f, 0.85f, 0.4f), new Color(0.1f, 0.9f, 0.35f) * 1.5f),
                Red = GetOrCreateMaterial("Hazard", new Color(0.9f, 0.15f, 0.1f), new Color(1f, 0.12f, 0.05f) * 1.3f),
                Orange = GetOrCreateMaterial("Box", new Color(1f, 0.55f, 0.12f)),
                Door = GetOrCreateMaterial("Door", new Color(0.14f, 0.15f, 0.18f)),
                Pad = GetOrCreateMaterial("SwitchPad", new Color(0.12f, 0.3f, 0.2f), Color.black),
                Purple = GetOrCreateMaterial("AnchoredBox", new Color(0.6f, 0.3f, 0.95f), new Color(0.25f, 0.1f, 0.45f)),
            };

            foreach (var level in Levels) BuildLevel(level, materials);

            UpdateBuildSettings();
            EditorPrefs.SetInt(LayoutVersionKey, LayoutVersion);

            // The single M1 test room is now level 2; drop the old copy.
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(OldTestRoomPath) != null)
            {
                AssetDatabase.MoveAssetToTrash(OldTestRoomPath);
            }

            EditorSceneManager.OpenScene(PathOf(Levels[0]));
            Debug.Log($"[FlipRoom] Built {Levels.Length} levels. Level 1 is open. Press Play to try it.");
        }

        // ───────────────────────── Levels ─────────────────────────

        /// <summary>
        /// Level 1 (1 flip): a tall shaft. Flip onto the white +X wall, walk up it around
        /// the red band, and reach the exit near the top.
        /// </summary>
        private static void WallClimb(Room r)
        {
            r.PlayerStart = new Vector3(-2f, -3.1f, -2f);
            r.PlayArea = new Bounds(new Vector3(0f, 4f, 0f), new Vector3(8f, 16f, 8f));

            r.Solid("Floor", new Vector3(0f, -4.5f, 0f), new Vector3(8f, 1f, 8f), false);
            r.Solid("Ceiling", new Vector3(0f, 12.5f, 0f), new Vector3(8f, 1f, 8f), false);
            r.Solid("Wall +X", new Vector3(4.5f, 4f, 0f), new Vector3(1f, 18f, 10f), true);
            r.Solid("Wall -X", new Vector3(-4.5f, 4f, 0f), new Vector3(1f, 18f, 10f), false);
            r.Solid("Wall -Z", new Vector3(0f, 4f, -4.5f), new Vector3(8f, 18f, 1f), false);
            r.Solid("Wall +Z", new Vector3(0f, 4f, 4.5f), new Vector3(8f, 18f, 1f), false);

            // Leaves a 2 m gap at z = 2..4 to walk through.
            r.Lava("Hazard Band", new Vector3(3.25f, 4f, -1f), new Vector3(1.5f, 2f, 6f));

            r.Exit(new Vector3(4f, 9f, 0f), Vector3.left);

            r.Lamp(new Vector3(0f, 0f, 0f));
            r.Lamp(new Vector3(0f, 8f, 0f));
        }

        /// <summary>
        /// Level 2 (2 flips, the original M1 room): flip onto the +X wall, walk past the pit,
        /// flip onto the white ceiling patch and walk into the exit.
        /// </summary>
        private static void Pit(Room r)
        {
            r.PlayerStart = new Vector3(0f, -3.1f, -12f);
            r.PlayArea = new Bounds(Vector3.zero, new Vector3(8f, 8f, 30f));

            r.Solid("Floor Near", new Vector3(0f, -4.5f, -9f), new Vector3(8f, 1f, 12f), true);
            r.Solid("Floor Far", new Vector3(0f, -4.5f, 9f), new Vector3(8f, 1f, 12f), true);
            r.Solid("Ceiling Near", new Vector3(0f, 4.5f, -9f), new Vector3(8f, 1f, 12f), false);
            r.Solid("Ceiling Middle Far", new Vector3(0f, 4.5f, 5.5f), new Vector3(8f, 1f, 5f), false);
            r.Solid("Ceiling Exit Patch", new Vector3(0f, 4.5f, 11.5f), new Vector3(8f, 1f, 7f), true);
            r.Solid("Wall +X", new Vector3(4.5f, 0f, 0f), new Vector3(1f, 10f, 32f), true);
            r.Solid("Wall -X", new Vector3(-4.5f, 0f, 0f), new Vector3(1f, 10f, 32f), false);
            r.Solid("Wall -Z", new Vector3(0f, 0f, -15.5f), new Vector3(8f, 10f, 1f), false);
            r.Solid("Wall +Z", new Vector3(0f, 0f, 15.5f), new Vector3(8f, 10f, 1f), false);
            r.Solid("Step", new Vector3(-2f, -3.5f, -9f), new Vector3(2f, 1f, 2f), false);

            r.Exit(new Vector3(0f, 4f, 12f), Vector3.down);

            foreach (float z in new[] { -10f, 0f, 10f }) r.Lamp(new Vector3(0f, 0f, z));
        }

        /// <summary>
        /// Level 3 (2 flips): a lava floor too wide to jump. Flip onto the white ceiling,
        /// walk over the lava, then flip back down onto the white island with the exit.
        /// </summary>
        private static void CeilingBridge(Room r)
        {
            r.PlayerStart = new Vector3(0f, -3.1f, -15f);
            r.PlayArea = new Bounds(Vector3.zero, new Vector3(8f, 8f, 36f));

            r.Solid("Start Floor", new Vector3(0f, -4.5f, -14f), new Vector3(8f, 1f, 8f), false);   // z -18..-10
            r.Solid("Lava Bed A", new Vector3(0f, -4.5f, -4f), new Vector3(8f, 1f, 12f), false);    // z -10..2
            r.Solid("Island", new Vector3(0f, -4.5f, 5f), new Vector3(8f, 1f, 6f), true);           // z 2..8
            r.Solid("Lava Bed B", new Vector3(0f, -4.5f, 13f), new Vector3(8f, 1f, 10f), false);    // z 8..18
            r.Lava("Lava A", new Vector3(0f, -3.85f, -4f), new Vector3(8f, 0.3f, 12f));
            r.Lava("Lava B", new Vector3(0f, -3.85f, 13f), new Vector3(8f, 0.3f, 10f));

            r.Solid("Ceiling Bridge", new Vector3(0f, 4.5f, -6f), new Vector3(8f, 1f, 24f), true);  // z -18..6
            r.Solid("Ceiling Far", new Vector3(0f, 4.5f, 12f), new Vector3(8f, 1f, 12f), false);    // z 6..18
            r.Solid("Wall +X", new Vector3(4.5f, 0f, 0f), new Vector3(1f, 10f, 38f), false);
            r.Solid("Wall -X", new Vector3(-4.5f, 0f, 0f), new Vector3(1f, 10f, 38f), false);
            r.Solid("Wall -Z", new Vector3(0f, 0f, -18.5f), new Vector3(8f, 10f, 1f), false);
            r.Solid("Wall +Z", new Vector3(0f, 0f, 18.5f), new Vector3(8f, 10f, 1f), false);

            r.Exit(new Vector3(0f, -4f, 6f), Vector3.up);

            foreach (float z in new[] { -12f, 0f, 12f }) r.Lamp(new Vector3(0f, 0f, z));
        }

        /// <summary>
        /// Level 4 (3 flips): a 48 m hall over lava. The far wall is out of range (15 m) until
        /// late. +X wall → ceiling (around the red fin) → far +Z wall, where the exit is.
        /// </summary>
        private static void LongHall(Room r)
        {
            r.PlayerStart = new Vector3(0f, -3.1f, -20f);
            r.PlayArea = new Bounds(Vector3.zero, new Vector3(8f, 8f, 48f));

            r.Solid("Start Pad", new Vector3(0f, -4.5f, -20f), new Vector3(8f, 1f, 8f), false);     // z -24..-16
            r.Solid("Lava Bed", new Vector3(0f, -4.5f, 4f), new Vector3(8f, 1f, 40f), false);       // z -16..24
            r.Lava("Lava", new Vector3(0f, -3.85f, 4f), new Vector3(8f, 0.3f, 40f));

            r.Solid("Ceiling Near", new Vector3(0f, 4.5f, -12f), new Vector3(8f, 1f, 24f), false);  // z -24..0
            r.Solid("Ceiling Patch", new Vector3(0f, 4.5f, 7f), new Vector3(8f, 1f, 14f), true);    // z 0..14 (over 15 m from the start pad)
            r.Solid("Ceiling Far", new Vector3(0f, 4.5f, 19f), new Vector3(8f, 1f, 10f), false);    // z 14..24

            r.Solid("Wall +X Near", new Vector3(4.5f, 0f, -19.5f), new Vector3(1f, 10f, 11f), false); // z -25..-14
            r.Solid("Wall +X Patch", new Vector3(4.5f, 0f, -4f), new Vector3(1f, 10f, 20f), true);    // z -14..6
            r.Solid("Wall +X Far", new Vector3(4.5f, 0f, 15.5f), new Vector3(1f, 10f, 19f), false);   // z 6..25
            r.Solid("Wall -X", new Vector3(-4.5f, 0f, 0f), new Vector3(1f, 10f, 50f), false);
            r.Solid("Wall -Z", new Vector3(0f, 0f, -24.5f), new Vector3(8f, 10f, 1f), false);
            r.Solid("Wall +Z", new Vector3(0f, 0f, 24.5f), new Vector3(8f, 10f, 1f), true);

            // Blocks walking along the +X wall; on the ceiling you can pass it at x < 1.5.
            r.Lava("Laser Fin", new Vector3(2.75f, 0f, 7f), new Vector3(2.5f, 8f, 2f));

            r.Exit(new Vector3(0f, 0f, 24f), Vector3.back);

            foreach (float z in new[] { -20f, -10f, 0f, 10f, 20f }) r.Lamp(new Vector3(0f, 0f, z));
        }

        /// <summary>
        /// Level 5 (2 flips): a 32 m shaft. Climb the white lower half of the +X wall (a red
        /// band stops you at 12 m), then flip across to the white upper half of the -X wall,
        /// which is out of range from the floor, and climb around a second band to the exit.
        /// </summary>
        private static void Tower(Room r)
        {
            r.PlayerStart = new Vector3(2f, -3.1f, 0f);
            r.PlayArea = new Bounds(new Vector3(0f, 12f, 0f), new Vector3(8f, 32f, 8f));

            r.Solid("Floor", new Vector3(0f, -4.5f, 0f), new Vector3(8f, 1f, 8f), false);
            r.Solid("Ceiling", new Vector3(0f, 28.5f, 0f), new Vector3(8f, 1f, 8f), false);
            r.Solid("Wall +X Low", new Vector3(4.5f, 3.5f, 0f), new Vector3(1f, 17f, 10f), true);    // y -5..12
            r.Solid("Wall +X High", new Vector3(4.5f, 20.5f, 0f), new Vector3(1f, 17f, 10f), false); // y 12..29
            r.Solid("Wall -X Low", new Vector3(-4.5f, 4.5f, 0f), new Vector3(1f, 19f, 10f), false);  // y -5..14
            r.Solid("Wall -X High", new Vector3(-4.5f, 21.5f, 0f), new Vector3(1f, 15f, 10f), true); // y 14..29
            r.Solid("Wall -Z", new Vector3(0f, 12f, -4.5f), new Vector3(8f, 34f, 1f), false);
            r.Solid("Wall +Z", new Vector3(0f, 12f, 4.5f), new Vector3(8f, 34f, 1f), false);

            r.Lava("Band +X", new Vector3(2.75f, 13f, 0f), new Vector3(2.5f, 2f, 8f));      // full width
            r.Lava("Band -X", new Vector3(-3.25f, 19f, -1.5f), new Vector3(1.5f, 2f, 5f));  // gap at z 1..4

            r.Exit(new Vector3(-4f, 24f, 0f), Vector3.right);

            foreach (float y in new[] { 0f, 8f, 16f, 24f }) r.Lamp(new Vector3(0f, y, 0f));
        }

        /// <summary>
        /// Level 6 (2 flips): the exit hangs under a white slab over lava. Flip onto the +X
        /// wall, walk along it until you are right under the slab, then aim at the slab's
        /// underside so you fall up onto it. Flip from anywhere else and you land on the ceiling.
        /// </summary>
        private static void HangingExit(Room r)
        {
            r.PlayerStart = new Vector3(0f, -3.1f, -18f);
            r.PlayArea = new Bounds(new Vector3(0f, 2f, -2f), new Vector3(8f, 12f, 36f));

            r.Solid("Start Pad", new Vector3(0f, -4.5f, -17f), new Vector3(8f, 1f, 6f), false);    // z -20..-14
            r.Solid("Lava Bed", new Vector3(0f, -4.5f, 1f), new Vector3(8f, 1f, 30f), false);      // z -14..16
            r.Lava("Lava", new Vector3(0f, -3.85f, 1f), new Vector3(8f, 0.3f, 30f));
            r.Solid("Ceiling", new Vector3(0f, 8.5f, -2f), new Vector3(8f, 1f, 36f), false);

            r.Solid("Wall +X Near", new Vector3(4.5f, 2f, -9.5f), new Vector3(1f, 14f, 23f), true); // z -21..2
            r.Solid("Wall +X Far", new Vector3(4.5f, 2f, 9.5f), new Vector3(1f, 14f, 15f), false); // z 2..17
            r.Solid("Wall -X", new Vector3(-4.5f, 2f, -2f), new Vector3(1f, 14f, 38f), false);
            r.Solid("Wall -Z", new Vector3(0f, 2f, -20.5f), new Vector3(8f, 14f, 1f), false);
            r.Solid("Wall +Z", new Vector3(0f, 2f, 16.5f), new Vector3(8f, 14f, 1f), false);

            r.Solid("Hanging Slab", new Vector3(0f, 0.5f, 7f), new Vector3(8f, 1f, 6f), true);     // y 0..1, z 4..10

            r.Exit(new Vector3(0f, 0f, 7f), Vector3.down);

            r.Lamp(new Vector3(0f, 2f, -14f));
            r.Lamp(new Vector3(0f, 2f, -3f));
            r.Lamp(new Vector3(0f, -2f, 7f));
            r.Lamp(new Vector3(0f, 5f, 10f));
        }

        /// <summary>
        /// Level 7 (3 flips): red fins cut each side wall, so you zigzag:
        /// +X wall → across to the -X wall → back to the far part of the +X wall, where the exit is.
        /// </summary>
        private static void Zigzag(Room r)
        {
            r.PlayerStart = new Vector3(0f, -3.1f, -18f);
            r.PlayArea = new Bounds(Vector3.zero, new Vector3(8f, 8f, 40f));

            r.Solid("Start Pad", new Vector3(0f, -4.5f, -18f), new Vector3(8f, 1f, 4f), false);    // z -20..-16
            r.Solid("Lava Bed", new Vector3(0f, -4.5f, 2f), new Vector3(8f, 1f, 36f), false);      // z -16..20
            r.Lava("Lava", new Vector3(0f, -3.85f, 2f), new Vector3(8f, 0.3f, 36f));
            r.Solid("Ceiling", new Vector3(0f, 4.5f, 0f), new Vector3(8f, 1f, 40f), false);

            r.Solid("Wall +X Near", new Vector3(4.5f, 0f, -12.5f), new Vector3(1f, 10f, 17f), true); // z -21..-4
            r.Solid("Wall +X Mid", new Vector3(4.5f, 0f, 1f), new Vector3(1f, 10f, 10f), false);     // z -4..6
            r.Solid("Wall +X Far", new Vector3(4.5f, 0f, 13.5f), new Vector3(1f, 10f, 15f), true);   // z 6..21
            r.Solid("Wall -X Near", new Vector3(-4.5f, 0f, -9.5f), new Vector3(1f, 10f, 23f), false); // z -21..2
            r.Solid("Wall -X Mid", new Vector3(-4.5f, 0f, 5f), new Vector3(1f, 10f, 6f), true);        // z 2..8 (over 15 m from the start pad)
            r.Solid("Wall -X Far", new Vector3(-4.5f, 0f, 14.5f), new Vector3(1f, 10f, 13f), false);   // z 8..21
            r.Solid("Wall -Z", new Vector3(0f, 0f, -20.5f), new Vector3(8f, 10f, 1f), false);
            r.Solid("Wall +Z", new Vector3(0f, 0f, 20.5f), new Vector3(8f, 10f, 1f), false);

            r.Lava("Fin +X", new Vector3(2.75f, 0f, 1f), new Vector3(2.5f, 8f, 2f));    // z 0..2
            r.Lava("Fin -X", new Vector3(-2.75f, 0f, 11f), new Vector3(2.5f, 8f, 2f));  // z 10..12

            r.Exit(new Vector3(4f, 0f, 16f), Vector3.left);

            foreach (float z in new[] { -16f, -6f, 4f, 14f }) r.Lamp(new Vector3(0f, 0f, z));
        }

        /// <summary>
        /// Level 8 (4 flips): everything at once. +X wall → ceiling (squeeze between two fins)
        /// → -X wall (duck under the hanging fin) → far +Z wall with the exit.
        /// </summary>
        private static void FinalTest(Room r)
        {
            r.PlayerStart = new Vector3(0f, -3.1f, -20f);
            r.PlayArea = new Bounds(new Vector3(0f, 0f, 3f), new Vector3(8f, 8f, 54f));

            r.Solid("Start Pad", new Vector3(0f, -4.5f, -20f), new Vector3(8f, 1f, 8f), false);    // z -24..-16
            r.Solid("Lava Bed", new Vector3(0f, -4.5f, 7f), new Vector3(8f, 1f, 46f), false);      // z -16..30
            r.Lava("Lava", new Vector3(0f, -3.85f, 7f), new Vector3(8f, 0.3f, 46f));

            r.Solid("Ceiling Near", new Vector3(0f, 4.5f, -12f), new Vector3(8f, 1f, 24f), false); // z -24..0
            r.Solid("Ceiling Patch", new Vector3(0f, 4.5f, 5f), new Vector3(8f, 1f, 10f), true);   // z 0..10
            r.Solid("Ceiling Far", new Vector3(0f, 4.5f, 20f), new Vector3(8f, 1f, 20f), false);   // z 10..30

            r.Solid("Wall +X Near", new Vector3(4.5f, 0f, -19.5f), new Vector3(1f, 10f, 11f), false); // z -25..-14
            r.Solid("Wall +X Patch", new Vector3(4.5f, 0f, -7f), new Vector3(1f, 10f, 14f), true);    // z -14..0
            r.Solid("Wall +X Far", new Vector3(4.5f, 0f, 15.5f), new Vector3(1f, 10f, 31f), false);   // z 0..31
            r.Solid("Wall -X Near", new Vector3(-4.5f, 0f, -8.5f), new Vector3(1f, 10f, 33f), false); // z -25..8
            r.Solid("Wall -X Far", new Vector3(-4.5f, 0f, 19.5f), new Vector3(1f, 10f, 23f), true);   // z 8..31
            r.Solid("Wall -Z", new Vector3(0f, 0f, -24.5f), new Vector3(8f, 10f, 1f), false);
            r.Solid("Wall +Z", new Vector3(0f, 0f, 30.5f), new Vector3(8f, 10f, 1f), true);

            r.Lava("Fin +X", new Vector3(2.75f, 0f, 3f), new Vector3(2.5f, 8f, 2f));         // z 2..4
            r.Lava("Fin -X", new Vector3(-2.75f, 0f, 5f), new Vector3(2.5f, 8f, 2f));        // z 4..6
            r.Lava("Hanging Fin", new Vector3(0f, 2.75f, 13f), new Vector3(8f, 2.5f, 2f));   // y 1.5..4, z 12..14

            r.Exit(new Vector3(0f, 0f, 30f), Vector3.back);

            foreach (float z in new[] { -20f, -10f, 0f, 10f, 20f, 28f }) r.Lamp(new Vector3(0f, 0f, z));
        }

        /// <summary>
        /// Level 9 (2 flips): the box sits on a shelf too high to reach. Flip onto the white +X
        /// wall so the box falls off the shelf onto the wall, pick it up, flip back to the floor
        /// carrying it, and drop it on the switch to open the door to the exit.
        /// </summary>
        private static void BoxAndDoor(Room r)
        {
            r.PlayerStart = new Vector3(-3f, -3.1f, -6f);
            r.PlayArea = new Bounds(Vector3.zero, new Vector3(12f, 8f, 16f));

            r.Solid("Floor", new Vector3(0f, -4.5f, 0f), new Vector3(12f, 1f, 16f), true);
            r.Solid("Ceiling", new Vector3(0f, 4.5f, 0f), new Vector3(12f, 1f, 16f), false);
            r.Solid("Wall +X", new Vector3(6.5f, 0f, 0f), new Vector3(1f, 10f, 18f), true);
            r.Solid("Wall -X", new Vector3(-6.5f, 0f, 0f), new Vector3(1f, 10f, 18f), false);
            r.Solid("Wall -Z", new Vector3(0f, 0f, -8.5f), new Vector3(12f, 10f, 1f), false);
            r.Solid("Wall +Z", new Vector3(0f, 0f, 8.5f), new Vector3(12f, 10f, 1f), false);

            // Partition at z = 4 with a 2 × 3 m doorway in the middle.
            r.Solid("Partition L", new Vector3(-3.5f, 0f, 4.25f), new Vector3(5f, 8f, 0.5f), false);
            r.Solid("Partition R", new Vector3(3.5f, 0f, 4.25f), new Vector3(5f, 8f, 0.5f), false);
            r.Solid("Partition Top", new Vector3(0f, 1.5f, 4.25f), new Vector3(2f, 5f, 0.5f), false);

            r.Solid("Shelf", new Vector3(4.5f, 1.5f, -2f), new Vector3(3f, 1f, 4f), false); // x 3..6, top at y 2
            r.Box(new Vector3(4.5f, 2.5f, -2f));

            var sw = r.Switch(new Vector3(-3f, -4f, -2f), Vector3.up);
            r.Door("Door", new Vector3(0f, -2.5f, 4.25f), new Vector3(2f, 3f, 0.4f), new Vector3(0f, 3f, 0f), sw);

            r.Exit(new Vector3(0f, -4f, 6.5f), Vector3.up);

            r.Lamp(new Vector3(-2f, 0f, -4f));
            r.Lamp(new Vector3(3f, 0f, -2f));
            r.Lamp(new Vector3(0f, 0f, 6f));
        }

        /// <summary>
        /// Level 10 (1 flip): the switch and the doorway are on the ceiling. Pick up the box,
        /// flip onto the ceiling while carrying it, set it on the ceiling switch, walk through.
        /// </summary>
        private static void CeilingSwitch(Room r)
        {
            r.PlayerStart = new Vector3(-2f, -3.1f, -6f);
            r.PlayArea = new Bounds(Vector3.zero, new Vector3(10f, 8f, 16f));

            r.Solid("Floor", new Vector3(0f, -4.5f, 0f), new Vector3(10f, 1f, 16f), false);
            r.Solid("Ceiling", new Vector3(0f, 4.5f, 0f), new Vector3(10f, 1f, 16f), true);
            r.Solid("Wall +X", new Vector3(5.5f, 0f, 0f), new Vector3(1f, 10f, 18f), false);
            r.Solid("Wall -X", new Vector3(-5.5f, 0f, 0f), new Vector3(1f, 10f, 18f), false);
            r.Solid("Wall -Z", new Vector3(0f, 0f, -8.5f), new Vector3(10f, 10f, 1f), false);
            r.Solid("Wall +Z", new Vector3(0f, 0f, 8.5f), new Vector3(10f, 10f, 1f), false);

            // Partition at z = 4; the doorway is at the ceiling end (y 1..4).
            r.Solid("Partition Low", new Vector3(0f, -1.5f, 4.25f), new Vector3(10f, 5f, 0.5f), false);
            r.Solid("Partition L", new Vector3(-3f, 2.5f, 4.25f), new Vector3(4f, 3f, 0.5f), false);
            r.Solid("Partition R", new Vector3(3f, 2.5f, 4.25f), new Vector3(4f, 3f, 0.5f), false);

            r.Box(new Vector3(2f, -3.5f, -3f));

            var sw = r.Switch(new Vector3(-3f, 4f, 0f), Vector3.down);
            r.Door("Door", new Vector3(0f, 2.5f, 4.25f), new Vector3(2f, 3f, 0.4f), new Vector3(0f, -3f, 0f), sw);

            r.Exit(new Vector3(0f, 4f, 6.5f), Vector3.down);

            r.Lamp(new Vector3(0f, 0f, -4f));
            r.Lamp(new Vector3(0f, 0f, 6f));
        }

        /// <summary>
        /// Level 11 (2 flips): the switch that raises a bridge over the lava is on your side,
        /// but the box is on the far side. Flip to the ceiling (the box falls up too), walk over,
        /// carry it back, flip down onto the white floor and drop it on the switch.
        /// </summary>
        private static void Bridge(Room r)
        {
            r.PlayerStart = new Vector3(0f, -3.1f, -9f);
            r.PlayArea = new Bounds(new Vector3(0f, 0f, 1f), new Vector3(8f, 8f, 26f));

            r.Solid("Start Floor", new Vector3(0f, -4.5f, -7f), new Vector3(8f, 1f, 10f), true);  // z -12..-2
            r.Solid("Lava Bed", new Vector3(0f, -4.5f, 2f), new Vector3(8f, 1f, 8f), false);      // z -2..6
            r.Lava("Lava", new Vector3(0f, -3.925f, 2f), new Vector3(8f, 0.15f, 8f));
            r.Solid("Far Floor", new Vector3(0f, -4.5f, 10f), new Vector3(8f, 1f, 8f), false);    // z 6..14

            r.Solid("Ceiling Start", new Vector3(0f, 4.5f, -7f), new Vector3(8f, 1f, 10f), true); // z -12..-2
            r.Solid("Ceiling Far", new Vector3(0f, 4.5f, 6f), new Vector3(8f, 1f, 16f), false);   // z -2..14
            r.Solid("Wall +X", new Vector3(4.5f, 0f, 1f), new Vector3(1f, 10f, 28f), false);
            r.Solid("Wall -X", new Vector3(-4.5f, 0f, 1f), new Vector3(1f, 10f, 28f), false);
            r.Solid("Wall -Z", new Vector3(0f, 0f, -12.5f), new Vector3(8f, 10f, 1f), false);
            r.Solid("Wall +Z", new Vector3(0f, 0f, 14.5f), new Vector3(8f, 10f, 1f), false);

            r.Box(new Vector3(2f, -3.5f, 9f));

            var sw = r.Switch(new Vector3(-2f, -4f, -7f), Vector3.up);
            // Hidden in the lava bed; rises 1 m so its top (y -3.8) sits just above the lava.
            r.Door("Bridge", new Vector3(0f, -5.05f, 2f), new Vector3(3f, 0.5f, 8f), new Vector3(0f, 1f, 0f), sw);

            r.Exit(new Vector3(0f, -4f, 11f), Vector3.up);

            foreach (float z in new[] { -8f, 2f, 10f }) r.Lamp(new Vector3(0f, 0f, z));
        }

        // ───────── Worlds 3–4. Flip range is 10 m; white panels are 0.1 m thick. ─────────

        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        /// <summary>A partition across the room at z..z+0.5 with a 2 × 3 m doorway on the floor, closed by a door.</summary>
        private static void FloorDoorway(Room r, string name, float x0, float x1, float y0, float y1, float z, params PressureSwitch[] switches)
        {
            r.SolidB($"{name} Wall L", V(x0, y0, z), V(-1f, y1, z + 0.5f));
            r.SolidB($"{name} Wall R", V(1f, y0, z), V(x1, y1, z + 0.5f));
            r.SolidB($"{name} Lintel", V(-1f, y0 + 3f, z), V(1f, y1, z + 0.5f));
            r.DoorB($"{name} Door", V(-1f, y0, z + 0.05f), V(1f, y0 + 3f, z + 0.45f), V(0f, 3f, 0f), switches);
        }

        /// <summary>
        /// Level 12 (2 flips): a laser curtain blocks the exit. The box that switches it off sits
        /// on a pillar out of reach: flip onto the +X wall so it falls off, carry it back down,
        /// and set it on the red emitter.
        /// </summary>
        private static void LaserCurtainLevel(Room r)
        {
            r.PlayerStart = V(-2f, -2.85f, -8f);
            r.PlayArea = new Bounds(Vector3.zero, V(8f, 8f, 20f));
            r.Shell(V(-4f, -4f, -10f), V(4f, 4f, 10f));
            r.Panel("Floor Panel", V(-4f, -4f, -10f), V(4f, -3.9f, 10f));
            r.Panel("Wall +X Panel", V(3.9f, -3.9f, -10f), V(4f, 4f, 10f));

            r.SolidB("Pillar", V(2f, -3.9f, -6f), V(3.9f, 0f, -4f));
            r.Box(V(2.95f, 0.5f, -5f));

            var emitter = r.Emitter(V(-2f, -3.9f, -2f), Vector3.up);
            r.Curtain("Laser Curtain", V(-4f, -4f, 2f), V(4f, 4f, 2.1f), emitter);

            r.Exit(V(0f, -3.9f, 7f), Vector3.up);
            foreach (float z in new[] { -6f, 0f, 6f }) r.Lamp(V(0f, 0f, z));
        }

        /// <summary>
        /// Level 13 (2 flips): the first door opens from a yellow latching switch on the ceiling
        /// (it stays open once pressed). The second door needs the box on its floor switch.
        /// Box in hand → ceiling → latch → back down → carry the box through → second switch.
        /// </summary>
        private static void LatchDoor(Room r)
        {
            r.PlayerStart = V(-2f, -2.85f, -10f);
            r.PlayArea = new Bounds(Vector3.zero, V(10f, 8f, 24f));
            r.Shell(V(-5f, -4f, -12f), V(5f, 4f, 12f));
            r.Panel("Floor Panel", V(-5f, -4f, -12f), V(5f, -3.9f, 0f));
            r.Panel("Ceiling Panel", V(-5f, 3.9f, -12f), V(5f, 4f, 0f));

            var latch = r.LatchSwitch(V(3f, 3.9f, -6f), Vector3.down);
            FloorDoorway(r, "Partition 1", -5f, 5f, -4f, 4f, 0f, latch);

            var plate = r.Switch(V(3f, -4f, 3f), Vector3.up);
            FloorDoorway(r, "Partition 2", -5f, 5f, -4f, 4f, 6f, plate);

            r.Box(V(-3f, -3.4f, -8f));
            r.Exit(V(0f, -4f, 9.5f), Vector3.up);
            foreach (float z in new[] { -8f, 3f, 9f }) r.Lamp(V(0f, 0f, z));
        }

        /// <summary>
        /// Level 14 (3 flips): a tall chimney. Three white wall sections, each cut off at the top
        /// by a red band, and each next one only in range from just below that band:
        /// +X low → -X middle → +X high, where the exit is. Same as the chimney template.
        /// </summary>
        private static void Chimney(Room r) => Chimney(r, 3, false, false);

        /// <summary>
        /// Level 15 (4 flips): the door needs a box on each of two plates. One box is on a pillar
        /// (fetch it via the +X wall), the other across the lava (fetch it via the ceiling).
        /// Boxes fall with every flip, so the order matters: a box on a plate rises straight up
        /// when you flip to the ceiling and drops straight back when you flip down.
        /// </summary>
        private static void TwoBoxes(Room r)
        {
            r.PlayerStart = V(-3f, -2.85f, -4f);
            r.PlayArea = new Bounds(Vector3.zero, V(12f, 8f, 20f));
            r.Shell(V(-6f, -4f, -10f), V(6f, 4f, 10f));
            r.Panel("Floor Panel", V(-6f, -4f, -5.5f), V(6f, -3.9f, 2f));
            r.Panel("Ceiling Panel", V(-6f, 3.9f, -5.5f), V(6f, 4f, 2f));
            r.Panel("Wall +X Panel", V(5.9f, -3.9f, -5.5f), V(6f, 4f, 2f));
            r.LavaB("Lava", V(-6f, -4f, 2f), V(6f, -3.7f, 7f));

            r.SolidB("Pillar", V(4f, -3.9f, -4f), V(5.9f, 0f, -2f));
            r.Box(V(5f, 0.5f, -3f));
            r.Box(V(-3f, -3.5f, 8.5f));

            var a = r.Switch(V(-2f, -3.9f, -2f), Vector3.up);
            var b = r.Switch(V(2f, -3.9f, -2f), Vector3.up);
            FloorDoorway(r, "Partition", -6f, 6f, -4f, 4f, -6f, a, b);

            r.Exit(V(0f, -4f, -8f), Vector3.up);
            foreach (float z in new[] { -8f, -2f, 5f }) r.Lamp(V(0f, 0f, z));
        }

        /// <summary>
        /// Level 16 (2 flips): the emitter is on the +X wall, 16 m of lava away from the start
        /// floor (out of range), so you go via the ceiling. The box sits across the lava and
        /// falls up with you. Ceiling → grab the box → +X wall → box on the emitter → exit.
        /// </summary>
        private static void WallLaser(Room r)
        {
            r.PlayerStart = V(-5f, -3f, -5f);
            r.PlayArea = new Bounds(V(3f, 0f, 0f), V(20f, 8f, 16f));
            r.Shell(V(-7f, -4f, -8f), V(13f, 4f, 8f));
            r.LavaB("Lava", V(-3f, -4f, -8f), V(13f, -3.7f, 8f));
            r.SolidB("Box Stand", V(10f, -4f, -6f), V(12f, -3.5f, -4f));
            r.Box(V(11f, -3f, -5f));

            r.Panel("Ceiling Panel", V(-7f, 3.9f, -8f), V(-1f, 4f, 8f));
            r.Panel("Wall +X Panel", V(12.9f, -4f, -8f), V(13f, 4f, 0f));

            var emitter = r.Emitter(V(12.9f, 0f, -2f), Vector3.left);
            r.Curtain("Laser Curtain", V(-7f, -4f, 2f), V(13f, 4f, 2.1f), emitter);

            r.Exit(V(13f, 0f, 5f), Vector3.left);
            r.Lamp(V(-5f, 0f, -4f));
            r.Lamp(V(3f, 0f, -4f));
            r.Lamp(V(10f, 0f, -4f));
            r.Lamp(V(9f, 0f, 5f));
        }

        /// <summary>
        /// Level 17 (2 flips): a plate raises a bridge over the lava, but the far side has a laser
        /// emitter that needs the same box. Using the bridge leaves the box behind. Carry the box
        /// across on the ceiling instead and drop down on the far side.
        /// </summary>
        private static void DecoyBridge(Room r)
        {
            r.PlayerStart = V(-2f, -2.85f, -10f);
            r.PlayArea = new Bounds(Vector3.zero, V(8f, 8f, 24f));
            r.Shell(V(-4f, -4f, -12f), V(4f, 4f, 12f));
            r.Panel("Start Floor", V(-4f, -4f, -12f), V(4f, -3.9f, -4f));
            r.LavaB("Lava", V(-4f, -4f, -4f), V(4f, -3.85f, 4f));
            r.Panel("Far Floor", V(-4f, -4f, 4f), V(4f, -3.9f, 12f));
            r.Panel("Ceiling Panel", V(-4f, 3.9f, -12f), V(4f, 4f, 12f));

            var plate = r.Switch(V(-2f, -3.9f, -8f), Vector3.up);
            r.DoorB("Bridge", V(-1.5f, -5.3f, -4f), V(1.5f, -4.8f, 4f), V(0f, 1f, 0f), plate);
            r.Box(V(2f, -3.4f, -8f));

            var emitter = r.Emitter(V(2f, -3.9f, 5.5f), Vector3.up);
            r.Curtain("Laser Curtain", V(-4f, -4f, 7f), V(4f, 4f, 7.1f), emitter);

            r.Exit(V(0f, -3.9f, 10f), Vector3.up);
            foreach (float z in new[] { -8f, 0f, 9f }) r.Lamp(V(0f, 0f, z));
        }

        /// <summary>
        /// Level 18 (4 flips): the exit is locked in a cage on the start pad. Its door needs three
        /// yellow latching switches: on the ceiling, on the island across the lava, and on the
        /// +X wall. Collect all three, then come back down to the start pad.
        /// </summary>
        private static void ThreeKeys(Room r)
        {
            r.PlayerStart = V(2f, -2.85f, -4f);
            r.PlayArea = new Bounds(V(0f, 1f, 0f), V(10f, 10f, 12f));
            r.Shell(V(-5f, -4f, -6f), V(5f, 6f, 6f));
            r.Panel("Start Pad", V(-5f, -4f, -6f), V(5f, -3.9f, -2f));
            r.LavaB("Lava", V(-5f, -4f, -2f), V(5f, -3.7f, 3f));
            r.Panel("Island", V(-5f, -4f, 3f), V(5f, -3.9f, 6f));
            r.Panel("Ceiling Panel", V(-5f, 5.9f, -6f), V(5f, 6f, 6f));
            r.Panel("Wall +X Panel", V(4.9f, -3.9f, -6f), V(5f, 6f, 6f));

            var island = r.LatchSwitch(V(0f, -3.9f, 4.5f), Vector3.up);
            var ceiling = r.LatchSwitch(V(-3f, 5.9f, 4f), Vector3.down);
            var wall = r.LatchSwitch(V(4.9f, 2f, 0f), Vector3.left);

            // Cage in the -X/-Z corner of the start pad.
            r.SolidB("Cage Roof", V(-5f, -1f, -6f), V(-1f, -0.6f, -2.6f));
            r.SolidB("Cage Wall", V(-5f, -3.9f, -3f), V(-1.4f, -1f, -2.6f));
            r.DoorB("Cage Door", V(-1.4f, -3.9f, -6f), V(-1f, -1f, -2.6f), V(0f, 3f, 0f), island, ceiling, wall);
            r.Exit(V(-3f, -3.9f, -4.5f), Vector3.up);

            r.Lamp(V(1f, 1f, -4f));
            r.Lamp(V(0f, 1f, 4f));
            r.Lamp(V(-3f, -2f, -4.5f));
        }

        /// <summary>
        /// Level 19 (4 flips): two latching switches on opposite walls open a door into the exit
        /// room; the doorway is halfway up the +X side, so you pass it walking on the +X wall.
        /// +X (switch 1) → -X (switch 2) → +X → through the doorway → down onto the exit floor.
        /// The start pad is 18 m from the -X panel, so you cannot go there first and save a flip.
        /// </summary>
        private static void CrossedSwitches(Room r)
        {
            r.PlayerStart = V(0f, -3f, -19f);
            r.PlayArea = new Bounds(V(0f, 0f, -4f), V(8f, 8f, 32f));
            r.Shell(V(-4f, -4f, -20f), V(4f, 4f, 12f));
            r.LavaB("Lava", V(-4f, -4f, -18f), V(4f, -3.7f, 6f));
            r.Panel("Wall +X Panel", V(3.9f, -4f, -20f), V(4f, 4f, -6f));
            r.Panel("Wall -X Panel", V(-4f, -4f, 0f), V(-3.9f, 4f, 4f));
            r.Panel("Exit Floor", V(-4f, -4f, 6.5f), V(4f, -3.9f, 12f));

            var s1 = r.LatchSwitch(V(3.9f, 0f, -8f), Vector3.left);
            var s2 = r.LatchSwitch(V(-3.9f, 0f, 2f), Vector3.right);

            r.SolidB("Partition", V(-4f, -4f, 6f), V(1f, 4f, 6.5f));
            r.SolidB("Partition Low", V(1f, -4f, 6f), V(4f, -1f, 6.5f));
            r.SolidB("Partition High", V(1f, 2f, 6f), V(4f, 4f, 6.5f));
            r.DoorB("Door", V(1f, -1f, 6.05f), V(4f, 2f, 6.45f), V(-3f, 0f, 0f), s1, s2);

            r.Exit(V(0f, -3.9f, 9.5f), Vector3.up);
            foreach (float z in new[] { -17f, -9f, -2f, 5f, 10f }) r.Lamp(V(0f, 0f, z));
        }

        /// <summary>
        /// Level 20 (4 flips): two rooms. Room 1 is a box-on-a-shelf puzzle that opens the door
        /// (+X wall, back down, box on the plate). Room 2 is lava you cross on the ceiling.
        /// </summary>
        private static void TwoRooms(Room r)
        {
            r.PlayerStart = V(-3f, -2.85f, -10f);
            r.PlayArea = new Bounds(V(0f, 0f, 1f), V(12f, 8f, 26f));
            r.Shell(V(-6f, -4f, -12f), V(6f, 4f, 14f));

            // Room 1
            r.Panel("Room 1 Floor", V(-6f, -4f, -12f), V(6f, -3.9f, 0f));
            r.Panel("Room 1 Wall +X", V(5.9f, -3.9f, -12f), V(6f, 4f, 0f));
            r.SolidB("Shelf", V(3f, 1f, -8f), V(5.9f, 2f, -4f));
            r.Box(V(4.5f, 2.5f, -6f));
            var plate = r.Switch(V(-3f, -3.9f, -6f), Vector3.up);
            FloorDoorway(r, "Partition", -6f, 6f, -4f, 4f, 0f, plate);

            // Room 2
            r.LavaB("Lava", V(-6f, -4f, 3f), V(6f, -3.7f, 9f));
            r.Panel("Far Floor", V(-6f, -4f, 9f), V(6f, -3.9f, 14f));
            r.Panel("Room 2 Ceiling", V(-6f, 3.9f, 0.5f), V(6f, 4f, 14f));

            r.Exit(V(0f, -3.9f, 12f), Vector3.up);
            foreach (float z in new[] { -9f, -3f, 3f, 11f }) r.Lamp(V(0f, 0f, z));
        }

        /// <summary>
        /// Level 21 (5 flips): the box is locked in a cage that opens with two latching switches
        /// (ceiling, island). Then the box must reach the emitter on the +X wall to switch off
        /// the curtain in front of the exit.
        /// Ceiling (switch) → island (switch) → ceiling → start pad (box) → +X wall (emitter).
        /// </summary>
        private static void FinalExperiment(Room r)
        {
            r.PlayerStart = V(2f, -2.85f, -8f);
            r.PlayArea = new Bounds(V(0f, 1f, 0f), V(10f, 10f, 20f));
            r.Shell(V(-5f, -4f, -10f), V(5f, 6f, 10f));
            r.Panel("Start Pad", V(-5f, -4f, -10f), V(5f, -3.9f, -6f));
            r.LavaB("Lava Near", V(-5f, -4f, -6f), V(5f, -3.7f, 2f));
            r.Panel("Island", V(-5f, -4f, 2f), V(5f, -3.9f, 6f));
            r.LavaB("Lava Far", V(-5f, -4f, 6f), V(5f, -3.7f, 10f));
            r.Panel("Ceiling Panel", V(-5f, 5.9f, -10f), V(5f, 6f, 0f));
            r.Panel("Wall +X Panel", V(4.9f, -3.9f, -2f), V(5f, 6f, 10f));

            var island = r.LatchSwitch(V(2f, -3.9f, 4f), Vector3.up);
            var ceiling = r.LatchSwitch(V(-3f, 5.9f, -2f), Vector3.down);

            // Cage holding the box, in the -X/-Z corner of the start pad.
            r.SolidB("Cage Roof", V(-5f, -2f, -10f), V(-1.6f, -1.6f, -6.6f));
            r.SolidB("Cage Wall", V(-5f, -3.9f, -7f), V(-2f, -2f, -6.6f));
            r.DoorB("Cage Door", V(-2f, -3.9f, -10f), V(-1.6f, -2f, -6.6f), V(0f, 2.5f, 0f), island, ceiling);
            r.Box(V(-3.5f, -3.4f, -8.5f));

            var emitter = r.Emitter(V(4.9f, 2f, 6f), Vector3.left);
            r.Curtain("Laser Curtain", V(-5f, -4f, 7f), V(5f, 6f, 7.1f), emitter);
            r.Exit(V(4.9f, 2f, 9f), Vector3.left);

            r.Lamp(V(1f, 1f, -8f));
            r.Lamp(V(0f, 1f, 0f));
            r.Lamp(V(0f, 1f, 5f));
            r.Lamp(V(2f, 2f, 9f));
        }

        // ───────────────────────── Scene assembly ─────────────────────────

        private sealed class Palette
        {
            public Material White, Grey, Green, Red, Orange, Door, Pad, Purple;
        }

        private sealed class Room
        {
            private readonly Palette palette;
            private readonly Transform root;
            private readonly Transform lights;

            public Vector3 PlayerStart;
            public Bounds PlayArea;

            public Room(Palette palette)
            {
                this.palette = palette;
                root = new GameObject("Room").transform;
                lights = new GameObject("Lights").transform;
            }

            public void Solid(string name, Vector3 center, Vector3 size, bool flippable)
            {
                var go = Cube(root, name, center, size, flippable ? palette.White : palette.Grey);
                go.isStatic = true;
                if (flippable) go.AddComponent<FlipSurface>();
            }

            public void Lava(string name, Vector3 center, Vector3 size)
            {
                var go = Cube(root, name, center, size, palette.Red);
                go.GetComponent<BoxCollider>().isTrigger = true;
                go.AddComponent<Hazard>();
            }

            /// <summary>Places the exit on a surface. <paramref name="up"/> is the floor's normal there.</summary>
            public void Exit(Vector3 surfacePoint, Vector3 up)
            {
                var exit = new GameObject("Exit");
                var rotation = up == Vector3.down ? Quaternion.Euler(180f, 0f, 0f) : Quaternion.FromToRotation(Vector3.up, up);
                exit.transform.SetPositionAndRotation(surfacePoint + up * 1.25f, rotation);

                var trigger = exit.AddComponent<BoxCollider>();
                trigger.isTrigger = true;
                trigger.size = new Vector3(1.4f, 2.5f, 1.4f);
                exit.AddComponent<ExitDoor>();

                FramePiece(exit.transform, "Post L", new Vector3(-0.75f, 0f, 0f), new Vector3(0.15f, 2.5f, 0.15f));
                FramePiece(exit.transform, "Post R", new Vector3(0.75f, 0f, 0f), new Vector3(0.15f, 2.5f, 0.15f));
                FramePiece(exit.transform, "Lintel", new Vector3(0f, 1.25f, 0f), new Vector3(1.65f, 0.15f, 0.15f));
                FramePiece(exit.transform, "Threshold", new Vector3(0f, -1.22f, 0f), new Vector3(1.5f, 0.06f, 1.5f));
            }

            /// <summary>A 1 m orange box that falls with gravity and can be carried.</summary>
            public void Box(Vector3 position)
            {
                var go = Cube(root, "Box", position, Vector3.one, palette.Orange);
                var body = go.AddComponent<Rigidbody>();
                body.mass = 2f;
                go.AddComponent<GravityBody>();
                go.AddComponent<Grabbable>();
            }

            // ── Corner-based helpers: min/max are opposite corners of the block. ──

            public void SolidB(string name, Vector3 min, Vector3 max, bool flippable = false) =>
                Solid(name, (min + max) * 0.5f, max - min, flippable);

            /// <summary>A white (flippable) panel, usually 0.1 m thick on the inside of a wall.</summary>
            public void Panel(string name, Vector3 min, Vector3 max) => SolidB(name, min, max, true);

            public void LavaB(string name, Vector3 min, Vector3 max) => Lava(name, (min + max) * 0.5f, max - min);

            public FlipRoom.Door DoorB(string name, Vector3 min, Vector3 max, Vector3 openOffset, params PressureSwitch[] switches) =>
                Door(name, (min + max) * 0.5f, max - min, openOffset, switches);

            /// <summary>Grey, 1 m thick walls, floor and ceiling around the inside box min..max.</summary>
            public void Shell(Vector3 min, Vector3 max)
            {
                const float t = 1f;
                SolidB("Floor", new Vector3(min.x - t, min.y - t, min.z - t), new Vector3(max.x + t, min.y, max.z + t));
                SolidB("Ceiling", new Vector3(min.x - t, max.y, min.z - t), new Vector3(max.x + t, max.y + t, max.z + t));
                SolidB("Wall -X", new Vector3(min.x - t, min.y, min.z - t), new Vector3(min.x, max.y, max.z + t));
                SolidB("Wall +X", new Vector3(max.x, min.y, min.z - t), new Vector3(max.x + t, max.y, max.z + t));
                SolidB("Wall -Z", new Vector3(min.x, min.y, min.z - t), new Vector3(max.x, max.y, min.z));
                SolidB("Wall +Z", new Vector3(min.x, min.y, max.z), new Vector3(max.x, max.y, max.z + t));
            }

            /// <summary>
            /// A wall of vertical laser beams filling min..max (one axis thin), switched off
            /// while a box covers any of the emitters.
            /// </summary>
            public void Curtain(string name, Vector3 min, Vector3 max, params PressureSwitch[] emitters)
            {
                var go = new GameObject(name);
                go.transform.SetParent(root, false);
                var curtain = go.AddComponent<LaserCurtain>();

                var beams = new GameObject("Beams");
                beams.transform.SetParent(go.transform, false);
                beams.transform.position = (min + max) * 0.5f;
                var trigger = beams.AddComponent<BoxCollider>();
                trigger.isTrigger = true;
                trigger.size = max - min;
                beams.AddComponent<Hazard>();

                // Beams run along Y; they are spaced along the longer horizontal axis.
                Vector3 size = max - min;
                bool alongX = size.x >= size.z;
                float width = alongX ? size.x : size.z;
                int count = Mathf.Max(2, Mathf.RoundToInt(width / 0.4f));
                for (int i = 0; i <= count; i++)
                {
                    float t = (float)i / count;
                    Vector3 p = (min + max) * 0.5f;
                    if (alongX) p.x = Mathf.Lerp(min.x + 0.05f, max.x - 0.05f, t);
                    else p.z = Mathf.Lerp(min.z + 0.05f, max.z - 0.05f, t);
                    var beam = Cube(beams.transform, "Beam", Vector3.zero, new Vector3(0.05f, size.y, 0.05f), palette.Red);
                    beam.transform.position = p;
                    Object.DestroyImmediate(beam.GetComponent<BoxCollider>());
                }

                var so = new SerializedObject(curtain);
                so.FindProperty("beams").objectReferenceValue = beams;
                var list = so.FindProperty("emitters");
                list.arraySize = emitters.Length;
                for (int i = 0; i < emitters.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = emitters[i];
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            /// <summary>A switch that stays on for good once pressed.</summary>
            public PressureSwitch LatchSwitch(Vector3 surfacePoint, Vector3 up)
            {
                var sw = Switch(surfacePoint, up);
                var so = new SerializedObject(sw);
                so.FindProperty("latch").boolValue = true;
                so.FindProperty("offColor").colorValue = new Color(0.35f, 0.3f, 0.1f);
                so.ApplyModifiedPropertiesWithoutUndo();
                return sw;
            }

            /// <summary>A laser emitter: glows red until a box rests on it. Only boxes count.</summary>
            public PressureSwitch Emitter(Vector3 surfacePoint, Vector3 up)
            {
                var sw = Switch(surfacePoint, up);
                sw.gameObject.name = "Laser Emitter";
                var so = new SerializedObject(sw);
                so.FindProperty("boxesOnly").boolValue = true;
                so.FindProperty("offColor").colorValue = new Color(0.9f, 0.15f, 0.1f);
                so.FindProperty("offEmission").colorValue = new Color(1.3f, 0.15f, 0.05f);
                so.FindProperty("onColor").colorValue = new Color(0.2f, 0.08f, 0.08f);
                so.FindProperty("onEmission").colorValue = Color.black;
                so.ApplyModifiedPropertiesWithoutUndo();
                return sw;
            }

            /// <summary>A pressure plate lying on a surface. <paramref name="up"/> is that surface's normal.</summary>
            public PressureSwitch Switch(Vector3 surfacePoint, Vector3 up)
            {
                var go = new GameObject("Pressure Switch");
                go.transform.SetParent(root, false);
                var rotation = up == Vector3.down ? Quaternion.Euler(180f, 0f, 0f) : Quaternion.FromToRotation(Vector3.up, up);
                go.transform.SetPositionAndRotation(surfacePoint, rotation);

                // Trigger volume above the plate: whatever rests on the plate is inside it.
                var trigger = go.AddComponent<BoxCollider>();
                trigger.isTrigger = true;
                trigger.center = new Vector3(0f, 0.55f, 0f);
                trigger.size = new Vector3(1.5f, 1f, 1.5f);

                var plate = Cube(go.transform, "Plate", new Vector3(0f, 0.04f, 0f), new Vector3(1.8f, 0.08f, 1.8f), palette.Grey);
                plate.isStatic = true;
                var pad = Cube(go.transform, "Pad", new Vector3(0f, 0.1f, 0f), new Vector3(1.3f, 0.06f, 1.3f), palette.Pad);
                Object.DestroyImmediate(pad.GetComponent<BoxCollider>());

                var sw = go.AddComponent<PressureSwitch>();
                Set(sw, "pad", pad.GetComponent<MeshRenderer>());
                return sw;
            }

            /// <summary>A sliding door or bridge that moves by <paramref name="openOffset"/> while its switches are pressed.</summary>
            public FlipRoom.Door Door(string name, Vector3 center, Vector3 size, Vector3 openOffset, params PressureSwitch[] switches)
            {
                var go = Cube(root, name, center, size, palette.Door);
                go.AddComponent<Rigidbody>().isKinematic = true;
                var door = go.AddComponent<FlipRoom.Door>();
                var so = new SerializedObject(door);
                so.FindProperty("openOffset").vector3Value = openOffset;
                var list = so.FindProperty("switches");
                list.arraySize = switches.Length;
                for (int i = 0; i < switches.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = switches[i];
                so.ApplyModifiedPropertiesWithoutUndo();
                return door;
            }

            /// <summary>Makes a door stay open for <paramref name="seconds"/> after its switches are released.</summary>
            public void MakeTimed(FlipRoom.Door door, float seconds)
            {
                var so = new SerializedObject(door);
                so.FindProperty("holdOpenSeconds").floatValue = seconds;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            /// <summary>A purple box that always falls toward <paramref name="direction"/>, whatever the room's gravity.</summary>
            public void AnchoredBox(Vector3 position, Vector3 direction)
            {
                var go = Cube(root, "Anchored Box", position, Vector3.one, palette.Purple);
                var body = go.AddComponent<Rigidbody>();
                body.mass = 2f;
                var gravityBody = go.AddComponent<GravityBody>();
                var so = new SerializedObject(gravityBody);
                so.FindProperty("anchored").boolValue = true;
                so.FindProperty("anchorDirection").vector3Value = direction;
                so.ApplyModifiedPropertiesWithoutUndo();
                go.AddComponent<Grabbable>();
            }

            public void Lamp(Vector3 position)
            {
                var lamp = new GameObject($"Room Light {position}").AddComponent<Light>();
                lamp.transform.SetParent(lights, false);
                lamp.type = LightType.Point;
                lamp.range = 14f;
                lamp.intensity = 2.5f;
                lamp.shadows = LightShadows.None;
                lamp.transform.position = position;
            }

            private void FramePiece(Transform parent, string name, Vector3 localPos, Vector3 size)
            {
                var go = Cube(parent, name, localPos, size, palette.Green);
                Object.DestroyImmediate(go.GetComponent<BoxCollider>());
            }

            private static GameObject Cube(Transform parent, string name, Vector3 localPos, Vector3 size, Material material)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = name;
                go.transform.SetParent(parent, false);
                go.transform.localPosition = localPos;
                go.transform.localScale = size;
                go.GetComponent<MeshRenderer>().sharedMaterial = material;
                return go;
            }
        }

        private static void BuildLevel(LevelDef def, Palette palette)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            BuildLighting();
            var gravity = new GameObject("Gravity").AddComponent<GravityManager>();
            gravity.transform.SetAsFirstSibling();

            var room = new Room(palette);
            def.Layout(room);

            var (player, gun, grab) = BuildPlayer(room.PlayerStart);

            var levelGo = new GameObject("Level");
            var manager = levelGo.AddComponent<LevelManager>();
            var so = new SerializedObject(manager);
            so.FindProperty("player").objectReferenceValue = player;
            so.FindProperty("gun").objectReferenceValue = gun;
            so.FindProperty("levelName").stringValue = def.Name;
            so.FindProperty("targetFlips").intValue = def.TargetFlips;
            so.FindProperty("maxFlips").intValue = def.MaxFlips;
            so.FindProperty("playArea").boundsValue = room.PlayArea;
            so.ApplyModifiedPropertiesWithoutUndo();

            var gunSo = new SerializedObject(gun);
            gunSo.FindProperty("range").floatValue = FlipRange;
            gunSo.ApplyModifiedPropertiesWithoutUndo();

            var hud = levelGo.AddComponent<PrototypeHud>();
            Set(hud, "level", manager);
            Set(hud, "player", player);
            Set(hud, "gun", gun);
            Set(hud, "grab", grab);

            EditorSceneManager.SaveScene(scene, PathOf(def));
        }

        private static void BuildLighting()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.43f, 0.48f);

            var sun = new GameObject("Directional Light").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 0.5f;
            sun.shadows = LightShadows.None;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        }

        private static (PlayerController, GravityGun, GrabHandler) BuildPlayer(Vector3 start)
        {
            var playerGo = new GameObject("Player") { layer = IgnoreRaycastLayer };
            playerGo.transform.position = start;

            var capsule = playerGo.AddComponent<CapsuleCollider>();
            capsule.height = 1.8f;
            capsule.radius = 0.4f;
            var body = playerGo.AddComponent<Rigidbody>();
            body.mass = 1f;
            var player = playerGo.AddComponent<PlayerController>();
            var gun = playerGo.AddComponent<GravityGun>();

            var camGo = new GameObject("Player Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.fieldOfView = 75f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.03f, 0.03f, 0.05f);
            camGo.AddComponent<AudioListener>();
            var view = camGo.AddComponent<FirstPersonCamera>();
            camGo.transform.position = start + Vector3.up * 0.7f;

            Set(player, "view", view);
            Set(view, "player", player);
            Set(gun, "player", player);
            Set(gun, "view", view);

            var grab = playerGo.AddComponent<GrabHandler>();
            Set(grab, "player", player);
            Set(grab, "view", view);
            return (player, gun, grab);
        }

        private static void UpdateBuildSettings()
        {
            var ours = Levels.Select(PathOf).ToList();
            var others = EditorBuildSettings.scenes
                .Where(s => !ours.Contains(s.path) && s.path != OldTestRoomPath);
            EditorBuildSettings.scenes = ours
                .Select(p => new EditorBuildSettingsScene(p, true))
                .Concat(others)
                .ToArray();
        }

        private static Material GetOrCreateMaterial(string name, Color color, Color? emission = null)
        {
            string path = $"{MaterialDir}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) throw new System.InvalidOperationException("URP Lit shader not found. Is URP installed?");
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", color);
            if (emission.HasValue)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission.Value);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
            return material;
        }

        private static void EnsureFolder(string parent, string child)
        {
            if (!AssetDatabase.IsValidFolder(Root)) AssetDatabase.CreateFolder("Assets", "FlipRoom");
            if (!AssetDatabase.IsValidFolder($"{parent}/{child}")) AssetDatabase.CreateFolder(parent, child);
        }

        private static void Set(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
