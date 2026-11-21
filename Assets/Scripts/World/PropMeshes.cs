using System.Collections.Generic;
using UnityEngine;

namespace Snowbound
{
    /// <summary>
    /// Procedural low-poly course props (D7.1): inflatable arches (checkpoints, start, finish), multiplier rings, golden
    /// snowflakes, rail tubes and kicker shells. Flat-shaded like the scenery; colour comes from the material (props are
    /// white in the vertex colours) except where a prop carries its own accent stripes. Visual only: colliders keep their
    /// greybox shapes. Runtime meshes are cached per shape; the builder saves the static ones as assets.
    /// </summary>
    public static class PropMeshes
    {
        static readonly Dictionary<string, Mesh> Cache = new Dictionary<string, Mesh>();

        public static readonly Color White = Color.white;
        public static readonly Color Accent = new Color(1f, 0.42f, 0.08f);

        static Mesh Get(string key, System.Func<MountainScenery.MeshData> build)
        {
            if (Cache.TryGetValue(key, out var m) && m != null) return m;
            m = build().ToMesh(key);
            Cache[key] = m;
            return m;
        }

        /// <summary>Inflatable arch in the local XY plane (x across, y up), feet at ±halfWidth, top at height.</summary>
        public static Mesh Arch(float halfWidth, float height, float tube) =>
            Get($"arch{halfWidth}_{height}_{tube}", () =>
            {
                var md = new MountainScenery.MeshData();
                const int segs = 22;
                var path = new Vector3[segs + 1];
                for (int i = 0; i <= segs; i++)
                {
                    float a = Mathf.PI * i / segs;
                    path[i] = new Vector3(Mathf.Cos(a) * halfWidth, Mathf.Sin(a) * height - tube * 0.5f, 0f);
                }
                Tube(md, path, tube, 8, White, Vector3.forward, caps: false);
                // Weighted feet so it reads as standing, not sunk.
                foreach (float x in new[] { -halfWidth, halfWidth })
                    Box(md, new Vector3(x, tube * 0.35f, 0f), new Vector3(tube * 2.6f, tube * 0.7f, tube * 2.6f), Quaternion.identity, White * 0.8f);
                return md;
            });

        /// <summary>Multiplier ring: a torus around local Z (fly along Z through it).</summary>
        public static Mesh Ring(float radius) =>
            Get($"ring{radius}", () =>
            {
                var md = new MountainScenery.MeshData();
                const int segs = 28;
                var path = new Vector3[segs + 1];
                for (int i = 0; i <= segs; i++)
                {
                    float a = Mathf.PI * 2f * i / segs;
                    path[i] = new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f);
                }
                Tube(md, path, 0.3f, 6, White, Vector3.forward, caps: false);
                return md;
            });

        /// <summary>Six-armed snowflake in the local XY plane, about 2.4 m across, with side branches.</summary>
        public static Mesh Snowflake() =>
            Get("snowflake", () =>
            {
                var md = new MountainScenery.MeshData();
                Box(md, Vector3.zero, new Vector3(0.6f, 0.6f, 0.35f), Quaternion.Euler(0f, 0f, 45f), White);
                for (int k = 0; k < 6; k++)
                {
                    var rot = Quaternion.Euler(0f, 0f, k * 60f);
                    Box(md, rot * new Vector3(0f, 0.65f, 0f), new Vector3(0.18f, 1.3f, 0.22f), rot, White);
                    foreach (float s in new[] { -1f, 1f })
                    {
                        var b = rot * Quaternion.Euler(0f, 0f, s * 45f);
                        Box(md, rot * new Vector3(s * 0.17f, 0.9f, 0f), new Vector3(0.12f, 0.45f, 0.18f), b, White);
                    }
                }
                return md;
            });

        /// <summary>Unit rail tube: radius 0.5 along local Z from -0.5 to 0.5 (scale it like the greybox rail box).</summary>
        public static Mesh RailTube() =>
            Get("railtube", () =>
            {
                var md = new MountainScenery.MeshData();
                Tube(md, new[] { new Vector3(0f, 0f, -0.5f), new Vector3(0f, 0f, 0.5f) }, 0.5f, 10, White, Vector3.up, caps: true);
                return md;
            });

        /// <summary>
        /// Kicker shell matching the unit wedge (ramp from z=0,y=0 to z=1,y=1, vertical back): packed snow with accent
        /// stripes down both ramp edges so the take-off reads against the snow.
        /// </summary>
        public static Mesh KickerShell() =>
            Get("kickershell", () =>
            {
                var md = new MountainScenery.MeshData();
                Color snow = new Color(0.96f, 0.97f, 1f), side = new Color(0.86f, 0.9f, 0.98f);
                float[] xs = { -0.5f, -0.44f, 0.44f, 0.5f };
                for (int i = 0; i < 3; i++)
                {
                    Color c = i == 1 ? snow : Accent;
                    Vector3 a = new Vector3(xs[i], 0, 0), b = new Vector3(xs[i + 1], 0, 0), e = new Vector3(xs[i], 1, 1), f = new Vector3(xs[i + 1], 1, 1);
                    QuadFacing(md, a, e, f, b, new Vector3(0, 1, -1), c);
                }
                Vector3 lb = new Vector3(-0.5f, 0, 1), rb = new Vector3(0.5f, 0, 1), lt = new Vector3(-0.5f, 1, 1), rt = new Vector3(0.5f, 1, 1);
                QuadFacing(md, lb, lt, rt, rb, Vector3.forward, side);                                            // back drop face
                TriFacing(md, new Vector3(-0.5f, 0, 0), lb, lt, Vector3.left, side);                                // left side
                TriFacing(md, new Vector3(0.5f, 0, 0), rb, rt, Vector3.right, side);                                // right side
                return md;
            });

        // ------------------------------------------------------------------ geometry helpers
        /// <summary>Tube along a polyline. <paramref name="reference"/> must not be parallel to any segment.</summary>
        public static void Tube(MountainScenery.MeshData md, Vector3[] path, float radius, int sides, Color col, Vector3 reference, bool caps)
        {
            var rings = new Vector3[path.Length, sides];
            for (int i = 0; i < path.Length; i++)
            {
                Vector3 t = (path[Mathf.Min(i + 1, path.Length - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                Vector3 side = Vector3.Cross(t, reference).normalized, up = Vector3.Cross(side, t);
                for (int k = 0; k < sides; k++)
                {
                    float a = Mathf.PI * 2f * k / sides;
                    rings[i, k] = path[i] + (side * Mathf.Cos(a) + up * Mathf.Sin(a)) * radius;
                }
            }
            for (int i = 0; i + 1 < path.Length; i++)
            for (int k = 0; k < sides; k++)
            {
                int k1 = (k + 1) % sides;
                Vector3 mid = (path[i] + path[i + 1]) * 0.5f;
                Vector3 a = rings[i, k], b = rings[i, k1], c = rings[i + 1, k1], d = rings[i + 1, k];
                QuadFacing(md, a, b, c, d, (a + c) * 0.5f - mid, col);
            }
            if (!caps) return;
            for (int end = 0; end < 2; end++)
            {
                int i = end == 0 ? 0 : path.Length - 1;
                Vector3 outward = end == 0 ? path[0] - path[1] : path[i] - path[i - 1];
                for (int k = 0; k < sides; k++) TriFacing(md, path[i], rings[i, k], rings[i, (k + 1) % sides], outward, col);
            }
        }

        public static void Box(MountainScenery.MeshData md, Vector3 centre, Vector3 size, Quaternion rot, Color col)
        {
            Vector3 h = size * 0.5f;
            Vector3 P(float x, float y, float z) => centre + rot * new Vector3(x * h.x, y * h.y, z * h.z);
            foreach (var (n, u, v) in new[]
                     {
                         (Vector3.right, Vector3.up, Vector3.forward), (Vector3.left, Vector3.up, Vector3.forward),
                         (Vector3.up, Vector3.right, Vector3.forward), (Vector3.down, Vector3.right, Vector3.forward),
                         (Vector3.forward, Vector3.right, Vector3.up), (Vector3.back, Vector3.right, Vector3.up),
                     })
            {
                Vector3 a = n - u - v, b = n + u - v, c = n + u + v, d = n - u + v;
                QuadFacing(md, P(a.x, a.y, a.z), P(b.x, b.y, b.z), P(c.x, c.y, c.z), P(d.x, d.y, d.z), rot * n, col);
            }
        }

        /// <summary>Triangle wound so its face points along <paramref name="facing"/>.</summary>
        public static void TriFacing(MountainScenery.MeshData md, Vector3 a, Vector3 b, Vector3 c, Vector3 facing, Color col)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), facing) < 0f) (b, c) = (c, b);
            md.Tri(a, b, c, col);
        }

        public static void QuadFacing(MountainScenery.MeshData md, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing, Color col)
        {
            TriFacing(md, a, b, c, facing, col);
            TriFacing(md, a, c, d, facing, col);
        }
    }
}
