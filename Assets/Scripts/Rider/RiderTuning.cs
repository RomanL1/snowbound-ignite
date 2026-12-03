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
        [Tooltip("Meltdown Caldera slush (MOUNTAINS.md): high drag, lower top speed, slightly more grip than powder.")]
        public SurfaceProfile Slush = new SurfaceProfile(1.45f, 0.78f, 1.05f);
        [Tooltip("Rails are spline-locked, so TurnGrip is unused.")]
        public SurfaceProfile Rail = new SurfaceProfile(0.15f, 1.05f, 1f);
        [Tooltip("How fast handling blends to a new surface (1/s). Avoids a hard step at surface edges.")]
        public float SurfaceBlendRate = 8f;

        [Header("Rider stats (GDD §4.1, DECISIONS D5.4)")]
        [Tooltip("Stat value that keeps the tuning above unchanged.")]
        public int StatNeutral = 5;
        [Tooltip("Multiplier change per stat point (0.02: stat 1 = 0.92x, stat 10 = 1.10x).")]
        public float StatStep = 0.02f;

        [Header("Air fantasy (D9.2)")]
        [Tooltip("Gravity while airborne (m/s²). Lower than the grounded stick force: big, floaty arcade air.")]
        public float AirGravity = 14f;
        [Tooltip("Pop speed of an uncharged ollie (m/s). Height scales with the square root of the charge multiplier.")]
        public float OllieSpeed = 8.5f;
        [Tooltip("Pop multiplier reached by a held charge at the sweet spot, and the cap when held past it.")]
        public float HeldPopMultiplier = 1.4f;
        [Tooltip("Pop multiplier for a release exactly on the sweet spot (Perfect Pop).")]
        public float PeakPopMultiplier = 2.2f;
        [Tooltip("Upward velocity multiplier when a rider leaves a kicker lip without an ollie, so L kickers launch big.")]
        public float KickerLaunchBoost = 1.12f;
        [Tooltip("Extra upward kick for an L kicker on top of KickerLaunchBoost (1.3 = 30%).")]
        public float KickerLaunchBoostL = 1.3f;
        [Tooltip("Metres either side of a kicker lip that count as a kicker launch.")]
        public float KickerLaunchWindow = 16f;
        [Tooltip("Minimum upward launch speed (m/s) off an L kicker, so a slow entry still gets 3–6 s of air.")]
        public float KickerMinLaunchL = 26f;
        [Tooltip("An L kicker launch must reach at least this many seconds of air (airtime check, D9.2).")]
        public float KickerAirSeconds = 3f;
        [Tooltip("Spin/flip rate ramp added per second while the stick is held in the air.")]
        public float AirRateRampPerSecond = 0.55f;
        [Tooltip("Cap on the spin/flip ramp multiplier (0.35 = up to +35% rate).")]
        public float AirRateRampMax = 0.35f;
        [Tooltip("Seconds of held stick before the spin/flip ramp starts.")]
        public float AirRateRampDelay = 0.12f;

        [Header("Perfect landing (D9.3)")]
        [Tooltip("Max board tilt (deg) off the ground normal for a Perfect Landing.")]
        public float PerfectLandingTilt = 15f;
        [Tooltip("Max board yaw (deg) off the travel direction for a Perfect Landing.")]
        public float PerfectLandingYaw = 15f;
        [Tooltip("Minimum airtime (s) for a Perfect Landing; ollie spam cannot farm it.")]
        public float PerfectLandingMinAir = 0.4f;
        [Tooltip("Boost (0..1) paid by a Perfect Landing.")]
        public float PerfectLandingBoost = 0.15f;

        [Header("Tweak feed (D9.5)")]
        [Tooltip("Points per second fed by a held tweaked grab, scaled by the grab's freshness.")]
        public float TweakFeedPointsPerSecond = 320f;
        [Tooltip("Boost (0..1) per second fed by a held tweaked grab, scaled by freshness.")]
        public float TweakFeedBoostPerSecond = 0.055f;

        [Header("Ground tricks (D9.6)")]
        [Tooltip("Points per second for riding a wall.")]
        public float WallRidePointsPerSecond = 700f;
        [Tooltip("Minimum seconds against a wall before it counts as a wall ride.")]
        public float WallRideMinTime = 0.25f;
        [Tooltip("Longest wall ride before it drops back onto the snow.")]
        public float WallRideMaxTime = 2f;

        [Header("IGNITE super state (D9.8)")]
        [Tooltip("Seconds of unlimited boost after landing a rider's full uber set.")]
        public float SuperStateDuration = 8f;
        [Tooltip("Extra top-speed multiplier while the super state runs (1.1 = +10%).")]
        public float SuperStateTopSpeed = 1.1f;

        [Header("Wipeout")]
        [Tooltip("Seconds down (fall, lie, sit up) before the rider recovers.")]
        public float WipeoutDuration = 1.6f;
        [Tooltip("Fraction of the current boost meter lost on a wipeout.")]
        public float BailBoostDrain = 0.3f;
        [Tooltip("Fraction of speed lost landing fully sideways (90 deg yaw). Scales with sin(yaw); straight or fakie loses none (D1.3).")]
        public float SidewaysLandingSpeedLoss = 0.4f;

        [Header("Freshness")]
        [Tooltip("Score factor for the Nth repeat of a trick name (index 0 = first time). The last entry is the floor.")]
        public float[] FreshnessTiers = { 1f, 0.6f, 0.3f, 0.1f };

        [Header("Boost meter (0..1; GDD amounts ÷ 100, see DECISIONS D2.4)")]
        [Tooltip("Meter at the start of a run.")]
        public float BoostStart = 0.5f;
        [Tooltip("Meter drained per second while boosting (GDD 16/s).")]
        public float BoostDrainPerSecond = 0.16f;
        [Tooltip("Flat refill per landed trick, scaled by freshness (DECISIONS D2.8). Plain jumps refill nothing.")]
        public float BoostPerTrick = 0.12f;
        [Tooltip("Extra refill per landed trick point (GDD 0.004 per point on the 0-100 scale).")]
        public float BoostPerTrickPoint = 0.00004f;
        [Tooltip("Cap on the total trick refill per landing, flat part included (GDD +45).")]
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
        [Tooltip("Seconds one uber takes: grab, feet out, trick, catch, feet back in (DECISIONS D10.3).")]
        public float UberDuration = 1.6f;
        public float UberMinHeight = 2f;

        [Header("Shove (GDD §4.2, DECISIONS D3.1-D3.5)")]
        [Tooltip("Max sideways distance (m) to a rival for a shove to connect.")]
        public float ShoveRangeLateral = 2.2f;
        [Tooltip("Max distance (m) ahead or behind for a shove to connect.")]
        public float ShoveRangeLongitudinal = 1.8f;
        [Tooltip("Max height difference (m) to a rival for a shove to connect (D12.1).")]
        public float ShoveRangeVertical = 1.6f;
        public float ShoveCooldown = 1f;
        [Tooltip("Seconds the shove button is held for a heavy knockdown (shoving while boosting is heavy at once).")]
        public float HeavyShoveHold = 0.3f;
        [Tooltip("Fraction of the victim's speed removed by any shove.")]
        public float ShoveSpeedSteal = 0.35f;
        [Tooltip("Fraction of the steal the attacker gains as speed.")]
        public float ShoveAttackerSpeedShare = 0.25f;
        [Tooltip("Sideways speed (m/s) a light shove gives the victim (about a 3.5 m push).")]
        public float LightShovePush = 6f;
        [Tooltip("Sideways speed (m/s) a heavy shove gives the victim.")]
        public float HeavyShovePush = 10f;
        [Tooltip("Chance a light shove forces a wipeout (D3.4).")]
        public float LightShoveBailChance = 0.2f;
        [Tooltip("Chance a heavy shove forces a wipeout (D3.4, D3.16).")]
        public float HeavyShoveBailChance = 0.5f;
        [Tooltip("Boost stolen by a light shove (GDD +10).")]
        public float BoostStealLight = 0.10f;
        [Tooltip("Boost stolen by a heavy shove (GDD +25).")]
        public float BoostStealHeavy = 0.25f;
        [Tooltip("Boost stolen by knocking down a Nemesis (GDD +50).")]
        public float BoostStealNemesis = 0.50f;
        [Tooltip("Banked points for knocking down a Nemesis (GDD 15,000, D3.10).")]
        public int NemesisKnockdownPoints = 15000;

        [Header("IGNITE aura")]
        [Tooltip("In IGNITE, boosting within this distance (m) of a rival knocks them aside (D3.17).")]
        public float IgniteAuraRange = 4f;
        [Tooltip("Chance an aura knock forces a wipeout (D3.17). The push is heavy-shove strength.")]
        public float IgniteAuraBailChance = 0.5f;
        [Tooltip("Seconds before the aura can knock the same rider again.")]
        public float IgniteAuraCooldown = 1f;

        [Header("Rival personality (D9.11)")]
        [Tooltip("Top-speed bonus a rival gains while well behind the player (rubber band).")]
        public float RubberBandCatchUp = 0.06f;
        [Tooltip("Top-speed penalty a rival carries while well ahead of the player.")]
        public float RubberBandDrop = 0.04f;
        [Tooltip("Course-distance gap (m) over which the rubber band reaches full strength.")]
        public float RubberBandRange = 250f;

        [Header("Game modes (GDD §5, DECISIONS D4.2-D4.5)")]
        [Tooltip("Race: seconds a missed checkpoint costs (fade out, reset to the gate, fade in).")]
        public float GateResetTime = 2f;
        [Tooltip("Race: speed (m/s) a rider leaves the missed gate with after the reset.")]
        public float GateResetSpeed = 15f;
        [Tooltip("Showoff: points per golden snowflake (GDD +5,000).")]
        public int SnowflakePoints = 5000;
        [Tooltip("Showoff: points lost per second past the target time (GDD 1,000).")]
        public int ShowoffOvertimePenalty = 1000;
        [Tooltip("Freeride: seconds to hold Restart to set the marker (a tap warps).")]
        public float MarkerHoldTime = 0.5f;

        [Header("Grudge (GDD §4.3, DECISIONS D3.6-D3.8)")]
        [Tooltip("Grudge (0-100) a victim gains against its attacker per light shove.")]
        public float GrudgeLight = 5f;
        [Tooltip("Grudge a victim gains against its attacker per heavy shove.")]
        public float GrudgeHeavy = 15f;
        [Tooltip("Grudge an attacker drops against the victim when it knocks them down (revenge).")]
        public float GrudgeRevenge = 10f;
        [Tooltip("Grudge at or above which an AI is Annoyed.")]
        public float AnnoyedGrudge = 30f;
        [Tooltip("Grudge at or above which an AI is a Nemesis.")]
        public float NemesisGrudge = 70f;
        [Tooltip("Extra top speed for a Nemesis AI while behind the player (GDD +5%).")]
        public float NemesisRubberBand = 0.05f;
        [Tooltip("Distance (m) within which a Nemesis AI goes for a heavy knockdown (GDD 3 m).")]
        public float NemesisKnockdownRange = 3f;
        [Tooltip("Distance (m) within which an Annoyed or Nemesis AI steers to intercept its target.")]
        public float HuntDistance = 25f;
        [Tooltip("Chance per second an AI shoves back at a rider that just shoved it, scaled by 0.5 + aggression (D3.15).")]
        public float DefensiveShoveRate = 1f;
        [Tooltip("Seconds after being shoved during which an AI may shove that rider back (D3.15).")]
        public float RetaliateWindow = 3f;
        [Tooltip("Chance per second an Annoyed AI shoves its target when in range.")]
        public float AnnoyedShoveRate = 1.2f;
        [Tooltip("Minimum seconds between trash-talk lines from one AI (D3.11).")]
        public float TrashTalkCooldown = 10f;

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
                case SurfaceType.Slush: return Slush;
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
