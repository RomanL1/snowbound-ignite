using System;
using System.Collections.Generic;
using UnityEngine;

namespace Snowbound
{
    public enum GrudgeTier { Neutral, Annoyed, Nemesis }

    /// <summary>
    /// Persistent grudge (0-100) that one rider holds against another (GDD §4.3, DECISIONS D3.6-D3.9). Stored in the
    /// <see cref="SaveGame"/> file; this class keeps a lookup table over it.
    /// </summary>
    public static class GrudgeStore
    {
        public const float Max = 100f;

        /// <summary>False = in-memory only, starting empty (harness runs must not read or write the player's save).</summary>
        public static bool Persist
        {
            get => SaveGame.Persist;
            set => SaveGame.Persist = value;
        }

        static readonly Dictionary<(string, string), float> Values = new Dictionary<(string, string), float>();
        static bool _loaded;

        static GrudgeStore() => SaveGame.OnReloaded += () => { Values.Clear(); _loaded = false; };

        public static event Action OnReset;

        /// <summary>Grudge <paramref name="holder"/> has against <paramref name="target"/>.</summary>
        public static float Get(string holder, string target)
        {
            Load();
            return Values.TryGetValue((holder, target), out float v) ? v : 0f;
        }

        /// <summary>Adds (or with a negative delta removes) grudge, clamped to 0-100. Returns the new value.</summary>
        public static float Add(string holder, string target, float delta)
        {
            if (holder == target || delta == 0f) return Get(holder, target);
            float v = Mathf.Clamp(Get(holder, target) + delta, 0f, Max);
            Values[(holder, target)] = v;
            return v;
        }

        public static GrudgeTier TierOf(float grudge, RiderTuning t) =>
            grudge >= t.NemesisGrudge ? GrudgeTier.Nemesis : grudge >= t.AnnoyedGrudge ? GrudgeTier.Annoyed : GrudgeTier.Neutral;

        public static GrudgeTier Tier(string holder, string target, RiderTuning t) => TierOf(Get(holder, target), t);

        /// <summary>"Reset rivalries": clears every grudge and saves.</summary>
        public static void Reset()
        {
            Load();
            Values.Clear();
            Save();
            OnReset?.Invoke();
        }

        /// <summary>Writes the grudges into the save and saves the file.</summary>
        public static void Save()
        {
            Load();
            var list = SaveGame.Data.Grudges;
            list.Clear();
            foreach (var kv in Values)
                if (kv.Value > 0f) list.Add(new GrudgeEntry { Holder = kv.Key.Item1, Target = kv.Key.Item2, Value = kv.Value });
            SaveGame.Save();
        }

        static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            Values.Clear();
            foreach (var e in SaveGame.Data.Grudges)
                if (!string.IsNullOrEmpty(e.Holder) && !string.IsNullOrEmpty(e.Target))
                    Values[(e.Holder, e.Target)] = Mathf.Clamp(e.Value, 0f, Max);
        }
    }
}
