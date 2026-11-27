using UnityEngine;

namespace Snowbound
{
    /// <summary>Which scenery set a mountain uses (D7.3). Summit is the original bank/forest/peaks pass.</summary>
    public enum MountainStyle { Summit, Glacier, Neon, Caldera }

    /// <summary>
    /// One mountain's look (D7.3, D7.4): lighting mood, sky, fog and the scenery palette. The greybox builder bakes the
    /// lighting, sky and fog into each track scene; <see cref="MountainScenery"/> reads the palette at load time.
    /// Assets live in Assets/Settings/Themes and are the source of truth once created (tune them in the Inspector, then
    /// rebuild the scenes).
    /// </summary>
    [CreateAssetMenu(menuName = "Snowbound/Mountain Theme")]
    public class MountainTheme : ScriptableObject
    {
        [Header("Identity")]
        public MountainStyle Style = MountainStyle.Summit;

        [Header("Sun")]
        public Vector3 SunEuler = new Vector3(52f, -30f, 0f);
        public Color SunColor = new Color(1f, 0.97f, 0.9f);
        public float SunIntensity = 1.7f;

        [Header("Sky")]
        public Color SkyTop = new Color(0.18f, 0.42f, 0.88f);
        public Color SkyHorizon = new Color(0.78f, 0.88f, 1f);
        public Color SkyBelow = new Color(0.78f, 0.85f, 0.95f);
        [Range(0f, 1f)] public float CloudAmount = 0.3f;
        public Color CloudColor = Color.white;

        [Header("Fog and ambient")]
        public Color FogColor = new Color(0.8f, 0.88f, 0.98f);
        public float FogDensity = 0.0022f;
        public Color AmbientSky = new Color(0.55f, 0.66f, 0.9f);
        public Color AmbientEquator = new Color(0.62f, 0.68f, 0.8f);
        public Color AmbientGround = new Color(0.45f, 0.48f, 0.6f);

        [Header("Palette")]
        public Color Snow = new Color(0.93f, 0.95f, 0.99f);
        public Color SnowShade = new Color(0.45f, 0.56f, 0.88f);
        [Tooltip("Glacier ice and cave light. Used by the Glacier cave shells and seracs.")]
        public Color Ice = new Color(0.55f, 0.82f, 1f);
        public Color Rock = new Color(0.36f, 0.37f, 0.45f);
        public Color PineNeedles = new Color(0.07f, 0.27f, 0.2f);
        public Color PineSnow = new Color(0.9f, 0.94f, 1f);
        public Color Trunk = new Color(0.33f, 0.22f, 0.15f);
        [Tooltip("Neon Timberline magenta (string lights, signs, rail edges).")]
        public Color Neon = new Color(1f, 0.25f, 0.64f);
        [Tooltip("Neon Timberline electric cyan.")]
        public Color NeonAlt = new Color(0.25f, 0.91f, 1f);
        [Tooltip("Warm cabin / lodge amber.")]
        public Color Warm = new Color(1f, 0.7f, 0.37f);
        [Tooltip("Meltdown Caldera lava.")]
        public Color Lava = new Color(1f, 0.42f, 0.12f);
        [Tooltip("Meltdown Caldera hot ember.")]
        public Color LavaHot = new Color(1f, 0.82f, 0.35f);
        [Tooltip("Meltdown Caldera ash.")]
        public Color Ash = new Color(0.29f, 0.27f, 0.28f);
        [Tooltip("Meltdown Caldera steam.")]
        public Color Steam = new Color(1f, 0.95f, 0.9f);

        [Header("Scenery")]
        [Tooltip("Bank trees per side, across the whole slope.")]
        public int ForestTrees = 1500;
        [Tooltip("Height of the outer ridges at their peak (metres above the slope).")]
        public float RidgeHeight = 280f;
        public int DistantPeaks = 16;
        public float PeakHeightMin = 380f, PeakHeightMax = 760f;
    }
}
