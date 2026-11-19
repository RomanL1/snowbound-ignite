using UnityEngine;

namespace Snowbound
{
    /// <summary>
    /// Single home for gameplay numbers: speeds (GDD §2), freshness (§3.2), boost, combo, trick points, shove and
    /// grudge. Systems read from here instead of hardcoding values. Speeds are authored in km/h, as in the GDD,
    /// and converted to m/s where used. Drag is derived from the speed targets so that terminal speed on
    /// <see cref="ReferenceSlopeDeg"/> matches the target. Assign the asset on BoardController, BoostManager,
    /// TrickSystem and RivalSystem; when none is assigned, the defaults below are used.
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

        [Header("Surfaces (GDD §1.2)")]
        public SurfaceProfile PackedSnow = new SurfaceProfile(1f, 1f, 1f);
        public SurfaceProfile Powder = new SurfaceProfile(1.35f, 0.82f, 1.15f);
        public SurfaceProfile Ice = new SurfaceProfile(0.45f, 1.12f, 0.55f);
        [Tooltip("Rails are spline-locked, so TurnGrip is unused.")]
        public SurfaceProfile Rail = new SurfaceProfile(0.15f, 1.05f, 1f);
        [Tooltip("How fast handling blends to a new surface (1/s). Avoids a hard step at surface edges.")]
        public float SurfaceBlendRate = 8f;

        [Header("Wipeout")]
        [Tooltip("Seconds of tumble before the rider recovers.")]
        public float WipeoutDuration = 1.6f;
        [Tooltip("Fraction of the current boost meter lost on a wipeout.")]
        public float BailBoostDrain = 0.3f;

        [Header("Freshness")]
        [Tooltip("Score factor for the Nth repeat of a trick name (index 0 = first time). The last entry is the floor.")]
        public float[] FreshnessTiers = { 1f, 0.6f, 0.3f, 0.1f };

        [Header("Boost meter (0..1)")]
        [Tooltip("Meter at the start of a run.")]
        public float BoostStart = 0.5f;
        [Tooltip("Meter drained per second while boosting.")]
        public float BoostDrainPerSecond = 0.28f;
        [Tooltip("Refill for a clean landing with no trick, when airtime exceeds PlainLandingMinAir.")]
        public float BoostPlainLanding = 0.03f;
        public float PlainLandingMinAir = 0.6f;
        [Tooltip("Trick refill = TrickBase + points / TrickPointsPerUnit, capped at TrickMax.")]
        public float BoostTrickBase = 0.06f;
        public float BoostTrickPointsPerUnit = 4000f;
        public float BoostTrickMax = 0.35f;
        [Tooltip("Grind refill = GrindBase + GrindPerSecond × grind time.")]
        public float BoostGrindBase = 0.05f;
        public float BoostGrindPerSecond = 0.1f;
        [Tooltip("Boost spent when an uber trick lands. Uber State holds anyway; this just competes with boosting.")]
        public float UberLandCost = 0.25f;
        [Tooltip("Boost lost when bailing mid-uber.")]
        public float UberBailCost = 0.5f;
        [Tooltip("Seconds Uber State holds without an uber landing or a full meter. Bails and shoves end it at once.")]
        public float UberIdleTimeout = 5f;

        [Header("Combo")]
        [Tooltip("Seconds without a new trick before the combo banks. Bails and shoves lose it immediately.")]
        public float ComboWindow = 20f;
        public float MaxMultiplier = 5f;
        public float MultiplierPerLink = 0.5f;

        [Header("Trick points")]
        public int SpinPointsPer180 = 150;
        public int FlipPoints = 500;
        public int GrabBasePoints = 200;
        public float GrabPointsPerSecond = 300f;
        public float MinGrabTime = 0.15f;
        public float AirtimePointsPerSecond = 100f;
        public int GrindBasePoints = 150;
        public float GrindPointsPerSecond = 450f;

        [Header("Uber tricks")]
        public int UberPoints = 2500;
        public float UberDuration = 0.75f;
        public float UberMinHeight = 2f;

        [Header("Shove")]
        public float ShoveRange = 3.2f;
        public float ShoveCooldown = 1f;
        [Tooltip("Fraction of the victim's speed removed by a shove.")]
        public float ShoveSpeedSteal = 0.35f;
        [Tooltip("Fraction of the steal the attacker gains as speed.")]
        public float ShoveAttackerSpeedShare = 0.25f;
        public float BoostShove = 0.08f;

        [Header("Grudge (AI)")]
        [Tooltip("AI aggression added per recorded grudge against the player.")]
        public float AggressionPerGrudge = 0.2f;
        [Tooltip("Aggression at or above which the AI steers to intercept the player's line.")]
        public float HuntAggression = 0.5f;
        [Tooltip("Distance (m) within which a hunting AI intercepts the player.")]
        public float HuntDistance = 25f;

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

        public SurfaceProfile Profile(SurfaceType type)
        {
            switch (type)
            {
                case SurfaceType.Powder: return Powder;
                case SurfaceType.Ice: return Ice;
                case SurfaceType.Rail: return Rail;
                default: return PackedSnow;
            }
        }

        /// <summary>Score factor for a trick repeated <paramref name="repeats"/> times before (0 = first time).</summary>
        public float FreshnessFor(int repeats)
        {
            if (FreshnessTiers == null || FreshnessTiers.Length == 0) return 1f;
            return FreshnessTiers[Mathf.Clamp(repeats, 0, FreshnessTiers.Length - 1)];
        }
    }
}
