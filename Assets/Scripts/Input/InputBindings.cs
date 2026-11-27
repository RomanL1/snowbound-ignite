using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Snowbound
{
    /// <summary>Rebindable game actions (Phase 8). Movement and the shoulder-grab set stay fixed; these are the buttons.</summary>
    public enum GameAction
    {
        Jump, Boost, Grab, Tweak, Uber, PressNose, PressTail, ShoveLeft, ShoveRight, Restart, NextMode,
    }

    /// <summary>
    /// Persisted keyboard + gamepad bindings. <see cref="PlayerInputSource"/> builds its InputActions from these paths;
    /// the pause menu's remap page writes them. Stored in PlayerPrefs so they survive a restart.
    /// </summary>
    public static class InputBindings
    {
        public static readonly GameAction[] Actions = (GameAction[])Enum.GetValues(typeof(GameAction));
        public static int Count => Actions.Length;
        public static string Name(GameAction a) => a switch
        {
            GameAction.Jump => "JUMP",
            GameAction.Boost => "BOOST",
            GameAction.Grab => "GRAB",
            GameAction.Tweak => "TWEAK",
            GameAction.Uber => "UBER",
            GameAction.PressNose => "PRESS NOSE",
            GameAction.PressTail => "PRESS TAIL",
            GameAction.ShoveLeft => "SHOVE LEFT",
            GameAction.ShoveRight => "SHOVE RIGHT",
            GameAction.Restart => "RESTART",
            _ => "NEXT MODE",
        };

        static readonly string[] DefaultKey =
        {
            "<Keyboard>/space", "<Keyboard>/leftShift", "<Keyboard>/j", "<Keyboard>/k", "<Keyboard>/u",
            "<Keyboard>/i", "<Keyboard>/m", "<Keyboard>/q", "<Keyboard>/e", "<Keyboard>/r", "<Keyboard>/tab",
        };
        static readonly string[] DefaultPad =
        {
            "<Gamepad>/buttonSouth", "<Gamepad>/buttonWest", "<Gamepad>/leftShoulder", "<Gamepad>/leftTrigger", "",
            "<Gamepad>/rightStick/up", "<Gamepad>/rightStick/down", "", "", "<Gamepad>/buttonNorth", "<Gamepad>/select",
        };

        static string KeyPref(GameAction a) => "input.key." + a;
        static string PadPref(GameAction a) => "input.pad." + a;

        public static string Key(GameAction a) =>
            PlayerPrefs.GetString(KeyPref(a), DefaultKey[(int)a]);
        public static string Pad(GameAction a) =>
            PlayerPrefs.GetString(PadPref(a), DefaultPad[(int)a]);

        public static void SetKey(GameAction a, string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            PlayerPrefs.SetString(KeyPref(a), path);
            PlayerPrefs.Save();
        }

        public static void SetPad(GameAction a, string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            PlayerPrefs.SetString(PadPref(a), path);
            PlayerPrefs.Save();
        }

        public static void ResetAll()
        {
            foreach (var a in Actions)
            {
                PlayerPrefs.DeleteKey(KeyPref(a));
                PlayerPrefs.DeleteKey(PadPref(a));
            }
            PlayerPrefs.Save();
        }

        /// <summary>Keyboard path last segment mapped to the Input System key, for the headless remap check.</summary>
        public static bool MatchesKey(GameAction a, Key key)
        {
            string path = Key(a);
            const string prefix = "<Keyboard>/";
            if (string.IsNullOrEmpty(path) || !path.StartsWith(prefix)) return false;
            string name = path.Substring(prefix.Length);
            return Enum.TryParse<Key>(name, true, out var parsed) && parsed == key;
        }

        /// <summary>A short readable name for a binding path (menu display).</summary>
        public static string Label(string path)
        {
            if (string.IsNullOrEmpty(path)) return "—";
            int slash = path.LastIndexOf('/');
            string name = slash >= 0 ? path.Substring(slash + 1) : path;
            if (name.Length == 0) return path;
            return char.ToUpperInvariant(name[0]) + name.Substring(1);
        }
    }
}
