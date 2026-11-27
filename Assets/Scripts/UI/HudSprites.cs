using UnityEngine;

namespace Snowbound
{
    /// <summary>
    /// Code-drawn HUD sprites (D6.8/D6.9): soft dot, upper half ring for the boost arc and the IGNITE flame bridge,
    /// flame tongue for lit letters, and the Nemesis skull. Generated once and cached. Since D7.13 the flame and ring
    /// sprites are masks for the Snowbound/UIFire shader. All are white with alpha so Image.color tints them.
    /// </summary>
    public static class HudSprites
    {
        static Sprite _dot, _flame, _skull;
        static Sprite[] _rings = new Sprite[4];

        /// <summary>Soft round dot (radar markers).</summary>
        public static Sprite Dot => _dot ??= Make(64, (x, y) =>
        {
            float d = new Vector2(x - 0.5f, y - 0.5f).magnitude * 2f;
            return 1f - Mathf.SmoothStep(0.75f, 1f, d);
        });

        /// <summary>
        /// Upper half ring: the rect's bottom edge is the circle's diameter. <paramref name="thickness"/> is the ring
        /// width as a fraction of the radius (bucketed). Pair with Image.Filled / Radial180 / origin Bottom.
        /// </summary>
        public static Sprite HalfRing(float thickness)
        {
            int bucket = Mathf.Clamp(Mathf.RoundToInt(thickness * 20f) - 1, 0, _rings.Length - 1);
            float inner = 1f - (bucket + 1) / 20f;
            return _rings[bucket] ??= Make(256, 128, (x, y) =>
            {
                // x 0..1 across the diameter, y 0..1 from the diameter up to the top of the circle
                float d = new Vector2((x - 0.5f) * 2f, y).magnitude;
                float edge = 1.5f / 128f;
                return Mathf.Clamp01((1f - d) / edge) * Mathf.Clamp01((d - inner) / edge);
            });
        }

        /// <summary>Flame tongue: wide soft base tapering to a tip at the top.</summary>
        public static Sprite Flame => _flame ??= Make(64, 96, (x, y) =>
        {
            float half = 0.48f * Mathf.Pow(1f - y, 0.7f) * Mathf.Clamp01(y * 6f + 0.3f);
            float dx = Mathf.Abs(x - 0.5f);
            if (half <= 0f) return 0f;
            return Mathf.Clamp01(1f - dx / half) * Mathf.Clamp01((1f - y) * 1.6f);
        });

        /// <summary>Skull: round cranium, two eye sockets, nose notch, jaw with teeth gaps.</summary>
        public static Sprite Skull => _skull ??= Make(64, (x, y) =>
        {
            var p = new Vector2(x - 0.5f, y - 0.5f);
            bool cranium = (p - new Vector2(0f, 0.08f)).magnitude < 0.36f;
            bool jaw = Mathf.Abs(p.x) < 0.2f && p.y > -0.42f && p.y < -0.12f;
            if (!cranium && !jaw) return 0f;
            bool eye = (new Vector2(Mathf.Abs(p.x) - 0.15f, p.y - 0.02f)).magnitude < 0.1f;
            bool nose = Mathf.Abs(p.x) < 0.04f + (p.y + 0.16f) * 0.2f && p.y < -0.06f && p.y > -0.16f;
            bool teeth = p.y < -0.28f && p.y > -0.42f && Mathf.Abs(Mathf.Repeat(p.x + 0.2f, 0.1f) - 0.05f) < 0.012f;
            return eye || nose || teeth ? 0f : 1f;
        });

        static Sprite Make(int size, System.Func<float, float, float> alpha) => Make(size, size, alpha);

        static Sprite Make(int w, int h, System.Func<float, float, float> alpha)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                px[y * w + x] = new Color(1f, 1f, 1f, alpha((x + 0.5f) / w, (y + 0.5f) / h));
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
        }
    }
}
