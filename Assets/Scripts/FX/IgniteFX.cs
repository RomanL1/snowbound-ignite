using UnityEngine;

namespace Snowbound
{
    /// <summary>
    /// Board trail while Boost is held (blue, fire in IGNITE), Uber State board pulse, and the IGNITE aura: both hands
    /// glow ember and leave fire trails for as long as IGNITE lasts (D3.18). In IGNITE the board trail burns for the
    /// rest of the run (GDD §1.1 "persistent fiery trail"), wider while boosting, sheds rising embers and lights the
    /// snow (D6.9). Since Phase 7 the trail, embers and aura use the procedural Snowbound/Fire shader (D7.1); the
    /// point light is the only extra object. Runs on every rider, so rivals and the LAN partner show it too.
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
        ParticleSystem _embers;
        Light _fireLight;

        void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            _glowMpb = new MaterialPropertyBlock();
            _boostGradient = MakeGradient(new Color(0.3f, 0.8f, 1f), new Color(0.6f, 0.3f, 1f), 0.9f);
            _fireGradient = MakeGradient(new Color(1f, 0.85f, 0.2f), new Color(1f, 0.15f, 0.02f), 0.9f);
            _handGradient = MakeGradient(Core, Ember, 0.85f);
            if (FireMaterials.Trail != null) Trail.sharedMaterial = FireMaterials.Trail;
            Trail.emitting = false;
            _embers = BuildEmbers();
            _fireLight = BuildLight();
        }

        ParticleSystem BuildEmbers()
        {
            var go = new GameObject("IgniteEmbers");
            go.transform.SetParent(Trail.transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 250;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 2.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.16f);
            main.gravityModifier = -0.35f; // embers rise
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(0.35f, 0.1f, 1.2f);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = _fireGradient;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.1f)));
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = FireMaterials.Particle != null ? FireMaterials.Particle : Trail.sharedMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        Light BuildLight()
        {
            var go = new GameObject("IgniteLight");
            go.transform.SetParent(Trail.transform, false);
            go.transform.localPosition = new Vector3(0f, 0.15f, 0.4f);
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 6f;
            light.color = new Color(1f, 0.5f, 0.15f);
            light.intensity = 0f;
            light.shadows = LightShadows.None;
            light.renderMode = LightRenderMode.Auto;
            return light;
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
            var glow = FireMaterials.Glow != null ? FireMaterials.Glow : Trail.sharedMaterial;
            var h = new HandAura
            {
                Orb = Sphere(anchor, "IgniteOrb", 0.13f, glow),
                Halo = Sphere(anchor, "IgniteHalo", 0.26f, glow),
            };
            h.OrbR = h.Orb.GetComponent<Renderer>();
            h.HaloR = h.Halo.GetComponent<Renderer>();

            h.Trail = anchor.gameObject.AddComponent<TrailRenderer>();
            h.Trail.sharedMaterial = FireMaterials.Trail != null ? FireMaterials.Trail : Trail.sharedMaterial;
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

        Transform Sphere(Transform parent, string name, float size, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * size;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = material;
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
            Trail.emitting = boosting || ignite;
            Trail.colorGradient = ignite ? _fireGradient : _boostGradient;
            float flicker = Mathf.Sin(Time.time * 20f) * 0.15f;
            Trail.widthMultiplier = ignite ? (boosting ? 0.9f : 0.5f) + flicker : 0.45f;
            Trail.time = ignite ? (boosting ? 0.6f : 0.4f) : 0.3f;
            var emission = _embers.emission;
            emission.rateOverTime = ignite ? (boosting ? 90f : 35f) : 0f;

            if (BoardRenderer != null)
            {
                BoardRenderer.GetPropertyBlock(_mpb);
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 10f);
                _mpb.SetColor(EmissionId, Boost.IsUberState && !ignite ? new Color(0.4f, 1.2f, 2f) * pulse : Color.black);
                BoardRenderer.SetPropertyBlock(_mpb);
            }

            UpdateHands(ignite, boosting);
            UpdateLight(ignite, boosting);
        }

        // A single short-range point light makes the fire read against the snow; it fades rather than popping.
        void UpdateLight(bool ignite, bool boosting)
        {
            if (_fireLight == null) return;
            float flicker = 0.8f + 0.2f * Mathf.Sin(Time.time * 23f) + 0.1f * Mathf.Sin(Time.time * 41f);
            float target = ignite ? (boosting ? 3.2f : 1.8f) * flicker : 0f;
            _fireLight.intensity = Mathf.MoveTowards(_fireLight.intensity, target, Time.deltaTime * 12f);
            _fireLight.enabled = _fireLight.intensity > 0.01f;
            _fireLight.color = Color.Lerp(Core, Ember, 0.5f + 0.5f * Mathf.Sin(Time.time * 7f));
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
