using System.Collections.Generic;
using UnityEngine;

namespace Snowbound
{
    /// <summary>
    /// World Circuit rules over <see cref="GameData"/> and the save (GDD §5.1, DECISIONS D5.2, D5.5, D5.7, D5.9):
    /// <list type="bullet">
    /// <item>Bronze on a track unlocks the next track in its tier.</item>
    /// <item>A tier opens once every track of the previous tier has Bronze.</item>
    /// <item>Gold on every track of a tier pays its board and its rival challenger.</item>
    /// <item>A challenger first races in the next tier; finishing ahead of them makes them playable. The last tier's
    /// challenger has no next tier and is playable at once.</item>
    /// </list>
    /// Only best medals and beaten challengers are stored; every unlock is derived from them.
    /// </summary>
    public static class Progression
    {
        /// <summary>Unlock messages waiting for the front end (also shown on the results screen).</summary>
        public static readonly List<string> Pending = new List<string>();

        public static Medal Best(SaveData s, string trackId) => s.Record(trackId)?.Medal ?? Medal.None;

        public static bool TierOpen(GameData g, SaveData s, int tier)
        {
            if (tier <= 0) return true;
            if (tier >= g.Tiers.Length) return false;
            foreach (var t in g.Tiers[tier - 1].Tracks) if (Best(s, t.Id) < Medal.Bronze) return false;
            return true;
        }

        public static bool TrackOpen(GameData g, SaveData s, int tier, int index)
        {
            if (!TierOpen(g, s, tier)) return false;
            return index <= 0 || Best(s, g.Tiers[tier].Tracks[index - 1].Id) >= Medal.Bronze;
        }

        public static bool TierGold(GameData g, SaveData s, int tier)
        {
            if (tier < 0 || tier >= g.Tiers.Length || g.Tiers[tier].Tracks.Length == 0) return false;
            foreach (var t in g.Tiers[tier].Tracks) if (Best(s, t.Id) < Medal.Gold) return false;
            return true;
        }

        public static bool BoardOwned(GameData g, SaveData s, BoardDef b) => b != null && (b.IsStarter || TierGold(g, s, b.RewardTier));

        /// <summary>A challenger is in the field once its tier is Gold (it races in the next tier).</summary>
        public static bool ChallengerActive(GameData g, SaveData s, RiderDef r) => r != null && !r.IsStarter && TierGold(g, s, r.ChallengerTier);

        public static bool RiderPlayable(GameData g, SaveData s, RiderDef r)
        {
            if (r == null) return false;
            if (r.IsStarter) return true;
            if (!ChallengerActive(g, s, r)) return false;
            return s.BeatenChallengers.Contains(r.Id) || r.ChallengerTier >= g.Tiers.Length - 1;
        }

        public static int CircuitPoints(GameData g, SaveData s, int perMedal)
        {
            int p = 0;
            foreach (var t in g.Tiers)
                foreach (var tr in t.Tracks) p += (int)Best(s, tr.Id) * perMedal;
            return p;
        }

        /// <summary>
        /// The <paramref name="count"/> AI opponents for a race on <paramref name="tier"/>: challengers who debut in this
        /// tier first, then the starting riders, then any other unlocked challengers. Never the player's own rider.
        /// </summary>
        public static List<RiderDef> Opponents(GameData g, SaveData s, int tier, RiderDef player, int count)
        {
            var list = new List<RiderDef>();
            void Add(RiderDef r) { if (r != null && r != player && !list.Contains(r) && list.Count < count) list.Add(r); }
            foreach (var r in g.Riders) if (ChallengerActive(g, s, r) && r.ChallengerTier == tier - 1) Add(r);
            foreach (var r in g.Riders) if (r != null && r.IsStarter) Add(r);
            foreach (var r in g.Riders) if (ChallengerActive(g, s, r)) Add(r);
            return list;
        }

        /// <summary>Challengers in a race on <paramref name="tier"/> who are not yet playable (finish ahead of them).</summary>
        public static bool IsDebutChallenger(GameData g, SaveData s, RiderDef r, int tier) =>
            r != null && ChallengerActive(g, s, r) && r.ChallengerTier == tier - 1 && !RiderPlayable(g, s, r);

        /// <summary>
        /// Stores a finished World Circuit event and returns what it unlocked. <paramref name="beaten"/> = rider ids
        /// still on the course when the player finished (Race only).
        /// </summary>
        public static List<string> Record(GameData g, SaveData s, string trackId, Medal medal, int score, float time, IEnumerable<string> beaten)
        {
            var before = Snapshot(g, s);

            var rec = s.Record(trackId);
            if (rec == null) s.Tracks.Add(rec = new TrackRecord { Id = trackId, Time = float.MaxValue });
            var extra = new List<string>();
            if (medal > rec.Medal)
            {
                int gain = medal switch { Medal.Bronze => 1, Medal.Silver => 2, Medal.Gold => 3, _ => 0 };
                s.AttributePoints += gain;
                if (gain > 0) extra.Add($"ATTRIBUTE POINTS +{gain}");
                rec.Medal = medal;
            }
            if (score > rec.Score) rec.Score = score;
            if (time > 0f && time < rec.Time) rec.Time = time;

            g.Track(trackId, out int tier, out _);
            // D9.16: Gold on this event unlocks the tier's outfit at once (per-event, not all-three). The id fallback
            // keeps the rule alive even if Resources/Outfits failed to load in a stripped build.
            if (medal == Medal.Gold)
            {
                string fallback = tier == 0 ? "neon" : tier == 1 ? "gold" : null;
                if (fallback != null && !s.UnlockedOutfits.Contains(fallback)) s.UnlockedOutfits.Add(fallback);
                foreach (var o in Outfits.All)
                    if (o != null && o.RewardTier == tier && !s.UnlockedOutfits.Contains(o.Id))
                        s.UnlockedOutfits.Add(o.Id);
                int beforeOutfits = before.Count;
                if (s.UnlockedOutfits.Count > 0)
                    extra.Add($"OUTFIT UNLOCKED: {(fallback ?? s.UnlockedOutfits[s.UnlockedOutfits.Count - 1]).ToUpper()}");
            }
            if (beaten != null)
                foreach (var id in beaten)
                {
                    var r = g.Rider(id);
                    if (IsDebutChallenger(g, s, r, tier) && !s.BeatenChallengers.Contains(id)) s.BeatenChallengers.Add(id);
                }

            var after = Snapshot(g, s);
            var news = new List<string>(extra);
            foreach (var item in after) if (!before.Contains(item) && !news.Contains(item)) news.Add(item);
            Pending.AddRange(news);
            return news;
        }

        /// <summary>D9.16: spend one earned attribute point on a stat (0 speed, 1 edging, 2 trick, 3 toughness).</summary>
        public static bool SpendAttributePoint(SaveData s, int stat)
        {
            if (s == null || s.AttributePoints <= 0) return false;
            s.AttributePoints--;
            switch (stat)
            {
                case 0: s.SpentSpeed++; break;
                case 1: s.SpentEdging++; break;
                case 2: s.SpentTrick++; break;
                default: s.SpentToughness++; break;
            }
            return true;
        }

        public static StatLine Upgrades(SaveData s) => s == null ? default : new StatLine(s.SpentSpeed, s.SpentEdging, s.SpentTrick, s.SpentToughness);

        /// <summary>Every unlock currently held, as display lines (diffed by <see cref="Record"/>).</summary>
        static HashSet<string> Snapshot(GameData g, SaveData s)
        {
            var set = new HashSet<string>();
            for (int t = 0; t < g.Tiers.Length; t++)
            {
                var tier = g.Tiers[t];
                if (t > 0 && TierOpen(g, s, t)) set.Add($"TIER {t + 1} OPEN: {tier.Name.ToUpper()}");
                for (int i = 1; i < tier.Tracks.Length; i++)
                    if (TrackOpen(g, s, t, i)) set.Add($"NEW TRACK: {tier.Tracks[i].Name.ToUpper()}");
            }
            foreach (var b in g.Boards)
                if (b != null && !b.IsStarter && BoardOwned(g, s, b)) set.Add($"BOARD UNLOCKED: {b.DisplayName.ToUpper()}");
            foreach (var o in Outfits.All)
                if (o != null && o.RewardTier >= 0 && Outfits.Owned(g, s, o))
                    set.Add($"OUTFIT UNLOCKED: {o.DisplayName.ToUpper()}");
            foreach (var r in g.Riders)
            {
                if (r == null || r.IsStarter) continue;
                if (RiderPlayable(g, s, r)) set.Add($"RIDER UNLOCKED: {r.DisplayName.ToUpper()}");
                else if (ChallengerActive(g, s, r))
                {
                    int debut = Mathf.Min(r.ChallengerTier + 1, g.Tiers.Length - 1);
                    set.Add($"RIVAL CHALLENGER: {r.DisplayName.ToUpper()} JOINS {g.Tiers[debut].Name.ToUpper()}");
                }
            }
            return set;
        }
    }
}
