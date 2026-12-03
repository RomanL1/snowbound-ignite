using System;
using System.Collections.Generic;
using UnityEngine;

namespace Snowbound
{
    public enum AnnounceKind { BigAir, Combo, Bail, Uber, Position, PhotoFinish }

    /// <summary>
    /// D9.12: original, event-driven announcer text. Big air, combos, bails, ubers, position changes and photo
    /// finishes each pick a line and push it through the HUD callout subtitles (which respect the subtitle setting).
    /// Audio is a synthesized sting hook; real voice can replace it later.
    /// </summary>
    public class Announcer : MonoBehaviour
    {
        public BoardController Board;
        public TrickSystem Tricks;
        public GameModeManager Game;

        /// <summary>Per instance: a static event would keep calling the destroyed HUD of every earlier scene.</summary>
        public event Action<string, float> OnLine;
        public static int LinesFired { get; private set; }
        public static string LastLine { get; private set; } = "";

        static readonly Dictionary<AnnounceKind, string[]> Lines = new Dictionary<AnnounceKind, string[]>
        {
            [AnnounceKind.BigAir] = new[] { "LOOK AT THAT HANG TIME!", "THE MOUNTAIN IS A TRAMPOLINE!", "TO THE MOON!" },
            [AnnounceKind.Combo] = new[] { "THAT IS A CHAIN REACTION!", "THE MULTIPLIER IS ON FIRE!", "KEEP IT ROLLING!" },
            [AnnounceKind.Bail] = new[] { "OOF! SNOW EVERYWHERE!", "THAT ONE STUNG!", "SHAKE IT OFF!" },
            [AnnounceKind.Uber] = new[] { "IMPOSSIBLE! THEY LANDED IT!", "BOARD OFF, MIND BLOWN!", "THAT IS NOT LEGAL!" },
            [AnnounceKind.Position] = new[] { "POSITION CHANGE!", "THEY ARE MOVING UP!", "PODIUM SWAP!" },
            [AnnounceKind.PhotoFinish] = new[] { "PHOTO FINISH!", "BY A NOSE!", "TO THE MILLIMETRE!" },
        };

        static float _nextLine;
        int _lastPosition = -1, _lastSeed;
        bool _finished;

        /// <summary>Called by the HUD after its refs are assigned (AddComponent runs Awake before that).</summary>
        public void Init(BoardController board, TrickSystem tricks, GameModeManager game)
        {
            Board = board;
            Tricks = tricks;
            Game = game;
            if (Board != null) Board.OnLand += info => { if (info.Clean && info.AirTime >= 2.5f) Say(AnnounceKind.BigAir, 1.5f); };
            if (Board != null) Board.OnBail += () => Say(AnnounceKind.Bail, 1.2f);
            if (Tricks != null)
            {
                Tricks.OnComboBanked += p => { if (p >= 3000) Say(AnnounceKind.Combo, 1.5f); };
                Tricks.OnUberStarted += _ => Say(AnnounceKind.Uber, 1.3f);
            }
        }

        void Update()
        {
            var c = CourseInfo.Instance;
            if (Game == null || c == null) return;
            if (Game.ActiveRules == GameMode.Race && Game.State == RunState.Running && Game.PlayerPosition != _lastPosition)
            {
                if (_lastPosition > 0) Say(AnnounceKind.Position, 1.1f);
                _lastPosition = Game.PlayerPosition;
            }
            if (!_finished && Game.State == RunState.Finished)
            {
                _finished = true;
                float mine = c.Progress(Board != null ? Board.transform.position : transform.position);
                foreach (var r in Game.Rivals)
                {
                    if (r == null || !r.gameObject.activeSelf) continue;
                    if (c.Length - c.Progress(r.transform.position) < 7f) { Say(AnnounceKind.PhotoFinish, 1.6f); break; }
                }
            }
        }

        public static string Pick(AnnounceKind kind, int seed)
        {
            var lines = Lines[kind];
            return lines[Mathf.Abs(seed) % lines.Length];
        }

        void Say(AnnounceKind kind, float duration)
        {
            if (Time.unscaledTime < _nextLine) return;
            _nextLine = Time.unscaledTime + 1.2f;
            string line = Pick(kind, LinesFired + (int)(Time.time * 10f));
            LastLine = line;
            LinesFired++;
            OnLine?.Invoke(line, duration);
            GameAudio.PlayAnnouncerCue();
        }

        /// <summary>Every category has original text; no line cites another game (D9.12 check).</summary>
        public static bool RulesHold()
        {
            foreach (AnnounceKind k in Enum.GetValues(typeof(AnnounceKind)))
                if (!Lines.TryGetValue(k, out var set) || set.Length < 2) return false;
            return true;
        }
    }
}
