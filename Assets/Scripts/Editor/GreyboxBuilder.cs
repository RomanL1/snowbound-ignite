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
    /// Deterministically generates the greybox tracks (Tier 1, D5.1), materials, rider prefab, roster data and the
    /// FrontEnd scene.
    /// Course frame: a parent tilted by <see cref="SlopeDeg"/>; local +Z downhill, slab top at local y = 0.
    /// </summary>
    public static class GreyboxBuilder
    {
        const string MatDir = "Assets/Materials";
        const string MeshDir = "Assets/Meshes";
        const string PrefabPath = "Assets/Prefabs/Rider.prefab";
        const string TuningPath = "Assets/Settings/RiderTuning.asset";
        const string LayoutPath = "Assets/Settings/GreyboxCourse.asset";
        const string GameDataPath = "Assets/Resources/GameData.asset";
        const string RosterDir = "Assets/Settings/Roster";
        const string ThemeDir = "Assets/Settings/Themes";
        const string StylizedShader = "Snowbound/Stylized";
        public const string FrontEndPath = "Assets/Scenes/FrontEnd.unity";

        const float SlopeDeg = 14f;
        const float CourseLength = 1520f;  // finish line
        const float SlabLength = 1630f;
        const float HalfWidth = 45f;

        static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();
        static MountainTheme _summit;
        static Material _sky;
        static Mesh _pine, _kickerShell, _railTube;

        /// <summary>One generated track scene (D5.1). Kickers: size S / M / L, x and start z in the course frame.</summary>
        class TrackSpec
        {
            public string Scene, LayoutPath;
            public int TreeSeed = 7;
            public (string name, float x, float z, char size)[] Kickers;
            public (string name, float x, float y, float z, float length)[] Rails;
            public (string name, float z0, float z1, SurfaceType type, string mat)[] Surfaces;
            /// <summary>Hand-made first-time layout; null = generated from the kickers and rails.</summary>
            public System.Func<CourseLayout> Layout;
            public string ScenePath => $"Assets/Scenes/{Scene}.unity";
        }

        static readonly TrackSpec[] Tracks =
        {
            // t1-1 Summit Run: the original greybox course (D1.6, D1.9), unchanged.
            new TrackSpec
            {
                Scene = "Greybox_Mountain", LayoutPath = LayoutPath, TreeSeed = 7, Layout = CreateGreyboxLayout,
                Kickers = new[]
                {
                    ("Kicker_S1", 0f, 220f, 'S'), ("Kicker_S2", 6f, 370f, 'S'), ("Kicker_M1", -4f, 520f, 'M'),
                    ("Kicker_M2", 4f, 680f, 'M'), ("Kicker_M3", -3f, 830f, 'M'), ("Kicker_L", 2f, 980f, 'L'),
                    ("Kicker_M4", -5f, 1130f, 'M'), ("Kicker_L2", 3f, 1280f, 'L'), ("Kicker_L3", 0f, 1430f, 'L'),
                },
                Rails = new[] { ("Rail_A", -18f, 1.0f, 295f, 50f), ("Rail_B", 16f, 1.2f, 755f, 70f) },
                Surfaces = new[] { ("Powder_Open", 545f, 665f, SurfaceType.Powder, "Powder"), ("Ice_KickerL", 900f, 978f, SurfaceType.Ice, "Ice") },
            },
            // t1-2 Ridge Run (Race): kickers swing side to side, ice before the first L, powder mid-course.
            new TrackSpec
            {
                Scene = "Greybox_Ridge", LayoutPath = "Assets/Settings/RidgeCourse.asset", TreeSeed = 11,
                Kickers = new[]
                {
                    ("Kicker_S1", 0f, 200f, 'S'), ("Kicker_M1", -6f, 340f, 'M'), ("Kicker_M2", 6f, 490f, 'M'),
                    ("Kicker_L1", 0f, 640f, 'L'), ("Kicker_M3", -7f, 800f, 'M'), ("Kicker_M4", 7f, 950f, 'M'),
                    ("Kicker_L2", -3f, 1100f, 'L'), ("Kicker_M5", 5f, 1250f, 'M'), ("Kicker_L3", 0f, 1400f, 'L'),
                },
                Rails = new[] { ("Rail_A", 16f, 1.0f, 420f, 60f), ("Rail_B", -17f, 1.2f, 1030f, 70f) },
                Surfaces = new[] { ("Ice_KickerL1", 560f, 638f, SurfaceType.Ice, "Ice"), ("Powder_Mid", 860f, 940f, SurfaceType.Powder, "Powder") },
            },
            // t1-3 Big Air Park (Showoff): four L kickers and four rails, ice into the second L.
            new TrackSpec
            {
                Scene = "Greybox_Park", LayoutPath = "Assets/Settings/ParkCourse.asset", TreeSeed = 23,
                Kickers = new[]
                {
                    ("Kicker_S1", 0f, 200f, 'S'), ("Kicker_M1", -4f, 330f, 'M'), ("Kicker_L1", 3f, 470f, 'L'),
                    ("Kicker_M2", -6f, 620f, 'M'), ("Kicker_L2", 0f, 760f, 'L'), ("Kicker_M3", 6f, 910f, 'M'),
                    ("Kicker_L3", -2f, 1060f, 'L'), ("Kicker_M4", 4f, 1210f, 'M'), ("Kicker_L4", 0f, 1360f, 'L'),
                },
                Rails = new[]
                {
                    ("Rail_A", -17f, 1.0f, 280f, 50f), ("Rail_B", 17f, 1.2f, 560f, 60f),
                    ("Rail_C", -16f, 1.2f, 1000f, 70f), ("Rail_D", 16f, 1.0f, 1300f, 50f),
                },
                Surfaces = new[] { ("Ice_KickerL2", 700f, 758f, SurfaceType.Ice, "Ice"), ("Powder_Park", 840f, 900f, SurfaceType.Powder, "Powder") },
            },
        };

        static (float width, float length, float angle) KickerSize(char size) => size switch
        {
            'S' => (14f, 6f, 20f),
            'M' => (16f, 9f, 25f),
            _ => (20f, 12f, 30f),
        };

        [MenuItem("Snowbound/Build Greybox Scene")]
        public static void Build()
        {
            foreach (var d in new[] { MatDir, MeshDir, "Assets/Prefabs", "Assets/Scenes", "Assets/Resources", RosterDir, ThemeDir })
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
            var board = Mat("Board", new Color(0.1f, 0.85f, 0.95f), 0.7f);
            board.EnableKeyword("_EMISSION");
            board.SetColor("_EmissionColor", Color.black);
            board.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            // Phase 7 art (D7.1): stylized snow, scenery and sky from the mountain theme.
            _summit = LoadOrCreate($"{ThemeDir}/SummitPeaks.asset", () => ScriptableObject.CreateInstance<MountainTheme>());
            ThemeMaterials(_summit);
            PropMaterials();
            _pine = PineMesh(_summit);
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
            LoadOrCreate(GameDataPath, CreateGameData);
            AssetDatabase.SaveAssets();

            var scenes = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(FrontEndPath, true) };
            foreach (var spec in Tracks)
            {
                BuildTrack(spec, riderPrefab, wedge);
                scenes.Add(new EditorBuildSettingsScene(spec.ScenePath, true));
            }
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
            Lightmapping.realtimeGI = false;

            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Settings/SampleSceneProfile.asset");
            if (profile != null)
            {
                var vol = new GameObject("Global Volume").AddComponent<Volume>();
                vol.isGlobal = true;
                vol.sharedProfile = profile;
            }

            // Course frame.
            var course = new GameObject("Course");
            course.transform.rotation = Quaternion.Euler(SlopeDeg, 0f, 0f);
            var info = course.AddComponent<CourseInfo>();
            info.Length = CourseLength;
            info.HalfWidth = HalfWidth;
            Transform ct = course.transform;

            // Start deck + slab + walls.
            Box("Slab", ct, new Vector3(0, -1f, SlabLength / 2f - 30f), new Vector3(HalfWidth * 2f, 2f, SlabLength), "Snow");
            // Walls stay as invisible colliders; the scenery banks are what the player sees (D7.1).
            Box("WallL", ct, new Vector3(-HalfWidth - 1f, 1.5f, SlabLength / 2f - 30f), new Vector3(2f, 5f, SlabLength), null);
            Box("WallR", ct, new Vector3(HalfWidth + 1f, 1.5f, SlabLength / 2f - 30f), new Vector3(2f, 5f, SlabLength), null);
            Box("BackWall", ct, new Vector3(0, 2.5f, -31f), new Vector3(HalfWidth * 2f + 4f, 7f, 2f), null);
            Box("EndWall", ct, new Vector3(0, 3f, SlabLength - 29f), new Vector3(HalfWidth * 2f + 4f, 8f, 2f), null);
            var scenery = course.AddComponent<MountainScenery>();
            scenery.Theme = theme;
            scenery.Seed = spec.TreeSeed;
            scenery.SlabStart = -30f;
            scenery.SlabEnd = SlabLength - 30f;
            scenery.HalfWidth = HalfWidth;
            scenery.CourseLength = CourseLength;
            scenery.TerrainMaterial = Mats["Terrain"];
            scenery.PineMaterial = Mats["PineStylized"];
            scenery.PeakMaterial = Mats["Peaks"];
            Box("StartLine", ct, new Vector3(0, 0.01f, 14f), new Vector3(HalfWidth * 2f, 0.02f, 0.6f), "Gate", collider: false);
            MeshObj("StartArch", ct, new Vector3(0, 0, 14f), SaveMesh(PropMeshes.Arch(HalfWidth - 1f, 11f, 0.9f), "StartArch"), "Gate", Upright(course));

            // Surfaces (GDD §1.2). Overlays sit 5 mm proud of the slab so the ground probe hits them first; the step is
            // far below the board radius, so it never registers as a wall hit.
            foreach (var s in spec.Surfaces) SurfacePatch(s.name, ct, s.z0, s.z1, s.type, s.mat);

            // Carving section 1: slalom gates.
            for (int i = 0; i < 6; i++)
            {
                float z = 45f + i * 28f;
                float x = (i % 2 == 0 ? -1f : 1f) * 12f;
                Gate(ct, new Vector3(x, 0, z), i % 2 == 0 ? "Gate" : "GateAlt");
            }

            // Kickers.
            var lips = new List<float>();
            foreach (var k in spec.Kickers)
            {
                var (w, l, a) = KickerSize(k.size);
                lips.Add(Kicker(k.name, ct, wedge, new Vector3(k.x, 0, k.z), w, l, a));
            }
            info.KickerLipsZ = lips.ToArray();

            // Mode content (D4.2-D4.4): data lives in the layout asset; CourseContent spawns it per mode at runtime.
            var content = course.AddComponent<CourseContent>();
            content.Layout = LoadOrCreate(spec.LayoutPath, spec.Layout ?? (() => GeneratedLayout(spec)));
            content.GateMaterial = Mats["Gate"];
            content.GateAltMaterial = Mats["GateAlt"];
            content.Ring2Material = Mats["Ring2"];
            content.Ring3Material = Mats["Ring3"];
            content.Ring5Material = Mats["Ring5"];
            content.SnowflakeMaterial = Mats["Snowflake"];

            // Rails.
            foreach (var r in spec.Rails) RailObj(r.name, ct, new Vector3(r.x, r.y, r.z), r.length);

            // Trees line the edges.
            var rnd = new System.Random(spec.TreeSeed);
            for (int i = 0; i < 110; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                float x = side * (30f + (float)rnd.NextDouble() * 12f);
                float z = 20f + (float)rnd.NextDouble() * (CourseLength - 20f);
                Tree(ct, new Vector3(x, 0, z), 0.8f + (float)rnd.NextDouble() * 0.8f);
            }

            // Finish.
            var finish = Box("FinishTrigger", ct, new Vector3(0, 5f, CourseLength), new Vector3(HalfWidth * 2f, 10f, 4f), null);
            finish.GetComponent<Collider>().isTrigger = true;
            finish.AddComponent<FinishLine>();
            // Inflatable finish arch with a checkered banner hanging under its crown (D7.1).
            var arch = MeshObj("FinishArch", ct, new Vector3(0, 0, CourseLength), SaveMesh(PropMeshes.Arch(HalfWidth - 1f, 17f, 1.5f), "FinishArch"), "Finish", Upright(course));
            Box("FinishBanner", arch.transform, new Vector3(0, 13f, 0f), new Vector3(36f, 3f, 0.3f), "CheckerBanner", collider: false);
            Box("FinishLine", ct, new Vector3(0, 0.01f, CourseLength), new Vector3(HalfWidth * 2f, 0.02f, 1f), "CheckerLine", collider: false);

            // Rider bodies. Who rides them comes from the roster at runtime (Session.CastRiders); the ids, colours and AI
            // values here are only the fallback without Resources/GameData.asset. Lanes stay with the body slot.
            var player = SpawnRider(riderPrefab, ct, new Vector3(0, 0.5f, 10f), "Player", "You", "RiderPlayer", true);
            var rivals = new List<RivalSystem>
            {
                SpawnRider(riderPrefab, ct, new Vector3(-5f, 0.5f, 8f), "Kaito", "Kaito", "RiderKaito", false, -12f, 0.5f),
                SpawnRider(riderPrefab, ct, new Vector3(5f, 0.5f, 8f), "Mira", "Mira", "RiderMira", false, 10f, 0.75f),
                SpawnRider(riderPrefab, ct, new Vector3(-10f, 0.5f, 6f), "Jax", "Jax", "RiderJax", false, -2f, 0.6f, 0.6f),
                SpawnRider(riderPrefab, ct, new Vector3(10f, 0.5f, 6f), "Sora", "Sora", "RiderSora", false, 20f, 0.7f, 0.2f),
                SpawnRider(riderPrefab, ct, new Vector3(0f, 0.5f, 4f), "Rook", "Rook", "RiderRook", false, 4f, 0.55f, 0.8f),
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
            cam.transform.position = player.transform.position - ct.forward * 7.5f + Vector3.up * 2.8f;
            cam.transform.LookAt(player.transform.position + ct.forward * 6f);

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
        /// First-time layout for a generated track (same rules as the hand-made greybox one): a 40 m gate between each
        /// pair of kickers, kept 15 m clear of rails; rings at the apex of a good pop (M lip+33 m / 13 m up, L lip+38 m /
        /// 17.5 m up, rails 16 m past the end / 6.5 m up; D4.3); snowflakes over S kickers, rails and the edges.
        /// </summary>
        static CourseLayout GeneratedLayout(TrackSpec spec)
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
                flakes.Add(new CourseLayout.Snowflake { Z = 450f + i * 300f, X = (i % 2 == 0 ? 1f : -1f) * 29f, Height = 1.5f });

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
            Prim(PrimitiveType.Cube, "NoseKick", boardMesh.transform, new Vector3(0, 0.6f, 0.52f), new Vector3(1f, 1f, 0.06f), "Board", Quaternion.Euler(-25f, 0, 0));
            Prim(PrimitiveType.Cube, "TailKick", boardMesh.transform, new Vector3(0, 0.6f, -0.52f), new Vector3(1f, 1f, 0.06f), "Board", Quaternion.Euler(25f, 0, 0));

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

        static RivalSystem SpawnRider(GameObject prefab, Transform course, Vector3 local, string id, string display, string matName,
            bool isPlayer, float lane = 0f, float skill = 0.6f, float aggression = 0.3f)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = isPlayer ? "Player" : $"Rival_{id}";
            go.transform.position = course.TransformPoint(local);
            go.transform.rotation = Quaternion.LookRotation(course.forward, course.up);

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

        /// <summary>
        /// First-time content for the greybox course. After that the asset is the source of truth (tune it in the
        /// Inspector); delete it to regenerate. Gates sit between kickers and clear of rails; rings sit at the apex of a good
        /// pop off each M/L kicker and past each rail; snowflakes float over kickers, rails and the course edges.
        /// </summary>
        static CourseLayout CreateGreyboxLayout()
        {
            var l = ScriptableObject.CreateInstance<CourseLayout>();
            l.Gates = new[]
            {
                G(345f, 0f), G(455f, 10f), G(610f, -10f), G(805f, 5f), G(920f, 0f), G(1065f, -8f), G(1215f, 8f), G(1365f, 0f),
            };
            // Rings sit at the apex of a good pop (bot data: M ~12 m at lip+33, L ~18 m at lip+38-41; rails need a
            // charged ollie). Higher multiplier = smaller ring: x2 r3.5, x3 r2.5, x5 r1.75 (D4.3).
            l.Rings = new[]
            {
                R(336f, -18f, 6.5f, 3.5f, 2), R(562f, -4f, 13.5f, 3.5f, 2), R(722f, 4f, 13.5f, 3.5f, 2), R(806f, 16f, 6f, 2.5f, 3),
                R(872f, -3f, 12.5f, 2.5f, 3), R(1030f, 2f, 17.5f, 1.75f, 5), R(1172f, -5f, 12.5f, 2.5f, 3),
                R(1330f, 3f, 17f, 2.5f, 3), R(1480f, 0f, 17.5f, 1.75f, 5),
            };
            l.Snowflakes = new[]
            {
                F(233f, 0f, 4f), F(295f, -18f, 2.6f), F(383f, 6f, 4f), F(470f, 28f, 1.5f), F(600f, -28f, 1.5f),
                F(755f, 16f, 2.8f), F(1050f, 30f, 1.5f), F(1200f, -30f, 1.5f),
            };
            return l;

            static CourseLayout.Gate G(float z, float x) => new CourseLayout.Gate { Z = z, X = x, Width = 40f };
            static CourseLayout.Ring R(float z, float x, float h, float r, int m) =>
                new CourseLayout.Ring { Z = z, X = x, Height = h, Radius = r, Multiplier = m };
            static CourseLayout.Snowflake F(float z, float x, float h) => new CourseLayout.Snowflake { Z = z, X = x, Height = h };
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
            // Tier 1 runs the three greybox tracks; tiers 2-4 reuse them as placeholders until Phase 7 (D5.1).
            string[] scenes = { Tracks[0].Scene, Tracks[1].Scene, Tracks[2].Scene };
            g.Tiers = new[]
            {
                Tier("Summit Peaks", 1, scenes, false, "Summit Run", "Ridge Run", "Big Air Park"),
                Tier("Glacier Cavern", 2, scenes, true, "Ice Shelf", "Crevasse Dash", "Frozen Falls Park"),
                Tier("Neon Timberline", 3, scenes, true, "Pine Circuit", "Lumber Line", "Neon Park"),
                Tier("Meltdown Caldera", 4, scenes, true, "Lava Chute", "Ash Run", "Caldera Park"),
            };
            return g;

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

        // -------------------------------------------------------------------- course pieces
        static float Kicker(string name, Transform course, Mesh wedge, Vector3 start, float width, float length, float angleDeg)
        {
            float h = length * Mathf.Tan(angleDeg * Mathf.Deg2Rad);
            var go = new GameObject(name);
            go.transform.SetParent(course, false);
            go.transform.localPosition = start;
            go.transform.localScale = new Vector3(width, h, length);
            go.AddComponent<MeshFilter>().sharedMesh = _kickerShell; // same shape as the collider wedge, with edge stripes
            go.AddComponent<MeshRenderer>().sharedMaterial = Mats["Kicker"];
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = wedge;
            mc.convex = true;
            // Lip stripe.
            Box($"{name}_Lip", course, start + new Vector3(0, h + 0.01f, length - 0.3f), new Vector3(width, 0.04f, 0.6f), "KickerLip",
                rot: null, collider: false).transform.localRotation = Quaternion.Euler(-angleDeg, 0, 0);
            return start.z + length;
        }

        static void SurfacePatch(string name, Transform course, float z0, float z1, SurfaceType type, string mat)
        {
            const float top = 0.005f, thick = 0.5f;
            var go = Box(name, course, new Vector3(0, top - thick / 2f, (z0 + z1) / 2f), new Vector3(HalfWidth * 2f, thick, z1 - z0), mat);
            go.AddComponent<Surface>().Type = type;
        }

        static void RailObj(string name, Transform course, Vector3 centre, float length)
        {
            var go = Box(name, course, centre, new Vector3(0.22f, 0.22f, length), "Rail", collider: false);
            go.GetComponent<MeshFilter>().sharedMesh = _railTube; // round pipe, same 0.22 m section and length
            go.AddComponent<Rail>().TopOffset = 0.11f;
            int posts = Mathf.CeilToInt(length / 10f) + 1;
            for (int i = 0; i < posts; i++)
            {
                float z = centre.z - length / 2f + i * (length / (posts - 1));
                Prim(PrimitiveType.Cylinder, $"{name}_Post{i}", course, new Vector3(centre.x, centre.y / 2f, z), new Vector3(0.12f, centre.y / 2f, 0.12f), "Post").isStatic = true;
                Box($"{name}_Foot{i}", course, new Vector3(centre.x, 0.04f, z), new Vector3(0.6f, 0.08f, 0.6f), "Post", collider: false);
            }
        }

        static void Gate(Transform course, Vector3 pos, string mat)
        {
            Prim(PrimitiveType.Cylinder, "GatePoleA", course, pos + new Vector3(-2.5f, 1.3f, 0), new Vector3(0.1f, 1.3f, 0.1f), mat).isStatic = true;
            Prim(PrimitiveType.Cylinder, "GatePoleB", course, pos + new Vector3(2.5f, 1.3f, 0), new Vector3(0.1f, 1.3f, 0.1f), mat).isStatic = true;
            Box("GateFlag", course, pos + new Vector3(0, 2.05f, 0), new Vector3(5f, 0.9f, 0.05f), mat, collider: false);
        }

        static void Tree(Transform course, Vector3 pos, float scale)
        {
            var root = new GameObject("Tree").transform;
            root.SetParent(course, false);
            root.localPosition = pos;
            root.localRotation = Quaternion.Inverse(course.rotation); // stand upright in world space
            root.localScale = Vector3.one * scale;
            root.gameObject.isStatic = true;
            root.gameObject.AddComponent<MeshFilter>().sharedMesh = _pine;
            root.gameObject.AddComponent<MeshRenderer>().sharedMaterial = Mats["PineStylized"];
            // The trunk keeps its collider (same size as the greybox one); the pine mesh is what shows.
            var trunk = Prim(PrimitiveType.Cylinder, "Trunk", root, new Vector3(0, 1f, 0), new Vector3(0.5f, 1f, 0.5f), "Trunk", keepCollider: true);
            Object.DestroyImmediate(trunk.GetComponent<MeshRenderer>());
            trunk.isStatic = true;
        }

        /// <summary>Local rotation that stands a child of the tilted course upright in world space.</summary>
        static Quaternion Upright(GameObject course) => Quaternion.Inverse(course.transform.rotation);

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
        /// <summary>Stylized materials and the sky for one mountain theme (D7.1, D7.4).</summary>
        static void ThemeMaterials(MountainTheme t)
        {
            StyMat("Snow", t.Snow * 0.9f, t.SnowShade, m => { m.SetFloat("_GrainStrength", 0.1f); m.SetFloat("_GrainScale", 0.05f); m.SetFloat("_Sparkle", 0.8f); });
            StyMat("Powder", Color.white, t.SnowShade, m => { m.SetFloat("_GrainStrength", 0.14f); m.SetFloat("_GrainScale", 0.35f); m.SetFloat("_Sparkle", 1.2f); m.SetFloat("_SparkleDensity", 9f); });
            StyMat("Terrain", Color.white, t.SnowShade, m => { m.SetFloat("_VertexColorWeight", 1f); m.SetFloat("_Sparkle", 0.5f); });
            StyMat("PineStylized", Color.white, t.SnowShade, m => { m.SetFloat("_VertexColorWeight", 1f); m.SetFloat("_RampSoftness", 0.35f); });
            StyMat("Peaks", Color.white, t.SnowShade, m => { m.SetFloat("_VertexColorWeight", 1f); m.SetFloat("_FogScale", 0.3f); m.SetFloat("_RimStrength", 0f); });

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
        static void PropMaterials()
        {
            static void Glow(Material m, float k) => m.SetColor("_Emission", m.GetColor("_BaseColor") * k);
            Color shade = new Color(0.5f, 0.6f, 0.9f);
            StyMat("Kicker", Color.white, shade, m => { m.SetFloat("_VertexColorWeight", 1f); m.SetFloat("_GrainStrength", 0.06f); m.SetFloat("_GrainScale", 0.4f); });
            StyMat("KickerLip", new Color(1f, 0.25f, 0.08f), shade, m => Glow(m, 0.35f));
            StyMat("Rail", new Color(1f, 0.82f, 0.12f), shade, m => { m.SetFloat("_RimStrength", 0.45f); m.SetFloat("_RimPower", 2.5f); Glow(m, 0.1f); });
            StyMat("Post", new Color(0.22f, 0.24f, 0.3f), shade, m => { });
            StyMat("Gate", new Color(0.1f, 0.6f, 1f), shade, m => Glow(m, 0.15f));
            StyMat("GateAlt", new Color(1f, 0.15f, 0.35f), shade, m => Glow(m, 0.15f));
            StyMat("Finish", new Color(1f, 0.3f, 0.1f), shade, m => Glow(m, 0.15f));
            StyMat("Ring2", new Color(0.3f, 0.8f, 1f), shade, m => Glow(m, 0.6f));
            StyMat("Ring3", new Color(1f, 0.85f, 0.15f), shade, m => Glow(m, 0.6f));
            StyMat("Ring5", new Color(1f, 0.35f, 0.05f), shade, m => Glow(m, 0.7f));
            StyMat("Snowflake", new Color(1f, 0.82f, 0.25f), shade, m => { Glow(m, 0.5f); m.SetFloat("_RimStrength", 0.5f); });
            StyMat("CheckerLine", Color.white, shade, m => m.SetVector("_CheckerCount", new Vector4(90f, 2f, 0f, 0f)));
            StyMat("CheckerBanner", Color.white, shade, m => m.SetVector("_CheckerCount", new Vector4(24f, 2f, 0f, 0f)));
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

        static Material StyMat(string name, Color color, Color shade, System.Action<Material> setup)
        {
            var shader = Shader.Find(StylizedShader);
            var m = LoadOrCreate($"{MatDir}/{name}.mat", () => new Material(shader));
            m.shader = shader;
            m.SetColor("_BaseColor", color);
            m.SetColor("_ShadeColor", shade);
            m.enableInstancing = true;
            m.SetFloat("_AmbientStrength", 0.6f);
            setup(m);
            EditorUtility.SetDirty(m);
            Mats[name] = m;
            return m;
        }

        /// <summary>The edge-tree pine (same generator as the scenery forest), saved as a mesh asset.</summary>
        static Mesh PineMesh(MountainTheme theme)
        {
            var md = new MountainScenery.MeshData();
            MountainScenery.AddPine(md, Matrix4x4.identity, theme, new System.Random(1));
            var built = md.ToMesh("Pine");
            var mesh = SaveMesh(built, "Pine");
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
