using System;
using UnityEngine;

namespace FlipRoom.EditorTools
{
    /// <summary>
    /// Levels 22–50. Most are built from parametric templates whose solutions were worked out
    /// once for any size (chimney, zigzag hall, key room, chained modules), plus hand-made
    /// levels for the new mechanics: purple anchored boxes, timed doors and flip limits.
    /// Layouts are spaced for the flip range (FlipRange, 15 m); every white panel is 0.1 m thick.
    /// </summary>
    public static partial class LevelBuilder
    {
        [Flags]
        private enum KeyFace
        {
            Ceiling = 1, PosX = 2, NegX = 4, PosZ = 8, NegZ = 16, Island = 32,
        }

        private enum Module { Shelf, Lava, Curtain, Latch, BoxLava }

        private static readonly LevelDef[] ExtraLevels =
        {
            // World 5: purple boxes and timed doors, first templates
            Def(22, "PurpleBox", "보라 상자", 2, PurpleBoxIntro),
            Def(23, "TimedDoor", "시간 제한 문", 2, TimedDoor),
            Def(24, "SideChimney", "옆 굴뚝", 3, r => Chimney(r, 3, true, true)),
            Def(25, "LeftFirst", "왼쪽부터", 3, r => Zigzag(r, 2, -1)),
            Def(26, "CeilingAndWall", "천장과 앞벽", 3, r => Keys(r, KeyFace.Ceiling | KeyFace.PosZ)),
            Def(27, "ShelfThenLava", "선반 다음 용암", 4, r => Chain(r, Module.Shelf, Module.Lava)),
            // World 6
            Def(28, "TwoColors", "두 색의 상자", 2, TwoColors),
            Def(29, "WallStickyBox", "벽에 붙는 상자", 2, WallStickyBox),
            Def(30, "FourStoreys", "네 층 굴뚝", 4, r => Chimney(r, 4, false, false)),
            Def(31, "ThreeTurns", "세 번 꺾기", 4, r => Zigzag(r, 3, 1)),
            Def(32, "IslandKeys", "섬의 열쇠", 4, r => Keys(r, KeyFace.Ceiling | KeyFace.Island | KeyFace.PosX)),
            Def(33, "LatchThenLaser", "스위치 다음 레이저", 4, r => Chain(r, Module.Latch, Module.Curtain)),
            // World 7
            Def(34, "WallTimer", "벽의 시계", 2, WallTimer),
            Def(35, "CrossedWeights", "엇갈린 무게", 3, CrossedWeights),
            Def(36, "TwistedChimney", "꼬인 굴뚝", 5, r => Chimney(r, 5, true, true)),
            Def(37, "FourTurns", "네 번 꺾기", 5, r => Zigzag(r, 4, -1)),
            Def(38, "FourWalls", "네 면의 열쇠", 5, r => Keys(r, KeyFace.Ceiling | KeyFace.PosX | KeyFace.NegX | KeyFace.PosZ)),
            Def(39, "ThreeRooms", "세 개의 방", 6, r => Chain(r, Module.Curtain, Module.Lava, Module.Shelf)),
            // World 8: harder, some with a hard flip limit
            Def(40, "BridgeAndLatch", "다리와 스위치", 4, r => Chain(r, Module.BoxLava, Module.Latch)),
            Def(41, "SixStoreys", "여섯 층 굴뚝", 6, r => Chimney(r, 6, false, false), maxFlips: 7),
            Def(42, "FiveTurns", "다섯 번 꺾기", 6, r => Zigzag(r, 5, 1), maxFlips: 7),
            Def(43, "AllKeys", "모든 면의 열쇠", 7,
                r => Keys(r, KeyFace.Ceiling | KeyFace.PosX | KeyFace.NegX | KeyFace.PosZ | KeyFace.NegZ | KeyFace.Island), maxFlips: 8),
            Def(44, "FourRooms", "네 개의 방", 8, r => Chain(r, Module.Shelf, Module.Curtain, Module.Latch, Module.Lava)),
            Def(45, "LavaRun", "용암 행진", 6, r => Chain(r, Module.Lava, Module.BoxLava, Module.Curtain)),
            // World 9: final tests
            Def(46, "Warehouse", "창고 탈출", 6, r => Chain(r, Module.Latch, Module.Shelf, Module.BoxLava), maxFlips: 7),
            Def(47, "BackWallKeys", "뒷벽의 열쇠", 4, r => Keys(r, KeyFace.Island | KeyFace.NegZ | KeyFace.NegX), maxFlips: 5),
            Def(48, "TightTurns", "빠듯한 지그재그", 5, r => Zigzag(r, 4, 1), maxFlips: 6),
            Def(49, "NarrowChimney", "좁은 굴뚝", 5, r => Chimney(r, 5, false, true), maxFlips: 6),
            Def(50, "GrandTour", "대장정", 10,
                r => Chain(r, Module.Curtain, Module.Latch, Module.Shelf, Module.Lava, Module.BoxLava)),
        };

        private static LevelDef Def(int number, string file, string name, int target, Action<Room> layout, int maxFlips = 0) =>
            new LevelDef { File = $"Level{number:00}_{file}", Name = name, TargetFlips = target, Layout = layout, MaxFlips = maxFlips };

        // ───────────────────────── Templates ─────────────────────────

        /// <summary>
        /// A chimney of <paramref name="storeys"/> white wall sections on alternating sides, each
        /// capped by a red band. The next section starts just above the band on the other side,
        /// so it is in range (about 7 m) from under the band. The first section is raised by the
        /// range beyond 10 m so the floor cannot reach section 2 (19 m away). One flip per
        /// section. With <paramref name="blobs"/> each section also
        /// has a red block halfway up that you walk around through a 3 m gap.
        /// </summary>
        private static void Chimney(Room r, int storeys, bool alongZ, bool blobs)
        {
            Vector3 M(float u, float y, float v) => alongZ ? V(v, y, u) : V(u, y, v);
            float lift = FlipRange - 10f;
            float top = 12f * (storeys - 1) + 14f + lift;

            r.PlayerStart = M(0f, -2.95f, 0f);
            r.PlayArea = new Bounds(M(0f, (top - 4f) * 0.5f, 0f), M(8f, top + 4f, 8f));
            r.Shell(M(-4f, -4f, -4f), M(4f, top, 4f));

            for (int i = 0; i < storeys; i++)
            {
                float s = i % 2 == 0 ? 1f : -1f;
                float lo = i == 0 ? -4f : 12f * i + lift;
                float hi = i == storeys - 1 ? top : 10f + 12f * i + lift;
                float wallIn = s * 3.9f, wallOut = s * 4f;

                r.Panel($"Section {i + 1}", Min(M(wallIn, lo, -4f), M(wallOut, hi, 4f)), Max(M(wallIn, lo, -4f), M(wallOut, hi, 4f)));

                if (i < storeys - 1)
                {
                    Vector3 a = M(s * 1.5f, hi, -4f), b = M(wallIn, hi + 2f, 4f);
                    r.LavaB($"Band {i + 1}", Min(a, b), Max(a, b));
                }

                if (blobs && hi - lo >= 8f)
                {
                    float mid = (lo + hi) * 0.5f;
                    Vector3 a = M(s * 1.9f, mid - 1f, -4f), b = M(wallIn, mid + 1f, 1f);
                    r.LavaB($"Block {i + 1}", Min(a, b), Max(a, b));
                }

                if (i == storeys - 1)
                {
                    r.Exit(M(wallIn, top - 4f, 0f), M(-s, 0f, 0f));
                }
            }

            for (float y = 0f; y < top; y += 8f) r.Lamp(M(0f, y, 0f));
        }

        /// <summary>
        /// A lava hall along Z. White sections alternate between the side walls; a red fin on
        /// each section stops you walking further, and the next section (other wall) starts 4 m
        /// before that fin, so you cross over just before it. Fins are 10 m apart, which keeps the
        /// section after next out of range (17 m), and the start pad ends 18 m before section 2.
        /// <paramref name="fins"/> + 1 flips.
        /// </summary>
        private static void Zigzag(Room r, int fins, int firstSide)
        {
            float end = 10f * fins + 10f;
            r.PlayerStart = V(0f, -3f, -14f);
            r.PlayArea = new Bounds(V(0f, 0f, (end - 16f) * 0.5f), V(8f, 8f, end + 16f));
            r.Shell(V(-4f, -4f, -16f), V(4f, 4f, end));
            r.LavaB("Lava", V(-4f, -4f, -12f), V(4f, -3.7f, end));

            float Side(int j) => firstSide * (j % 2 == 1 ? 1f : -1f);
            void WallPanel(string name, float s, float z0, float z1)
            {
                Vector3 a = V(s * 3.9f, -4f, z0), b = V(s * 4f, 4f, z1);
                r.Panel(name, Min(a, b), Max(a, b));
            }

            WallPanel("Section 1", Side(1), -16f, 8f);
            for (int j = 2; j <= fins + 1; j++)
            {
                float f = 10f * (j - 1);
                WallPanel($"Section {j}", Side(j), f - 4f, f + 4f);
            }
            for (int j = 1; j <= fins; j++)
            {
                float s = Side(j), f = 10f * j;
                Vector3 a = V(s * 1.5f, -4f, f), b = V(s * 4f, 4f, f + 2f);
                r.LavaB($"Fin {j}", Min(a, b), Max(a, b));
            }

            float last = Side(fins + 1);
            r.Exit(V(last * 4f, 0f, 10f * fins + 7f), V(-last, 0f, 0f));
            for (float z = -14f; z < end; z += 8f) r.Lamp(V(0f, 0f, z));
        }

        /// <summary>
        /// A 10 × 10 × 12 m room over lava. The exit is in a cage on the start pad; its door needs
        /// a yellow latching switch on every face in <paramref name="faces"/>. Only those faces
        /// (and the start pad) are white. Faces + 1 flips (the last one back down onto the pad).
        /// </summary>
        private static void Keys(Room r, KeyFace faces)
        {
            bool Has(KeyFace f) => (faces & f) != 0;

            r.PlayerStart = V(2f, -2.85f, -4f);
            r.PlayArea = new Bounds(V(0f, 1f, 0f), V(10f, 10f, 12f));
            r.Shell(V(-5f, -4f, -6f), V(5f, 6f, 6f));
            r.Panel("Start Pad", V(-5f, -4f, -6f), V(5f, -3.9f, -2f));

            var keys = new System.Collections.Generic.List<PressureSwitch>();
            if (Has(KeyFace.Island))
            {
                r.LavaB("Lava", V(-5f, -4f, -2f), V(5f, -3.7f, 3f));
                r.Panel("Island", V(-5f, -4f, 3f), V(5f, -3.9f, 6f));
                keys.Add(r.LatchSwitch(V(0f, -3.9f, 4.5f), Vector3.up));
            }
            else
            {
                r.LavaB("Lava", V(-5f, -4f, -2f), V(5f, -3.7f, 6f));
            }
            if (Has(KeyFace.Ceiling))
            {
                r.Panel("Ceiling Panel", V(-5f, 5.9f, -6f), V(5f, 6f, 6f));
                keys.Add(r.LatchSwitch(V(-2f, 5.9f, 3f), Vector3.down));
            }
            if (Has(KeyFace.PosX))
            {
                r.Panel("Wall +X Panel", V(4.9f, -3.9f, -6f), V(5f, 6f, 6f));
                keys.Add(r.LatchSwitch(V(4.9f, 1f, 2f), Vector3.left));
            }
            if (Has(KeyFace.NegX))
            {
                r.Panel("Wall -X Panel", V(-5f, -3.9f, -2.6f), V(-4.9f, 6f, 6f));
                keys.Add(r.LatchSwitch(V(-4.9f, 1f, 2f), Vector3.right));
            }
            if (Has(KeyFace.PosZ))
            {
                r.Panel("Wall +Z Panel", V(-5f, -3.9f, 5.9f), V(5f, 6f, 6f));
                keys.Add(r.LatchSwitch(V(2f, 1f, 5.9f), Vector3.back));
            }
            if (Has(KeyFace.NegZ))
            {
                r.Panel("Wall -Z Panel", V(-1f, -3.9f, -6f), V(5f, 6f, -5.9f));
                keys.Add(r.LatchSwitch(V(2f, 2f, -5.9f), Vector3.forward));
            }

            // Cage in the -X/-Z corner of the start pad.
            r.SolidB("Cage Roof", V(-5f, -1f, -6f), V(-1f, -0.6f, -2.6f));
            r.SolidB("Cage Wall", V(-5f, -3.9f, -3f), V(-1.4f, -1f, -2.6f));
            r.DoorB("Cage Door", V(-1.4f, -3.9f, -6f), V(-1f, -1f, -2.6f), V(0f, 3f, 0f), keys.ToArray());
            r.Exit(V(-3f, -3.9f, -4.5f), Vector3.up);

            r.Lamp(V(1f, 1f, -4f));
            r.Lamp(V(0f, 1f, 3f));
            r.Lamp(V(-3f, -2f, -4.5f));
        }

        /// <summary>
        /// Rooms in a row along Z, each a small 2-flip puzzle that ends in a floor-level doorway.
        /// Only X/Y flips are used, so boxes never leave their own room; whatever earlier flips
        /// did to them, they end up back on a floor, shelf or pillar where the room still works.
        /// </summary>
        private static void Chain(Room r, params Module[] modules)
        {
            float total = 5f;
            foreach (var m in modules) total += ModuleLength(m) + 0.5f;

            r.PlayerStart = V(0f, -2.85f, 2f);
            r.PlayArea = new Bounds(V(0f, 0f, total * 0.5f), V(10f, 8f, total));
            r.Shell(V(-5f, -4f, 0f), V(5f, 4f, total));

            float z = 0f;
            for (int i = 0; i < modules.Length; i++)
            {
                BuildModule(r, modules[i], z, $"Room {i + 1}");
                z += ModuleLength(modules[i]) + 0.5f;
            }

            r.Exit(V(0f, -4f, total - 2.5f), Vector3.up);
            for (float lz = 3f; lz < total; lz += 7f) r.Lamp(V(0f, 0f, lz));
        }

        private static float ModuleLength(Module m) => m switch
        {
            Module.Shelf => 14f,
            Module.Lava => 18f,
            Module.Curtain => 14f,
            Module.Latch => 12f,
            Module.BoxLava => 22f,
            _ => 14f,
        };

        private static void BuildModule(Room r, Module m, float z0, string name)
        {
            float L = ModuleLength(m), z1 = z0 + L;
            switch (m)
            {
                case Module.Shelf:
                {
                    // Box on a shelf out of reach: +X wall, grab, back down, box on the plate.
                    r.Panel($"{name} Floor", V(-5f, -4f, z0), V(5f, -3.9f, z1));
                    r.Panel($"{name} Wall +X", V(4.9f, -3.9f, z0), V(5f, 4f, z1));
                    r.SolidB($"{name} Shelf", V(2f, 1f, z0 + 4f), V(4.9f, 2f, z0 + 8f));
                    r.Box(V(3.5f, 2.5f, z0 + 6f));
                    var plate = r.Switch(V(-3f, -3.9f, z0 + 7f), Vector3.up);
                    FloorDoorway(r, $"{name} Exit", -5f, 5f, -4f, 4f, z1, plate);
                    break;
                }
                case Module.Lava:
                {
                    // 8 m of lava: cross on the ceiling, drop onto the white far floor.
                    r.LavaB($"{name} Lava", V(-5f, -4f, z0 + 4f), V(5f, -3.7f, z0 + 12f));
                    r.Panel($"{name} Far Floor", V(-5f, -4f, z0 + 12f), V(5f, -3.9f, z1));
                    r.Panel($"{name} Ceiling", V(-5f, 3.9f, z0), V(5f, 4f, z1));
                    OpenDoorway(r, $"{name} Exit", z1);
                    break;
                }
                case Module.Curtain:
                {
                    // Box on a pillar: +X wall, grab, back down, box on the emitter, curtain off.
                    r.Panel($"{name} Floor", V(-5f, -4f, z0), V(5f, -3.9f, z1));
                    r.Panel($"{name} Wall +X", V(4.9f, -3.9f, z0), V(5f, 4f, z1));
                    r.SolidB($"{name} Pillar", V(2f, -3.9f, z0 + 4f), V(4.9f, 0f, z0 + 6f));
                    r.Box(V(3.45f, 0.5f, z0 + 5f));
                    var emitter = r.Emitter(V(-2f, -3.9f, z0 + 8f), Vector3.up);
                    r.Curtain($"{name} Laser", V(-5f, -4f, z0 + 12f), V(5f, 4f, z0 + 12.1f), emitter);
                    OpenDoorway(r, $"{name} Exit", z1);
                    break;
                }
                case Module.Latch:
                {
                    // Up to the ceiling, press the latch, back down, the door stays open.
                    r.Panel($"{name} Floor", V(-5f, -4f, z0), V(5f, -3.9f, z1));
                    r.Panel($"{name} Ceiling", V(-5f, 3.9f, z0), V(5f, 4f, z1));
                    var latch = r.LatchSwitch(V(2f, 3.9f, z0 + 6f), Vector3.down);
                    FloorDoorway(r, $"{name} Exit", -5f, 5f, -4f, 4f, z1, latch);
                    break;
                }
                case Module.BoxLava:
                {
                    // Plate on this side raises a bridge; the box is across the lava. Ceiling over
                    // and back (the box falls up too), down onto the white floor, box on the plate.
                    r.Panel($"{name} Near Floor", V(-5f, -4f, z0), V(5f, -3.9f, z0 + 8f));
                    r.Panel($"{name} Ceiling", V(-5f, 3.9f, z0), V(5f, 4f, z0 + 8f));
                    r.LavaB($"{name} Lava", V(-5f, -4f, z0 + 8f), V(5f, -3.85f, z0 + 14f));
                    var plate = r.Switch(V(-2f, -3.9f, z0 + 4f), Vector3.up);
                    r.DoorB($"{name} Bridge", V(-1.5f, -5.3f, z0 + 8f), V(1.5f, -4.8f, z0 + 14f), V(0f, 1f, 0f), plate);
                    r.Box(V(2f, -3.5f, z0 + 18f));
                    OpenDoorway(r, $"{name} Exit", z1);
                    break;
                }
            }
        }

        /// <summary>A partition with an always-open 2 × 3 m doorway on the floor.</summary>
        private static void OpenDoorway(Room r, string name, float z)
        {
            r.SolidB($"{name} Wall L", V(-5f, -4f, z), V(-1f, 4f, z + 0.5f));
            r.SolidB($"{name} Wall R", V(1f, -4f, z), V(5f, 4f, z + 0.5f));
            r.SolidB($"{name} Lintel", V(-1f, -1f, z), V(1f, 4f, z + 0.5f));
        }

        private static Vector3 Min(Vector3 a, Vector3 b) => Vector3.Min(a, b);
        private static Vector3 Max(Vector3 a, Vector3 b) => Vector3.Max(a, b);

        // ───────────────────────── Hand-made levels ─────────────────────────

        /// <summary>
        /// Level 22 (2 flips): purple boxes always fall the same way, whatever the gravity. This
        /// one falls up. Carry it along the ceiling to the ceiling plate; it stays there when you
        /// flip back down, holding the door open.
        /// </summary>
        private static void PurpleBoxIntro(Room r)
        {
            r.PlayerStart = V(-2f, -2.85f, -8f);
            r.PlayArea = new Bounds(Vector3.zero, V(10f, 8f, 20f));
            r.Shell(V(-5f, -4f, -10f), V(5f, 4f, 10f));
            r.Panel("Floor Panel", V(-5f, -4f, -10f), V(5f, -3.9f, 4f));
            r.Panel("Ceiling Panel", V(-5f, 3.9f, -10f), V(5f, 4f, 4f));

            r.AnchoredBox(V(3f, 3.4f, -7f), Vector3.up);
            var plate = r.Switch(V(-3f, 3.9f, 0f), Vector3.down);
            FloorDoorway(r, "Partition", -5f, 5f, -4f, 4f, 4f, plate);

            r.Exit(V(0f, -4f, 7f), Vector3.up);
            foreach (float z in new[] { -6f, 0f, 7f }) r.Lamp(V(0f, 0f, z));
        }

        /// <summary>
        /// Level 23 (2 flips): the door only stays open 4 seconds after you step off the ceiling
        /// plate. Flip up, stand on the plate, flip down and run.
        /// </summary>
        private static void TimedDoor(Room r)
        {
            r.PlayerStart = V(-2f, -2.85f, -8f);
            r.PlayArea = new Bounds(Vector3.zero, V(10f, 8f, 20f));
            r.Shell(V(-5f, -4f, -10f), V(5f, 4f, 10f));
            r.Panel("Floor Panel", V(-5f, -4f, -10f), V(5f, -3.9f, 4f));
            r.Panel("Ceiling Panel", V(-5f, 3.9f, -10f), V(5f, 4f, 4f));

            var plate = r.Switch(V(2f, 3.9f, -4f), Vector3.down);
            r.SolidB("Partition L", V(-5f, -4f, 4f), V(-1f, 4f, 4.5f));
            r.SolidB("Partition R", V(1f, -4f, 4f), V(5f, 4f, 4.5f));
            r.SolidB("Partition Top", V(-1f, -1f, 4f), V(1f, 4f, 4.5f));
            var door = r.DoorB("Timed Door", V(-1f, -4f, 4.05f), V(1f, -1f, 4.45f), V(0f, 3f, 0f), plate);
            r.MakeTimed(door, 4f);

            r.Exit(V(0f, -4f, 7f), Vector3.up);
            foreach (float z in new[] { -6f, 0f, 7f }) r.Lamp(V(0f, 0f, z));
        }

        /// <summary>
        /// Level 28 (2 flips): the door needs a box on the floor plate AND one on the ceiling
        /// plate. Only a purple (falls-up) box can stay on the ceiling while you are on the floor.
        /// Both boxes are across the lava: flip up, carry the purple box to the ceiling plate,
        /// fetch the orange box (it fell up too), flip down holding it, drop it on the floor plate.
        /// </summary>
        private static void TwoColors(Room r)
        {
            r.PlayerStart = V(0f, -2.85f, -4f);
            r.PlayArea = new Bounds(Vector3.zero, V(10f, 8f, 24f));
            r.Shell(V(-5f, -4f, -12f), V(5f, 4f, 12f));
            r.Panel("Start Floor", V(-5f, -4f, -7.5f), V(5f, -3.9f, -2f));
            r.Panel("Start Ceiling", V(-5f, 3.9f, -7.5f), V(5f, 4f, -2f));
            r.LavaB("Lava", V(-5f, -4f, -2f), V(5f, -3.7f, 4f));

            r.AnchoredBox(V(-2f, 3.5f, 8f), Vector3.up);
            r.Box(V(2f, -3.5f, 8f));

            var floorPlate = r.Switch(V(2f, -3.9f, -5f), Vector3.up);
            var ceilingPlate = r.Switch(V(-2f, 3.9f, -5f), Vector3.down);
            FloorDoorway(r, "Partition", -5f, 5f, -4f, 4f, -8f, floorPlate, ceilingPlate);

            r.Exit(V(0f, -4f, -10f), Vector3.up);
            foreach (float z in new[] { -9f, -4f, 1f, 8f }) r.Lamp(V(0f, 0f, z));
        }

        /// <summary>
        /// Level 29 (2 flips): the laser emitter is on the +X wall and the exit is on the floor
        /// beyond the curtain. An orange box would fall off the wall when you flip down; the
        /// purple box falls toward +X and stays. +X wall → carry it to the emitter → floor.
        /// </summary>
        private static void WallStickyBox(Room r)
        {
            r.PlayerStart = V(-3f, -2.85f, -8f);
            r.PlayArea = new Bounds(Vector3.zero, V(12f, 8f, 20f));
            r.Shell(V(-6f, -4f, -10f), V(6f, 4f, 10f));
            r.Panel("Floor Panel", V(-6f, -4f, -10f), V(6f, -3.9f, 10f));
            r.Panel("Wall +X Panel", V(5.9f, -3.9f, -10f), V(6f, 4f, 2f));

            r.AnchoredBox(V(5.4f, 2.8f, -8f), Vector3.right);
            var emitter = r.Emitter(V(5.9f, -1f, 0f), Vector3.left);
            r.Curtain("Laser Curtain", V(-6f, -4f, 4f), V(6f, 4f, 4.1f), emitter);

            r.Exit(V(0f, -3.9f, 7f), Vector3.up);
            foreach (float z in new[] { -7f, 0f, 7f }) r.Lamp(V(0f, 0f, z));
        }

        /// <summary>
        /// Level 34 (2 flips): the plate is on the +X wall far from the timed door, which stays
        /// open 6 seconds. Step off the plate, run along the wall over the lava, drop onto the
        /// small white floor in front of the door and get through.
        /// </summary>
        private static void WallTimer(Room r)
        {
            r.PlayerStart = V(-2f, -2.85f, -8f);
            r.PlayArea = new Bounds(Vector3.zero, V(10f, 8f, 20f));
            r.Shell(V(-5f, -4f, -10f), V(5f, 4f, 10f));
            r.Panel("Start Floor", V(-5f, -4f, -10f), V(5f, -3.9f, -4f));
            r.LavaB("Lava", V(-5f, -4f, -4f), V(5f, -3.7f, 4f));
            r.Panel("Door Ledge", V(-5f, -4f, 4f), V(5f, -3.9f, 6.5f));
            r.Panel("Wall +X Panel", V(4.9f, -3.9f, -10f), V(5f, 4f, 6.5f));

            var plate = r.Switch(V(4.9f, 0f, -6f), Vector3.left);
            r.SolidB("Partition L", V(-5f, -4f, 6.5f), V(-1f, 4f, 7f));
            r.SolidB("Partition R", V(1f, -4f, 6.5f), V(5f, 4f, 7f));
            r.SolidB("Partition Top", V(-1f, -1f, 6.5f), V(1f, 4f, 7f));
            var door = r.DoorB("Timed Door", V(-1f, -4f, 6.55f), V(1f, -1f, 6.95f), V(0f, 3f, 0f), plate);
            r.MakeTimed(door, 6f);

            r.Exit(V(0f, -4f, 8.5f), Vector3.up);
            foreach (float z in new[] { -7f, 0f, 7f }) r.Lamp(V(0f, 0f, z));
        }

        /// <summary>
        /// Level 35 (3 flips): the door needs plates on both side walls pressed at once. A purple
        /// box anchored to each wall waits at the far end. +X wall: carry its box to the plate.
        /// -X wall: same. Then drop onto the small white floor before the door.
        /// </summary>
        private static void CrossedWeights(Room r)
        {
            r.PlayerStart = V(0f, -2.85f, -8f);
            r.PlayArea = new Bounds(Vector3.zero, V(8f, 8f, 20f));
            r.Shell(V(-4f, -4f, -10f), V(4f, 4f, 10f));
            r.Panel("Start Floor", V(-4f, -4f, -10f), V(4f, -3.9f, -6f));
            r.LavaB("Lava", V(-4f, -4f, -6f), V(4f, -3.7f, 2f));
            r.Panel("Door Ledge", V(-4f, -4f, 2f), V(4f, -3.9f, 4f));
            r.Panel("Wall +X Panel", V(3.9f, -3.9f, -10f), V(4f, 4f, 4f));
            r.Panel("Wall -X Panel", V(-4f, -3.9f, -10f), V(-3.9f, 4f, 4f));

            r.AnchoredBox(V(3.4f, 2.5f, -8f), Vector3.right);
            r.AnchoredBox(V(-3.4f, 2.5f, -8f), Vector3.left);
            var right = r.Switch(V(3.9f, 0f, -2f), Vector3.left);
            var left = r.Switch(V(-3.9f, 0f, 0f), Vector3.right);
            FloorDoorway(r, "Partition", -4f, 4f, -4f, 4f, 4f, right, left);

            r.Exit(V(0f, -4f, 7f), Vector3.up);
            foreach (float z in new[] { -7f, -1f, 7f }) r.Lamp(V(0f, 0f, z));
        }
    }
}
