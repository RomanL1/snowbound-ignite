using UnityEngine;

namespace Snowbound
{
    /// <summary>A snowboard: stat points added to the rider's stats (DECISIONS D5.5).</summary>
    [CreateAssetMenu(menuName = "Snowbound/Board")]
    public class BoardDef : ScriptableObject
    {
        public string Id;
        public string DisplayName;
        public Color Color = new Color(0.1f, 0.85f, 0.95f);

        [Header("Stat points (added, then clamped to 1-10)")]
        public int Speed;
        public int Edging;
        public int Trick;
        public int Toughness;

        [Tooltip("-1 = starter board. N = reward for Gold on every track of tier N (0-based).")]
        public int RewardTier = -1;

        public bool IsStarter => RewardTier < 0;
        public StatLine Delta => new StatLine(Speed, Edging, Trick, Toughness);
    }
}
