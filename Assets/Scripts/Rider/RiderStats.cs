using System;
using UnityEngine;

namespace Snowbound
{
    /// <summary>Four rider stats as points (GDD §4.1).</summary>
    [Serializable]
    public struct StatLine
    {
        public int Speed, Edging, Trick, Toughness;

        public StatLine(int speed, int edging, int trick, int toughness)
        {
            Speed = speed;
            Edging = edging;
            Trick = trick;
            Toughness = toughness;
        }

        public static StatLine operator +(StatLine a, StatLine b) =>
            new StatLine(a.Speed + b.Speed, a.Edging + b.Edging, a.Trick + b.Trick, a.Toughness + b.Toughness);

        public StatLine Clamped(int min, int max) => new StatLine(
            Mathf.Clamp(Speed, min, max), Mathf.Clamp(Edging, min, max), Mathf.Clamp(Trick, min, max), Mathf.Clamp(Toughness, min, max));

        public override string ToString() => $"SPD {Speed} EDG {Edging} TRK {Trick} TGH {Toughness}";
    }

    /// <summary>
    /// The one place stat points become handling multipliers (DECISIONS D5.4, D5.5). Multiplier = 1 + (stat - neutral)
    /// × step, so stat 5 keeps today's tuning and 1..10 spans 0.92..1.10 with the default 0.02 step.
    /// <list type="bullet">
    /// <item>Speed: every top speed and boost acceleration.</item>
    /// <item>Edging: turn rate, edge grip (carve radius, ice grip) and the Perfect Pop window (ollie stability).</item>
    /// <item>Trick: spin/flip rate; uber duration is divided by it.</item>
    /// <item>Toughness: <see cref="Resist"/> scales shove push taken, shove bail chance and wipeout time.</item>
    /// </list>
    /// </summary>
    public readonly struct RiderStats
    {
        public readonly StatLine Points;
        public readonly float Speed, Edging, Trick, Toughness;

        /// <summary>Inverse toughness: lower is tougher (push, bail chance and wipeout time taken).</summary>
        public float Resist => Mathf.Max(0.1f, 2f - Toughness);

        public static readonly RiderStats Neutral = new RiderStats(new StatLine(5, 5, 5, 5), 1f, 1f, 1f, 1f);

        RiderStats(StatLine points, float speed, float edging, float trick, float toughness)
        {
            Points = points;
            Speed = speed;
            Edging = edging;
            Trick = trick;
            Toughness = toughness;
        }

        public static float Multiplier(int stat, RiderTuning t) => 1f + (stat - t.StatNeutral) * t.StatStep;

        /// <summary>Rider stats plus board points, clamped to 1-10, then mapped to multipliers.</summary>
        public static RiderStats From(StatLine rider, StatLine board, RiderTuning t)
        {
            var p = (rider + board).Clamped(1, 10);
            return new RiderStats(p, Multiplier(p.Speed, t), Multiplier(p.Edging, t), Multiplier(p.Trick, t), Multiplier(p.Toughness, t));
        }

        public static RiderStats From(RiderDef rider, BoardDef board, RiderTuning t) =>
            rider == null ? Neutral : From(rider.Stats, board != null ? board.Delta : default, t);

        /// <summary>D9.16: career attribute points bought on top of the rider and board stats.</summary>
        public static RiderStats From(RiderDef rider, BoardDef board, RiderTuning t, SaveData save) =>
            rider == null ? Neutral : From(rider.Stats + Progression.Upgrades(save), board != null ? board.Delta : default, t);
    }
}
