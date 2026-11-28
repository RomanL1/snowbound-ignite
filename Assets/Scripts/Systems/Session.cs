using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Snowbound
{
    /// <summary>
    /// What the front end picked for the next run (track, tier) and how a track scene casts its riders from the roster
    /// (DECISIONS D5.3, D5.9). Survives scene loads through static fields.
    /// </summary>
    public static class Session
    {
        public const string FrontEndScene = "FrontEnd";

        /// <summary>Track picked in the front end; null = the track the open scene belongs to.</summary>
        public static TrackDef Track;
        public static int Tier;

        /// <summary>Command-line rider / board ids (harness: "-rider Sora -board iceblade"), ahead of the save.</summary>
        static string _argRider, _argBoard;
        static bool _argsRead;

        static void ReadArgs()
        {
            if (_argsRead) return;
            _argsRead = true;
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-rider") _argRider = args[i + 1];
                if (args[i] == "-board") _argBoard = args[i + 1];
            }
        }

        /// <summary>The track to play: the front end's pick, else the open scene's own track.</summary>
        public static TrackDef CurrentTrack(GameData g, out int tier)
        {
            if (Track != null) { tier = Tier; return Track; }
            tier = 0;
            if (g == null) return null;
            var t = g.TrackForScene(SceneManager.GetActiveScene().name);
            if (t != null) g.Track(t.Id, out tier, out _);
            return t;
        }

        public static void Start(TrackDef track, int tier, GameMode mode)
        {
            Track = track;
            Tier = tier;
            GameModeManager.PendingMode = mode;
            Freeride.Clear();
            SceneManager.LoadScene(track.Scene);
        }

        public static void ToFrontEnd()
        {
            if (GameModeManager.PendingMode == GameMode.Lan) LanSession.Shutdown();
            Freeride.Clear();
            SceneManager.LoadScene(FrontEndScene);
        }

        public static RiderDef PlayerRider(GameData g, SaveData s)
        {
            ReadArgs();
            var r = g.Rider(_argRider);
            if (r != null) return r;
            r = g.Rider(s.SelectedRider);
            if (Progression.RiderPlayable(g, s, r)) return r;
            foreach (var x in g.Riders) if (x != null && x.IsStarter) return x;
            return null;
        }

        public static BoardDef PlayerBoard(GameData g, SaveData s)
        {
            ReadArgs();
            var b = g.Board(_argBoard);
            if (b != null) return b;
            b = g.Board(s.SelectedBoard);
            if (Progression.BoardOwned(g, s, b)) return b;
            return StarterBoard(g);
        }

        public static BoardDef StarterBoard(GameData g)
        {
            foreach (var b in g.Boards) if (b != null && b.IsStarter) return b;
            return null;
        }

        /// <summary>
        /// Gives the scene's rider bodies their roster riders: the player's pick (with board) and the opponents for this
        /// tier on the AI bodies. Stats, colours, names and AI personality all come from the roster.
        /// </summary>
        public static void CastRiders(RivalSystem player, List<RivalSystem> rivals)
        {
            var g = GameData.Instance;
            if (g == null || player == null) return;
            var s = SaveGame.Data;
            CurrentTrack(g, out int tier);

            var me = PlayerRider(g, s);
            var board = PlayerBoard(g, s);
            Cast(player, me, board, PlayerOutfit(g, s));

            var field = Progression.Opponents(g, s, tier, me, rivals.Count);
            for (int i = 0; i < rivals.Count && i < field.Count; i++)
            {
                var r = rivals[i];
                if (r == null) continue;
                var def = field[i];
                r.RiderId = def.Id;
                r.DisplayName = def.DisplayName;
                // AI riders cycle the schemes so the field shows the outfits; ownership is per player.
                var outfit = Outfits.All.Length > 0 ? Outfits.All[(i + 1) % Outfits.All.Length] : null;
                Cast(r, def, StarterBoard(g), outfit);
                var ai = r.GetComponent<AIInputSource>();
                if (ai != null)
                {
                    ai.Skill = def.Skill;
                    ai.BaseAggression = def.Aggression;
                }
            }
            Debug.Log($"[Snowbound] cast: player {me?.Id} on {board?.Id} ({player.Board.Stats.Points}); field " +
                      string.Join(", ", field.ConvertAll(d => d.Id)));
        }

        /// <summary>The player's equipped outfit (falls back to the free scheme).</summary>
        public static OutfitDef PlayerOutfit(GameData g, SaveData s) => Outfits.Selected(g, s);

        static void Cast(RivalSystem r, RiderDef def, BoardDef board, OutfitDef outfit)
        {
            if (def == null) return;
            r.Def = def;
            r.Color = def.Color;
            r.Board.Stats = r.IsPlayer
                ? RiderStats.From(def, board, r.T, SaveGame.Data)
                : RiderStats.From(def, board, r.T);
            RiderOutfit.Apply(r, def, outfit);
            foreach (var mr in r.GetComponentsInChildren<MeshRenderer>(true))
                if (mr.gameObject.name == "Board") BoardArt.ApplyDeck(mr, board);
        }
    }
}
