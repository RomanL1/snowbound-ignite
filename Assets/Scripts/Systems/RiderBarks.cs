using System.Collections.Generic;

namespace Snowbound
{
    /// <summary>
    /// D9.11: original per-rider trash-talk barks. Each rider has an Annoyed and a Nemesis set; the AI picks one
    /// when its grudge tier fires. Kept out of the RiderDef assets so the lines are one reviewable table.
    /// </summary>
    public static class RiderBarks
    {
        static readonly Dictionary<string, string[]> Annoyed = new Dictionary<string, string[]>
        {
            ["Kaito"] = new[] { "Stay off my tail, spark.", "That line was mine.", "You call that a carve?" },
            ["Mira"] = new[] { "Green means go, not grab.", "I saw that coming.", "Smooth is faster." },
            ["Jax"] = new[] { "Mind the paint, kid.", "That all you got?", "I lean, you learn." },
            ["Sora"] = new[] { "Cool your edges.", "The sky is mine.", "Too slow on the takeoff." },
            ["Rook"] = new[] { "Keep your distance.", "This hill bites back.", "You bumped the wrong rock." },
            ["Nova"] = new[] { "Watch the spin.", "That was cute.", "Try keeping up." },
            ["Blaze"] = new[] { "Feel the burn?", "My line is fire.", "Catch me if you can." },
            ["Frost"] = new[] { "Chill out.", "Cold shoulder, huh?", "You are on thin ice." },
            ["Volt"] = new[] { "Shocking, right?", "Stay grounded.", "I run this circuit." },
            ["Onyx"] = new[] { "Darkness suits you.", "You blink, you lose.", "Nothing personal." },
        };

        static readonly Dictionary<string, string[]> Nemesis = new Dictionary<string, string[]>
        {
            ["Kaito"] = new[] { "This ends at the finish.", "No more warnings.", "I remember every shove." },
            ["Mira"] = new[] { "You made this personal.", "Now I take the line.", "Every gate, every metre." },
            ["Jax"] = new[] { "You want a fight?", "I will bury that board.", "Round two, right now." },
            ["Sora"] = new[] { "The wind says payback.", "I am done being nice.", "High line is closed." },
            ["Rook"] = new[] { "You woke the mountain.", "It is on.", "No more free passes." },
            ["Nova"] = new[] { "Supernova time.", "You asked for this.", "Watch the sky fall." },
            ["Blaze"] = new[] { "Burn with me.", "You lit the fuse.", "No brakes now." },
            ["Frost"] = new[] { "Absolute zero.", "I will freeze that line.", "Cold revenge." },
            ["Volt"] = new[] { "Full voltage.", "You are grounded.", "Blow a fuse." },
            ["Onyx"] = new[] { "Event horizon.", "No way back.", "I own the dark." },
        };

        static readonly string[] FallbackAnnoyed = { "Watch your line!", "That rail's mine.", "Nice try." };
        static readonly string[] FallbackNemesis = { "You're going down!", "Remember me?", "Payback time." };

        public static string Line(string riderId, GrudgeTier tier)
        {
            var table = tier == GrudgeTier.Nemesis ? Nemesis : Annoyed;
            var lines = table.TryGetValue(riderId ?? "", out var set) ? set
                : tier == GrudgeTier.Nemesis ? FallbackNemesis : FallbackAnnoyed;
            return lines[UnityEngine.Random.Range(0, lines.Length)];
        }

        /// <summary>Every roster rider has both bark sets (D9.11 check).</summary>
        public static bool HasAll(IEnumerable<RiderDef> riders)
        {
            foreach (var r in riders)
                if (r == null || !Annoyed.ContainsKey(r.Id) || !Nemesis.ContainsKey(r.Id)) return false;
            return true;
        }
    }
}
