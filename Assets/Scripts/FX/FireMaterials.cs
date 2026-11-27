using UnityEngine;

namespace Snowbound
{
    /// <summary>
    /// The Phase 7 fire materials (D6.9, D7.1), loaded once from Resources so the shader is always included in a
    /// player build. Trail, particle and glow share Snowbound/Fire modes; the HUD uses Snowbound/UIFire. If an
    /// asset is missing we return null and the caller keeps its greybox material.
    /// </summary>
    public static class FireMaterials
    {
        static Material _trail, _particle, _glow, _ui;
        static bool _warned;

        public static Material Trail => Load(ref _trail, "FX/FireTrail");
        public static Material Particle => Load(ref _particle, "FX/FireParticle");
        public static Material Glow => Load(ref _glow, "FX/FireGlow");
        public static Material UI => Load(ref _ui, "FX/FireUI");

        /// <summary>All four materials loaded and pointing at the fire shaders.</summary>
        public static bool Ready =>
            Has(Trail, "Snowbound/Fire") && Has(Particle, "Snowbound/Fire")
            && Has(Glow, "Snowbound/Fire") && Has(UI, "Snowbound/UIFire");

        static bool Has(Material m, string shader) => m != null && m.shader != null && m.shader.name == shader;

        static Material Load(ref Material slot, string path)
        {
            if (slot != null) return slot;
            slot = Resources.Load<Material>(path);
            if (slot == null && !_warned)
            {
                _warned = true;
                Debug.LogWarning($"[FIRE] missing Resources/{path}; keeping the greybox material.");
            }
            return slot;
        }
    }
}
