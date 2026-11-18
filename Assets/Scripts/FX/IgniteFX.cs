using UnityEngine;

namespace Snowbound
{
    /// <summary>Board trail: cool blue while boosting, fire while IGNITE is active.</summary>
    public class IgniteFX : MonoBehaviour
    {
        public BoostManager Boost;
        public TrailRenderer Trail;
        public Renderer BoardRenderer;

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        Gradient _boostGradient, _fireGradient;
        MaterialPropertyBlock _mpb;

        void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            _boostGradient = MakeGradient(new Color(0.3f, 0.8f, 1f), new Color(0.6f, 0.3f, 1f));
            _fireGradient = MakeGradient(new Color(1f, 0.85f, 0.2f), new Color(1f, 0.15f, 0.02f));
            Trail.emitting = false;
        }

        static Gradient MakeGradient(Color a, Color b)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 1f) },
                      new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        void Update()
        {
            bool ignite = Boost.IgniteActive;
            Trail.emitting = ignite || Boost.IsBoosting;
            Trail.colorGradient = ignite ? _fireGradient : _boostGradient;
            Trail.widthMultiplier = ignite ? 0.9f + Mathf.Sin(Time.time * 20f) * 0.15f : 0.45f;
            Trail.time = ignite ? 0.6f : 0.3f;

            if (BoardRenderer != null)
            {
                BoardRenderer.GetPropertyBlock(_mpb);
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 10f);
                Color e = ignite ? new Color(4f, 1.2f, 0.1f) * (0.6f + pulse * 0.6f)
                        : Boost.IsUberState ? new Color(0.4f, 1.2f, 2f) * pulse
                        : Color.black;
                _mpb.SetColor(EmissionId, e);
                BoardRenderer.SetPropertyBlock(_mpb);
            }
        }
    }
}
