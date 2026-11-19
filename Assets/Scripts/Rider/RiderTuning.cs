using UnityEngine;

namespace Snowbound
{
    /// <summary>
    /// Rider tuning numbers from the GDD (§2 speeds, §3.2 freshness). Speeds are authored in km/h, as in the GDD,
    /// and converted to m/s where used. Drag is derived from the speed targets so that terminal speed on
    /// <see cref="ReferenceSlopeDeg"/> matches the target. Assign the asset on BoardController and TrickSystem;
    /// when none is assigned, the defaults below (the GDD values) are used.
    /// </summary>
    [CreateAssetMenu(fileName = "RiderTuning", menuName = "Snowbound/Rider Tuning")]
    public class RiderTuning : ScriptableObject
    {
        static RiderTuning _defaults;

        [Header("Top speeds (km/h)")]
        [Tooltip("Terminal speed with no tuck, on the reference slope.")]
        public float CruiseKmh = 75f;
        [Tooltip("Terminal speed while tucking. Highest speed without boost.")]
        public float TuckKmh = 105f;
        [Tooltip("Top speed while boosting.")]
        public float BoostKmh = 135f;
        [Tooltip("Top speed in IGNITE mode.")]
        public float IgniteKmh = 155f;
        [Tooltip("Slope (degrees) the speed targets are defined on. Drag coefficients are derived from it.")]
        public float ReferenceSlopeDeg = 15f;

        [Header("Freshness")]
        [Tooltip("Score factor for the Nth repeat of a trick name (index 0 = first time). The last entry is the floor.")]
        public float[] FreshnessTiers = { 1f, 0.6f, 0.3f, 0.1f };

        /// <summary>Asset if assigned, otherwise shared GDD defaults.</summary>
        public static RiderTuning OrDefault(RiderTuning asset)
        {
            if (asset != null) return asset;
            if (_defaults == null) _defaults = CreateInstance<RiderTuning>();
            return _defaults;
        }

        /// <summary>Quadratic drag coefficient k (accel = -k v²) whose terminal speed on the reference slope is topKmh.</summary>
        public float DragFor(float topKmh, float gravity)
        {
            float topMs = Mathf.Max(0.1f, topKmh / 3.6f);
            return gravity * Mathf.Sin(ReferenceSlopeDeg * Mathf.Deg2Rad) / (topMs * topMs);
        }

        /// <summary>Score factor for a trick repeated <paramref name="repeats"/> times before (0 = first time).</summary>
        public float FreshnessFor(int repeats)
        {
            if (FreshnessTiers == null || FreshnessTiers.Length == 0) return 1f;
            return FreshnessTiers[Mathf.Clamp(repeats, 0, FreshnessTiers.Length - 1)];
        }
    }
}
