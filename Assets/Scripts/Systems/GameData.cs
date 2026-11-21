using System;
using UnityEngine;

namespace Snowbound
{
    /// <summary>One World Circuit track (GDD §5.1, DECISIONS D5.1).</summary>
    [Serializable]
    public class TrackDef
    {
        [Tooltip("Save key, e.g. \"t1-2\" = tier 1, track 2.")]
        public string Id;
        public string Name;
        [Tooltip("Scene name in the build settings.")]
        public string Scene;
        [Tooltip("Race or Showoff.")]
        public GameMode Rules = GameMode.Race;
        [Tooltip("Greybox stand-in until the mountain's real tracks exist (Phase 7).")]
        public bool Placeholder;
    }

    [Serializable]
    public class TierDef
    {
        public string Name;
        public TrackDef[] Tracks = new TrackDef[0];
    }

    /// <summary>
    /// Roster, boards and the World Circuit (GDD §4.1, §5.1; DECISIONS D5.1-D5.9). Lives at
    /// <c>Resources/GameData.asset</c> so every scene (front end and tracks) can load it.
    /// </summary>
    [CreateAssetMenu(menuName = "Snowbound/Game Data")]
    public class GameData : ScriptableObject
    {
        public const string ResourcePath = "GameData";

        public RiderDef[] Riders = new RiderDef[0];
        public BoardDef[] Boards = new BoardDef[0];
        public TierDef[] Tiers = new TierDef[0];

        static GameData _instance;

        /// <summary>The shared asset, or null when it is missing.</summary>
        public static GameData Instance
        {
            get
            {
                if (_instance == null) _instance = Resources.Load<GameData>(ResourcePath);
                return _instance;
            }
        }

        public RiderDef Rider(string id)
        {
            foreach (var r in Riders) if (r != null && r.Id == id) return r;
            return null;
        }

        public BoardDef Board(string id)
        {
            foreach (var b in Boards) if (b != null && b.Id == id) return b;
            return null;
        }

        /// <summary>Finds a track by id; tier = its tier index, index = its position in the tier.</summary>
        public TrackDef Track(string id, out int tier, out int index)
        {
            for (tier = 0; tier < Tiers.Length; tier++)
                for (index = 0; index < Tiers[tier].Tracks.Length; index++)
                    if (Tiers[tier].Tracks[index].Id == id) return Tiers[tier].Tracks[index];
            tier = index = -1;
            return null;
        }

        /// <summary>First real (non-placeholder) track that uses <paramref name="scene"/>.</summary>
        public TrackDef TrackForScene(string scene)
        {
            foreach (var t in Tiers)
                foreach (var tr in t.Tracks)
                    if (tr.Scene == scene && !tr.Placeholder) return tr;
            return null;
        }
    }
}
