using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Snowbound
{
    public enum GrudgeTier { Neutral, Annoyed, Nemesis }

    /// <summary>
    /// Persistent grudge (0-100) that one rider holds against another (GDD §4.3, DECISIONS D3.6-D3.9).
    /// Saved as versioned JSON in <c>persistentDataPath/save.json</c>; Phase 5 grows the same file into the full save.
    /// </summary>
    public static class GrudgeStore
    {
        public const int Version = 1;
        public const float Max = 100f;

        /// <summary>False = in-memory only, starting empty (harness runs must not read or write the player's save).</summary>
        public static bool Persist
        {
            get => _persist;
            set
            {
                if (_persist == value) return;
                _persist = value;
                Values.Clear();
                _loaded = !value;
                _dirty = false;
            }
        }
        static bool _persist = true;

        [Serializable] class Entry { public string Holder; public string Target; public float Value; }
        [Serializable] class SaveData { public int Version = GrudgeStore.Version; public List<Entry> Grudges = new List<Entry>(); }

        static readonly Dictionary<(string, string), float> Values = new Dictionary<(string, string), float>();
        static bool _loaded, _dirty;

        public static string FilePath => Path.Combine(Application.persistentDataPath, "save.json");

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
            _dirty = true;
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
            _dirty = true;
            Save();
            OnReset?.Invoke();
        }

        public static void Save()
        {
            if (!Persist || !_dirty) return;
            var data = new SaveData();
            foreach (var kv in Values)
                if (kv.Value > 0f) data.Grudges.Add(new Entry { Holder = kv.Key.Item1, Target = kv.Key.Item2, Value = kv.Value });
            try
            {
                string tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(data, true));
                if (File.Exists(FilePath)) File.Delete(FilePath);
                File.Move(tmp, FilePath);
                _dirty = false;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Snowbound] grudge save failed: {e.Message}");
            }
        }

        static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            if (!Persist || !File.Exists(FilePath)) return;
            try
            {
                var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath));
                if (data?.Grudges == null) return;
                if (data.Version > Version) Debug.LogWarning($"[Snowbound] save.json version {data.Version} is newer than {Version}");
                foreach (var e in data.Grudges)
                    if (!string.IsNullOrEmpty(e.Holder) && !string.IsNullOrEmpty(e.Target))
                        Values[(e.Holder, e.Target)] = Mathf.Clamp(e.Value, 0f, Max);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Snowbound] grudge load failed, starting fresh: {e.Message}");
            }
        }
    }
}
