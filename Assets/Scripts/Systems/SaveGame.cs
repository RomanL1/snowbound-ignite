using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Snowbound
{
    /// <summary>Per-track best result (DECISIONS D5.11).</summary>
    [Serializable]
    public class TrackRecord
    {
        public string Id;
        public Medal Medal;
        public int Score;
        public float Time;
    }

    [Serializable]
    public class GrudgeEntry
    {
        public string Holder;
        public string Target;
        public float Value;
    }

    /// <summary>Everything in <c>save.json</c> (version 2, DECISIONS D5.11). Settings stay in PlayerPrefs.</summary>
    [Serializable]
    public class SaveData
    {
        public int Version = SaveGame.Version;
        public List<GrudgeEntry> Grudges = new List<GrudgeEntry>();
        public List<TrackRecord> Tracks = new List<TrackRecord>();
        [Tooltip("Rival challengers beaten in a race, so now playable (D5.9).")]
        public List<string> BeatenChallengers = new List<string>();
        public string SelectedRider = "";
        public string SelectedBoard = "";
        public string SelectedOutfit = "";
        [Header("Career (D9.16)")]
        public int AttributePoints;
        public int SpentSpeed, SpentEdging, SpentTrick, SpentToughness;
        [Tooltip("Outfits earned by Gold on an event (D9.16: per-event unlocks).")]
        public List<string> UnlockedOutfits = new List<string>();

        public TrackRecord Record(string id)
        {
            foreach (var r in Tracks) if (r.Id == id) return r;
            return null;
        }
    }

    /// <summary>
    /// Versioned JSON save in <c>persistentDataPath/save.json</c>. A file of another version is discarded (D5.11: v1 held
    /// dev grudge data only). With <see cref="Persist"/> off (harness runs) the save is in-memory and starts empty.
    /// </summary>
    public static class SaveGame
    {
        public const int Version = 3;

        public static string FilePath => Path.Combine(Application.persistentDataPath, "save.json");

        /// <summary>False = in-memory only, starting empty; nothing is read or written.</summary>
        public static bool Persist
        {
            get => _persist;
            set
            {
                if (_persist == value) return;
                _persist = value;
                _data = null;
                OnReloaded?.Invoke();
            }
        }
        // Harness runs never read or write the player's save, from the very first access (before the harness wakes).
        static bool _persist = !IsTestRun();
        static bool IsTestRun()
        {
            foreach (var a in Environment.GetCommandLineArgs())
                if (a == "-autopilot" || a == "-checks" || a == "-autoquit") return true;
            return false;
        }
        static SaveData _data;

        /// <summary>The save was replaced (persistence switched, or a reset); caches built on it must reload.</summary>
        public static event Action OnReloaded;

        public static SaveData Data
        {
            get
            {
                if (_data == null) _data = Persist ? Load() : new SaveData();
                return _data;
            }
        }

        public static void Save()
        {
            if (!Persist || _data == null) return;
            try
            {
                string tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, ToJson(_data));
                if (File.Exists(FilePath)) File.Delete(FilePath);
                File.Move(tmp, FilePath);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Snowbound] save failed: {e.Message}");
            }
        }

        /// <summary>Starts a fresh save (in memory; written on the next <see cref="Save"/>).</summary>
        public static void ResetAll()
        {
            _data = new SaveData();
            OnReloaded?.Invoke();
            Save();
        }

        public static string ToJson(SaveData d) => JsonUtility.ToJson(d, true);

        /// <summary>
        /// Parses a save. Version 2 is current; version 1 (dev-era grudge-only file, D5.11) is migrated in place by
        /// keeping its grudge list and defaulting the Phase 5/8 fields; unreadable or unknown versions return null.
        /// </summary>
        public static SaveData FromJson(string json)
        {
            try
            {
                var d = JsonUtility.FromJson<SaveData>(json);
                if (d == null) return null;
                if (d.Version is 1 or 2)
                {
                    int old = d.Version;
                    if (d.Grudges == null) d.Grudges = new List<GrudgeEntry>();
                    d.Version = Version;
                    Defaults(d);
                    Debug.Log($"[Snowbound] save.json migrated v{old} -> v{Version} ({d.Grudges.Count} grudge entries)");
                    return d;
                }
                if (d.Version != Version)
                {
                    Debug.Log($"[Snowbound] save.json version {d.Version} discarded (current {Version})");
                    return null;
                }
                Defaults(d);
                return d;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Snowbound] save unreadable, starting fresh: {e.Message}");
                return null;
            }
        }

        static void Defaults(SaveData d)
        {
            d.Grudges ??= new List<GrudgeEntry>();
            d.Tracks ??= new List<TrackRecord>();
            d.BeatenChallengers ??= new List<string>();
            d.SelectedRider ??= "";
            d.SelectedBoard ??= "";
            d.SelectedOutfit ??= "";
            d.UnlockedOutfits ??= new List<string>();
        }

        static SaveData Load()
        {
            if (!File.Exists(FilePath)) return new SaveData();
            try { return FromJson(File.ReadAllText(FilePath)) ?? new SaveData(); }
            catch (Exception e)
            {
                Debug.LogWarning($"[Snowbound] save load failed, starting fresh: {e.Message}");
                return new SaveData();
            }
        }
    }
}
