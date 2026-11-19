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

        [Header("Boost meter (0..1; GDD amounts ÷ 100, see DECISIONS D2.4)")]
        [Tooltip("Meter at the start of a run.")]
        public float BoostStart = 0.5f;
        [Tooltip("Meter drained per second while boosting (GDD 16/s).")]
        public float BoostDrainPerSecond = 0.16f;
        [Tooltip("Refill for a clean landing with no trick (GDD +10), only after PlainLandingMinAir of air.")]
        public float BoostPlainLanding = 0.10f;
        public float PlainLandingMinAir = 0.6f;
        [Tooltip("Refill per landed trick point (GDD 0.004 per point on the 0-100 scale).")]
        public float BoostPerTrickPoint = 0.00004f;
        [Tooltip("Cap on the trick refill per landing (GDD +45).")]
        public float BoostTrickMax = 0.45f;
        [Tooltip("Boost lost when bailing mid-uber.")]
        public float UberBailCost = 0.5f;
        [Tooltip("Seconds Uber State holds without an uber landing (DECISIONS D2.2). A full meter restarts the clock; bails and shoves end it at once.")]
        public float UberIdleTimeout = 15f;

        [Header("I-G-N-I-T-E letters")]
        [Tooltip("Permanent top-speed bonus per lit letter 1-5, for the rest of the run.")]
        public float LetterTopSpeedBonus = 0.02f;
        [Tooltip("Boost refill on the landing that lights letters 1-5 (GDD +35).")]
        public float LetterBoostRefill = 0.35f;

        [Header("Combo")]
        [Tooltip("Seconds without a new trick before the combo banks (DECISIONS D2.1). Bails and shoves lose it immediately.")]
        public float ComboWindow = 20f;
        public float MaxMultiplier = 5f;
        [Tooltip("Multiplier added per trick link (the first link adds nothing).")]
        public float MultiplierPerLink = 0.5f;
        [Tooltip("Multiplier added per grind link (GDD: +1x per rail transition).")]
        public float MultiplierPerGrind = 1f;
        [Tooltip("Distinct tricks in one combo that refresh older tricks by one freshness tier.")]
        public int FreshnessRefreshDistinct = 3;

        [Header("Trick points (GDD §3.1)")]
        [Tooltip("Rotation points by 180° step: 180, 360, 540, 720, 900+. Uses the larger of spin and flip.")]
        public int[] RotationPoints = { 500, 1200, 2200, 3500, 5000 };
        [Tooltip("Bonus for spin and flip in the same air (off-axis / rodeo / misty).")]
        public float OffAxisBonus = 0.5f;
        public float GrabPointsPerSecond = 800f;
        public float TweakedGrabPointsPerSecond = 1400f;
        public float MinGrabTime = 0.15f;
        public float GrindPointsPerSecond = 1000f;
        [Tooltip("Flatland manual points per second (not in GDD; DECISIONS Phase 2 interpretations).")]
        public float ManualPointsPerSecond = 500f;
        [Tooltip("Max seconds a manual holds the combo window before the balance runs out.")]
        public float ManualMaxTime = 3f;
        public float ManualMinTime = 0.3f;

        [Header("Uber tricks")]
        [Tooltip("Tier-1 uber base points (GDD 10,000).")]
        public int UberPoints = 10000;
        [Tooltip("Tier-2 Ignite Uber base points, IGNITE only (GDD 25,000).")]
        public int IgniteUberPoints = 25000;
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

        [Header("IGNITE aura")]
        [Tooltip("In IGNITE, boosting within this distance (m) of a rival knocks them aside.")]
        public float IgniteAuraRange = 1.5f;
        [Tooltip("Seconds before the aura can knock the same rider again.")]
        public float IgniteAuraCooldown = 1f;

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

        /// <summary>GDD rotation points for a spin/flip of <paramref name="degrees"/> (rounded to 180° steps).</summary>
        public int RotationPointsFor(int degrees)
        {
            int steps = degrees / 180;
            if (steps <= 0 || RotationPoints == null || RotationPoints.Length == 0) return 0;
            return RotationPoints[Mathf.Min(steps, RotationPoints.Length) - 1];
        }

        /// <summary>Score factor for a trick repeated <paramref name="repeats"/> times before (0 = first time).</summary>
        public float FreshnessFor(int repeats)
        {
            if (FreshnessTiers == null || FreshnessTiers.Length == 0) return 1f;
            return FreshnessTiers[Mathf.Clamp(repeats, 0, FreshnessTiers.Length - 1)];
        }
    }
}
