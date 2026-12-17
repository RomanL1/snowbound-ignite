using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Snowbound.EditorTools
{
    /// <summary>
    /// Deterministically generates the tracks (Tier 1, D5.1; curved since D7.9), materials, rider prefab, roster data
    /// and the FrontEnd scene. Each track is a <see cref="CourseShape"/> built from segments: feature stretches (straight,
    /// steady pitch: kickers and rails go only here) and flow stretches (bends, berms, pitch and width changes).
    /// Props are placed through <see cref="CourseInfo"/>: local +Z along the centreline, X across, Y off the surface.
    /// </summary>
    public static class GreyboxBuilder
    {
        const string MatDir = "Assets/Materials";
        const string MeshDir = "Assets/Meshes";
        const string PrefabPath = "Assets/Prefabs/Rider.prefab";
        const string TuningPath = "Assets/Settings/RiderTuning.asset";
        const string GameDataPath = "Assets/Resources/GameData.asset";
        const string RosterDir = "Assets/Settings/Roster";
        const string ThemeDir = "Assets/Settings/Themes";
        const string ShapeDir = "Assets/Settings/Shapes";
        const string TextureDir = "Assets/Resources/Textures/Boards";
        const string OutfitDir = "Assets/Resources/Outfits";
        const string StylizedShader = "Snowbound/Stylized";
        public const string FrontEndPath = "Assets/Scenes/FrontEnd.unity";

        const float SlabStart = -30f;
        const float SlabPastFinish = 100f;

        static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();
        static MountainTheme _summit;
        static Material _sky;
        static Mesh _pine, _kickerShell, _railTube;

        /// <summary>
        /// One stretch of track. Feature: keeps heading, pitch and width (kickers/rails allowed). Flow: eases to a new
        /// heading (+Turn, + = right), pitch and half-width; a berm banks by Bank at its middle (+ = right edge lower).
        /// </summary>
        struct Seg
        {
            public float Len, Turn, Pitch, HalfWidth, Bank;
            public bool Feature;
        }

        static Seg Feature(float len) => new Seg { Len = len, Feature = true };
        static Seg Flow(float len, float turn, float pitch, float halfWidth, float bank = 0f) =>
            new Seg { Len = len, Turn = turn, Pitch = pitch, HalfWidth = halfWidth, Bank = bank };

        /// <summary>One generated track scene (D5.1). Kickers: size S / M / L, x and start z in the course frame.</summary>
        class TrackSpec
        {
            public string Scene, LayoutPath;
            public string Tier = "Summit Peaks";
            public string Theme = "SummitPeaks";
            public int TreeSeed = 7;
            public float StartPitch = 14f, StartHalfWidth = 40f, Finish = 1520f;
            public Seg[] Segs;
            public (string name, float x, float z, char size)[] Kickers;
            public (string name, float x, float y, float z, float length)[] Rails;
            public (string name, float z0, float z1, SurfaceType type, string mat)[] Surfaces;
            public ShortcutSpec[] Shortcuts = new ShortcutSpec[0];
            public (float z0, float z1, float height)[] Caves = new (float, float, float)[0];
            public string ScenePath => $"Assets/Scenes/{Scene}.unity";
            public float SlabEnd => Finish + SlabPastFinish;
        }

        struct ShortcutSpec
        {
            public string Name;
            public float Z0, Z1, Merge, X, HalfWidth, Skill;
            public string Kind;
        }

        static readonly TrackSpec[] Tracks =
        {
            // t1-1 Summit Run (Race): two straight kicker sections, a steep narrow chute, a left berm, ice into the big L.
            new TrackSpec
            {
                Scene = "Greybox_Mountain", LayoutPath = "Assets/Settings/GreyboxCourse.asset", TreeSeed = 7,
                StartPitch = 14f, StartHalfWidth = 40f, Finish = 1600f,
                Segs = new[]
                {
                    Feature(200f),                     // start deck + slalom
                    Feature(270f),                     // 200-470 kickers A
                    Flow(170f, 35f, 19f, 26f),         // 470-640 right sweep into a steep chute
                    Feature(260f),                     // 640-900 kickers B
                    Flow(120f, -60f, 13f, 34f, -12f),  // 900-1020 banked left berm, flattening
                    Feature(310f),                     // 1020-1330 ice into the big L
                    Flow(110f, 30f, 17f, 40f),         // 1330-1440 right sweep, steeper
                    Feature(300f),                     // 1440-1740 last L, finish
                },
                Kickers = new[]
                {
                    ("Kicker_S1", 0f, 215f, 'S'), ("Kicker_S2", 6f, 335f, 'S'), ("Kicker_M1", -4f, 400f, 'M'),
                    ("Kicker_M2", 4f, 660f, 'M'), ("Kicker_M3", -3f, 820f, 'M'), ("Kicker_L", 2f, 1150f, 'L'),
                    ("Kicker_M4", -5f, 1265f, 'M'), ("Kicker_L2", 3f, 1460f, 'L'),
                },
                Rails = new[] { ("Rail_A", -16f, 1.0f, 290f, 50f), ("Rail_B", 14f, 1.2f, 760f, 60f) },
                Surfaces = new[] { ("Powder_Chute", 530f, 610f, SurfaceType.Powder, "Powder"), ("Ice_KickerL", 1080f, 1148f, SurfaceType.Ice, "Ice") },
                Shortcuts = new[] { new ShortcutSpec { Name = "Berm Cut", Z0 = 905f, Z1 = 960f, Merge = 25f, X = -20f, HalfWidth = 4.5f, Skill = 0.7f } },
            },
            // t1-2 Ridge Run (Race): S-bends, a right berm, a steep narrow powder chute.
            new TrackSpec
            {
                Scene = "Greybox_Ridge", LayoutPath = "Assets/Settings/RidgeCourse.asset", TreeSeed = 11,
                StartPitch = 15f, StartHalfWidth = 38f, Finish = 1650f,
                Segs = new[]
                {
                    Feature(190f),                     // 0-190 start
                    Flow(140f, -30f, 15f, 36f),        // 190-330 left sweep
                    Feature(230f),                     // 330-560 kickers A
                    Flow(140f, 55f, 20f, 30f, 12f),    // 560-700 banked right berm, steeper
                    Feature(260f),                     // 700-960 ice into L1
                    Flow(120f, -40f, 22f, 24f),        // 960-1080 steep narrow chute (powder)
                    Feature(270f),                     // 1080-1350 rail + kickers B
                    Flow(110f, 15f, 16f, 40f),         // 1350-1460 open out
                    Feature(300f),                     // 1460-1760 last kickers, finish
                },
                Kickers = new[]
                {
                    ("Kicker_S1", 0f, 345f, 'S'), ("Kicker_M1", -6f, 500f, 'M'), ("Kicker_L1", 0f, 790f, 'L'),
                    ("Kicker_M2", 7f, 905f, 'M'), ("Kicker_M3", 5f, 1190f, 'M'), ("Kicker_L2", -3f, 1270f, 'L'),
                    ("Kicker_M5", 5f, 1480f, 'M'), ("Kicker_L3", 0f, 1560f, 'L'),
                },
                Rails = new[] { ("Rail_A", 16f, 1.0f, 440f, 60f), ("Rail_B", -12f, 1.2f, 1125f, 70f) },
                Surfaces = new[] { ("Ice_KickerL1", 730f, 788f, SurfaceType.Ice, "Ice"), ("Powder_Chute", 1000f, 1060f, SurfaceType.Powder, "Powder") },
                Shortcuts = new[] { new ShortcutSpec { Name = "Tree Line", Z0 = 220f, Z1 = 300f, Merge = 35f, X = -20f, HalfWidth = 5f, Skill = 0.65f } },
            },
            // t1-3 Big Air Park (Showoff): wide and gentle, four L kickers and four rails, one left berm.
            new TrackSpec
            {
                Scene = "Greybox_Park", LayoutPath = "Assets/Settings/ParkCourse.asset", TreeSeed = 23,
                StartPitch = 14f, StartHalfWidth = 40f, Finish = 1560f,
                Segs = new[]
                {
                    Feature(180f),                     // 0-180 start
                    Feature(340f),                     // 180-520 park A
                    Flow(120f, 25f, 16f, 40f),         // 520-640 right sweep
                    Feature(360f),                     // 640-1000 park B
                    Flow(120f, -45f, 15f, 38f, -10f),  // 1000-1120 banked left berm (powder)
                    Feature(540f),                     // 1120-1660 park C, finish
                },
                Kickers = new[]
                {
                    ("Kicker_S1", 0f, 200f, 'S'), ("Kicker_M1", -4f, 330f, 'M'), ("Kicker_L1", 3f, 420f, 'L'),
                    ("Kicker_L2", 0f, 750f, 'L'), ("Kicker_M2", -6f, 860f, 'M'), ("Kicker_L3", -2f, 1140f, 'L'),
                    ("Kicker_M3", 6f, 1240f, 'M'), ("Kicker_L4", 0f, 1400f, 'L'),
                },
                Rails = new[]
                {
                    ("Rail_A", -17f, 1.0f, 270f, 50f), ("Rail_B", 17f, 1.2f, 680f, 60f),
                    ("Rail_C", -16f, 1.2f, 945f, 50f), ("Rail_D", 16f, 1.0f, 1330f, 50f),
                },
                Surfaces = new[] { ("Ice_KickerL2", 690f, 748f, SurfaceType.Ice, "Ice"), ("Powder_Berm", 1020f, 1080f, SurfaceType.Powder, "Powder") },
            },
            // t2-1 Ice Shelf (Race, D7.18): sweeping blue ice, a serac alley and a cave section above the cloud sea.
            new TrackSpec
            {
                Scene = "Greybox_IceShelf", LayoutPath = "Assets/Settings/IceShelfCourse.asset",
                Tier = "Glacier Cavern", Theme = "GlacierCavern", TreeSeed = 31,
                StartPitch = 14f, StartHalfWidth = 40f, Finish = 1520f,
                Segs = new[]
                {
                    Feature(90f),                       // 0-90 start deck
                    Flow(30f, 0f, 18f, 40f),            // 90-120 pitch step
                    Feature(80f),                       // 120-200 start kicker
                    Flow(50f, 0f, 20f, 38f),            // 200-250 steeper shelf
                    Flow(130f, -25f, 20f, 34f),         // 250-380 left sweep
                    Feature(260f),                      // 380-640 kickers A
                    Flow(40f, 0f, 23f, 34f),            // 640-680 drop into the cave
                    Flow(120f, 35f, 18f, 30f, 10f),     // 680-800 right berm inside the cave
                    Feature(280f),                      // 800-1080 ice shelf
                    Flow(40f, 0f, 22f, 28f),            // 1080-1120 pitch step
                    Flow(100f, -40f, 22f, 26f, -8f),    // 1120-1220 left berm
                    Flow(50f, 0f, 9f, 26f),             // 1220-1270 flatten onto the lake
                    Feature(250f),                      // 1270-1520 frozen lake, finish
                },
                Kickers = new[]
                {
                    ("Kicker_M1", -6f, 140f, 'M'), ("Kicker_L1", 2f, 420f, 'L'), ("Kicker_M2", 6f, 540f, 'M'),
                    ("Kicker_L2", 0f, 900f, 'L'), ("Kicker_M3", -5f, 1000f, 'M'), ("Kicker_L3", 4f, 1290f, 'L'),
                },
                Rails = new[]
                {
                    ("Rail_A", -14f, 1.0f, 480f, 60f), ("Rail_B", 14f, 1.2f, 880f, 60f),
                    ("Rail_C", -12f, 1.0f, 1310f, 60f),
                },
                Surfaces = new[]
                {
                    ("Ice_Shelf_A", 400f, 620f, SurfaceType.Ice, "Ice"),
                    ("Ice_Shelf_B", 820f, 1060f, SurfaceType.Ice, "Ice"),
                    ("Powder_Drift", 660f, 720f, SurfaceType.Powder, "Powder"),
                    ("Ice_Lake", 1230f, 1340f, SurfaceType.Ice, "Ice"),
                },
                Caves = new[] { (660f, 800f, 20f) },
                Shortcuts = new[] { new ShortcutSpec { Name = "Meltwater Line", Z0 = 1120f, Z1 = 1170f, Merge = 25f, X = -16f, HalfWidth = 4.5f, Skill = 0.72f } },
            },
            // t2-2 Crevasse Dash (Race): narrow chutes, snow bridges and a cave on the steep headwall.
            new TrackSpec
            {
                Scene = "Greybox_Crevasse", LayoutPath = "Assets/Settings/CrevasseCourse.asset",
                Tier = "Glacier Cavern", Theme = "GlacierCavern", TreeSeed = 37,
                StartPitch = 15f, StartHalfWidth = 38f, Finish = 1700f,
                Segs = new[]
                {
                    Feature(70f),                       // 0-70 start
                    Flow(30f, 0f, 19f, 38f),            // 70-100 pitch step
                    Feature(80f),                       // 100-180 start kicker
                    Flow(150f, -45f, 18f, 32f),         // 180-330 left sweep
                    Feature(230f),                      // 330-560 kickers A
                    Flow(40f, 0f, 24f, 30f),            // 560-600 drop into the chute
                    Flow(100f, 55f, 24f, 24f),          // 600-700 narrow right chute
                    Feature(260f),                      // 700-960 ice and kickers B
                    Flow(120f, -35f, 24f, 26f),         // 960-1080 steep headwall (cave)
                    Feature(260f),                      // 1080-1340 kickers C
                    Flow(120f, 25f, 16f, 34f),          // 1340-1460 open out
                    Feature(240f),                      // 1460-1700 finish
                },
                Kickers = new[]
                {
                    ("Kicker_M1", -4f, 120f, 'M'), ("Kicker_M2", 5f, 380f, 'M'), ("Kicker_L1", -2f, 490f, 'L'),
                    ("Kicker_M3", 0f, 760f, 'M'), ("Kicker_S1", 6f, 880f, 'S'), ("Kicker_L2", 3f, 1120f, 'L'),
                    ("Kicker_M4", -6f, 1230f, 'M'), ("Kicker_L3", 0f, 1500f, 'L'),
                },
                Rails = new[]
                {
                    ("Rail_A", 10f, 1.0f, 430f, 60f), ("Rail_B", -8f, 1.2f, 800f, 60f),
                    ("Rail_C", 12f, 1.0f, 1160f, 60f), ("Rail_D", -10f, 1.0f, 1540f, 60f),
                },
                Surfaces = new[]
                {
                    ("Ice_KickersA", 340f, 540f, SurfaceType.Ice, "Ice"),
                    ("Ice_Chute", 700f, 760f, SurfaceType.Ice, "Ice"),
                    ("Powder_Chute", 980f, 1040f, SurfaceType.Powder, "Powder"),
                    ("Ice_Headwall", 1080f, 1300f, SurfaceType.Ice, "Ice"),
                    ("Ice_Finish", 1600f, 1680f, SurfaceType.Ice, "Ice"),
                },
                Caves = new[] { (990f, 1070f, 15f) },
                Shortcuts = new[] { new ShortcutSpec { Name = "The Narrows", Z0 = 600f, Z1 = 660f, Merge = 20f, X = -14f, HalfWidth = 3.6f, Skill = 0.78f } },
            },
            // t2-3 Frozen Falls Park (Showoff): a wide cavern amphitheatre with ice ledges and frozen flumes.
            new TrackSpec
            {
                Scene = "Greybox_FrozenFalls", LayoutPath = "Assets/Settings/FrozenFallsCourse.asset",
                Tier = "Glacier Cavern", Theme = "GlacierCavern", TreeSeed = 43,
                StartPitch = 13f, StartHalfWidth = 40f, Finish = 1640f,
                Segs = new[]
                {
                    Feature(90f),                       // 0-90 start
                    Flow(40f, 0f, 17f, 40f),            // 90-130 pitch step
                    Feature(410f),                      // 130-540 park A
                    Flow(120f, 30f, 16f, 38f),          // 540-660 right sweep
                    Flow(30f, 0f, 11f, 38f),            // 660-690 flatten into the cave
                    Feature(130f),                      // 690-820 cave kicker
                    Flow(40f, 0f, 16f, 38f),            // 820-860 pitch step
                    Feature(180f),                      // 860-1040 park B
                    Flow(40f, 0f, 20f, 36f),            // 1040-1080 steeper berm entry
                    Flow(80f, -40f, 20f, 36f, -10f),    // 1080-1160 banked left berm
                    Flow(40f, 0f, 10f, 36f),            // 1160-1200 flatten into park C
                    Feature(440f),                      // 1200-1640 park C, finish
                },
                Kickers = new[]
                {
                    ("Kicker_S1", 0f, 240f, 'S'), ("Kicker_M1", -5f, 370f, 'M'), ("Kicker_L1", 3f, 470f, 'L'),
                    ("Kicker_L2", 0f, 750f, 'L'), ("Kicker_M2", -6f, 900f, 'M'), ("Kicker_L3", 4f, 1220f, 'L'),
                    ("Kicker_M3", -2f, 1350f, 'M'), ("Kicker_L4", 0f, 1500f, 'L'),
                },
                Rails = new[]
                {
                    ("Rail_A", -18f, 1.0f, 300f, 50f), ("Rail_B", 16f, 1.2f, 730f, 60f),
                    ("Rail_C", -16f, 1.2f, 980f, 50f), ("Rail_D", 17f, 1.0f, 1300f, 50f),
                    ("Rail_E", -16f, 1.0f, 1450f, 50f),
                },
                Surfaces = new[]
                {
                    ("Ice_ParkA", 190f, 360f, SurfaceType.Ice, "Ice"),
                    ("Powder_Berm", 540f, 600f, SurfaceType.Powder, "Powder"),
                    ("Ice_ParkB", 960f, 1020f, SurfaceType.Ice, "Ice"),
                    ("Ice_ParkC", 1270f, 1330f, SurfaceType.Ice, "Ice"),
                    ("Ice_ParkD", 1460f, 1560f, SurfaceType.Ice, "Ice"),
                },
                Caves = new[] { (670f, 750f, 20f) },
            },
            // t3-1 Pine Circuit (Race, D7.3/D7.4): night forest, neon tree gates, a rail garden and a lodge straight.
            new TrackSpec
            {
                Scene = "Greybox_PineCircuit", LayoutPath = "Assets/Settings/PineCircuitCourse.asset",
                Tier = "Neon Timberline", Theme = "NeonTimberline", TreeSeed = 53,
                StartPitch = 13f, StartHalfWidth = 38f, Finish = 1580f,
                Segs = new[]
                {
                    Feature(100f),                      // 0-100 start deck
                    Flow(60f, 0f, 18f, 36f),            // 100-160 pitch step
                    Feature(270f),                      // 160-430 slalom and neon tree gates
                    Flow(140f, -35f, 19f, 34f),         // 430-570 left sweep
                    Feature(300f),                      // 570-870 rail garden
                    Flow(120f, 45f, 17f, 30f, 10f),     // 870-990 banked right berm
                    Feature(240f),                      // 990-1230 overlook
                    Flow(100f, -25f, 20f, 32f),         // 1230-1330 left sweep
                    Feature(350f),                      // 1330-1680 lodge straight, finish
                },
                Kickers = new[]
                {
                    ("Kicker_M1", -4f, 210f, 'M'), ("Kicker_L1", 3f, 330f, 'L'),
                    ("Kicker_S1", -2f, 610f, 'S'), ("Kicker_M2", 5f, 700f, 'M'), ("Kicker_L2", 0f, 800f, 'L'),
                    ("Kicker_M3", -5f, 1080f, 'M'), ("Kicker_L3", 4f, 1160f, 'L'),
                    ("Kicker_L4", 0f, 1380f, 'L'), ("Kicker_M4", -3f, 1490f, 'M'),
                },
                Rails = new[]
                {
                    ("Rail_A", -15f, 1.0f, 385f, 44f), ("Rail_B", 14f, 1.2f, 620f, 60f),
                    ("Rail_C", -13f, 1.0f, 1030f, 60f), ("Rail_D", 12f, 1.1f, 1360f, 40f),
                },
                Surfaces = new[]
                {
                    ("Ice_Garden", 575f, 610f, SurfaceType.Ice, "Ice"),
                    ("Powder_Berm", 900f, 940f, SurfaceType.Powder, "Powder"),
                    ("Powder_Overlook", 1240f, 1270f, SurfaceType.Powder, "Powder"),
                    ("Ice_Lodge", 1335f, 1365f, SurfaceType.Ice, "Ice"),
                },
                Shortcuts = new[] { new ShortcutSpec { Name = "The Flume", Z0 = 880f, Z1 = 935f, Merge = 25f, X = -16f, HalfWidth = 4.5f, Skill = 0.70f } },
            },
            // t3-2 Lumber Line (Race): old logging railway, long trestle rails, a ravine and a dark tunnel.
            new TrackSpec
            {
                Scene = "Greybox_LumberLine", LayoutPath = "Assets/Settings/LumberLineCourse.asset",
                Tier = "Neon Timberline", Theme = "NeonTimberline", TreeSeed = 59,
                StartPitch = 15f, StartHalfWidth = 36f, Finish = 1600f,
                Segs = new[]
                {
                    Feature(90f),                       // 0-90 start
                    Flow(50f, 0f, 20f, 34f),            // 90-140 pitch step
                    Feature(260f),                      // 140-400 trestle rails and kickers A
                    Flow(130f, 40f, 19f, 28f, 12f),     // 400-530 banked right berm
                    Feature(280f),                      // 530-810 ravine jump
                    Flow(60f, 0f, 23f, 26f),            // 810-870 dark tunnel
                    Feature(240f),                      // 870-1110 signal posts and kickers C
                    Flow(120f, -30f, 17f, 34f),         // 1110-1230 left sweep
                    Feature(370f),                      // 1230-1600 finish straight
                },
                Kickers = new[]
                {
                    ("Kicker_M1", -4f, 180f, 'M'), ("Kicker_L1", 3f, 300f, 'L'),
                    ("Kicker_S1", -2f, 550f, 'S'), ("Kicker_M2", 5f, 750f, 'M'),
                    ("Kicker_S2", 0f, 900f, 'S'), ("Kicker_M3", -5f, 980f, 'M'), ("Kicker_L2", 3f, 1040f, 'L'),
                    ("Kicker_L3", 0f, 1290f, 'L'), ("Kicker_M4", -4f, 1420f, 'M'), ("Kicker_L4", 4f, 1510f, 'L'),
                },
                Rails = new[]
                {
                    ("Rail_A", -14f, 1.0f, 350f, 50f), ("Rail_B", 12f, 1.2f, 770f, 20f),
                    ("Rail_D", 15f, 1.1f, 930f, 40f), ("Rail_E", -15f, 1.0f, 1070f, 20f),
                    ("Rail_F", 14f, 1.2f, 1370f, 40f),
                    ("Rail_G", -12f, 1.0f, 1460f, 40f), ("Rail_H", 10f, 1.0f, 1560f, 30f),
                },
                Surfaces = new[]
                {
                    ("Ice_Trestle", 150f, 190f, SurfaceType.Ice, "Ice"),
                    ("Powder_Berm", 450f, 490f, SurfaceType.Powder, "Powder"),
                    ("Ice_Ravine", 900f, 940f, SurfaceType.Ice, "Ice"),
                    ("Powder_Chute", 1120f, 1160f, SurfaceType.Powder, "Powder"),
                    ("Ice_Finish", 1340f, 1380f, SurfaceType.Ice, "Ice"),
                },
                Caves = new[] { (815f, 875f, 14f) },
                Shortcuts = new[] { new ShortcutSpec { Name = "Ghost Train", Z0 = 620f, Z1 = 690f, Merge = 25f, X = -13f, HalfWidth = 4f, Skill = 0.74f } },
            },
            // t3-3 Neon Park (Showoff): wide clearing, neon kickers and rails around a big lit sign.
            new TrackSpec
            {
                Scene = "Greybox_NeonPark", LayoutPath = "Assets/Settings/NeonParkCourse.asset",
                Tier = "Neon Timberline", Theme = "NeonTimberline", TreeSeed = 61,
                StartPitch = 13f, StartHalfWidth = 40f, Finish = 1640f,
                Segs = new[]
                {
                    Feature(100f),                      // 0-100 start
                    Flow(50f, 0f, 16f, 40f),            // 100-150 pitch step
                    Feature(430f),                      // 150-580 park A
                    Flow(120f, 30f, 15f, 38f),          // 580-700 right sweep
                    Feature(400f),                      // 700-1100 park B
                    Flow(120f, -45f, 14f, 36f, -10f),   // 1100-1220 banked left berm
                    Feature(420f),                      // 1220-1640 park C, finish
                },
                Kickers = new[]
                {
                    ("Kicker_S1", 0f, 220f, 'S'), ("Kicker_M1", -5f, 320f, 'M'), ("Kicker_L1", 3f, 420f, 'L'),
                    ("Kicker_L2", 0f, 720f, 'L'), ("Kicker_M2", -6f, 820f, 'M'), ("Kicker_L3", 4f, 930f, 'L'),
                    ("Kicker_L4", -2f, 1250f, 'L'), ("Kicker_M3", 5f, 1370f, 'M'), ("Kicker_L5", 0f, 1500f, 'L'),
                },
                Rails = new[]
                {
                    ("Rail_A", -17f, 1.0f, 180f, 50f), ("Rail_B", 16f, 1.2f, 530f, 60f),
                    ("Rail_C", -16f, 1.1f, 1030f, 60f), ("Rail_D", 15f, 1.0f, 1450f, 40f),
                },
                Surfaces = new[]
                {
                    ("Ice_ParkA", 190f, 230f, SurfaceType.Ice, "Ice"),
                    ("Powder_Berm", 610f, 650f, SurfaceType.Powder, "Powder"),
                    ("Ice_ParkB", 760f, 800f, SurfaceType.Ice, "Ice"),
                    ("Powder_BermB", 1130f, 1170f, SurfaceType.Powder, "Powder"),
                    ("Ice_ParkC", 1400f, 1440f, SurfaceType.Ice, "Ice"),
                },
            },
            // t4-1 Lava Chute (Race): a narrow basalt chute above a lava river, bridges and a lava tube.
            new TrackSpec
            {
                Scene = "Greybox_LavaChute", LayoutPath = "Assets/Settings/LavaChuteCourse.asset",
                Tier = "Meltdown Caldera", Theme = "MeltdownCaldera", TreeSeed = 71,
                StartPitch = 16f, StartHalfWidth = 34f, Finish = 1560f,
                Segs = new[]
                {
                    Feature(80f),                       // 0-80 start
                    Flow(40f, 0f, 20f, 32f),            // 80-120 pitch step
                    Feature(200f),                      // 120-320 basalt chute kickers
                    Flow(120f, 30f, 24f, 24f),          // 320-440 narrow 24 degree chute
                    Feature(260f),                      // 440-700 bridge crossings
                    Flow(100f, -40f, 22f, 28f, -10f),   // 700-800 banked left berm
                    Feature(240f),                      // 800-1040 lava tube
                    Flow(60f, 0f, 18f, 34f),            // 1040-1100 open out
                    Feature(460f),                      // 1100-1560 finish
                },
                Kickers = new[]
                {
                    ("Kicker_M1", -4f, 150f, 'M'), ("Kicker_L1", 3f, 240f, 'L'),
                    ("Kicker_M2", 4f, 550f, 'M'), ("Kicker_L2", -2f, 630f, 'L'),
                    ("Kicker_S1", 0f, 820f, 'S'), ("Kicker_M3", -5f, 960f, 'M'),
                    ("Kicker_L3", 3f, 1200f, 'L'), ("Kicker_M4", -3f, 1400f, 'M'),
                },
                Rails = new[]
                {
                    ("Rail_A", -13f, 1.0f, 280f, 40f), ("Rail_B", 12f, 1.2f, 480f, 50f),
                    ("Rail_C", 14f, 1.0f, 890f, 60f), ("Rail_D", -12f, 1.1f, 1150f, 50f),
                    ("Rail_E", 13f, 1.0f, 1450f, 50f),
                },
                Surfaces = new[]
                {
                    ("Slush_Chute", 180f, 240f, SurfaceType.Slush, "Slush"),
                    ("Ice_Chute", 330f, 360f, SurfaceType.Ice, "Ice"),
                    ("Slush_Bridge", 500f, 560f, SurfaceType.Slush, "Slush"),
                    ("Powder_Berm", 740f, 770f, SurfaceType.Powder, "Powder"),
                    ("Slush_Tube", 860f, 920f, SurfaceType.Slush, "Slush"),
                    ("Ice_Open", 1050f, 1080f, SurfaceType.Ice, "Ice"),
                    ("Slush_FinishA", 1250f, 1310f, SurfaceType.Slush, "Slush"),
                    ("Slush_FinishB", 1420f, 1480f, SurfaceType.Slush, "Slush"),
                },
                Caves = new[] { (900f, 960f, 14f) },
                Shortcuts = new[] { new ShortcutSpec { Name = "The Fissure", Z0 = 660f, Z1 = 705f, Merge = 30f, X = -13f, HalfWidth = 3.8f, Skill = 0.80f } },
            },
            // t4-2 Ash Run (Race): wide outer-cone ash field, ruined lift towers and a caldera lake bridge.
            new TrackSpec
            {
                Scene = "Greybox_AshRun", LayoutPath = "Assets/Settings/AshRunCourse.asset",
                Tier = "Meltdown Caldera", Theme = "MeltdownCaldera", TreeSeed = 73,
                StartPitch = 14f, StartHalfWidth = 40f, Finish = 1740f,
                Segs = new[]
                {
                    Feature(100f),                      // 0-100 start
                    Flow(60f, 0f, 18f, 40f),            // 100-160 pitch step
                    Feature(300f),                      // 160-460 ash field kickers
                    Flow(140f, -35f, 16f, 38f),         // 460-600 left sweep
                    Feature(360f),                      // 600-960 long traverse
                    Flow(100f, 45f, 20f, 32f, 12f),     // 960-1060 banked right berm
                    Feature(300f),                      // 1060-1360 caldera lake bridge
                    Flow(80f, -20f, 15f, 40f),          // 1360-1440 open out
                    Feature(300f),                      // 1440-1740 finish
                },
                Kickers = new[]
                {
                    ("Kicker_M1", -5f, 210f, 'M'), ("Kicker_L1", 3f, 330f, 'L'),
                    ("Kicker_S1", 0f, 640f, 'S'), ("Kicker_M2", -5f, 740f, 'M'), ("Kicker_L2", 3f, 880f, 'L'),
                    ("Kicker_L3", 0f, 1140f, 'L'), ("Kicker_M3", -4f, 1240f, 'M'),
                    ("Kicker_L4", 4f, 1520f, 'L'), ("Kicker_M4", -3f, 1640f, 'M'),
                },
                Rails = new[]
                {
                    ("Rail_A", -15f, 1.0f, 400f, 50f), ("Rail_B", 14f, 1.2f, 700f, 40f),
                    ("Rail_C", -14f, 1.0f, 1090f, 50f), ("Rail_D", 12f, 1.1f, 1480f, 60f),
                },
                Surfaces = new[]
                {
                    ("Slush_AshA", 240f, 300f, SurfaceType.Slush, "Slush"),
                    ("Powder_Sweep", 500f, 540f, SurfaceType.Powder, "Powder"),
                    ("Slush_Traverse", 700f, 760f, SurfaceType.Slush, "Slush"),
                    ("Slush_Lake", 1140f, 1200f, SurfaceType.Slush, "Slush"),
                    ("Ice_Open", 1340f, 1370f, SurfaceType.Ice, "Ice"),
                    ("Slush_Finish", 1540f, 1600f, SurfaceType.Slush, "Slush"),
                },
                Caves = new[] { (910f, 960f, 13f) },
                Shortcuts = new[] { new ShortcutSpec { Name = "The Vent", Z0 = 780f, Z1 = 840f, Merge = 25f, X = -15f, HalfWidth = 4.2f, Skill = 0.82f } },
            },
            // t4-3 Caldera Park (Showoff): inside the crater rim, steam vents, basalt kickers and rails over lava.
            new TrackSpec
            {
                Scene = "Greybox_CalderaPark", LayoutPath = "Assets/Settings/CalderaParkCourse.asset",
                Tier = "Meltdown Caldera", Theme = "MeltdownCaldera", TreeSeed = 79,
                StartPitch = 13f, StartHalfWidth = 40f, Finish = 1620f,
                Segs = new[]
                {
                    Feature(100f),                      // 0-100 start
                    Flow(50f, 0f, 15f, 40f),            // 100-150 pitch step
                    Feature(430f),                      // 150-580 park A
                    Flow(120f, 30f, 16f, 38f),          // 580-700 right sweep
                    Feature(420f),                      // 700-1120 park B
                    Flow(120f, -40f, 15f, 36f, -10f),   // 1120-1240 banked left berm
                    Feature(380f),                      // 1240-1620 park C, finish
                },
                Kickers = new[]
                {
                    ("Kicker_S1", 0f, 210f, 'S'), ("Kicker_M1", -5f, 320f, 'M'), ("Kicker_L1", 3f, 420f, 'L'),
                    ("Kicker_L2", 0f, 500f, 'L'), ("Kicker_M2", -6f, 760f, 'M'), ("Kicker_L3", 4f, 900f, 'L'),
                    ("Kicker_L4", -2f, 1280f, 'L'), ("Kicker_M3", 5f, 1400f, 'M'), ("Kicker_L5", 0f, 1520f, 'L'),
                },
                Rails = new[]
                {
                    ("Rail_A", -17f, 1.0f, 180f, 50f), ("Rail_B", 16f, 1.2f, 460f, 30f),
                    ("Rail_C", -16f, 1.1f, 730f, 40f), ("Rail_D", 15f, 1.0f, 1000f, 50f),
                    ("Rail_E", -14f, 1.0f, 1440f, 40f),
                },
                Surfaces = new[]
                {
                    ("Slush_ParkA", 240f, 300f, SurfaceType.Slush, "Slush"),
                    ("Powder_Berm", 610f, 650f, SurfaceType.Powder, "Powder"),
                    ("Ice_ParkB", 780f, 820f, SurfaceType.Ice, "Ice"),
                    ("Slush_ParkC", 1170f, 1210f, SurfaceType.Slush, "Slush"),
                    ("Ice_Crater", 1300f, 1330f, SurfaceType.Ice, "Ice"),
                    ("Slush_Finish", 1480f, 1540f, SurfaceType.Slush, "Slush"),
                },
            },
        };

        static (float width, float length, float angle) KickerSize(char size) => size switch
        {
            'S' => (14f, 6f, 20f),
            'M' => (16f, 9f, 25f),
            _ => (20f, 12f, 30f),
        };

        /// <summary>
        /// D9.9: every track carries at least two alternate routes. Authored shortcuts stay tunnels; a breakable-fence
        /// line is added on the other side of the course, and Showoff tracks also get a rail-chain line through their
        /// existing rails. Returned specs are the source for the shape, layout gates and validation.
        /// </summary>
        static ShortcutSpec[] RouteSpecs(TrackSpec spec)
        {
            var list = new List<ShortcutSpec>(spec.Shortcuts);
            for (int i = 0; i < list.Count; i++)
                if (string.IsNullOrEmpty(list[i].Kind)) { var s = list[i]; s.Kind = "Tunnel"; list[i] = s; }
            if (list.Count >= 2) return list.ToArray();

            if (TryRouteGap(spec, list, out float fz, out float fx))
                list.Add(new ShortcutSpec { Name = "Fence Break", Z0 = fz, Z1 = fz + 45f, Merge = 22f, X = fx,
                    HalfWidth = 4.5f, Skill = 0.55f, Kind = "Fence" });
            if (list.Count < 2 && spec.Rails.Length > 0)
            {
                foreach (var rail in spec.Rails)
                {
                    float z0 = rail.z - rail.length * 0.5f - 8f, z1 = rail.z + rail.length * 0.5f + 8f;
                    if (z0 <= 80f || z1 >= spec.Finish - 60f || OverlapsRoute(list, z0, z1) || OverlapsKicker(spec, z0, z1))
                        continue;
                    list.Add(new ShortcutSpec { Name = "Rail Chain", Z0 = z0, Z1 = z1, Merge = 10f, X = rail.x,
                        HalfWidth = 5f, Skill = 0.35f, Kind = "RailChain" });
                    break;
                }
            }
            if (list.Count < 2 && TryRouteGap(spec, list, out fz, out fx))
                list.Add(new ShortcutSpec { Name = "Second Fence", Z0 = fz, Z1 = fz + 40f, Merge = 20f, X = -fx,
                    HalfWidth = 4.2f, Skill = 0.5f, Kind = "Fence" });
            return list.ToArray();
        }

        static bool OverlapsRoute(List<ShortcutSpec> taken, float z0, float z1)
        {
            foreach (var s in taken)
                if (z0 < s.Z1 + s.Merge && z1 > s.Z0 - s.Merge) return true;
            return false;
        }

        static bool OverlapsKicker(TrackSpec spec, float z0, float z1)
        {
            foreach (var k in spec.Kickers)
            {
                float lip = k.z + KickerSize(k.size).length;
                if (z0 < lip + 20f && z1 > k.z - 20f) return true;
            }
            return false;
        }

        static bool TryRouteGap(TrackSpec spec, List<ShortcutSpec> taken, out float z0, out float x)
        {
            for (float z = 140f; z < spec.Finish - 160f; z += 25f)
            {
                float hw = WidthAt(spec, z);
                float side = taken.Count > 0 && taken[0].X < 0f ? 1f : -1f;
                x = side * Mathf.Min(16f, Mathf.Max(6f, hw - 9f));
                if (Mathf.Abs(x) + 4.5f > hw - 3f) continue;
                bool clear = true;
                foreach (var k in spec.Kickers)
                {
                    float lip = k.z + KickerSize(k.size).length;
                    if (z - 40f < lip + 10f && z + 70f > k.z - 10f) { clear = false; break; }
                }
                if (!clear) continue;
                foreach (var r in spec.Rails)
                    if (z - 40f < r.z + r.length * 0.5f && z + 70f > r.z - r.length * 0.5f) { clear = false; break; }
                if (!clear || OverlapsRoute(taken, z, z + 70f)) continue;
                z0 = z;
                return true;
            }
            z0 = x = 0f;
            return false;
        }

        static float WidthAt(TrackSpec spec, float z)
        {
            float zz = 0f, hw = spec.StartHalfWidth;
            foreach (var seg in spec.Segs)
            {
                float end = zz + seg.Len;
                if (z <= end)
                    return seg.Feature ? hw : Mathf.Lerp(hw, seg.HalfWidth, Mathf.SmoothStep(0f, 1f, (z - zz) / seg.Len));
                if (!seg.Feature) hw = seg.HalfWidth;
                zz = end;
            }
            return hw;
        }

        /// <summary>
        /// D9.9: refresh every layout's gates/rings/snowflakes from the current shape routes without rebuilding the
        /// scenes. Existing Showoff thresholds and other authored layout fields are kept.
        /// </summary>
        [MenuItem("Snowbound/Regenerate Course Layouts")]
        public static void RegenerateLayouts()
        {
            foreach (var spec in Tracks)
            {
                var shape = AssetDatabase.LoadAssetAtPath<CourseShape>($"{ShapeDir}/{spec.Scene}.asset");
                if (shape == null) { Debug.LogWarning($"[Snowbound] no shape for {spec.Scene}"); continue; }
                var go = new GameObject("LayoutProbe");
                var info = go.AddComponent<CourseInfo>();
                info.Shape = shape;
                info.Length = spec.Finish;
                info.Rebuild();
                var fresh = GeneratedLayout(spec, info);
                var old = AssetDatabase.LoadAssetAtPath<CourseLayout>(spec.LayoutPath);
                if (old != null)
                {
                    old.Gates = fresh.Gates;
                    old.Rings = fresh.Rings;
                    old.Snowflakes = fresh.Snowflakes;
                    EditorUtility.SetDirty(old);
                }
                else AssetDatabase.CreateAsset(fresh, spec.LayoutPath);
                Object.DestroyImmediate(go);
                Debug.Log($"[Snowbound] layout refreshed {spec.LayoutPath}: gates={fresh.Gates.Length} rings={fresh.Rings.Length}");
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>Update GameData's tier → scene links without rebuilding the scenes (used after authoring a mountain).</summary>
        [MenuItem("Snowbound/Sync GameData")]
        public static void SyncOnly()
        {
            var game = AssetDatabase.LoadAssetAtPath<GameData>(GameDataPath);
            Debug.Log($"[Snowbound] sync only: game={(game != null)} tiers={(game != null && game.Tiers != null ? game.Tiers.Length : -1)}");
            SyncGameData(game);
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Snowbound/Build Greybox Scene")]
        public static void Build()
        {
            foreach (var d in new[] { MatDir, MeshDir, "Assets/Prefabs", "Assets/Scenes", "Assets/Resources", "Assets/Resources/Textures", TextureDir, OutfitDir, RosterDir, ThemeDir })
                if (!AssetDatabase.IsValidFolder(d)) AssetDatabase.CreateFolder(Path.GetDirectoryName(d), Path.GetFileName(d));

            Mats.Clear();
            Mat("Trunk", new Color(0.35f, 0.24f, 0.16f), 0.1f);
            Mat("Ice", new Color(0.55f, 0.82f, 1f), 0.95f, 0.1f);
            Mat("RiderPlayer", new Color(0.95f, 0.18f, 0.2f), 0.4f);
            Mat("RiderKaito", new Color(0.55f, 0.25f, 0.95f), 0.4f);
            Mat("RiderMira", new Color(0.2f, 0.85f, 0.45f), 0.4f);
            Mat("RiderJax", new Color(1f, 0.8f, 0.1f), 0.4f);
            Mat("RiderSora", new Color(0.15f, 0.8f, 0.95f), 0.4f);
            Mat("RiderRook", new Color(1f, 0.45f, 0.1f), 0.4f);
            Mat("Skin", new Color(0.95f, 0.78f, 0.62f), 0.3f);
            Mat("Goggles", new Color(0.05f, 0.05f, 0.08f), 0.95f, 0.5f);
            // Board decks are generated atlases (D7.16); the prefab carries the starter graphic.
            var standardDeck = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureDir}/standard_atlas.png");
            var board = Mat("Board", standardDeck != null ? Color.white : new Color(0.1f, 0.85f, 0.95f), 0.7f);
            board.SetTexture("_BaseMap", standardDeck);
            EditorUtility.SetDirty(board);
            board.EnableKeyword("_EMISSION");
            board.SetColor("_EmissionColor", Color.black);
            board.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeIndirectEmission;
            // Phase 7 art (D7.1): stylized snow, scenery and sky from the mountain theme.
            UseTheme(ThemeAsset("SummitPeaks"));
            _kickerShell = SaveMesh(PropMeshes.KickerShell(), "KickerShell");
            _railTube = SaveMesh(PropMeshes.RailTube(), "RailTube");

            var trail = LoadOrCreate($"{MatDir}/Trail.mat", () => new Material(Shader.Find("Sprites/Default")));
            trail.shader = Shader.Find("Sprites/Default");
            EditorUtility.SetDirty(trail);

            var wedge = WedgeMesh();
            var physMat = LoadOrCreate($"{MatDir}/Frictionless.physicsMaterial", () => new PhysicsMaterial("Frictionless"));
            physMat.dynamicFriction = 0f;
            physMat.staticFriction = 0f;
            physMat.frictionCombine = PhysicsMaterialCombine.Minimum;
            physMat.bounciness = 0f;
            physMat.bounceCombine = PhysicsMaterialCombine.Minimum;
            EditorUtility.SetDirty(physMat);

            var tuning = LoadOrCreate(TuningPath, () => ScriptableObject.CreateInstance<RiderTuning>());
            var riderPrefab = BuildRiderPrefab(physMat, trail, tuning);
            var game = LoadOrCreate(GameDataPath, CreateGameData);
            CreateOutfits();
            AssetDatabase.SaveAssets();

            var scenes = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(FrontEndPath, true) };
            foreach (var spec in Tracks)
            {
                UseTheme(ThemeAsset(spec.Theme));
                BuildTrack(spec, riderPrefab, wedge);
                scenes.Add(new EditorBuildSettingsScene(spec.ScenePath, true));
            }
            SyncGameData(game);
            BuildFrontEnd();
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log($"[Snowbound] Greybox scene built: {FrontEndPath} + {Tracks.Length} tracks");
        }

        /// <summary>Front end scene (D5.10): camera, light and the menu.</summary>
        static void BuildFrontEnd()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var cam = Camera.main;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.04f, 0.06f, 0.12f);
            new GameObject("FrontEnd").AddComponent<FrontEndMenu>();
            EditorSceneManager.SaveScene(scene, FrontEndPath);
        }

        static void BuildTrack(TrackSpec spec, GameObject riderPrefab, Mesh wedge)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var cam = Camera.main;
            var sun = Object.FindAnyObjectByType<Light>();

            var theme = _summit;
            sun.transform.rotation = Quaternion.Euler(theme.SunEuler);
            sun.intensity = theme.SunIntensity;
            sun.color = theme.SunColor;
            sun.shadows = LightShadows.Soft;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = theme.FogDensity;
            RenderSettings.fogColor = theme.FogColor;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = theme.AmbientSky;
            RenderSettings.ambientEquatorColor = theme.AmbientEquator;
            RenderSettings.ambientGroundColor = theme.AmbientGround;
            _sky.SetVector("_SunDir", -sun.transform.forward);
            RenderSettings.skybox = _sky;
            RenderSettings.sun = sun;
            Lightmapping.bakedGI = false;
            // Enlighten is deprecated from 6000.7 but scenes can still carry the flag; keep it off.
#pragma warning disable CS0618
            Lightmapping.realtimeGI = false;
#pragma warning restore CS0618

            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Settings/SampleSceneProfile.asset");
            if (profile != null)
            {
                var vol = new GameObject("Global Volume").AddComponent<Volume>();
                vol.isGlobal = true;
                vol.sharedProfile = profile;
            }

            // Course frame: an unrotated root; the shape carries heading, pitch, bank and width (D7.9-D7.11).
            var course = new GameObject("Course");
            var shape = ShapeFor(spec);
            var info = course.AddComponent<CourseInfo>();
            info.Shape = shape;
            info.Length = spec.Finish;
            info.HalfWidth = spec.StartHalfWidth;
            info.Rebuild();
            Transform ct = course.transform;
            ValidateFeatures(spec, shape);

            // Ground: slab ribbon, invisible walls and surface strips, generated on load from the shape.
            var ground = course.AddComponent<CourseGround>();
            ground.SlabStart = SlabStart;
            ground.SlabEnd = spec.SlabEnd;
            ground.SnowMaterial = Mats["Snow"];
            ground.ShortcutMaterial = Mats["ShortcutIce"];
            ground.TunnelMaterial = Mats["Rock"];
            ground.ShortcutArchMaterial = Mats["ShortcutGlow"];
            ground.CaveMaterial = Mats["Cave"];
            ground.CaveLightColor = theme.Ice;
            var patches = new List<CourseGround.Patch>();
            foreach (var p in spec.Surfaces) patches.Add(new CourseGround.Patch { Z0 = p.z0, Z1 = p.z1, Type = p.type, Material = Mats[p.mat] });
            ground.Patches = patches.ToArray();
            var caves = new List<CourseGround.Cave>();
            foreach (var c in spec.Caves) caves.Add(new CourseGround.Cave { Z0 = c.z0, Z1 = c.z1, Height = c.height });
            ground.Caves = caves.ToArray();
            ground.Build();

            var scenery = course.AddComponent<MountainScenery>();
            scenery.Theme = theme;
            scenery.Seed = spec.TreeSeed;
            scenery.SlabStart = SlabStart;
            scenery.SlabEnd = spec.SlabEnd;
            scenery.CourseLength = spec.Finish;
            scenery.CrowdStands = 4; // D7.19: 2D crowd bleachers along the banks
            scenery.TerrainMaterial = Mats["Terrain"];
            scenery.PineMaterial = Mats["PineStylized"];
            scenery.PeakMaterial = Mats["Peaks"];
            scenery.IceMaterial = Mats["Cave"];
            scenery.NeonMaterial = Mats["NeonMagenta"];
            scenery.NeonAltMaterial = Mats["NeonCyan"];
            scenery.WarmMaterial = Mats["WarmGlow"];
            scenery.LavaMaterial = Mats["Lava"];
            scenery.LavaHotMaterial = Mats["LavaHot"];
            scenery.BasaltMaterial = Mats["Basalt"];
            scenery.AshMaterial = Mats["Ash"];
            scenery.SteamMaterial = Mats["Steam"];

            float startHw = info.HalfWidthAt(14f);
            Place(Box("StartLine", ct, Vector3.zero, new Vector3(startHw * 2f, 0.02f, 0.6f), "Gate", collider: false), info, new Vector3(0, 0.01f, 14f));
            PlaceUpright(MeshObj("StartArch", ct, Vector3.zero, SaveMesh(PropMeshes.Arch(startHw - 1f, 11f, 0.9f), $"StartArch{startHw:0}"), "Gate"), info, 14f);

            // Carving section 1: slalom gates.
            for (int i = 0; i < 6; i++)
            {
                float z = 45f + i * 28f;
                float x = (i % 2 == 0 ? -1f : 1f) * 12f;
                Gate(ct, info, new Vector3(x, 0, z), i % 2 == 0 ? "Gate" : "GateAlt");
            }

            // Kickers.
            var lips = new List<float>();
            var lipSizes = new System.Text.StringBuilder();
            foreach (var k in spec.Kickers)
            {
                var (w, l, a) = KickerSize(k.size);
                lips.Add(Kicker(k.name, ct, info, wedge, new Vector3(k.x, 0, k.z), w, l, a));
                lipSizes.Append(k.size);
            }
            info.KickerLipsZ = lips.ToArray();
            info.KickerSizesZ = lipSizes.ToString();

            // D9.10: one scripted set piece per mountain.
            AddSetPiece(spec, ct, info);

            // Mode content (D4.2-D4.4): data lives in the layout asset; CourseContent spawns it per mode at runtime.
            var content = course.AddComponent<CourseContent>();
            content.Layout = LoadOrCreate(spec.LayoutPath, () => GeneratedLayout(spec, info));
            content.GateMaterial = Mats["Gate"];
            content.GateAltMaterial = Mats["GateAlt"];
            content.Ring2Material = Mats["Ring2"];
            content.Ring3Material = Mats["Ring3"];
            content.Ring5Material = Mats["Ring5"];
            content.SnowflakeMaterial = Mats["Snowflake"];

            // Rails.
            foreach (var r in spec.Rails) RailObj(r.name, ct, info, new Vector3(r.x, r.y, r.z), r.length);

            // Trees line the edges where the run is wide enough for them (D7.11 chutes stay clear).
            var rnd = new System.Random(spec.TreeSeed);
            for (int i = 0; i < 110; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                float z = 20f + (float)rnd.NextDouble() * (spec.Finish - 20f);
                float inset = 3f + (float)rnd.NextDouble() * 9f, scale = 0.8f + (float)rnd.NextDouble() * 0.8f;
                float hw = info.HalfWidthAt(z);
                if (hw < 30f) continue;
                Tree(ct, info.ToWorld(new Vector3(side * (hw - inset), 0f, z)), scale);
            }

            // Finish.
            float finHw = info.HalfWidthAt(spec.Finish);
            var finish = Box("FinishTrigger", ct, Vector3.zero, new Vector3(finHw * 2f, 10f, 4f), null);
            Place(finish, info, new Vector3(0, 5f, spec.Finish));
            finish.GetComponent<Collider>().isTrigger = true;
            finish.AddComponent<FinishLine>();
            // Inflatable finish arch with a checkered banner hanging under its crown (D7.1).
            var arch = MeshObj("FinishArch", ct, Vector3.zero, SaveMesh(PropMeshes.Arch(finHw - 1f, 17f, 1.5f), $"FinishArch{finHw:0}"), "Finish");
            PlaceUpright(arch, info, spec.Finish);
            Box("FinishBanner", arch.transform, new Vector3(0, 13f, 0f), new Vector3(36f, 3f, 0.3f), "CheckerBanner", collider: false);
            Place(Box("FinishLine", ct, Vector3.zero, new Vector3(finHw * 2f, 0.02f, 1f), "CheckerLine", collider: false), info, new Vector3(0, 0.01f, spec.Finish));

            // Rider bodies. Who rides them comes from the roster at runtime (Session.CastRiders); the ids, colours and AI
            // values here are only the fallback without Resources/GameData.asset. Lanes stay with the body slot.
            var player = SpawnRider(riderPrefab, info, new Vector3(0, 0.5f, 10f), "Player", "You", "RiderPlayer", true);
            var rivals = new List<RivalSystem>
            {
                SpawnRider(riderPrefab, info, new Vector3(-5f, 0.5f, 8f), "Kaito", "Kaito", "RiderKaito", false, -12f, 0.5f),
                SpawnRider(riderPrefab, info, new Vector3(5f, 0.5f, 8f), "Mira", "Mira", "RiderMira", false, 10f, 0.75f),
                SpawnRider(riderPrefab, info, new Vector3(-10f, 0.5f, 6f), "Jax", "Jax", "RiderJax", false, -2f, 0.6f, 0.6f),
                SpawnRider(riderPrefab, info, new Vector3(10f, 0.5f, 6f), "Sora", "Sora", "RiderSora", false, 20f, 0.7f, 0.2f),
                SpawnRider(riderPrefab, info, new Vector3(0f, 0.5f, 4f), "Rook", "Rook", "RiderRook", false, 4f, 0.55f, 0.8f),
            };

            // Game loop.
            var gm = new GameObject("GameModeManager").AddComponent<GameModeManager>();
            gm.Player = player;
            gm.PlayerInput = player.GetComponent<PlayerInputSource>();
            gm.Rivals = rivals;

            // Camera.
            cam.farClipPlane = 2600f; // distant peaks sit up to ~2 km out
            cam.nearClipPlane = 0.1f;
            cam.fieldOfView = 65f;
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            cam.GetUniversalAdditionalCameraData().antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var arcade = cam.gameObject.AddComponent<ArcadeCamera>();
            arcade.Target = player.Board;
            Vector3 down0 = info.DownhillAt(10f);
            cam.transform.position = player.transform.position - down0 * 7.5f + Vector3.up * 2.8f;
            cam.transform.LookAt(player.transform.position + down0 * 6f);

            // HUD.
            var hudGo = new GameObject("HUD", typeof(RectTransform), typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler));
            hudGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var hud = hudGo.AddComponent<HUDController>();
            hud.Board = player.Board;
            hud.Boost = player.Boost;
            hud.Tricks = player.GetComponent<TrickSystem>();
            hud.Rival = player;
            hud.Game = gm;

            // Smoke-test harness (inert unless launched with -autopilot / -autoquit / -shot).
            new GameObject("AutoTestHarness").AddComponent<AutoTestHarness>().Player = player.gameObject;

            EditorSceneManager.SaveScene(scene, spec.ScenePath);
        }

        /// <summary>
        /// D9.10: Summit and Caldera get a Chasm Jump, Glacier a Chasing Collapse, Neon a Ring Jump. The trigger and
        /// effect prop live in the scene, so TrackPreview renders them; the camera treatment is runtime only.
        /// </summary>
        static void AddSetPiece(TrackSpec spec, Transform courseRoot, CourseInfo info)
        {
            string kind = spec.Theme switch
            {
                "GlacierCavern" => "ChasingCollapse",
                "NeonTimberline" => "RingJump",
                _ => "ChasmJump",
            };
            string display = kind switch
            {
                "ChasingCollapse" => "AVALANCHE!",
                "RingJump" => "RING JUMP",
                _ => "CHASM JUMP",
            };
            float z = Mathf.Clamp(spec.Finish * 0.72f, 320f, spec.Finish - 180f);
            foreach (var k in spec.Kickers)
            {
                float lip = k.z + KickerSize(k.size).length;
                if (z > k.z - 80f && z < lip + 110f) z = lip + 130f;
            }
            z = Mathf.Clamp(z, 260f, spec.Finish - 150f);
            float hw = info.HalfWidthAt(z);

            var go = new GameObject($"SetPiece_{kind}");
            go.transform.SetParent(courseRoot, false);
            var dir = go.AddComponent<SetPieceDirector>();
            dir.Kind = kind;
            dir.DisplayName = display;
            dir.Z0 = z;
            dir.Z1 = z + 90f;
            dir.Effect = null;
            if (kind == "ChasingCollapse")
            {
                var wall = new GameObject("CollapseWall");
                wall.transform.SetParent(courseRoot, false);
                for (int i = -2; i <= 2; i++)
                    Box($"Collapse{i}", wall.transform, new Vector3(i * hw * 0.42f, 3f, 0f),
                        new Vector3(hw * 0.46f, 6f, 2.4f), "Snow", collider: false);
                Place(wall, info, new Vector3(0f, 0f, z));
                wall.SetActive(false);
                dir.Effect = wall;
            }
            else if (kind == "RingJump")
            {
                var ring = MeshObj("SetPiece_Ring", courseRoot, Vector3.zero,
                    SaveMesh(PropMeshes.Ring(10f), "SetPieceRing"), "Ring5");
                Place(ring, info, new Vector3(0f, 12f, z + 35f));
                dir.Effect = ring;
                var arch = MeshObj("SetPiece_Arch", courseRoot, Vector3.zero,
                    SaveMesh(PropMeshes.Arch(hw + 4f, 24f, 1.6f), $"SetPieceArch{hw:0}"), "ShortcutGlow");
                PlaceUpright(arch, info, z + 20f);
            }
            else
            {
                var arch = MeshObj("SetPiece_Arch", courseRoot, Vector3.zero,
                    SaveMesh(PropMeshes.Arch(hw + 4f, 26f, 2f), $"SetPieceArch{hw:0}"), "ShortcutGlow");
                PlaceUpright(arch, info, z + 30f);
                dir.Effect = arch;
                // A dark visual band reads as the chasm; the slab underneath stays continuous.
                var gap = Box("SetPiece_Chasm", courseRoot, Vector3.zero, new Vector3(hw * 2f, 0.05f, 16f), "Rock", collider: false);
                Place(gap, info, new Vector3(0f, 0.04f, z + 55f));
            }
        }

        /// <summary>
        /// First-time layout for a generated track (same rules as the hand-made greybox one): a 40 m gate between each
        /// pair of kickers, kept 15 m clear of rails; rings at the apex of a good pop (M lip+33 m / 13 m up, L lip+38 m /
        /// 17.5 m up, rails 16 m past the end / 6.5 m up; D4.3); snowflakes over S kickers, rails and the edges.
        /// </summary>
        static CourseLayout GeneratedLayout(TrackSpec spec, CourseInfo course)
        {
            var l = ScriptableObject.CreateInstance<CourseLayout>();
            var gates = new List<CourseLayout.Gate>();
            var rings = new List<CourseLayout.Ring>();
            var flakes = new List<CourseLayout.Snowflake>();

            for (int i = 0; i + 1 < spec.Kickers.Length; i++)
            {
                var a = spec.Kickers[i];
                var b = spec.Kickers[i + 1];
                float lip = a.z + KickerSize(a.size).length;
                float z = (lip + b.z) / 2f;
                foreach (var r in spec.Rails)
                {
                    float r0 = r.z - r.length / 2f, r1 = r.z + r.length / 2f;
                    if (z < r0 - 10f || z > r1 + 10f) continue;
                    if (r1 + 15f < b.z - 10f) z = r1 + 15f;
                    else if (r0 - 15f > lip + 10f) z = r0 - 15f;
                    break;
                }
                // A shortcut owns its lane and merge: move a gate that would sit inside it (D7.5).
                foreach (var s in course.Shape.Shortcuts)
                {
                    float lo = s.Z0 - s.Merge, hi = s.Z1 + s.Merge;
                    if (z <= lo || z >= hi) continue;
                    float before = lo - 12f, after = hi + 12f;
                    bool canBefore = before > lip + 12f, canAfter = after < b.z - 12f;
                    if (canBefore && canAfter)
                        z = before - (lip + 12f) >= (b.z - 12f) - after ? before : after;
                    else if (canBefore) z = before;
                    else if (canAfter) z = after;
                    else if (hi + 2f < b.z - 10f) z = hi + 2f; // just past the merge (Ash Run's Vent is tight)
                    else z = lo - 2f;
                }
                float x = (a.x + b.x) / 2f + (i % 2 == 0 ? 6f : -6f);
                // Coming off a rail just before the gate, its line must lie inside the gate (6 m from the edge).
                foreach (var r in spec.Rails)
                    if (r.z + r.length / 2f < z && r.z + r.length / 2f > z - 60f) x = Mathf.Clamp(x, r.x - 14f, r.x + 14f);
                x = Mathf.Clamp(x, -10f, 10f);
                gates.Add(new CourseLayout.Gate { Z = Mathf.Round(z), X = x, Width = 40f });
            }

            int m = 0, big = 0;
            foreach (var k in spec.Kickers)
            {
                float lip = k.z + KickerSize(k.size).length;
                if (k.size == 'S') { flakes.Add(new CourseLayout.Snowflake { Z = lip + 13f, X = k.x, Height = 4f }); continue; }
                if (k.size == 'M') rings.Add(Ring(lip + 33f, k.x, 13f, m++ % 2 == 0 ? 2 : 3));
                else rings.Add(Ring(lip + 38f, k.x, 17.5f, big++ % 2 == 0 ? 5 : 3));
            }
            int n = 0;
            foreach (var r in spec.Rails)
            {
                rings.Add(Ring(r.z + r.length / 2f + 16f, r.x, 6.5f, n++ % 2 == 0 ? 2 : 3));
                flakes.Add(new CourseLayout.Snowflake { Z = r.z, X = r.x, Height = r.y + 1.6f });
            }
            for (int i = 0; i < 4; i++)
            {
                float z = 450f + i * 300f;
                float x = (i % 2 == 0 ? 1f : -1f) * Mathf.Min(29f, course.HalfWidthAt(z) - 5f); // inside narrow chutes too
                flakes.Add(new CourseLayout.Snowflake { Z = z, X = x, Height = 1.5f });
            }

            l.Gates = gates.ToArray();
            l.Rings = rings.ToArray();
            l.Snowflakes = flakes.ToArray();
            return l;

            static CourseLayout.Ring Ring(float z, float x, float h, int mult) => new CourseLayout.Ring
            {
                Z = z, X = x, Height = h, Multiplier = mult, Radius = mult >= 5 ? 1.75f : mult >= 3 ? 2.5f : 3.5f,
            };
        }

        // -------------------------------------------------------------------- rider
        static GameObject BuildRiderPrefab(PhysicsMaterial physMat, Material trailMat, RiderTuning tuning)
        {
            var root = new GameObject("Rider");
            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 70f;
            rb.useGravity = false;
            rb.freezeRotation = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var col = root.AddComponent<SphereCollider>();
            col.radius = 0.4f;
            col.sharedMaterial = physMat;

            var board = root.AddComponent<BoardController>();
            var boost = root.AddComponent<BoostManager>();
            var tricks = root.AddComponent<TrickSystem>();
            var rival = root.AddComponent<RivalSystem>();
            board.Boost = boost;
            board.Tuning = tuning;
            boost.Board = board;
            boost.Tuning = tuning;
            tricks.Board = board;
            tricks.Boost = boost;
            tricks.Tuning = tuning;
            rival.Board = board;
            rival.Boost = boost;
            rival.Tuning = tuning;

            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            visual.localPosition = new Vector3(0, -0.4f, 0);

            var boardMesh = Prim(PrimitiveType.Cube, "Board", visual, new Vector3(0, 0.04f, 0), new Vector3(0.34f, 0.07f, 1.7f), "Board");

            var body = new GameObject("BodyPivot").transform;
            body.SetParent(visual, false);
            body.localPosition = new Vector3(0, 0.08f, 0);
            body.localRotation = Quaternion.Euler(0, 70f, 0);
            var torso = Prim(PrimitiveType.Capsule, "Torso", body, new Vector3(0, 0.78f, 0), new Vector3(0.5f, 0.5f, 0.36f), "RiderPlayer");
            Prim(PrimitiveType.Cube, "LegL", body, new Vector3(-0.13f, 0.28f, 0), new Vector3(0.18f, 0.5f, 0.2f), "Post");
            Prim(PrimitiveType.Cube, "LegR", body, new Vector3(0.13f, 0.28f, 0), new Vector3(0.18f, 0.5f, 0.2f), "Post");
            Prim(PrimitiveType.Sphere, "Head", body, new Vector3(0, 1.45f, 0), Vector3.one * 0.34f, "Skin");
            Prim(PrimitiveType.Cube, "Goggles", body, new Vector3(0, 1.48f, 0.15f), new Vector3(0.3f, 0.1f, 0.08f), "Goggles");
            var helmet = Prim(PrimitiveType.Sphere, "Helmet", body, new Vector3(0, 1.53f, -0.02f), new Vector3(0.37f, 0.3f, 0.37f), "RiderPlayer");
            var arm = Prim(PrimitiveType.Cube, "Arm", body, new Vector3(0.33f, 0.95f, 0), new Vector3(0.12f, 0.55f, 0.12f), "RiderPlayer");
            Prim(PrimitiveType.Cube, "ArmL", body, new Vector3(-0.33f, 0.95f, 0), new Vector3(0.12f, 0.55f, 0.12f), "RiderPlayer", Quaternion.Euler(0, 0, -20f));
            torso.name = "Torso";
            helmet.name = "Helmet";

            // Scarf accessory: a neck gaiter plus a tail, hidden until an outfit asks for it (D7.17).
            var scarf = new GameObject("Scarf").transform;
            scarf.SetParent(body, false);
            scarf.localPosition = new Vector3(0, 1.30f, 0);
            Prim(PrimitiveType.Cylinder, "ScarfCollar", scarf, Vector3.zero, new Vector3(0.26f, 0.05f, 0.26f), "RiderPlayer");
            Prim(PrimitiveType.Cube, "ScarfTail", scarf, new Vector3(0, -0.08f, -0.13f), new Vector3(0.10f, 0.16f, 0.04f), "RiderPlayer", Quaternion.Euler(15f, 0, 0));
            scarf.gameObject.SetActive(false);

            var rv = visual.gameObject.AddComponent<RiderVisual>();
            rv.Board = board;
            rv.Tricks = tricks;
            rv.Rival = rival;
            rv.Body = body;
            rv.BoardMesh = boardMesh.transform;
            rv.Arm = arm.transform;

            var trailGo = new GameObject("Trail");
            trailGo.transform.SetParent(visual, false);
            trailGo.transform.localPosition = new Vector3(0, 0.05f, -0.8f);
            var trail = trailGo.AddComponent<TrailRenderer>();
            trail.sharedMaterial = trailMat;
            trail.time = 0.3f;
            trail.minVertexDistance = 0.2f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.emitting = false;

            var fx = root.AddComponent<IgniteFX>();
            fx.Boost = boost;
            fx.Trail = trail;
            fx.BoardRenderer = boardMesh.GetComponent<Renderer>();
            var surfaceFx = root.AddComponent<SurfaceFX>();
            surfaceFx.Board = board;
            surfaceFx.Material = trailMat;

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        static RivalSystem SpawnRider(GameObject prefab, CourseInfo course, Vector3 local, string id, string display, string matName,
            bool isPlayer, float lane = 0f, float skill = 0.6f, float aggression = 0.3f)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = isPlayer ? "Player" : $"Rival_{id}";
            go.transform.position = course.ToWorld(local);
            go.transform.rotation = Quaternion.LookRotation(course.DownhillAt(local.z), course.UpAt(local.z));

            var rival = go.GetComponent<RivalSystem>();
            rival.RiderId = id;
            rival.DisplayName = display;
            rival.IsPlayer = isPlayer;
            rival.Color = Mats[matName].GetColor("_BaseColor");

            RiderInputSource src;
            if (isPlayer)
            {
                src = go.AddComponent<PlayerInputSource>();
            }
            else
            {
                var ai = go.AddComponent<AIInputSource>();
                ai.Board = rival.Board;
                ai.Self = rival;
                ai.Lane = lane;
                ai.Skill = skill;
                ai.BaseAggression = aggression;
                src = ai;
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
                    if (r.sharedMaterial == Mats["RiderPlayer"]) r.sharedMaterial = Mats[matName];
            }
            rival.Board.InputSource = src;
            rival.Boost.InputSource = src;
            return rival;
        }

        // -------------------------------------------------------------------- roster (D5.2-D5.7)
        /// <summary>
        /// First-time roster, boards and World Circuit. After that the assets are the source of truth (tune them in the
        /// Inspector); delete Resources/GameData.asset to regenerate. Rider and board assets are reused if present.
        /// </summary>
        static GameData CreateGameData()
        {
            var g = ScriptableObject.CreateInstance<GameData>();
            g.Riders = new[]
            {
                //     id       colour                          spd edg trk tgh  skill aggr  tier  ubers / ignite uber
                Rider("Kaito", new Color(0.55f, 0.25f, 0.95f), 6, 5, 6, 5, 0.5f, 0.3f, -1, "Thunder Lotus", "Board Helicopter", "Headspin Stall", "Kaito Kick"),
                Rider("Mira", new Color(0.2f, 0.85f, 0.45f), 7, 6, 4, 5, 0.75f, 0.3f, -1, "Aurora Bloom", "Handstand Surf", "Mirage Spin", "Emerald Twist"),
                Rider("Jax", new Color(1f, 0.8f, 0.1f), 5, 4, 5, 8, 0.6f, 0.6f, -1, "Big Rig Inferno", "Guitar Shred", "Jackhammer", "Crowd Surf"),
                Rider("Sora", new Color(0.15f, 0.8f, 0.95f), 5, 8, 6, 3, 0.7f, 0.2f, -1, "Stratosphere", "Sky Walk", "Cloud Ballet", "Feather Drop"),
                Rider("Rook", new Color(1f, 0.45f, 0.1f), 6, 4, 4, 8, 0.55f, 0.8f, -1, "Siege Breaker", "Wrecking Ball", "Castle Crush", "Iron Cartwheel"),
                Rider("Nova", new Color(1f, 0.3f, 0.75f), 4, 5, 9, 4, 0.65f, 0.4f, -1, "Big Bang", "Supernova Spin", "Star Split", "Orbit Flip", "Comet Tail"),
                Rider("Blaze", new Color(1f, 0.2f, 0.05f), 8, 5, 6, 5, 0.8f, 0.6f, 0, "Solar Flare", "Phoenix Flip", "Wildfire Method", "Ember Twirl"),
                Rider("Frost", new Color(0.85f, 0.95f, 1f), 5, 9, 6, 4, 0.85f, 0.4f, 1, "Absolute Zero", "Glacier Slide", "Snow Angel", "Ice Sculpture"),
                Rider("Volt", new Color(0.7f, 1f, 0.2f), 6, 5, 9, 4, 0.85f, 0.5f, 2, "Overload", "Lightning Rod", "Static Spin", "Circuit Breaker"),
                Rider("Onyx", new Color(0.22f, 0.22f, 0.28f), 6, 5, 4, 9, 0.9f, 0.7f, 3, "Event Horizon", "Black Hole", "Obsidian Roll", "Eclipse"),
            };
            g.Boards = new[]
            {
                Board("standard", "Standard", new Color(0.1f, 0.85f, 0.95f), 0, 0, 0, 0, -1),
                Board("iceblade", "Ice Blade", new Color(0.7f, 0.9f, 1f), 0, 2, -1, 0, 0),
                Board("rocket", "Rocket", new Color(1f, 0.2f, 0.15f), 2, -1, 0, 0, 1),
                Board("spindeck", "Spin Deck", new Color(0.6f, 0.3f, 1f), 0, 0, 2, -1, 2),
                Board("tank", "Tank", new Color(0.45f, 0.5f, 0.3f), -1, 0, 0, 2, 3),
            };
            // Every tier now has its own three tracks (D7.8). A tier still falls back to Summit while a mountain is
            // being authored, but the final build must carry no placeholder scenes.
            var summitScenes = TierScenes("Summit Peaks", out bool summitReady);
            var glacierScenes = TierScenes("Glacier Cavern", out bool glacierReady);
            var neonScenes = TierScenes("Neon Timberline", out bool neonReady);
            var calderaScenes = TierScenes("Meltdown Caldera", out bool calderaReady);
            g.Tiers = new[]
            {
                Tier("Summit Peaks", 1, summitScenes, !summitReady, "Summit Run", "Ridge Run", "Big Air Park"),
                Tier("Glacier Cavern", 2, glacierScenes, !glacierReady, "Ice Shelf", "Crevasse Dash", "Frozen Falls Park"),
                Tier("Neon Timberline", 3, neonScenes, !neonReady, "Pine Circuit", "Lumber Line", "Neon Park"),
                Tier("Meltdown Caldera", 4, calderaScenes, !calderaReady, "Lava Chute", "Ash Run", "Caldera Park"),
            };
            return g;

            static string[] TierScenes(string tierName, out bool ready)
            {
                var list = new List<string>();
                foreach (var t in Tracks)
                    if (t.Tier == tierName) list.Add(t.Scene);
                ready = list.Count == 3;
                return ready ? list.ToArray() : new[] { Tracks[0].Scene, Tracks[1].Scene, Tracks[2].Scene };
            }

            static TierDef Tier(string name, int n, string[] scenes, bool placeholder, string race1, string race2, string showoff) => new TierDef
            {
                Name = name,
                Tracks = new[]
                {
                    new TrackDef { Id = $"t{n}-1", Name = race1, Scene = scenes[0], Rules = GameMode.Race, Placeholder = placeholder },
                    new TrackDef { Id = $"t{n}-2", Name = race2, Scene = scenes[1], Rules = GameMode.Race, Placeholder = placeholder },
                    new TrackDef { Id = $"t{n}-3", Name = showoff, Scene = scenes[2], Rules = GameMode.Showoff, Placeholder = placeholder },
                },
            };
        }

        /// <summary>
        /// Existing GameData assets are the source of truth after creation (D5.1), so only point the tracks of a built
        /// mountain at their new scenes. Tiers with no specs yet stay placeholders.
        /// </summary>
        static void SyncGameData(GameData game)
        {
            if (game == null) return;
            int synced = 0;
            foreach (var tier in game.Tiers)
            {
                var specs = new List<TrackSpec>();
                foreach (var spec in Tracks)
                    if (spec.Tier == tier.Name) specs.Add(spec);
                Debug.Log($"[Snowbound] sync tier '{tier.Name}': {specs.Count} specs, {tier.Tracks.Length} tracks");
                if (specs.Count != tier.Tracks.Length || specs.Count == 0) continue;
                for (int i = 0; i < tier.Tracks.Length; i++)
                {
                    tier.Tracks[i].Scene = specs[i].Scene;
                    tier.Tracks[i].Placeholder = false;
                }
                synced++;
            }
            EditorUtility.SetDirty(game);
            AssetDatabase.SaveAssets();
            if (synced > 0)
                Debug.Log($"[Snowbound] GameData tracks synced for {synced} mountain(s)");
        }

        static RiderDef Rider(string id, Color color, int spd, int edg, int trk, int tgh, float skill, float aggression, int tier,
            string ignite, params string[] ubers) =>
            LoadOrCreate($"{RosterDir}/Rider_{id}.asset", () =>
            {
                var r = ScriptableObject.CreateInstance<RiderDef>();
                r.Id = id;
                r.DisplayName = id;
                r.Color = color;
                r.Speed = spd; r.Edging = edg; r.Trick = trk; r.Toughness = tgh;
                r.Skill = skill;
                r.Aggression = aggression;
                r.ChallengerTier = tier;
                r.UberNames = ubers;
                r.IgniteUberName = ignite;
                return r;
            });

        static BoardDef Board(string id, string name, Color color, int spd, int edg, int trk, int tgh, int tier) =>
            LoadOrCreate($"{RosterDir}/Board_{id}.asset", () =>
            {
                var b = ScriptableObject.CreateInstance<BoardDef>();
                b.Id = id;
                b.DisplayName = name;
                b.Color = color;
                b.Speed = spd; b.Edging = edg; b.Trick = trk; b.Toughness = tgh;
                b.RewardTier = tier;
                return b;
            });

        // -------------------------------------------------------------------- outfits (D7.17)
        /// <summary>The shared outfit schemes. Existing assets are the source of truth; delete them to regenerate.</summary>
        static void CreateOutfits()
        {
            Outfit("team", "Team", 0, -1,
                Color.white, 0f, new Color(0.12f, 0.15f, 0.22f), Color.white, 0f,
                new Color(0.02f, 0.02f, 0.04f), false, new Color(0.9f, 0.92f, 1f), "jacket_puffer");
            Outfit("neon", "Neon", 1, 0,
                new Color(0.227f, 0.082f, 0.369f), 0.85f, new Color(0.133f, 0.063f, 0.18f), new Color(0.1f, 0.9f, 1f), 0.25f,
                new Color(0.02f, 0.02f, 0.04f), true, new Color(0.1f, 0.9f, 1f), "jacket_shell");
            Outfit("gold", "Gold", 2, 1,
                new Color(0.722f, 0.525f, 0.165f), 0.85f, new Color(0.18f, 0.141f, 0.071f), new Color(1f, 0.831f, 0.353f), 0.3f,
                new Color(0.039f, 0.031f, 0.016f), true, new Color(1f, 0.831f, 0.353f), "jacket_metal");
        }

        static OutfitDef Outfit(string id, string name, int order, int tier,
            Color jacketAccent, float jacketMix, Color pants, Color helmetAccent, float helmetMix,
            Color goggles, bool scarf, Color scarfColor, string jacketTexture) =>
            LoadOrCreate($"{OutfitDir}/Outfit_{name}.asset", () =>
            {
                var o = ScriptableObject.CreateInstance<OutfitDef>();
                o.Id = id;
                o.DisplayName = name;
                o.SortOrder = order;
                o.RewardTier = tier;
                o.JacketAccent = jacketAccent;
                o.JacketMix = jacketMix;
                o.Pants = pants;
                o.HelmetAccent = helmetAccent;
                o.HelmetMix = helmetMix;
                o.Goggles = goggles;
                o.Scarf = scarf;
                o.ScarfColor = scarfColor;
                o.JacketTexture = jacketTexture;
                return o;
            });

        // -------------------------------------------------------------------- course pieces
        // -------------------------------------------------------------------- shape (D7.9-D7.11)
        /// <summary>Turns a track's segments into its shape asset (rewritten every build; the builder is its source).</summary>
        static CourseShape ShapeFor(TrackSpec spec)
        {
            if (!AssetDatabase.IsValidFolder(ShapeDir)) AssetDatabase.CreateFolder("Assets/Settings", "Shapes");
            var shape = LoadOrCreate($"{ShapeDir}/{spec.Scene}.asset", () => ScriptableObject.CreateInstance<CourseShape>());
            var nodes = new List<CourseShape.Node>();
            var zones = new List<CourseShape.Zone>();
            float z = 0f, yaw = 0f, pitch = spec.StartPitch, hw = spec.StartHalfWidth;
            nodes.Add(new CourseShape.Node { Z = 0f, Yaw = yaw, Pitch = pitch, HalfWidth = hw });
            foreach (var seg in spec.Segs)
            {
                float z1 = z + seg.Len;
                if (seg.Feature)
                {
                    nodes.Add(new CourseShape.Node { Z = z1, Yaw = yaw, Pitch = pitch, HalfWidth = hw });
                    zones.Add(new CourseShape.Zone { Z0 = z + 5f, Z1 = z1 - 5f });
                }
                else
                {
                    if (Mathf.Abs(seg.Bank) > 0f)
                        nodes.Add(new CourseShape.Node
                        {
                            Z = z + seg.Len * 0.5f, Yaw = yaw + seg.Turn * 0.5f, Pitch = (pitch + seg.Pitch) * 0.5f,
                            Bank = seg.Bank, HalfWidth = (hw + seg.HalfWidth) * 0.5f,
                        });
                    yaw += seg.Turn;
                    pitch = seg.Pitch;
                    hw = seg.HalfWidth;
                    nodes.Add(new CourseShape.Node { Z = z1, Yaw = yaw, Pitch = pitch, HalfWidth = hw });
                }
                z = z1;
            }
            shape.Nodes = nodes.ToArray();
            shape.FeatureZones = zones.ToArray();
            var routes = RouteSpecs(spec);
            shape.Shortcuts = new CourseShape.Shortcut[routes.Length];
            for (int i = 0; i < routes.Length; i++)
            {
                var s = routes[i];
                shape.Shortcuts[i] = new CourseShape.Shortcut
                {
                    Name = s.Name, Z0 = s.Z0, Z1 = s.Z1, Merge = s.Merge, X = s.X, HalfWidth = s.HalfWidth,
                    AiSkill = s.Skill, Surface = SurfaceType.Ice, Kind = string.IsNullOrEmpty(s.Kind) ? "Tunnel" : s.Kind,
                };
            }
            shape.From = -60f;
            shape.To = spec.SlabEnd + 300f;
            shape.Step = 2f;
            EditorUtility.SetDirty(shape);
            return shape;
        }

        /// <summary>Kickers (with landing), rails (with run-out) and ice must sit where the rules allow (Phase 7 interpretations).</summary>
        static void ValidateFeatures(TrackSpec spec, CourseShape shape)
        {
            var errors = new List<string>();
            foreach (var k in spec.Kickers)
            {
                float lip = k.z + KickerSize(k.size).length, landing = k.size == 'L' ? 50f : 40f;
                if (!shape.InFeatureZone(k.z - 10f, lip + landing)) errors.Add($"{k.name} ({k.z:0}-{lip + landing:0}) outside a feature zone");
            }
            foreach (var r in spec.Rails)
                if (!shape.InFeatureZone(r.z - r.length / 2f, r.z + r.length / 2f + 15f)) errors.Add($"{r.name} outside a feature zone");
            foreach (var p in spec.Surfaces)
                if (p.type == SurfaceType.Ice)
                    for (float z = p.z0; z <= p.z1; z += 2f)
                        if (Mathf.Abs(shape.ValuesAt(z).Bank) > 0.5f) { errors.Add($"{p.name}: ice on a berm"); break; }
            foreach (var s in RouteSpecs(spec))
            {
                if (s.Z1 <= s.Z0 || s.Merge <= 0f || s.HalfWidth < 3f) errors.Add($"{s.Name}: invalid shortcut range");
                for (float z = s.Z0; z <= s.Z1; z += 2f)
                    if (Mathf.Abs(s.X) + s.HalfWidth > shape.ValuesAt(z).HalfWidth - 1f)
                    { errors.Add($"{s.Name}: lane outside the run at z={z:0}"); break; }
                foreach (var k in spec.Kickers)
                    if (k.z > s.Z0 - s.Merge && k.z < s.Z1 + s.Merge) errors.Add($"{s.Name}: overlaps {k.name}");
            }
            if (errors.Count > 0) throw new System.Exception($"[Snowbound] {spec.Scene}: " + string.Join("; ", errors));
        }

        /// <summary>Puts an object at a course-local point, oriented with the course frame there (plus an optional local tilt).</summary>
        static void Place(GameObject go, CourseInfo course, Vector3 local, Quaternion? tilt = null)
        {
            go.transform.SetPositionAndRotation(course.ToWorld(local), course.RotationAt(local.z) * (tilt ?? Quaternion.identity));
        }

        /// <summary>Stands an object upright (world up) on the centreline at distance z, facing downhill.</summary>
        static void PlaceUpright(GameObject go, CourseInfo course, float z)
        {
            Vector3 down = course.DownhillAt(z);
            go.transform.SetPositionAndRotation(course.ToWorld(new Vector3(0f, 0f, z)), Quaternion.LookRotation(new Vector3(down.x, 0f, down.z), Vector3.up));
        }

        // -------------------------------------------------------------------- course pieces
        static float Kicker(string name, Transform parent, CourseInfo course, Mesh wedge, Vector3 start, float width, float length, float angleDeg)
        {
            float h = length * Mathf.Tan(angleDeg * Mathf.Deg2Rad);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Place(go, course, start);
            go.transform.localScale = new Vector3(width, h, length);
            go.isStatic = true;
            go.AddComponent<MeshFilter>().sharedMesh = _kickerShell; // same shape as the collider wedge, with edge stripes
            go.AddComponent<MeshRenderer>().sharedMaterial = Mats["Kicker"];
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = wedge;
            mc.convex = true;
            // Lip stripe (the kicker sits in a feature zone, so the frame at its start holds over its length).
            var lip = Box($"{name}_Lip", parent, Vector3.zero, new Vector3(width, 0.04f, 0.6f), "KickerLip", collider: false);
            Vector3 lipPos = go.transform.TransformPoint(new Vector3(0f, 1f, 1f - 0.3f / length)) + go.transform.up * 0.01f;
            lip.transform.SetPositionAndRotation(lipPos, go.transform.rotation * Quaternion.Euler(-angleDeg, 0, 0));
            return start.z + length;
        }

        static void RailObj(string name, Transform parent, CourseInfo course, Vector3 centre, float length)
        {
            var go = Box(name, parent, Vector3.zero, new Vector3(0.22f, 0.22f, length), "Rail", collider: false);
            Place(go, course, centre);
            go.GetComponent<MeshFilter>().sharedMesh = _railTube; // round pipe, same 0.22 m section and length
            go.AddComponent<Rail>().TopOffset = 0.11f;
            int posts = Mathf.CeilToInt(length / 10f) + 1;
            for (int i = 0; i < posts; i++)
            {
                float z = centre.z - length / 2f + i * (length / (posts - 1));
                var post = Prim(PrimitiveType.Cylinder, $"{name}_Post{i}", parent, Vector3.zero, new Vector3(0.12f, centre.y / 2f, 0.12f), "Post");
                post.isStatic = true;
                Place(post, course, new Vector3(centre.x, centre.y / 2f, z));
                Place(Box($"{name}_Foot{i}", parent, Vector3.zero, new Vector3(0.6f, 0.08f, 0.6f), "Post", collider: false), course, new Vector3(centre.x, 0.04f, z));
            }
        }

        static void Gate(Transform parent, CourseInfo course, Vector3 pos, string mat)
        {
            var a = Prim(PrimitiveType.Cylinder, "GatePoleA", parent, Vector3.zero, new Vector3(0.1f, 1.3f, 0.1f), mat);
            var b = Prim(PrimitiveType.Cylinder, "GatePoleB", parent, Vector3.zero, new Vector3(0.1f, 1.3f, 0.1f), mat);
            a.isStatic = b.isStatic = true;
            Place(a, course, pos + new Vector3(-2.5f, 1.3f, 0));
            Place(b, course, pos + new Vector3(2.5f, 1.3f, 0));
            Place(Box("GateFlag", parent, Vector3.zero, new Vector3(5f, 0.9f, 0.05f), mat, collider: false), course, pos + new Vector3(0, 2.05f, 0));
        }

        static void Tree(Transform parent, Vector3 worldPos, float scale)
        {
            var root = new GameObject("Tree").transform;
            root.SetParent(parent, false);
            root.position = worldPos;
            root.rotation = Quaternion.identity; // upright in world space
            root.localScale = Vector3.one * scale;
            root.gameObject.isStatic = true;
            root.gameObject.AddComponent<MeshFilter>().sharedMesh = _pine;
            root.gameObject.AddComponent<MeshRenderer>().sharedMaterial = Mats["PineStylized"];
            // The trunk keeps its collider (same size as the greybox one); the pine mesh is what shows.
            var trunk = Prim(PrimitiveType.Cylinder, "Trunk", root, new Vector3(0, 1f, 0), new Vector3(0.5f, 1f, 0.5f), "Trunk", keepCollider: true);
            Object.DestroyImmediate(trunk.GetComponent<MeshRenderer>());
            trunk.isStatic = true;
        }

        static GameObject Box(string name, Transform parent, Vector3 localPos, Vector3 scale, string mat, Quaternion? rot = null, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale;
            go.isStatic = true;
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = Mats[mat];
            else Object.DestroyImmediate(go.GetComponent<MeshRenderer>());
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, string mat, Quaternion? rot = null, bool keepCollider = false)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = Mats[mat];
            if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        // -------------------------------------------------------------------- art (Phase 7)
        /// <summary>Theme asset by name; a fresh project gets sensible defaults for each mountain.</summary>
        static MountainTheme ThemeAsset(string name) =>
            LoadOrCreate($"{ThemeDir}/{name}.asset", () => CreateTheme(name));

        static MountainTheme CreateTheme(string name)
        {
            var t = ScriptableObject.CreateInstance<MountainTheme>();
            t.name = name;
            if (name == "GlacierCavern")
            {
                t.Style = MountainStyle.Glacier;
                t.SunEuler = new Vector3(24f, 35f, 0f);
                t.SunColor = new Color(0.82f, 0.9f, 1f);
                t.SunIntensity = 1.15f;
                t.SkyTop = new Color(0.03f, 0.12f, 0.26f);
                t.SkyHorizon = new Color(0.45f, 0.72f, 0.88f);
                t.SkyBelow = new Color(0.3f, 0.5f, 0.68f);
                t.CloudAmount = 0.12f;
                t.CloudColor = new Color(0.85f, 0.93f, 1f);
                t.FogColor = new Color(0.5f, 0.72f, 0.86f);
                t.FogDensity = 0.0035f;
                t.AmbientSky = new Color(0.3f, 0.45f, 0.65f);
                t.AmbientEquator = new Color(0.28f, 0.42f, 0.58f);
                t.AmbientGround = new Color(0.16f, 0.25f, 0.38f);
                t.Snow = new Color(0.84f, 0.93f, 1f);
                t.SnowShade = new Color(0.32f, 0.52f, 0.8f);
                t.Ice = new Color(0.45f, 0.8f, 1f);
                t.Rock = new Color(0.16f, 0.2f, 0.28f);
                t.PineNeedles = new Color(0.05f, 0.2f, 0.18f);
                t.PineSnow = new Color(0.82f, 0.92f, 1f);
                t.Trunk = new Color(0.22f, 0.2f, 0.22f);
                t.ForestTrees = 320;
                t.RidgeHeight = 340f;
                t.DistantPeaks = 14;
                t.PeakHeightMin = 450f;
                t.PeakHeightMax = 900f;
            }
            else if (name == "NeonTimberline")
            {
                // MOUNTAINS.md §3: deep indigo night, a low silver moon, neon magenta/cyan and warm cabin amber.
                t.Style = MountainStyle.Neon;
                t.SunEuler = new Vector3(18f, 210f, 0f);
                t.SunColor = new Color(0.72f, 0.8f, 1f);
                t.SunIntensity = 0.5f;
                t.SkyTop = new Color(0.01f, 0.015f, 0.07f);
                t.SkyHorizon = new Color(0.15f, 0.06f, 0.26f);
                t.SkyBelow = new Color(0.015f, 0.025f, 0.07f);
                t.CloudAmount = 0.16f;
                t.CloudColor = new Color(0.35f, 0.4f, 0.62f);
                t.FogColor = new Color(0.055f, 0.08f, 0.16f);
                t.FogDensity = 0.0032f;
                t.AmbientSky = new Color(0.2f, 0.25f, 0.42f);
                t.AmbientEquator = new Color(0.14f, 0.16f, 0.3f);
                t.AmbientGround = new Color(0.04f, 0.05f, 0.11f);
                t.Snow = new Color(0.72f, 0.81f, 0.96f);
                t.SnowShade = new Color(0.24f, 0.3f, 0.58f);
                t.Ice = new Color(0.25f, 0.91f, 1f);
                t.Rock = new Color(0.07f, 0.09f, 0.12f);
                t.PineNeedles = new Color(0.025f, 0.11f, 0.085f);
                t.PineSnow = new Color(0.58f, 0.7f, 0.9f);
                t.Trunk = new Color(0.09f, 0.075f, 0.06f);
                t.Neon = new Color(1f, 0.25f, 0.64f);
                t.NeonAlt = new Color(0.25f, 0.91f, 1f);
                t.Warm = new Color(1f, 0.7f, 0.37f);
                t.ForestTrees = 1900;
                t.RidgeHeight = 210f;
                t.DistantPeaks = 12;
                t.PeakHeightMin = 320f;
                t.PeakHeightMax = 640f;
            }
            else if (name == "MeltdownCaldera")
            {
                // MOUNTAINS.md §4: burnt-orange sunset, purple shadows, black basalt and lava glow.
                t.Style = MountainStyle.Caldera;
                t.SunEuler = new Vector3(12f, 250f, 0f);
                t.SunColor = new Color(1f, 0.58f, 0.28f);
                t.SunIntensity = 0.95f;
                t.SkyTop = new Color(0.16f, 0.05f, 0.13f);
                t.SkyHorizon = new Color(0.88f, 0.3f, 0.08f);
                t.SkyBelow = new Color(0.16f, 0.04f, 0.04f);
                t.CloudAmount = 0.28f;
                t.CloudColor = new Color(0.55f, 0.28f, 0.22f);
                t.FogColor = new Color(0.3f, 0.13f, 0.1f);
                t.FogDensity = 0.0038f;
                t.AmbientSky = new Color(0.36f, 0.2f, 0.22f);
                t.AmbientEquator = new Color(0.36f, 0.19f, 0.15f);
                t.AmbientGround = new Color(0.12f, 0.07f, 0.06f);
                t.Snow = new Color(0.88f, 0.84f, 0.8f);
                t.SnowShade = new Color(0.35f, 0.28f, 0.34f);
                t.Ice = new Color(0.55f, 0.75f, 0.85f);
                t.Rock = new Color(0.1f, 0.09f, 0.1f);
                t.PineNeedles = new Color(0.05f, 0.1f, 0.08f);
                t.PineSnow = new Color(0.7f, 0.65f, 0.62f);
                t.Trunk = new Color(0.15f, 0.1f, 0.08f);
                t.Lava = new Color(1f, 0.42f, 0.12f);
                t.LavaHot = new Color(1f, 0.82f, 0.35f);
                t.Ash = new Color(0.29f, 0.27f, 0.28f);
                t.Steam = new Color(1f, 0.95f, 0.9f);
                t.ForestTrees = 420;
                t.RidgeHeight = 270f;
                t.DistantPeaks = 10;
                t.PeakHeightMin = 330f;
                t.PeakHeightMax = 720f;
            }
            return t;
        }

        /// <summary>Switches the shared material dictionary to one mountain before its tracks are built.</summary>
        static void UseTheme(MountainTheme t)
        {
            _summit = t;
            ThemeMaterials(t);
            PropMaterials(t);
            _pine = PineMesh(t);
        }

        /// <summary>Stylized materials and the sky for one mountain theme (D7.1, D7.4).</summary>
        static void ThemeMaterials(MountainTheme t)
        {
            string id = t.name;
            StyMat("Snow", $"Snow_{id}", t.Snow * 0.9f, t.SnowShade, m => { m.SetFloat("_GrainStrength", 0.1f); m.SetFloat("_GrainScale", 0.05f); m.SetFloat("_Sparkle", 0.8f); });
            StyMat("Powder", $"Powder_{id}", Color.white, t.SnowShade, m => { m.SetFloat("_GrainStrength", 0.14f); m.SetFloat("_GrainScale", 0.35f); m.SetFloat("_Sparkle", 1.2f); m.SetFloat("_SparkleDensity", 9f); });
            StyMat("Ice", $"Ice_{id}", Color.Lerp(t.Ice, Color.white, 0.2f), t.SnowShade, m => { m.SetFloat("_RimStrength", 0.28f); m.SetFloat("_Sparkle", 0.5f); });
            StyMat("Slush", $"Slush_{id}", Color.Lerp(t.Ash, t.Snow, 0.55f), Color.Lerp(t.SnowShade, t.Ash, 0.6f),
                m => { m.SetFloat("_GrainStrength", 0.22f); m.SetFloat("_GrainScale", 0.8f); m.SetFloat("_Sparkle", 0.1f); m.SetFloat("_RimStrength", 0f); });
            StyMat("Terrain", $"Terrain_{id}", Color.white, t.SnowShade, m => { m.SetFloat("_VertexColorWeight", 1f); m.SetFloat("_Sparkle", 0.5f); });
            StyMat("PineStylized", $"PineStylized_{id}", Color.white, t.SnowShade, m => { m.SetFloat("_VertexColorWeight", 1f); m.SetFloat("_RampSoftness", 0.35f); });
            StyMat("Peaks", $"Peaks_{id}", Color.white, t.SnowShade, m => { m.SetFloat("_VertexColorWeight", 1f); m.SetFloat("_FogScale", 0.3f); m.SetFloat("_RimStrength", 0f); });

            _sky = LoadOrCreate($"{MatDir}/Sky_{t.name}.mat", () => new Material(Shader.Find("Snowbound/Sky")));
            _sky.shader = Shader.Find("Snowbound/Sky");
            _sky.SetColor("_TopColor", t.SkyTop);
            _sky.SetColor("_HorizonColor", t.SkyHorizon);
            _sky.SetColor("_BottomColor", t.SkyBelow);
            _sky.SetColor("_SunColor", t.SunColor);
            _sky.SetColor("_CloudColor", t.CloudColor);
            _sky.SetFloat("_CloudAmount", t.CloudAmount);
            EditorUtility.SetDirty(_sky);
        }

        /// <summary>Course props (D7.1): stylized, with a little glow on what the player aims for.</summary>
        static void PropMaterials(MountainTheme t)
        {
            static void Glow(Material m, float k) => m.SetColor("_Emission", m.GetColor("_BaseColor") * k);
            Color shade = Color.Lerp(t.SnowShade, t.Rock, 0.5f);
            string id = t.name;
            StyMat("Kicker", $"Kicker_{id}", Color.white, shade, m => { m.SetFloat("_VertexColorWeight", 1f); m.SetFloat("_GrainStrength", 0.06f); m.SetFloat("_GrainScale", 0.4f); });
            StyMat("KickerLip", $"KickerLip_{id}", new Color(1f, 0.25f, 0.08f), shade, m => Glow(m, 0.35f));
            bool neon = t.Style == MountainStyle.Neon;
            StyMat("Rail", $"Rail_{id}", neon ? t.NeonAlt : new Color(1f, 0.82f, 0.12f), shade,
                m => { m.SetFloat("_RimStrength", neon ? 0.9f : 0.45f); m.SetFloat("_RimPower", 2.5f); Glow(m, neon ? 0.8f : 0.1f); });
            StyMat("Post", $"Post_{id}", new Color(0.22f, 0.24f, 0.3f), shade, m => { });
            StyMat("Gate", $"Gate_{id}", new Color(0.1f, 0.6f, 1f), shade, m => Glow(m, 0.15f));
            StyMat("GateAlt", $"GateAlt_{id}", new Color(1f, 0.15f, 0.35f), shade, m => Glow(m, 0.15f));
            StyMat("Finish", $"Finish_{id}", new Color(1f, 0.3f, 0.1f), shade, m => Glow(m, 0.15f));
            StyMat("Ring2", $"Ring2_{id}", new Color(0.3f, 0.8f, 1f), shade, m => Glow(m, 0.6f));
            StyMat("Ring3", $"Ring3_{id}", new Color(1f, 0.85f, 0.15f), shade, m => Glow(m, 0.6f));
            StyMat("Ring5", $"Ring5_{id}", new Color(1f, 0.35f, 0.05f), shade, m => Glow(m, 0.7f));
            StyMat("Snowflake", $"Snowflake_{id}", new Color(1f, 0.82f, 0.25f), shade, m => { Glow(m, 0.5f); m.SetFloat("_RimStrength", 0.5f); });
            StyMat("CheckerLine", $"CheckerLine_{id}", Color.white, shade, m => m.SetVector("_CheckerCount", new Vector4(90f, 2f, 0f, 0f)));
            StyMat("CheckerBanner", $"CheckerBanner_{id}", Color.white, shade, m => m.SetVector("_CheckerCount", new Vector4(24f, 2f, 0f, 0f)));
            // D7.5 shortcut: dark rock tunnel, bright ice lane, glowing entry arch.
            StyMat("Rock", $"Rock_{id}", new Color(0.22f, 0.23f, 0.28f), shade, m => { m.SetFloat("_GrainStrength", 0.18f); m.SetFloat("_GrainScale", 0.6f); m.SetFloat("_RimStrength", 0.05f); });
            StyMat("ShortcutIce", $"ShortcutIce_{id}", t.Ice, shade, m => { m.SetFloat("_RimStrength", 0.3f); m.SetFloat("_Sparkle", 0.35f); Glow(m, 0.05f); });
            StyMat("ShortcutGlow", $"ShortcutGlow_{id}", t.Style == MountainStyle.Caldera ? t.LavaHot : new Color(1f, 0.45f, 0.1f), shade, m => Glow(m, 0.6f));
            // D7.18 glacier cave shell and seracs: per-face vertex colours, no texture.
            StyMat("Cave", $"Cave_{id}", Color.white, shade, m =>
            {
                m.SetFloat("_VertexColorWeight", 1f);
                m.SetFloat("_RampSoftness", 0.45f);
                m.SetFloat("_Sparkle", t.Style == MountainStyle.Caldera ? 0.1f : 0.65f);
                m.SetFloat("_RimStrength", 0.12f);
            });
            // D7.3 signature props: neon string lights/signs for Neon Timberline, lava/basalt/steam for Caldera.
            StyMat("NeonMagenta", $"NeonMagenta_{id}", t.Neon, shade, m => { m.SetFloat("_RimStrength", 0.9f); Glow(m, 2.6f); });
            StyMat("NeonCyan", $"NeonCyan_{id}", t.NeonAlt, shade, m => { m.SetFloat("_RimStrength", 0.9f); Glow(m, 2.6f); });
            StyMat("WarmGlow", $"WarmGlow_{id}", t.Warm, shade, m => { m.SetFloat("_RimStrength", 0.2f); Glow(m, 2.2f); });
            StyMat("Lava", $"Lava_{id}", t.Lava, shade, m => { m.SetFloat("_RimStrength", 0f); Glow(m, 2.4f); });
            StyMat("LavaHot", $"LavaHot_{id}", t.LavaHot, shade, m => { m.SetFloat("_RimStrength", 0f); Glow(m, 3.4f); });
            StyMat("Basalt", $"Basalt_{id}", Color.Lerp(t.Rock, Color.black, 0.25f), shade,
                m => { m.SetFloat("_GrainStrength", 0.16f); m.SetFloat("_GrainScale", 0.9f); m.SetFloat("_RimStrength", 0.04f); });
            StyMat("Ash", $"Ash_{id}", t.Ash, shade, m => { m.SetFloat("_GrainStrength", 0.22f); m.SetFloat("_GrainScale", 0.5f); m.SetFloat("_Sparkle", 0.05f); });
            StyMat("Steam", $"Steam_{id}", t.Steam, shade, m => { m.SetFloat("_AmbientStrength", 0.95f); m.SetFloat("_RimStrength", 0.15f); Glow(m, 0.15f); });
        }

        /// <summary>Saves a generated mesh as an asset (reusing the asset if it exists, so scene references hold).</summary>
        static Mesh SaveMesh(Mesh built, string name)
        {
            const string dir = MeshDir + "/Props";
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(MeshDir, "Props");
            string path = $"{dir}/{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = new Mesh { name = name };
                AssetDatabase.CreateAsset(mesh, path);
            }
            mesh.Clear();
            mesh.indexFormat = built.indexFormat;
            mesh.SetVertices(built.vertices);
            mesh.SetColors(built.colors);
            mesh.SetNormals(built.normals);
            mesh.SetTriangles(built.triangles, 0);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        static GameObject MeshObj(string name, Transform parent, Vector3 localPos, Mesh mesh, string mat, Quaternion? rot = null, Vector3? scale = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale ?? Vector3.one;
            go.isStatic = true;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = Mats[mat];
            return go;
        }

        static Material StyMat(string name, Color color, Color shade, System.Action<Material> setup) =>
            StyMat(name, name, color, shade, setup);

        /// <summary>One stylized material; <paramref name="file"/> lets each mountain own its theme-dependent assets.</summary>
        static Material StyMat(string key, string file, Color color, Color shade, System.Action<Material> setup)
        {
            var shader = Shader.Find(StylizedShader);
            var m = LoadOrCreate($"{MatDir}/{file}.mat", () => new Material(shader));
            m.shader = shader;
            m.SetColor("_BaseColor", color);
            m.SetColor("_ShadeColor", shade);
            m.enableInstancing = true;
            m.SetFloat("_AmbientStrength", 0.6f);
            setup(m);
            EditorUtility.SetDirty(m);
            Mats[key] = m;
            return m;
        }

        /// <summary>The edge-tree pine (same generator as the scenery forest), saved as a mesh asset.</summary>
        static Mesh PineMesh(MountainTheme theme)
        {
            var md = new MountainScenery.MeshData();
            MountainScenery.AddPine(md, Matrix4x4.identity, theme, new System.Random(1));
            var built = md.ToMesh("Pine");
            var mesh = SaveMesh(built, $"Pine_{theme.name}");
            Object.DestroyImmediate(built);
            return mesh;
        }

        // -------------------------------------------------------------------- assets
        static Material Mat(string name, Color color, float smoothness, float metallic = 0f)
        {
            var m = LoadOrCreate($"{MatDir}/{name}.mat", () => new Material(Shader.Find("Universal Render Pipeline/Lit")));
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            EditorUtility.SetDirty(m);
            Mats[name] = m;
            return m;
        }

        static T LoadOrCreate<T>(string path, System.Func<T> create) where T : Object
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a != null) return a;
            a = create();
            AssetDatabase.CreateAsset(a, path);
            return a;
        }

        /// <summary>Unit kicker wedge: x ∈ [-0.5, 0.5], ramp rises from (z=0, y=0) to (z=1, y=1), vertical back face.</summary>
        static Mesh WedgeMesh()
        {
            string path = $"{MeshDir}/KickerWedge.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = new Mesh { name = "KickerWedge" };
                AssetDatabase.CreateAsset(mesh, path);
            }
            Vector3 a = new Vector3(-0.5f, 0, 0), b = new Vector3(0.5f, 0, 0);   // front bottom
            Vector3 c = new Vector3(-0.5f, 0, 1), d = new Vector3(0.5f, 0, 1);   // back bottom
            Vector3 e = new Vector3(-0.5f, 1, 1), f = new Vector3(0.5f, 1, 1);   // back top (lip)
            var verts = new List<Vector3>();
            var tris = new List<int>();
            void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3)
            {
                int i = verts.Count;
                verts.AddRange(new[] { p0, p1, p2, p3 });
                tris.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
            void Tri(Vector3 p0, Vector3 p1, Vector3 p2)
            {
                int i = verts.Count;
                verts.AddRange(new[] { p0, p1, p2 });
                tris.AddRange(new[] { i, i + 1, i + 2 });
            }
            Quad(a, e, f, b);   // ramp surface
            Quad(d, f, e, c);   // back (drop) face
            Quad(a, b, d, c);   // bottom
            Tri(a, c, e);       // left side
            Tri(b, f, d);       // right side
            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }
    }
}
