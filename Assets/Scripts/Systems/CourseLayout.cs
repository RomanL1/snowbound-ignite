using System;
using UnityEngine;

namespace Snowbound
{
    public enum Medal { None, Bronze, Silver, Gold }

    /// <summary>
    /// Per-course content and rules: Race checkpoint gates, Showoff multiplier rings and golden snowflakes, Showoff medal
    /// thresholds and target time (GDD §5.2-5.3, DECISIONS D4.2-D4.4). Positions are in the course frame
    /// (<see cref="CourseInfo"/>: local +Z downhill, X across, Y up from the slab). <see cref="CourseContent"/> spawns it.
    /// </summary>
    [CreateAssetMenu(menuName = "Snowbound/Course Layout")]
    public class CourseLayout : ScriptableObject
    {
        [Serializable]
        public struct Gate
        {
            public float Z, X, Width;
        }

        [Serializable]
        public struct Ring
        {
            public float Z, X, Height, Radius;
            public int Multiplier;
        }

        [Serializable]
        public struct Snowflake
        {
            public float Z, X, Height;
        }

        [Header("Race (D4.4)")]
        public Gate[] Gates = new Gate[0];

        [Header("Showoff (D4.2, D4.3)")]
        public Ring[] Rings = new Ring[0];
        public Snowflake[] Snowflakes = new Snowflake[0];
        public int ShowoffBronze = 100000;
        public int ShowoffSilver = 200000;
        public int ShowoffGold = 400000;
        [Tooltip("Seconds; finishing later costs ShowoffOvertimePenalty points per second (RiderTuning).")]
        public float ShowoffTargetTime = 75f;

        public Medal MedalFor(int score) =>
            score >= ShowoffGold ? Medal.Gold : score >= ShowoffSilver ? Medal.Silver : score >= ShowoffBronze ? Medal.Bronze : Medal.None;

        /// <summary>Next threshold above <paramref name="score"/>, or Gold once Gold is reached.</summary>
        public int NextTarget(int score) => score < ShowoffBronze ? ShowoffBronze : score < ShowoffSilver ? ShowoffSilver : ShowoffGold;
    }
}
