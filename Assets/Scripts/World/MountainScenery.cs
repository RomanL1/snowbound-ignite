using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Snowbound
{
    /// <summary>
    /// Procedural scenery around a track (D7.1): faceted snow banks and ridges on both sides of the run, a pine forest on
    /// the banks and a ring of distant peaks. Visual only, no colliders: <see cref="CourseGround"/>, kickers and edge
    /// trees stay the gameplay geometry. Built from <see cref="Seed"/> and <see cref="Theme"/> when the scene loads, so
    /// the repo carries no mesh assets; skipped when there is no GPU (headless checks).
    /// Follows the course centreline (D7.9): a near band of bank strips hugs the run (narrower on the inside of tight
    /// bends so it never folds), and a far world-space height grid, sharing the same height function, carries the
    /// ridges. Heights are measured from the run's edge by (distance past the edge d, distance along the course z).
    /// A few procedural bleacher stands sit on snow terraces cut into the banks (D7.19), with generated 2D crowd cards.
    /// </summary>
    public class MountainScenery : MonoBehaviour
    {
        public MountainTheme Theme;
        public int Seed = 7;
        [Tooltip("Course-frame extent of the slab the banks wrap around.")]
        public float SlabStart = -30f, SlabEnd = 1600f, CourseLength = 1520f;
        [Range(0, 8), Tooltip("Bleacher crowds generated along the run (0 = none).")]
        public int CrowdStands = 4;
        public Material TerrainMaterial, PineMaterial, PeakMaterial;
        [Tooltip("Vertex-coloured ice for glacier seracs (uses the same shader as the cave shell).")]
        public Material IceMaterial;

        const float ChunkLength = 300f;   // forest and band chunks along the course, for culling
        const float NearReach = 60f;      // near band width past the edge on straights
        const float FarCell = 25f;        // far grid spacing
        const float FarMargin = 800f;     // far grid reaches this far past the course's bounding box
        static readonly float[] BandD = { -1.5f, 0.5f, 2f, 5f, 9f, 14f, 20f, 28f, 38f, 49f, 60f };

        // Crowd jacket/hat palette; the vertex-coloured scenery material supplies the shading.
        static readonly Color[] Jackets =
        {
            new Color(0.85f, 0.18f, 0.16f), new Color(0.16f, 0.42f, 0.9f), new Color(0.1f, 0.7f, 0.65f),
            new Color(0.95f, 0.75f, 0.15f), new Color(0.55f, 0.25f, 0.75f), new Color(1f, 0.45f, 0.1f),
            new Color(0.3f, 0.7f, 0.25f), new Color(0.95f, 0.4f, 0.6f), new Color(0.88f, 0.9f, 0.94f),
            new Color(0.2f, 0.24f, 0.32f),
        };
        static readonly Color[] Pants =
        {
            new Color(0.12f, 0.14f, 0.2f), new Color(0.25f, 0.27f, 0.32f), new Color(0.35f, 0.3f, 0.26f),
            new Color(0.08f, 0.1f, 0.14f),
        };
        static readonly Color[] Skins =
        {
            new Color(0.96f, 0.8f, 0.66f), new Color(0.85f, 0.65f, 0.48f), new Color(0.62f, 0.43f, 0.3f),
            new Color(0.42f, 0.28f, 0.2f),
        };
        static readonly Color[] Hats =
        {
            new Color(0.85f, 0.18f, 0.16f), new Color(0.16f, 0.42f, 0.9f), new Color(0.95f, 0.75f, 0.15f),
            new Color(0.88f, 0.9f, 0.94f), new Color(0.12f, 0.14f, 0.2f),
        };

        class CrowdStand
        {
            public float Z, Side, Width, Depth, FrontD;
            public Vector3 Origin;
            public Quaternion Rotation;
        }

        class Terrace
        {
            public float Z, Side, HalfZ, D0, D1, Height;
        }

        readonly List<Object> _owned = new List<Object>();
        readonly List<CrowdStand> _stands = new List<CrowdStand>();
        readonly List<Terrace> _terraces = new List<Terrace>();
        CourseInfo _course;

        void Awake()
        {
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null) Build();
        }

        void OnDestroy() => Clear();

        /// <summary>(Re)generates everything. Also called by the editor preview, where nothing gets saved.</summary>
        public void Build()
        {
            Clear();
            _course = GetComponent<CourseInfo>();
            if (Theme == null || _course == null) return;
            _course.Rebuild();
            _stands.Clear();
            _terraces.Clear();
            PlanCrowdStands();
            var rnd = new System.Random(Seed);
            BuildBands();
            BuildFarGrid();
            BuildForest(rnd);
            if (Theme.Style == MountainStyle.Glacier) BuildSeracs(rnd);
            BuildCrowdStands(new System.Random(Seed * 977 + 5));
            BuildPeaks(rnd);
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
        }

        // ------------------------------------------------------------------ height
        /// <summary>Bank height above the run's edge at d metres past the edge, z along the course, on side -1/+1.</summary>
        public float BankHeight(float d, float z, float side)
        {
            d = Mathf.Max(0f, d);
            float s = side < 0f ? 0f : 57f;
            float n1 = Mathf.PerlinNoise((d + s * 7f) * 0.006f + Seed, z * 0.006f);
            float n2 = Mathf.PerlinNoise(d * 0.021f + s, z * 0.021f + Seed * 0.37f);
            float h = 7f * Smooth(0f, 10f, d) + d * 0.08f + (n1 * 0.7f + n2 * 0.3f - 0.35f) * Mathf.Min(d, 120f) * 0.35f;
            float r = Mathf.Max(0f, d - 90f) / 550f;
            h += Mathf.Pow(r, 1.4f) * Theme.RidgeHeight * (0.5f + 0.8f * Mathf.PerlinNoise(z * 0.0025f + s, Seed * 0.1f));
            h += (Mathf.PerlinNoise(d * 0.03f + s, z * 0.03f) - 0.5f) * Mathf.Clamp(d - 60f, 0f, 200f) * 0.25f;
            h += Rise(z);
            // Cut a level shelf for each crowd stand, blending back into the natural bank at the edges.
            foreach (var t in _terraces)
            {
                if (side != t.Side) continue;
                float fz = 1f - Smooth(t.HalfZ, t.HalfZ + 4f, Mathf.Abs(z - t.Z));
                if (fz <= 0f) continue;
                float halfD = (t.D1 - t.D0) * 0.5f;
                float fd = 1f - Smooth(halfD, halfD + 4f, Mathf.Abs(d - (t.D0 + t.D1) * 0.5f));
                if (fd <= 0f) continue;
                h = Mathf.Lerp(h, t.Height + Rise(z), fz * fd);
            }
            return h;
        }

        /// <summary>Extra height uphill of the start deck, so the run starts in a bowl.</summary>
        float Rise(float z) => Mathf.Max(0f, SlabStart - z) * 0.45f;

        /// <summary>Edge point on the (possibly banked) run surface, and the horizontal outward direction there.</summary>
        void Edge(float z, float side, out Vector3 edge, out Vector3 outward)
        {
            edge = _course.ToWorld(new Vector3(side * _course.HalfWidthAt(z), 0f, z));
            Vector3 across = _course.AcrossAt(z) * side;
            outward = new Vector3(across.x, 0f, across.z).normalized;
        }

        /// <summary>How far the near band may reach at z on this side: shorter on the inside of a bend (no folding).</summary>
        float Reach(float z, float side)
        {
            float yawRate = (_course.YawAt(z + 10f) - _course.YawAt(z - 10f)) / 20f; // deg/m, + = right turn
            if (yawRate * side >= 0f || Mathf.Abs(yawRate) < 1e-4f) return NearReach;  // outside of the bend
            float radius = 57.2958f / Mathf.Abs(yawRate);
            return Mathf.Clamp((radius - _course.HalfWidthAt(z)) * 0.75f, 12f, NearReach);
        }

        /// <summary>A world point on the bank: d past the edge at z on a side, scaled into this row's reach.</summary>
        Vector3 BankPoint(float z, float side, float d, float reach)
        {
            Edge(z, side, out var edge, out var outward);
            if (d < 0f) return _course.ToWorld(new Vector3(side * (_course.HalfWidthAt(z) + d), -2.5f, z)); // tucked under the slab
            float dd = d * reach / NearReach;
            return edge + outward * dd + Vector3.up * BankHeight(dd, z, side);
        }

        // ------------------------------------------------------------------ crowd stands
        /// <summary>
        /// A few bleacher stands along the run (D7.19). Each is a simple stepped block set on a shelf cut into the bank;
        /// the spectators themselves are generated 2D sprite strips, not models.
        /// </summary>
        void PlanCrowdStands()
        {
            int count = Mathf.Clamp(CrowdStands, 0, 8);
            if (count == 0 || CourseLength < 120f) return;
            var rng = new System.Random(Seed * 131 + 17);
            for (int i = 0; i < count; i++)
            {
                float frac = count == 1 ? 0.7f : Mathf.Lerp(0.12f, 0.92f, i / (float)(count - 1));
                float baseZ = Mathf.Clamp(frac * CourseLength, 35f, CourseLength - 35f);
                int preferred = i % 2 == 0 ? 1 : -1;
                if (!TryStandSpot(baseZ, preferred, out float z, out int side)) continue;

                float width = 16f + (float)rng.NextDouble() * 4f;
                const float depth = 8.5f, front = 4.5f, height = 2f;
                var stand = new CrowdStand
                {
                    Z = z, Side = side, Width = width, Depth = depth, FrontD = front
                };
                Edge(z, side, out var edge, out var outward);
                stand.Origin = edge + outward * front + Vector3.up * height;
                stand.Rotation = Quaternion.LookRotation(outward, _course.UpAt(z));
                _stands.Add(stand);
                _terraces.Add(new Terrace
                {
                    Z = z, Side = side, HalfZ = width * 0.5f + 1f,
                    D0 = front - 0.5f, D1 = front + depth + 1.5f, Height = height
                });
            }
        }

        /// <summary>Finds a nearby straight/outside section with the full-width near band (so the shelf is not squeezed).</summary>
        bool TryStandSpot(float baseZ, int preferred, out float z, out int side)
        {
            for (int i = 0; i < 15; i++)
            {
                float off = i == 0 ? 0f : (i % 2 == 1 ? 1f : -1f) * Mathf.Ceil(i * 0.5f) * 7f;
                z = Mathf.Clamp(baseZ + off, 30f, CourseLength - 30f);
                side = i % 2 == 0 ? preferred : -preferred;
                if (Reach(z, side) >= NearReach - 0.5f) return true;
                side = -side;
                if (Reach(z, side) >= NearReach - 0.5f) return true;
            }
            z = baseZ;
            side = preferred;
            return false;
        }

        void BuildCrowdStands(System.Random rnd)
        {
            if (_stands.Count == 0 || TerrainMaterial == null) return;
            var sprites = new[] { MakeCrowdSprite(0), MakeCrowdSprite(1), MakeCrowdSprite(2) };
            for (int i = 0; i < _stands.Count; i++)
            {
                var stand = _stands[i];
                var md = new MeshData();
                AddCrowdStandStructure(md, stand);
                var root = Spawn($"CrowdStand{i}", transform, md, TerrainMaterial, ShadowCastingMode.On);
                AddCrowdCards(root, stand, sprites, i, rnd);
            }
        }

        void AddCrowdStandStructure(MeshData md, CrowdStand s)
        {
            Color frame = Color.Lerp(Theme.Rock, Theme.SnowShade, 0.45f);
            Color deck = Color.Lerp(Theme.Snow, Theme.SnowShade, 0.12f);
            Color back = Color.Lerp(Theme.Rock, Theme.SnowShade, 0.25f);
            Color rail = new Color(1f, 0.45f, 0.08f);
            float W = s.Width, D = s.Depth;
            const int rows = 5;
            float rowDepth = (D - 0.35f) / rows;
            const float frontY = 1.2f, rise = 0.85f;
            float backY = frontY + rows * rise;

            void Box(float x, float y, float z, float sx, float sy, float sz, Color c)
            {
                Vector3 world = s.Origin + s.Rotation * new Vector3(x, y, z);
                PropMeshes.Box(md, L(world), new Vector3(sx, sy, sz),
                    Quaternion.Inverse(transform.rotation) * s.Rotation, c);
            }

            Box(0f, 0.1f, D * 0.5f, W - 0.2f, 0.5f, D - 0.1f, frame);                         // plinth, sunk into the shelf
            Box(0f, (backY + 0.9f) * 0.5f, D, W - 0.3f, backY + 1.5f, 0.35f, back);           // back wall
            Box(-W * 0.5f, (frontY - 0.3f) * 0.5f, D * 0.5f, 0.3f, frontY + 0.3f, D, frame);  // side base
            Box(W * 0.5f, (frontY - 0.3f) * 0.5f, D * 0.5f, 0.3f, frontY + 0.3f, D, frame);
            for (int k = 0; k < rows; k++)
            {
                float z0 = 0.35f + k * rowDepth, z1 = z0 + rowDepth;
                float y = frontY + k * rise;
                float prev = k == 0 ? 0.3f : frontY + (k - 1) * rise;
                Box(0f, (prev + y) * 0.5f, z0 - 0.08f, W, y - prev, 0.16f, frame);            // riser
                Box(0f, y - 0.07f, (z0 + z1) * 0.5f, W, 0.14f, rowDepth, deck);               // tread
                if (k > 0)
                {
                    Box(-W * 0.5f, (prev + y) * 0.5f, (z0 + z1) * 0.5f, 0.3f, y - prev, rowDepth, frame);
                    Box(W * 0.5f, (prev + y) * 0.5f, (z0 + z1) * 0.5f, 0.3f, y - prev, rowDepth, frame);
                }
            }
            Box(0f, 1.15f, 0.16f, W, 0.12f, 0.1f, rail);                                      // front rail
            for (int i = 0; i < 6; i++)
            {
                Color c = i % 2 == 0 ? rail : Color.Lerp(Theme.Ice, Color.white, 0.25f);
                Box(-W * 0.5f + W * (i + 0.5f) / 6f, 0.85f, 0.02f, W / 6f - 0.15f, 0.6f, 0.06f, c);
            }
            for (int f = -1; f <= 1; f += 2)
            {
                float x = f * (W * 0.5f - 1.1f);
                Box(x, (backY + 4.6f) * 0.5f, D - 0.3f, 0.12f, backY + 4.6f, 0.12f, frame);
                Box(x, backY + 3.9f, D - 0.3f, 1.4f, 0.8f, 0.08f,
                    f < 0 ? rail : Color.Lerp(Theme.Ice, Color.white, 0.2f));
            }
        }

        void AddCrowdCards(GameObject root, CrowdStand s, Sprite[] sprites, int standIndex, System.Random rnd)
        {
            const int rows = 5;
            const float cardWidth = 18f;
            float rowDepth = (s.Depth - 0.35f) / rows;
            const float frontY = 1.2f, rise = 0.85f;
            for (int k = 0; k < rows; k++)
            {
                float y = frontY + k * rise;
                float z = 0.35f + k * rowDepth + rowDepth * 0.72f;
                Vector3 world = s.Origin + s.Rotation * new Vector3(0f, y, z);
                var go = new GameObject($"Crowd{k}") { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = L(world);
                // Face the run: the stand's local +Z points outward, so turn the card around.
                go.transform.localRotation = Quaternion.Inverse(transform.rotation) * s.Rotation * Quaternion.Euler(0f, 180f, 0f);
                go.transform.localScale = new Vector3(s.Width / cardWidth, 1f, 1f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprites[(standIndex + k + rnd.Next(sprites.Length)) % sprites.Length];
                sr.flipX = ((standIndex + k) & 1) == 1;
                sr.sortingOrder = -k;
                sr.receiveShadows = false;
            }
        }

        /// <summary>Generates a transparent strip of 2D fans, used as one row card on every stand.</summary>
        Sprite MakeCrowdSprite(int variant)
        {
            const int W = 512, H = 48;
            var px = new Color32[W * H];
            // Light RGB under zero alpha keeps mipmaps from growing dark halos around the fans.
            var clear = new Color32(220, 228, 240, 0);
            for (int i = 0; i < px.Length; i++) px[i] = clear;
            var rng = new System.Random(Seed * 977 + variant * 313 + 11);
            const int count = 24;
            float slot = W / (float)count;
            for (int i = 0; i < count; i++)
            {
                if (rng.NextDouble() < 0.04) continue;
                float cx = (i + 0.5f) * slot + ((float)rng.NextDouble() - 0.5f) * 3f;
                float scale = 0.8f + (float)rng.NextDouble() * 0.2f;
                float height = 44f * scale;
                float feet = 1f;
                float headR = 4.2f * scale;
                float headY = feet + height - headR;
                float torsoTop = headY - headR * 0.8f;
                float torsoBottom = torsoTop - 18f * scale;
                float torsoW = 12f * scale;
                Color32 jacket = (Color32)Jackets[rng.Next(Jackets.Length)];
                Color32 pants = (Color32)Pants[rng.Next(Pants.Length)];
                Color32 skin = (Color32)Skins[rng.Next(Skins.Length)];
                Color32 hat = (Color32)Hats[rng.Next(Hats.Length)];

                FillRect(px, W, H, cx - torsoW * 0.34f, feet, cx - torsoW * 0.04f, torsoBottom + 1f, pants);
                FillRect(px, W, H, cx + torsoW * 0.04f, feet, cx + torsoW * 0.34f, torsoBottom + 1f, pants);
                FillRect(px, W, H, cx - torsoW * 0.55f, torsoBottom, cx + torsoW * 0.55f, torsoTop, jacket);
                if (rng.NextDouble() < 0.38)
                {
                    FillRect(px, W, H, cx - torsoW * 0.85f, torsoTop - 1f, cx - torsoW * 0.58f, torsoTop + 9f * scale, jacket);
                    FillRect(px, W, H, cx + torsoW * 0.58f, torsoTop - 1f, cx + torsoW * 0.85f, torsoTop + 9f * scale, jacket);
                }
                else
                {
                    FillRect(px, W, H, cx - torsoW * 0.82f, torsoBottom + 2f, cx - torsoW * 0.55f, torsoTop, jacket);
                    FillRect(px, W, H, cx + torsoW * 0.55f, torsoBottom + 2f, cx + torsoW * 0.82f, torsoTop, jacket);
                }
                FillCircle(px, W, H, cx, headY, headR, skin);
                FillRect(px, W, H, cx - headR * 1.05f, headY + headR * 0.3f, cx + headR * 1.05f, headY + headR * 0.95f, hat);
                FillCircle(px, W, H, cx, headY + headR * 0.95f, headR * 0.32f, hat);
                FillRect(px, W, H, cx - torsoW * 0.42f, torsoTop - 1.5f, cx + torsoW * 0.42f, torsoTop + 1.2f, hat);
            }
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true)
            {
                name = $"CrowdCard{variant}", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
            };
            tex.SetPixels32(px);
            tex.Apply(true, false);
            var sprite = Sprite.Create(tex, new Rect(0f, 0f, W, H), new Vector2(0.5f, 0f), W / 18f, 0,
                SpriteMeshType.FullRect);
            sprite.name = $"CrowdSprite{variant}";
            _owned.Add(tex);
            _owned.Add(sprite);
            return sprite;
        }

        static void FillRect(Color32[] px, int w, int h, float x0, float y0, float x1, float y1, Color32 c)
        {
            int ix0 = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(x0, x1)), 0, w - 1);
            int ix1 = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(x0, x1)), 0, w - 1);
            int iy0 = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(y0, y1)), 0, h - 1);
            int iy1 = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(y0, y1)), 0, h - 1);
            for (int y = iy0; y <= iy1; y++)
            for (int x = ix0; x <= ix1; x++)
                px[y * w + x] = c;
        }

        static void FillCircle(Color32[] px, int w, int h, float cx, float cy, float r, Color32 c)
        {
            int x0 = Mathf.Clamp(Mathf.FloorToInt(cx - r), 0, w - 1);
            int x1 = Mathf.Clamp(Mathf.CeilToInt(cx + r), 0, w - 1);
            int y0 = Mathf.Clamp(Mathf.FloorToInt(cy - r), 0, h - 1);
            int y1 = Mathf.Clamp(Mathf.CeilToInt(cy + r), 0, h - 1);
            float r2 = r * r;
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float dx = x - cx, dy = y - cy;
                if (dx * dx + dy * dy <= r2) px[y * w + x] = c;
            }
        }

        bool InStandFootprint(float z, float d, float side)
        {
            foreach (var s in _stands)
            {
                if (s.Side != side) continue;
                if (Mathf.Abs(z - s.Z) > s.Width * 0.5f + 4f) continue;
                if (d < s.FrontD - 4f || d > s.FrontD + s.Depth + 4f) continue;
                return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ near band
        void BuildBands()
        {
            for (int side = -1; side <= 1; side += 2)
            for (float c0 = SlabStart; c0 < SlabEnd; c0 += ChunkLength)
            {
                var md = new MeshData();
                float c1 = Mathf.Min(SlabEnd, c0 + ChunkLength);
                for (float z = c0; z < c1 - 0.01f; z += 6f)
                {
                    float z1 = Mathf.Min(c1, z + 6f);
                    float r0 = Reach(z, side), r1 = Reach(z1, side);
                    for (int k = 0; k + 1 < BandD.Length; k++)
                    {
                        Vector3 a = BankPoint(z, side, BandD[k], r0), b = BankPoint(z, side, BandD[k + 1], r0);
                        Vector3 c = BankPoint(z1, side, BandD[k + 1], r1), d = BankPoint(z1, side, BandD[k], r1);
                        PropMeshes.QuadFacing(md, L(a), L(b), L(c), L(d), Vector3.up, TerrainColour(a, b, c, BandD[k + 1]));
                    }
                }
                Spawn($"Bank{side}_{c0:0}", transform, md, TerrainMaterial, ShadowCastingMode.On);
            }
        }

        // ------------------------------------------------------------------ far grid
        void BuildFarGrid()
        {
            var b = new Bounds(_course.ToWorld(Vector3.zero), Vector3.zero);
            for (float z = SlabStart; z <= SlabEnd; z += 20f) b.Encapsulate(_course.ToWorld(new Vector3(0f, 0f, z)));
            float x0 = b.min.x - FarMargin, x1 = b.max.x + FarMargin, z0 = b.min.z - FarMargin, z1 = b.max.z + FarMargin;
            int nx = Mathf.CeilToInt((x1 - x0) / FarCell), nz = Mathf.CeilToInt((z1 - z0) / FarCell);
            var h = new Vector3[nx + 1, nz + 1];
            for (int i = 0; i <= nx; i++)
            for (int j = 0; j <= nz; j++)
                h[i, j] = FarPoint(new Vector3(x0 + i * FarCell, 0f, z0 + j * FarCell));

            // Chunked along world Z so off-screen strips cull.
            int rowsPer = Mathf.Max(1, Mathf.CeilToInt(ChunkLength / FarCell));
            for (int j0 = 0; j0 < nz; j0 += rowsPer)
            {
                var md = new MeshData();
                for (int j = j0; j < Mathf.Min(nz, j0 + rowsPer); j++)
                for (int i = 0; i < nx; i++)
                {
                    Vector3 a = h[i, j], bb = h[i + 1, j], c = h[i + 1, j + 1], d = h[i, j + 1];
                    TerrainTriUp(md, a, d, c);
                    TerrainTriUp(md, a, c, bb);
                }
                Spawn($"Far{j0}", transform, md, TerrainMaterial, ShadowCastingMode.Off);
            }
        }

        /// <summary>Far grid height at a world XZ: the bank height by distance past the run's edge, sunk where the near band
        /// or the slab cover it.</summary>
        Vector3 FarPoint(Vector3 p)
        {
            Locate(p, out float z, out float lateral);
            float side = lateral < 0f ? -1f : 1f;
            float hw = _course.HalfWidthAt(z);
            float d = Mathf.Abs(lateral) - hw;
            bool alongSlab = z > SlabStart - 5f && z < SlabEnd + 5f;
            Vector3 edge = _course.ToWorld(new Vector3(side * Mathf.Min(Mathf.Abs(lateral), hw), 0f, z));
            float y;
            if (alongSlab && d < Reach(z, side) - FarCell * 1.2f) y = edge.y - 14f;               // under the band / slab
            else if (d < 0f) y = _course.ToWorld(new Vector3(0f, 0f, z)).y + Rise(z) - (alongSlab ? 14f : 0.05f);
            else y = edge.y + BankHeight(d, z, side);
            p.y = y;
            return L(p);
        }

        /// <summary>Distance along the course and signed horizontal offset from the centreline for a world XZ point.</summary>
        void Locate(Vector3 p, out float z, out float lateral)
        {
            Vector3 l = _course.ToLocalFlat(p);
            z = l.z;
            lateral = l.x;
        }

        void TerrainTriUp(MeshData md, Vector3 a, Vector3 b, Vector3 c)
        {
            if (Vector3.Cross(b - a, c - a).y < 0f) (b, c) = (c, b);
            md.Tri(a, b, c, TerrainColour(a, b, c, 999f));
        }

        Color TerrainColour(Vector3 a, Vector3 b, Vector3 c, float dOut)
        {
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            if (n.y < 0f) n = -n;
            Vector3 mid = (a + b + c) / 3f;
            float grain = Mathf.PerlinNoise(mid.x * 0.05f + 3.3f, mid.z * 0.05f);
            // The berm beside the run is packed snow however steep; rock starts further out.
            bool rock = dOut > 18f && n.y < 0.78f + grain * 0.1f;
            Color col = rock ? Theme.Rock * (0.85f + grain * 0.3f) : Theme.Snow * (0.95f + grain * 0.05f);
            col.a = 1f;
            return col;
        }

        Vector3 L(Vector3 world) => transform.InverseTransformPoint(world);

        // ------------------------------------------------------------------ forest
        void BuildForest(System.Random rnd)
        {
            var chunks = new Dictionary<int, MeshData>();
            for (int side = -1; side <= 1; side += 2)
            for (int t = 0; t < Theme.ForestTrees; t++)
            {
                float z = Mathf.Lerp(SlabStart - 220f, SlabEnd + 320f, (float)rnd.NextDouble());
                float d = 2.5f + Mathf.Pow((float)rnd.NextDouble(), 2.2f) * 190f;
                float yaw = (float)rnd.NextDouble() * 360f;
                float scale = Mathf.Lerp(0.9f, 1.7f, (float)rnd.NextDouble()) * (1f + d / 200f);
                Edge(z, side, out var edge, out var outward);
                Vector3 guess = edge + outward * d;
                // Re-locate: on the inside of a bend the guess may land nearer another stretch of the run.
                Locate(guess, out float zz, out float lat);
                float dd = Mathf.Abs(lat) - _course.HalfWidthAt(zz);
                if (dd < 2.5f) continue;
                float sd = lat < 0f ? -1f : 1f;
                if (InStandFootprint(zz, dd, sd)) continue;
                // Clearings and no trees on steep faces.
                if (Mathf.PerlinNoise(dd * 0.012f + Seed + sd * 31f, zz * 0.012f) < 0.28f) continue;
                if (Mathf.Abs(BankHeight(dd + 2f, zz, sd) - BankHeight(dd - 2f, zz, sd)) / 4f > 0.85f) continue;
                Vector3 e2 = _course.ToWorld(new Vector3(sd * _course.HalfWidthAt(zz), 0f, zz));
                float y = e2.y + BankHeight(dd, zz, sd); // band and far grid share this height
                var pos = new Vector3(guess.x, y - 0.25f, guess.z);
                int key = Mathf.FloorToInt(zz / ChunkLength) * 2 + (sd > 0 ? 1 : 0);
                if (!chunks.TryGetValue(key, out var md)) chunks[key] = md = new MeshData();
                AddPine(md, Matrix4x4.TRS(L(pos), Quaternion.Inverse(transform.rotation) * Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale), Theme, rnd, dd < 60f);
            }
            foreach (var kv in chunks)
                Spawn($"Forest{kv.Key}", transform, kv.Value, PineMaterial, ShadowCastingMode.On);
        }

        // ------------------------------------------------------------------ glacier seracs
        /// <summary>
        /// Glacier Cavern (D7.3): jagged ice shards scattered along both banks, denser near the edge, so the run reads as
        /// a blue ice field rather than a snow field. Visual only, like the rest of the scenery.
        /// </summary>
        void BuildSeracs(System.Random rnd)
        {
            const int count = 52;
            for (int side = -1; side <= 1; side += 2)
            {
                var md = new MeshData();
                for (int i = 0; i < count; i++)
                {
                    float z = Mathf.Lerp(SlabStart, SlabEnd, (float)rnd.NextDouble());
                    float reach = Reach(z, side);
                    float d = 3f + Mathf.Pow((float)rnd.NextDouble(), 2f) * 38f;
                    if (d > reach * 0.9f) continue;
                    if (InStandFootprint(z, d, side)) continue;
                    Vector3 p = BankPoint(z, side, d, reach) + Vector3.down * 0.35f;
                    float scale = Mathf.Lerp(1.1f, 4.2f, (float)rnd.NextDouble()) * (1f + d / 90f);
                    var rot = Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, ((float)rnd.NextDouble() - 0.5f) * 18f);
                    AddSerac(md, L(p), Quaternion.Inverse(transform.rotation) * rot, scale, rnd);
                }
                Spawn($"Seracs{side}", transform, md, IceMaterial != null ? IceMaterial : TerrainMaterial,
                    ShadowCastingMode.On);
            }
        }

        /// <summary>A cluster of 1–3 faceted ice shards: a jagged cone with a tilted apex, flat-shaded in ice tones.</summary>
        void AddSerac(MeshData md, Vector3 centre, Quaternion rot, float scale, System.Random rnd)
        {
            int shards = 1 + rnd.Next(3);
            for (int s = 0; s < shards; s++)
            {
                Vector3 c = centre + rot * new Vector3(
                    ((float)rnd.NextDouble() - 0.5f) * 1.8f * scale, 0f,
                    ((float)rnd.NextDouble() - 0.5f) * 1.8f * scale);
                float radius = Mathf.Lerp(0.35f, 1.1f, (float)rnd.NextDouble()) * scale;
                float height = Mathf.Lerp(1.4f, 4.0f, (float)rnd.NextDouble()) * scale;
                Vector3 apex = c + rot * new Vector3(
                    ((float)rnd.NextDouble() - 0.5f) * 0.9f * scale, height,
                    ((float)rnd.NextDouble() - 0.5f) * 0.9f * scale);
                var basePts = new Vector3[5];
                float twist = (float)rnd.NextDouble() * 72f;
                for (int k = 0; k < 5; k++)
                {
                    float a = (k * 72f + twist) * Mathf.Deg2Rad;
                    float r = radius * Mathf.Lerp(0.75f, 1.15f, (float)rnd.NextDouble());
                    basePts[k] = c + rot * new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                }
                for (int k = 0; k < 5; k++)
                {
                    Vector3 a = basePts[k], b = basePts[(k + 1) % 5];
                    Vector3 mid = (a + b) * 0.5f;
                    Vector3 outward = mid - c + Vector3.up * (height * 0.25f);
                    Color col = Color.Lerp(Theme.Ice, Theme.Snow, 0.25f + (float)rnd.NextDouble() * 0.45f);
                    if (k % 2 == 0) col = Color.Lerp(col, Theme.SnowShade, 0.35f);
                    col.a = 1f;
                    PropMeshes.TriFacing(md, a, b, apex, outward, col);
                }
            }
        }

        /// <summary>
        /// One low-poly pine: a six-sided trunk and three cone tiers, needles below and a snow-dusted tip on each tier.
        /// About 5.6 m tall at scale 1. Shared with the builder's edge trees.
        /// </summary>
        public static void AddPine(MeshData md, Matrix4x4 m, MountainTheme theme, System.Random rnd, bool trunk = true)
        {
            const int sides = 6;
            Color needles = theme.PineNeedles, snow = theme.PineSnow, bark = theme.Trunk;
            if (trunk)
                for (int s = 0; s < sides; s++)
                {
                    Vector3 a = Ring(s, 0.22f, 0f), b = Ring(s + 1, 0.22f, 0f), c = Ring(s + 1, 0.18f, 1.4f), d = Ring(s, 0.18f, 1.4f);
                    md.Quad(m.MultiplyPoint3x4(a), m.MultiplyPoint3x4(d), m.MultiplyPoint3x4(c), m.MultiplyPoint3x4(b), bark);
                }
            for (int k = 0; k < 3; k++)
            {
                float baseY = 1.0f + k * 1.25f, h = 2.3f - k * 0.25f, r = 1.65f - k * 0.42f;
                float twist = (float)(rnd?.NextDouble() ?? 0.5) * 60f + k * 30f;
                float shadeJitter = 0.9f + (float)(rnd?.NextDouble() ?? 0.5) * 0.2f;
                Color tier = needles * shadeJitter;
                tier.a = 1f;
                Vector3 apex = m.MultiplyPoint3x4(new Vector3(0f, baseY + h, 0f));
                for (int s = 0; s < sides; s++)
                {
                    Vector3 o0 = m.MultiplyPoint3x4(Ring(s, r, baseY - 0.15f, twist)), o1 = m.MultiplyPoint3x4(Ring(s + 1, r, baseY - 0.15f, twist));
                    Vector3 i0 = m.MultiplyPoint3x4(Ring(s, r * 0.45f, baseY + h * 0.5f, twist)), i1 = m.MultiplyPoint3x4(Ring(s + 1, r * 0.45f, baseY + h * 0.5f, twist));
                    md.Quad(o0, i0, i1, o1, tier);
                    md.Tri(i0, apex, i1, snow);
                    if (k == 0) md.Tri(o1, m.MultiplyPoint3x4(new Vector3(0f, baseY + 0.3f, 0f)), o0, needles * 0.6f);
                }
            }

            static Vector3 Ring(int s, float radius, float y, float twistDeg = 0f)
            {
                float a = (s * 60f + twistDeg) * Mathf.Deg2Rad;
                return new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius);
            }
        }

        // ------------------------------------------------------------------ distant peaks
        void BuildPeaks(System.Random rnd)
        {
            // World space: the peaks stand upright, ringed around the middle of the course.
            var root = new GameObject("DistantPeaks") { hideFlags = HideFlags.DontSave };
            _owned.Add(root);
            Vector3 centre = _course.ToWorld(new Vector3(0f, 0f, CourseLength * 0.5f));
            var md = new MeshData();
            for (int p = 0; p < Theme.DistantPeaks; p++)
            {
                float ang = (p + (float)rnd.NextDouble() * 0.6f) / Theme.DistantPeaks * Mathf.PI * 2f;
                float dist = Mathf.Lerp(1250f, 1700f, (float)rnd.NextDouble());
                float height = Mathf.Lerp(Theme.PeakHeightMin, Theme.PeakHeightMax, (float)rnd.NextDouble());
                // Keep every base well clear of the run (the course is ~1.5 km long, so ~800 m from its middle).
                float radius = Mathf.Min(height * Mathf.Lerp(0.6f, 0.9f, (float)rnd.NextDouble()), dist - 950f);
                var basePos = centre + new Vector3(Mathf.Sin(ang) * dist, -260f, Mathf.Cos(ang) * dist);
                // A curved course can swing toward a peak: keep every base well clear of the run.
                Locate(basePos, out float pz, out float plat);
                Vector3 nearest = _course.ToWorld(new Vector3(Mathf.Clamp(plat, -40f, 40f), 0f, Mathf.Clamp(pz, SlabStart, SlabEnd)));
                float clear = new Vector2(basePos.x - nearest.x, basePos.z - nearest.z).magnitude;
                radius = Mathf.Min(radius, clear - 350f);
                if (radius < 150f) continue;
                AddPeak(md, basePos, height + 260f, radius, rnd);
            }
            Spawn("Peaks", root.transform, md, PeakMaterial, ShadowCastingMode.Off);
        }

        void AddPeak(MeshData md, Vector3 basePos, float height, float radius, System.Random rnd)
        {
            const int sides = 9;
            float[] ringH = { 0f, 0.38f, 0.72f };
            float[] ringR = { 1f, 0.62f, 0.27f };
            var rings = new Vector3[ringH.Length, sides];
            for (int k = 0; k < ringH.Length; k++)
            for (int s = 0; s < sides; s++)
            {
                float a = (s + (float)rnd.NextDouble() * 0.5f) / sides * Mathf.PI * 2f;
                float rr = radius * ringR[k] * Mathf.Lerp(0.75f, 1.2f, (float)rnd.NextDouble());
                float hh = height * (ringH[k] + ((float)rnd.NextDouble() - 0.5f) * 0.08f * k);
                rings[k, s] = basePos + new Vector3(Mathf.Cos(a) * rr, hh, Mathf.Sin(a) * rr);
            }
            Vector3 apex = basePos + new Vector3(((float)rnd.NextDouble() - 0.5f) * radius * 0.3f, height, ((float)rnd.NextDouble() - 0.5f) * radius * 0.3f);
            float snowLine = basePos.y + height * Mathf.Lerp(0.6f, 0.72f, (float)rnd.NextDouble());

            void Face(Vector3 a, Vector3 b, Vector3 c)
            {
                Vector3 n = Vector3.Cross(b - a, c - a).normalized;
                float y = (a.y + b.y + c.y) / 3f;
                bool snow = y > snowLine || (n.y > 0.8f && y > snowLine - height * 0.2f);
                Color col = snow ? Theme.Snow : Theme.Rock * Mathf.Lerp(0.8f, 1.05f, Mathf.PerlinNoise(a.x * 0.01f, a.z * 0.01f));
                col.a = 1f;
                md.Tri(a, b, c, col);
            }

            for (int k = 0; k + 1 < ringH.Length; k++)
            for (int s = 0; s < sides; s++)
            {
                int s1 = (s + 1) % sides;
                Face(rings[k, s], rings[k + 1, s], rings[k + 1, s1]);
                Face(rings[k, s], rings[k + 1, s1], rings[k, s1]);
            }
            int top = ringH.Length - 1;
            for (int s = 0; s < sides; s++) Face(rings[top, s], apex, rings[top, (s + 1) % sides]);
        }

        // ------------------------------------------------------------------ mesh plumbing
        GameObject Spawn(string name, Transform parent, MeshData md, Material mat, ShadowCastingMode shadows)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            var mesh = md.ToMesh(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = shadows;
            mr.receiveShadows = true;
            _owned.Add(mesh);
            if (parent == transform) _owned.Add(go);
            return go;
        }

        static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        /// <summary>Flat-shaded mesh under construction: every triangle gets its own vertices and one colour.</summary>
        public class MeshData
        {
            readonly List<Vector3> _v = new List<Vector3>();
            readonly List<Color> _c = new List<Color>();
            readonly List<int> _t = new List<int>();

            public void Tri(Vector3 a, Vector3 b, Vector3 c, Color col)
            {
                // Vertex colours reach the shader as-is; the palette is authored in sRGB like material colours.
                if (QualitySettings.activeColorSpace == ColorSpace.Linear) col = col.linear;
                int i = _v.Count;
                _v.Add(a); _v.Add(b); _v.Add(c);
                _c.Add(col); _c.Add(col); _c.Add(col);
                _t.Add(i); _t.Add(i + 1); _t.Add(i + 2);
            }

            /// <summary>Quad a-b-c-d, wound so the front faces the viewer when the corners run clockwise.</summary>
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col)
            {
                Tri(a, b, c, col);
                Tri(a, c, d, col);
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
                if (_v.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(_v);
                mesh.SetColors(_c);
                mesh.SetTriangles(_t, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
