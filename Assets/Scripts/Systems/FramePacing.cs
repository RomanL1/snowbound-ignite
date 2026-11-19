using System;
using UnityEngine;

namespace Snowbound
{
    /// <summary>
    /// Caps presentation rate before the first scene loads.
    /// An uncapped, non-vsynced Metal swap chain on a high-refresh external display was the trigger for a
    /// WindowServer kernel panic ("mismatched swapID's" in the display coprocessor), so we always pace frames:
    ///  - vsync on by default (one present per display refresh),
    ///  - targetFrameRate as a backstop where vsync is ignored (Editor Game view, vsync off, batchmode).
    /// Saved settings (GameSettings, editable in the Esc menu) are applied here.
    /// Command line: -fps &lt;n&gt; overrides the cap, -novsync disables vsync (cap still applies).
    /// </summary>
    public static class FramePacing
    {
        public const int DefaultCap = 120;
        public const int HeadlessCap = 60;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Apply()
        {
            var args = Environment.GetCommandLineArgs();
            if (!Application.isBatchMode && GameSettings.HasSavedQuality) GameSettings.ApplyQuality(GameSettings.Quality);

            bool vsync = Array.IndexOf(args, "-novsync") < 0 && GameSettings.VSync;
            int cap = Application.isBatchMode ? HeadlessCap : GameSettings.FpsCap;
            int i = Array.IndexOf(args, "-fps");
            if (i >= 0 && i + 1 < args.Length && int.TryParse(args[i + 1], out int fps) && fps > 0) cap = fps;

            GameSettings.ApplyPacing(vsync, cap);
            Debug.Log($"[Snowbound] frame pacing: vSyncCount={QualitySettings.vSyncCount} targetFrameRate={cap} quality={QualitySettings.names[QualitySettings.GetQualityLevel()]}");
        }
    }
}
