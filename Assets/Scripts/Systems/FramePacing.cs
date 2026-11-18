using System;
using UnityEngine;

namespace Snowbound
{
    /// <summary>
    /// Caps presentation rate before the first scene loads.
    /// An uncapped, non-vsynced Metal swap chain on a high-refresh external display was the trigger for a
    /// WindowServer kernel panic ("mismatched swapID's" in the display coprocessor), so we always pace frames:
    ///  - vsync on (one present per display refresh),
    ///  - targetFrameRate as a backstop where vsync is ignored (Editor Game view, -novsync, batchmode).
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
            bool vsync = Array.IndexOf(args, "-novsync") < 0;
            int cap = Application.isBatchMode ? HeadlessCap : DefaultCap;
            int i = Array.IndexOf(args, "-fps");
            if (i >= 0 && i + 1 < args.Length && int.TryParse(args[i + 1], out int fps) && fps > 0) cap = fps;

            QualitySettings.vSyncCount = vsync && !Application.isBatchMode ? 1 : 0;
            Application.targetFrameRate = cap;
            QualitySettings.maxQueuedFrames = 2;
            Debug.Log($"[Snowbound] frame pacing: vSyncCount={QualitySettings.vSyncCount} targetFrameRate={cap}");
        }
    }
}
