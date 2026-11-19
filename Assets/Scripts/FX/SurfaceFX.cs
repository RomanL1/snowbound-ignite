using UnityEngine;

namespace Snowbound
{
    /// <summary>
    /// Placeholder surface spray (GDD §1.2): white spray on packed snow, a heavy plume in powder, cyan sparks on ice,
    /// yellow sparks on rails. One runtime-built particle system whose look follows <see cref="BoardController.Surface"/>.
    /// Real VFX replace this in Phase 6.
    /// </summary>
    public class SurfaceFX : MonoBehaviour
    {
        public BoardController Board;
        [Tooltip("Unlit material for the particles (greybox uses the trail material).")]
        public Material Material;

        struct Look
        {
            public Color Color;
            public float Rate, Size, Speed, Life, Gravity;
            public Look(Color c, float rate, float size, float speed, float life, float gravity)
            { Color = c; Rate = rate; Size = size; Speed = speed; Life = life; Gravity = gravity; }
        }

        static readonly Look Packed = new Look(new Color(1f, 1f, 1f, 0.8f), 25f, 0.18f, 2.5f, 0.45f, 0.6f);
        static readonly Look Powder = new Look(new Color(1f, 1f, 1f, 0.9f), 90f, 0.4f, 4f, 0.9f, 0.25f);
        static readonly Look Ice = new Look(new Color(0.6f, 0.9f, 1f, 1f), 60f, 0.06f, 6f, 0.3f, 1f);
        static readonly Look Rail = new Look(new Color(1f, 0.8f, 0.25f, 1f), 80f, 0.05f, 5f, 0.25f, 1.2f);

        ParticleSystem _ps;

        void Awake()
        {
            if (Board == null) Board = GetComponent<BoardController>();
            var go = new GameObject("SurfaceFX");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, -0.35f, -0.6f);
            _ps = go.AddComponent<ParticleSystem>();
            _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = _ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 300;
            main.playOnAwake = false;
            var shape = _ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 35f;
            shape.radius = 0.15f;
            shape.rotation = new Vector3(-150f, 0f, 0f); // backward and up, away from the board
            var r = go.GetComponent<ParticleSystemRenderer>();
            if (Material != null) r.sharedMaterial = Material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            _ps.Play();
        }

        void Update()
        {
            if (Board == null || _ps == null) return;
            bool grinding = Board.State == RiderState.Grinding;
            bool active = (Board.State == RiderState.Grounded || grinding) && Board.Speed > 4f && !Board.IsFrozen;
            Look look = grinding ? Rail : Board.Surface == SurfaceType.Powder ? Powder : Board.Surface == SurfaceType.Ice ? Ice : Packed;

            float speed01 = Mathf.Clamp01(Board.Speed / Mathf.Max(1f, Board.MaxSpeed));
            float carve = Board.IsBraking ? 2f : 1f + Mathf.Abs(Board.CurrentInput.Move.x);

            var main = _ps.main;
            main.startColor = look.Color;
            main.startSize = new ParticleSystem.MinMaxCurve(look.Size * 0.6f, look.Size * 1.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(look.Speed * 0.5f, look.Speed);
            main.startLifetime = look.Life;
            main.gravityModifier = look.Gravity;
            var emission = _ps.emission;
            emission.rateOverTime = active ? look.Rate * speed01 * carve : 0f;
        }
    }
}
