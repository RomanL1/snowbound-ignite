using UnityEngine;
using UnityEngine.UI;

namespace Snowbound
{
    /// <summary>
    /// D9.4 speed feel. Pure rules for the boost FOV kick, boost shake, edge speed lines and the big-air camera
    /// pull-back, so the headless check can exercise the state toggles. Reduced motion switches every extra off; the
    /// camera shake setting scales the shake.
    /// </summary>
    public static class SpeedFx
    {
        public const float LineSpeedLow = 65f;
        public const float LineSpeedHigh = 145f;

        public static bool MotionEnabled(bool reducedMotion) => !reducedMotion;

        /// <summary>0..1 edge-line intensity from speed and boost. Zero with reduced motion.</summary>
        public static float LineIntensity(float speedKmh, bool boosting, bool reducedMotion)
        {
            if (reducedMotion) return 0f;
            float speed = Mathf.InverseLerp(LineSpeedLow, LineSpeedHigh, speedKmh);
            return Mathf.Clamp01(speed * (boosting ? 1f : 0.35f) + (boosting ? 0.45f : 0f));
        }

        /// <summary>0..1 big-air pull-back. Needs a real air and height; zero with reduced motion.</summary>
        public static float Pullback01(float heightAboveGround, float airTime, bool reducedMotion)
        {
            if (reducedMotion) return 0f;
            float height = Mathf.Clamp01((heightAboveGround - 6f) / 18f);
            float air = Mathf.Clamp01(airTime / 1.2f);
            return height * air;
        }

        /// <summary>Camera shake strength while boosting. Reduced motion or a zero shake setting turns it off.</summary>
        public static float BoostShake(bool boosting, float speed01, int shakePercent, bool reducedMotion) =>
            reducedMotion || !boosting ? 0f : Mathf.Clamp01(speed01) * Mathf.Clamp01(shakePercent / 100f) * 0.2f;

        /// <summary>Extra FOV on boost, on top of the speed FOV. Zero with reduced motion.</summary>
        public static float FovKick(bool boosting, float speed01, bool reducedMotion, float kick) =>
            reducedMotion || !boosting ? 0f : kick * Mathf.Clamp01(speed01);
    }

    /// <summary>
    /// Screen-edge speed lines. Built on the HUD canvas, driven only by read-only board/boost state; hidden entirely
    /// when <see cref="SpeedFx.LineIntensity"/> is zero (slow, filtered or reduced motion).
    /// </summary>
    public class SpeedLinesFX : MonoBehaviour
    {
        public BoardController Board;
        public BoostManager Boost;
        public int Count = 44;

        /// <summary>Last intensity applied (diagnostics / harness).</summary>
        public static float LastIntensity { get; private set; }

        RectTransform _root;
        Image[] _lines;
        float[] _phase;
        float[] _speed;
        float[] _side;

        void Awake() => Build();

        void Build()
        {
            var canvas = GetComponent<Canvas>();
            if (canvas == null) canvas = gameObject.AddComponent<Canvas>();
            _root = new GameObject("SpeedLines", typeof(RectTransform)).GetComponent<RectTransform>();
            _root.SetParent(transform, false);
            _root.anchorMin = Vector2.zero;
            _root.anchorMax = Vector2.one;
            _root.offsetMin = _root.offsetMax = Vector2.zero;
            _root.SetAsFirstSibling();

            _lines = new Image[Count];
            _phase = new float[Count];
            _speed = new float[Count];
            _side = new float[Count];
            for (int i = 0; i < Count; i++)
            {
                var go = new GameObject($"Line{i}", typeof(RectTransform), typeof(Image));
                var rt = (RectTransform)go.transform;
                rt.SetParent(_root, false);
                var img = go.GetComponent<Image>();
                img.color = new Color(1f, 1f, 1f, 0f);
                img.raycastTarget = false;
                rt.sizeDelta = new Vector2(Random.Range(90f, 260f), Random.Range(2f, 5f));
                rt.anchorMin = rt.anchorMax = new Vector2(Random.value < 0.5f ? 0f : 1f, Random.value);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-6f, 6f));
                _lines[i] = img;
                _side[i] = rt.anchorMin.x == 0f ? 1f : -1f;
                _phase[i] = Random.value;
                _speed[i] = Random.Range(0.7f, 1.4f);
            }
        }

        void Update()
        {
            if (Board == null) return;
            float intensity = SpeedFx.LineIntensity(Board.SpeedKmh, Boost != null && Boost.IsBoosting,
                GameSettings.ReducedMotion);
            LastIntensity = intensity;
            bool show = intensity > 0.01f;
            float t = Time.unscaledTime;
            for (int i = 0; i < _lines.Length; i++)
            {
                var img = _lines[i];
                img.enabled = show;
                if (!show) continue;
                var rt = img.rectTransform;
                float travel = Mathf.Repeat(_phase[i] + t * _speed[i] * (0.6f + intensity), 1f);
                float edge = Mathf.Lerp(-40f, 120f, travel);
                rt.anchoredPosition = new Vector2(_side[i] * edge, 0f);
                float fade = Mathf.Sin(travel * Mathf.PI);
                img.color = new Color(1f, 1f, 1f, intensity * fade * 0.35f);
            }
        }
    }
}
