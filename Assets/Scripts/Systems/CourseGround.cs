using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Snowbound
{
    /// <summary>
    /// The rideable ground of a shaped course (D7.9–D7.11): the slab as a ribbon along the <see cref="CourseInfo"/>
    /// centreline, invisible walls along both edges and at both ends, powder/ice strips (GDD §1.2) and the D7.5
    /// shortcut ice lanes with their rock tunnels. Generated on load (and in the editor) from the shape, so scenes
    /// carry no large collider meshes. Kickers, rails and gates stay builder-placed objects.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(CourseInfo))]
    public class CourseGround : MonoBehaviour
    {
        [Serializable]
        public struct Patch
        {
            public float Z0, Z1;
            public SurfaceType Type;
            public Material Material;
        }

        /// <summary>A roofed ice section (D7.18): visual shell only, open enough to keep the course readable.</summary>
        [Serializable]
        public struct Cave
        {
            public float Z0, Z1;
            [Tooltip("Height of the vault above the course surface.")]
            public float Height;
        }

        public float SlabStart = -30f, SlabEnd = 1600f;
        public Material SnowMaterial;
        public Patch[] Patches = new Patch[0];

        [Header("Caves (D7.18)")]
        public Cave[] Caves = new Cave[0];
        [Tooltip("Vertex-coloured ice shell; no collider, so the chase camera stays inside the cave.")]
        public Material CaveMaterial;
        public Color CaveLightColor = new Color(0.45f, 0.8f, 1f);

        [Header("Shortcuts (D7.5)")]
        [Tooltip("Ice lane surface; falls back to Resources/Materials/ShortcutIce.")]
        public Material ShortcutMaterial;
        [Tooltip("Rock tunnel shell; falls back to Resources/Materials/TunnelRock.")]
        public Material TunnelMaterial;
        [Tooltip("Glowing entrance arch; falls back to Resources/Materials/ShortcutGlow.")]
        public Material ShortcutArchMaterial;

        const float Step = 2f;          // rows along the course
        const int Across = 8;           // columns across (banked surfaces stay flat across, but walls need edges)
        const float WallHeight = 6f;
        const float WallDepth = 10f;    // walls reach well below the slab, so nothing slips under an edge
        const float PatchLift = 0.005f; // proud of the slab, so the ground probe hits it first
        const float LaneLift = 0.02f;   // above surface patches so the shortcut ice owns the ground probe

        readonly List<UnityEngine.Object> _owned = new List<UnityEngine.Object>();
        bool _built;

        void Awake() => Build();
        void OnEnable() { if (!_built) Build(); }
        void OnDestroy() => Clear();

        public void Build()
        {
            Clear();
            var course = GetComponent<CourseInfo>();
            if (course == null) return;
            course.Rebuild();

            Spawn("Slab", Ribbon(course, SlabStart, SlabEnd, 0f), SnowMaterial, true, null);
            Walls(course);
            for (int i = 0; i < Patches.Length; i++)
            {
                var p = Patches[i];
                Spawn($"{p.Type}_{i}", Ribbon(course, p.Z0, p.Z1, PatchLift), p.Material, true, p.Type);
            }
            BuildShortcuts(course);
            BuildCaves(course);
            _built = true;
        }

        void Clear()
        {
            foreach (var o in _owned)
                if (o != null)
                {
                    if (Application.isPlaying) Destroy(o);
                    else DestroyImmediate(o);
                }
            _owned.Clear();
            _built = false;
        }

        // ------------------------------------------------------------------ meshes (world-space vertices, root at identity)
        Mesh Ribbon(CourseInfo course, float z0, float z1, float lift)
        {
            int rows = Mathf.Max(1, Mathf.CeilToInt((z1 - z0) / Step));
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            for (int r = 0; r <= rows; r++)
            {
                float z = Mathf.Lerp(z0, z1, (float)r / rows);
                float hw = course.HalfWidthAt(z);
                for (int c = 0; c <= Across; c++)
                {
                    float x = Mathf.Lerp(-hw, hw, (float)c / Across);
                    v.Add(Local(course.ToWorld(new Vector3(x, lift, z))));
                    uv.Add(new Vector2((float)c / Across, z / 100f));
                }
            }
            for (int r = 0; r < rows; r++)
            for (int c = 0; c < Across; c++)
            {
                int a = r * (Across + 1) + c, b = a + 1, d = a + Across + 1, e = d + 1;
                t.AddRange(new[] { a, d, e, a, e, b });
            }
            return MakeMesh("Ribbon", v, uv, t);
        }

        /// <summary>
        /// Invisible walls as thick boxes laid along the frames: both edges in short overlapping pieces, and a cap at each
        /// end that overlaps the slab's last metre, so there is no slot to drop through (thin mesh walls let riders slip
        /// past the end, playtest 2026-11-22). Boxes reach <see cref="WallDepth"/> below the surface.
        /// </summary>
        void Walls(CourseInfo course)
        {
            const float piece = 8f, thick = 2f;
            float height = WallHeight + WallDepth;
            var root = new GameObject("Walls") { hideFlags = HideFlags.DontSave };
            root.transform.SetParent(transform, false);
            _owned.Add(root);
            for (int side = -1; side <= 1; side += 2)
                for (float z = SlabStart; z < SlabEnd; z += piece)
                {
                    float zc = Mathf.Min(z + piece * 0.5f, SlabEnd);
                    float x = side * (course.HalfWidthAt(zc) + 0.5f + thick * 0.5f);
                    Box(root.transform, side < 0 ? "WallL" : "WallR", course, new Vector3(x, (WallHeight - WallDepth) * 0.5f, zc),
                        new Vector3(thick, height, piece + 1f));
                }
            float hwStart = course.HalfWidthAt(SlabStart) + 4f, hwEnd = course.HalfWidthAt(SlabEnd) + 4f;
            Box(root.transform, "BackWall", course, new Vector3(0f, (WallHeight - WallDepth) * 0.5f, SlabStart + 1f - thick * 0.5f - 0.5f),
                new Vector3(hwStart * 2f, height + 2f, thick + 1f));
            Box(root.transform, "EndWall", course, new Vector3(0f, (WallHeight - WallDepth) * 0.5f, SlabEnd - 1f + thick * 0.5f + 0.5f),
                new Vector3(hwEnd * 2f, height + 2f, thick + 1f));
        }

        static void Box(Transform parent, string name, CourseInfo course, Vector3 local, Vector3 size)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(course.ToWorld(local), course.RotationAt(local.z));
            go.layer = parent.gameObject.layer;
            go.AddComponent<BoxCollider>().size = size;
        }

        // ------------------------------------------------------------------ shortcuts (D7.5)
        void BuildShortcuts(CourseInfo course)
        {
            var shape = course.Shape;
            if (shape == null || shape.Shortcuts == null || shape.Shortcuts.Length == 0) return;

            var ice = ShortcutMaterial != null ? ShortcutMaterial : Resources.Load<Material>("Materials/ShortcutIce");
            var rock = TunnelMaterial != null ? TunnelMaterial : Resources.Load<Material>("Materials/TunnelRock");
            var glow = ShortcutArchMaterial != null ? ShortcutArchMaterial : Resources.Load<Material>("Materials/ShortcutGlow");
            foreach (var s in shape.Shortcuts) BuildShortcut(course, s, ice, rock, glow);
        }

        void BuildShortcut(CourseInfo course, CourseShape.Shortcut s, Material ice, Material rock, Material glow)
        {
            if (s.HalfWidth <= 0f || s.Z1 <= s.Z0) return;
            string kind = string.IsNullOrEmpty(s.Kind) ? "Tunnel" : s.Kind;
            // D9.9: a fence route is an open breakable line; a rail chain is an open line through existing rails.
            Spawn($"{s.Name}_Lane", LaneRibbon(course, s), kind == "Tunnel" ? ice : SnowMaterial, true, s.Surface);
            if (kind == "Fence")
            {
                BuildFence(course, s, glow);
                TunnelArches(course, s, glow, glow);
                return;
            }
            if (kind == "RailChain")
            {
                TunnelArches(course, s, glow, glow);
                return;
            }
            Spawn($"{s.Name}_Tunnel", TunnelShell(course, s), rock, false, null);
            TunnelWalls(course, s);
            TunnelArches(course, s, rock, glow);
        }

        /// <summary>Breakable fence across the entry of a D9.9 fence route.</summary>
        void BuildFence(CourseInfo course, CourseShape.Shortcut s, Material glow)
        {
            float z = s.Z0 + 1f;
            CourseShape.Lane(s, z, out float x, out float hw);
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = $"{s.Name}_Fence";
            go.hideFlags = HideFlags.DontSave;
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(course.ToWorld(new Vector3(x, 1.2f, z)), course.RotationAt(z));
            go.transform.localScale = new Vector3(hw * 2f, 2.4f, 0.28f);
            var mr = go.GetComponent<MeshRenderer>();
            if (glow != null) mr.sharedMaterial = glow;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            go.AddComponent<BreakableFence>();
            Debug.Log($"[Snowbound] fence built {s.Name} at local ({x:0.0},{z:0.0})");
            _owned.Add(go);
        }

        /// <summary>Narrow ice ribbon that leaves the main line, runs through the tunnel and merges back.</summary>
        Mesh LaneRibbon(CourseInfo course, CourseShape.Shortcut s)
        {
            float z0 = s.Z0 - Mathf.Max(1f, s.Merge), z1 = s.Z1 + Mathf.Max(1f, s.Merge);
            int rows = Mathf.Max(1, Mathf.CeilToInt((z1 - z0) / Step));
            const int Across = 4;
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            for (int r = 0; r <= rows; r++)
            {
                float z = Mathf.Lerp(z0, z1, (float)r / rows);
                CourseShape.Lane(s, z, out float x, out float hw);
                for (int c = 0; c <= Across; c++)
                {
                    float lx = x + Mathf.Lerp(-hw, hw, (float)c / Across);
                    v.Add(Local(course.ToWorld(new Vector3(lx, LaneLift, z))));
                    uv.Add(new Vector2((float)c / Across, z / 10f));
                }
            }
            for (int r = 0; r < rows; r++)
            for (int c = 0; c < Across; c++)
            {
                int a = r * (Across + 1) + c, b = a + 1, d = a + Across + 1, e = d + 1;
                t.AddRange(new[] { a, d, e, a, e, b });
            }
            return MakeMesh($"{s.Name}_Lane", v, uv, t);
        }

        /// <summary>Half-arch rock shell over the tunnel core, rendered from both sides.</summary>
        Mesh TunnelShell(CourseInfo course, CourseShape.Shortcut s)
        {
            const int segs = 12;
            int rows = Mathf.Max(2, Mathf.CeilToInt((s.Z1 - s.Z0) / 3f));
            float half = s.HalfWidth + 0.8f;
            float height = Mathf.Max(4.5f, s.HalfWidth * 1.2f + 1.5f);
            var md = new MountainScenery.MeshData();

            Vector3[] Row(float z)
            {
                var row = new Vector3[segs + 1];
                for (int k = 0; k <= segs; k++)
                {
                    float a = Mathf.PI * k / segs;
                    row[k] = Local(course.ToWorld(new Vector3(s.X + Mathf.Cos(a) * half, Mathf.Sin(a) * height, z)));
                }
                return row;
            }

            for (int r = 0; r < rows; r++)
            {
                float za = Mathf.Lerp(s.Z0, s.Z1, (float)r / rows);
                float zb = Mathf.Lerp(s.Z0, s.Z1, (float)(r + 1) / rows);
                var a = Row(za);
                var b = Row(zb);
                Vector3 axis = Local(course.ToWorld(new Vector3(s.X, height * 0.4f, (za + zb) * 0.5f)));
                for (int k = 0; k < segs; k++)
                {
                    Vector3 mid = (a[k] + a[k + 1] + b[k] + b[k + 1]) * 0.25f;
                    Vector3 inward = axis - mid;
                    PropMeshes.QuadFacing(md, a[k], a[k + 1], b[k + 1], b[k], inward, Color.white);
                    PropMeshes.QuadFacing(md, a[k], a[k + 1], b[k + 1], b[k], -inward, Color.white);
                }
            }
            return md.ToMesh($"{s.Name}_Tunnel");
        }

        /// <summary>
        /// Invisible collision walls just inside the rock shell, with open ends for entry and exit. The roof stays
        /// visual-only: the chase camera's terrain-avoidance raycast treats any roof collider as ground and lifts the
        /// camera above the tunnel.
        /// </summary>
        void TunnelWalls(CourseInfo course, CourseShape.Shortcut s)
        {
            const float piece = 8f, thick = 1.2f, height = 6.5f;
            var root = new GameObject($"{s.Name}_Walls") { hideFlags = HideFlags.DontSave };
            root.transform.SetParent(transform, false);
            _owned.Add(root);
            for (int side = -1; side <= 1; side += 2)
                for (float z = s.Z0; z < s.Z1; z += piece)
                {
                    float zc = Mathf.Min(z + piece * 0.5f, s.Z1);
                    float x = s.X + side * (s.HalfWidth + 0.5f + thick * 0.5f);
                    Box(root.transform, side < 0 ? "ShortcutWallL" : "ShortcutWallR", course, new Vector3(x, height * 0.5f, zc),
                        new Vector3(thick, height, piece + 1f));
                }
        }

        /// <summary>Rock arches frame the lane; the entry arch glows so the shortcut reads from a distance.</summary>
        void TunnelArches(CourseInfo course, CourseShape.Shortcut s, Material rock, Material glow)
        {
            float half = s.HalfWidth + 1.2f;
            float height = Mathf.Max(4.5f, s.HalfWidth * 1.2f + 1.5f);
            var mesh = PropMeshes.Arch(half, height, 0.65f);
            int count = Mathf.Max(1, Mathf.RoundToInt((s.Z1 - s.Z0) / 15f));
            for (int i = 0; i <= count; i++)
            {
                float z = Mathf.Lerp(s.Z0, s.Z1, (float)i / count);
                var go = new GameObject($"{s.Name}_Arch{i}") { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(transform, false);
                go.transform.SetPositionAndRotation(course.ToWorld(new Vector3(s.X, 0f, z)), course.RotationAt(z));
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = i == 0 ? glow : rock;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                _owned.Add(go);
            }
        }

        // ------------------------------------------------------------------ caves (D7.18)
        void BuildCaves(CourseInfo course)
        {
            if (Caves == null) return;
            for (int i = 0; i < Caves.Length; i++)
            {
                var c = Caves[i];
                if (c.Z1 <= c.Z0 || c.Height <= 1f) continue;
                Spawn($"Cave{i}_Shell", CaveShell(course, c), CaveMaterial, false, null);
                CaveLights(course, c, i);
            }
        }

        /// <summary>
        /// A vaulted ice shell over the run: two side walls curving into a roof, with skylight holes along the crown and
        /// icicles under the solid parts. Faces are drawn from both sides, so it reads from inside without backface
        /// culling tricks. No collider: the chase camera's terrain raycast must stay inside the cave.
        /// </summary>
        Mesh CaveShell(CourseInfo course, Cave c)
        {
            const int segs = 14;
            const float rowStep = 3f;
            int rows = Mathf.Max(2, Mathf.CeilToInt((c.Z1 - c.Z0) / rowStep));
            var md = new MountainScenery.MeshData();
            Color ice = Color.Lerp(Color.white, CaveLightColor, 0.22f);
            ice.a = 1f;

            Vector3[] Row(float z)
            {
                float half = course.HalfWidthAt(z) + 4f;
                var row = new Vector3[segs + 1];
                for (int k = 0; k <= segs; k++)
                {
                    float a = Mathf.PI * k / segs;
                    row[k] = Local(course.ToWorld(new Vector3(-Mathf.Cos(a) * half, Mathf.Sin(a) * c.Height, z)));
                }
                return row;
            }

            bool Open(int k, float z) =>
                Mathf.Abs(k - segs / 2) <= 1 && Mathf.Repeat(z - c.Z0, 55f) < 11f;

            for (int r = 0; r < rows; r++)
            {
                float za = Mathf.Lerp(c.Z0, c.Z1, (float)r / rows);
                float zb = Mathf.Lerp(c.Z0, c.Z1, (float)(r + 1) / rows);
                var a = Row(za);
                var b = Row(zb);
                Vector3 centre = Local(course.ToWorld(new Vector3(0f, c.Height * 0.45f, (za + zb) * 0.5f)));
                for (int k = 0; k < segs; k++)
                {
                    if (Open(k, za) || Open(k, zb)) continue;
                    Vector3 mid = (a[k] + a[k + 1] + b[k] + b[k + 1]) * 0.25f;
                    Vector3 inward = centre - mid;
                    float grain = 0.82f + Mathf.PerlinNoise(za * 0.08f, k * 0.41f) * 0.25f;
                    Color col = ice * grain;
                    col.a = 1f;
                    Color back = col * 0.92f;
                    back.a = 1f;
                    PropMeshes.QuadFacing(md, a[k], a[k + 1], b[k + 1], b[k], inward, col);
                    PropMeshes.QuadFacing(md, a[k], a[k + 1], b[k + 1], b[k], -inward, back);
                }
            }

            // Icicles under the solid roof, longest near the walls where meltwater refreezes.
            for (int r = 2; r < rows - 1; r += 3)
            {
                float z = Mathf.Lerp(c.Z0, c.Z1, (float)r / rows);
                var row = Row(z);
                foreach (int k in new[] { 3, segs - 3 })
                {
                    if (Open(k, z)) continue;
                    float n = Mathf.PerlinNoise(z * 0.13f, k * 1.7f);
                    float length = 1.1f + n * 2.9f;
                    Icicle(md, row[k] + Vector3.down * 0.15f, 0.09f + n * 0.11f, length, ice * 1.05f);
                }
            }
            return md.ToMesh("CaveShell");
        }

        static void Icicle(MountainScenery.MeshData md, Vector3 top, float radius, float length, Color col)
        {
            Vector3 tip = top + Vector3.down * length;
            var ring = new Vector3[4];
            for (int i = 0; i < 4; i++)
            {
                float a = Mathf.PI * 0.5f * i;
                ring[i] = top + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
            }
            for (int i = 0; i < 4; i++)
            {
                Vector3 a = ring[i], b = ring[(i + 1) % 4];
                Vector3 outward = (a + b) * 0.5f - top + Vector3.down * 0.1f;
                PropMeshes.TriFacing(md, a, b, tip, outward, col);
            }
        }

        void CaveLights(CourseInfo course, Cave c, int index)
        {
            for (float z = c.Z0 + 10f; z < c.Z1 - 5f; z += 32f)
            {
                var go = new GameObject($"Cave{index}_Light") { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(transform, false);
                go.transform.SetPositionAndRotation(
                    course.ToWorld(new Vector3(0f, c.Height * 0.55f, z)), Quaternion.identity);
                var light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = CaveLightColor;
                light.intensity = 1.3f;
                light.range = Mathf.Max(24f, c.Height * 1.6f);
                light.shadows = LightShadows.None;
                light.renderMode = LightRenderMode.ForcePixel;
                _owned.Add(go);
            }
        }

        Vector3 Local(Vector3 world) => transform.InverseTransformPoint(world);

        static Mesh MakeMesh(string name, List<Vector3> v, List<Vector2> uv, List<int> t)
        {
            var m = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            if (v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(v);
            if (uv != null) m.SetUVs(0, uv);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        void Spawn(string name, Mesh mesh, Material mat, bool collider, SurfaceType? surface)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(transform, false);
            go.layer = gameObject.layer;
            if (mat != null)
            {
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }
            if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            if (surface.HasValue) go.AddComponent<Surface>().Type = surface.Value;
            _owned.Add(mesh);
            _owned.Add(go);
        }
    }
}
