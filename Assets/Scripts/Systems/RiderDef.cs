using UnityEngine;

namespace Snowbound
{
    /// <summary>
    /// A roster rider (GDD §4.1, DECISIONS D5.2-D5.6): four 1-10 stats, per-rider uber names and AI personality.
    /// </summary>
    [CreateAssetMenu(menuName = "Snowbound/Rider")]
    public class RiderDef : ScriptableObject
    {
        public string Id;
        public string DisplayName;
        public Color Color = Color.white;

        [Header("Stats (1-10, 5 = baseline tuning)")]
        [Range(1, 10)] public int Speed = 5;
        [Range(1, 10)] public int Edging = 5;
        [Range(1, 10)] public int Trick = 5;
        [Range(1, 10)] public int Toughness = 5;

        [Header("Ubers (D5.6)")]
        [Tooltip("Tier-1 uber names, used in turn.")]
        public string[] UberNames = { "Supernova Spin", "Phoenix Flip", "Comet Tail" };
        [Tooltip("Signature Tier-2 Ignite Uber.")]
        public string IgniteUberName = "Ignite Overdrive";

        [Header("AI personality")]
        [Range(0, 1)] public float Skill = 0.6f;
        [Range(0, 1)] public float Aggression = 0.3f;

        [Header("Unlock (D5.2, D5.9)")]
        [Tooltip("-1 = starting rider. N = rival challenger unlocked by Gold on every track of tier N (0-based).")]
        public int ChallengerTier = -1;

        public bool IsStarter => ChallengerTier < 0;
        public StatLine Stats => new StatLine(Speed, Edging, Trick, Toughness);
    }
}
