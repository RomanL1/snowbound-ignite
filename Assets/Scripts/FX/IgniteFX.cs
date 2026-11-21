using UnityEngine;

namespace Snowbound
{
    /// <summary>
    /// Board trail while Boost is held (blue, fire in IGNITE), Uber State board pulse, and the IGNITE aura: both hands
    /// glow ember and leave fire trails for as long as IGNITE lasts (D3.18). Runs on every rider, so rivals and the LAN
    /// partner show it too.
    /// </summary>
    public class IgniteFX : MonoBehaviour
    {
        public BoostManager Boost;
        public TrailRenderer Trail;
        public Renderer BoardRenderer;

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly Color Core = new Color(1f, 0.9f, 0.35f), Ember = new Color(1f, 0.35f, 0.05f);
        Gradient _boostGradient, _fireGradient, _handGradient;
        MaterialPropertyBlock _mpb, _glowMpb;

        struct HandAura { public Transform Orb, Halo; public Renderer OrbR, HaloR; public TrailRenderer Trail; }
        HandAura[] _hands;

        void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            _glowMpb = new MaterialPropertyBlock();
            _boostGradient = MakeGradient(new Color(0.3f, 0.8f, 1f), new Color(0.6f, 0.3f, 1f), 0.9f);
            _fireGradient = MakeGradient(new Color(1f, 0.85f, 0.2f), new Color(1f, 0.15f, 0.02f), 0.9f);
            _handGradient = MakeGradient(Core, Ember, 0.85f);
            Trail.emitting = false;
        }

        // RiderVisual builds its hand anchors in Awake.
        void Start()
        {
            var visual = GetComponentInChildren<RiderVisual>();
            if (visual == null || visual.HandFront == null) return;
            _hands = new[] { BuildHand(visual.HandFront), BuildHand(visual.HandRear) };
            SetHandsVisible(false);
        }

        HandAura BuildHand(Transform anchor)
        {
            var h = new HandAura
            {
                Orb = Sphere(anchor, "IgniteOrb", 0.13f),
                Halo = Sphere(anchor, "IgniteHalo", 0.26f),
            };
            h.OrbR = h.Orb.GetComponent<Renderer>();
            h.HaloR = h.Halo.GetComponent<Renderer>();

            h.Trail = anchor.gameObject.AddComponent<TrailRenderer>();
            h.Trail.sharedMaterial = Trail.sharedMaterial;
            h.Trail.colorGradient = _handGradient;
            h.Trail.time = 0.45f;
            h.Trail.minVertexDistance = 0.1f;
            h.Trail.widthMultiplier = 0.16f;
            h.Trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
            h.Trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            h.Trail.receiveShadows = false;
            h.Trail.emitting = false;
            return h;
        }

        Transform Sphere(Transform parent, string name, float size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * size;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = Trail.sharedMaterial; // unlit, tinted per renderer below
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }

        static Gradient MakeGradient(Color a, Color b, float alpha)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 1f) },
                      new[] { new GradientAlphaKey(alpha, 0f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        void Update()
        {
            bool ignite = Boost.IgniteActive;
            bool boosting = Boost.IsBoosting;
            Trail.emitting = boosting;
            Trail.colorGradient = ignite ? _fireGradient : _boostGradient;
            Trail.widthMultiplier = ignite ? 0.9f + Mathf.Sin(Time.time * 20f) * 0.15f : 0.45f;
            Trail.time = ignite ? 0.6f : 0.3f;

            if (BoardRenderer != null)
            {
                BoardRenderer.GetPropertyBlock(_mpb);
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 10f);
                _mpb.SetColor(EmissionId, Boost.IsUberState && !ignite ? new Color(0.4f, 1.2f, 2f) * pulse : Color.black);
                BoardRenderer.SetPropertyBlock(_mpb);
            }

            UpdateHands(ignite, boosting);
        }

        bool _handsOn;

        void UpdateHands(bool ignite, bool boosting)
        {
            if (_hands == null) return;
            if (ignite != _handsOn) SetHandsVisible(ignite);
            if (!ignite) return;

            // Flicker; brighter and longer while boosting, when the aura can knock rivals (D3.17).
            float t = Time.time;
            for (int i = 0; i < _hands.Length; i++)
            {
                var h = _hands[i];
                float flicker = 0.85f + 0.15f * Mathf.Sin(t * 31f + i * 2.1f) + 0.08f * Mathf.Sin(t * 53f + i);
                float boost = boosting ? 1.35f : 1f;
                h.Orb.localScale = Vector3.one * (0.13f * flicker * boost);
                h.Halo.localScale = Vector3.one * (0.26f * (0.9f + 0.2f * Mathf.Sin(t * 9f + i)) * boost);
                Tint(h.OrbR, Core);
                Tint(h.HaloR, new Color(Ember.r, Ember.g, Ember.b, boosting ? 0.5f : 0.35f));
                h.Trail.time = boosting ? 0.6f : 0.4f;
                h.Trail.widthMultiplier = (boosting ? 0.22f : 0.15f) * flicker;
            }
        }

        void Tint(Renderer r, Color c)
        {
            r.GetPropertyBlock(_glowMpb);
            _glowMpb.SetColor(ColorId, c);
            r.SetPropertyBlock(_glowMpb);
        }

        void SetHandsVisible(bool on)
        {
            _handsOn = on;
            foreach (var h in _hands)
            {
                h.OrbR.enabled = on;
                h.HaloR.enabled = on;
                if (!on) h.Trail.Clear();
                h.Trail.emitting = on;
            }
        }
    }
}
