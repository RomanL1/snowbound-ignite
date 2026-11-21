using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Snowbound
{
    /// <summary>
    /// Player-facing settings (vsync, frame cap, graphics quality, audio mix), persisted in PlayerPrefs.
    /// FramePacing applies them at startup; SettingsMenu edits them at runtime.
    /// </summary>
    public static class GameSettings
    {
        // No "unlimited": an uncapped, non-vsynced swap chain is what triggered the WindowServer panic (see FramePacing).
        public static readonly int[] FpsOptions = { 30, 60, 90, 120, 144, 165, 240 };

        struct QualityPreset
        {
            public string Name, Level;
            public float RenderScale, ShadowDistance;
            public int Msaa;
        }

        static readonly QualityPreset[] Presets =
        {
            new QualityPreset { Name = "LOW", Level = "Mobile", RenderScale = 0.7f, Msaa = 1, ShadowDistance = 25f },
            new QualityPreset { Name = "MEDIUM", Level = "Mobile", RenderScale = 0.85f, Msaa = 2, ShadowDistance = 40f },
            new QualityPreset { Name = "HIGH", Level = "PC", RenderScale = 1f, Msaa = 2, ShadowDistance = 60f },
            new QualityPreset { Name = "ULTRA", Level = "PC", RenderScale = 1f, Msaa = 4, ShadowDistance = 100f },
        };

        public const int DefaultQuality = 2;
        const string KeyVsync = "settings.vsync", KeyFps = "settings.fpsCap", KeyQuality = "settings.quality",
            KeyVolume = "settings.volume";
        public const int VolumeSteps = 10;

        public static int QualityCount => Presets.Length;
        public static string QualityName(int i) => Presets[Mathf.Clamp(i, 0, Presets.Length - 1)].Name;

        public static bool VSync => PlayerPrefs.GetInt(KeyVsync, 1) == 1;
        public static int FpsCap => PlayerPrefs.GetInt(KeyFps, FramePacing.DefaultCap);
        public static int Quality => Mathf.Clamp(PlayerPrefs.GetInt(KeyQuality, DefaultQuality), 0, Presets.Length - 1);
        public static bool HasSavedQuality => PlayerPrefs.HasKey(KeyQuality);
        /// <summary>Master volume in steps of 0..<see cref="VolumeSteps"/>.</summary>
        public static int Volume => Mathf.Clamp(PlayerPrefs.GetInt(KeyVolume, 8), 0, VolumeSteps);

        public static void SetVolume(int step)
        {
            step = Mathf.Clamp(step, 0, VolumeSteps);
            PlayerPrefs.SetInt(KeyVolume, step);
            PlayerPrefs.Save();
            ApplyVolume(step);
        }

        public static void ApplyVolume(int step) => AudioMix.SetGain(AudioMix.MasterParam, step / (float)VolumeSteps);

        // ---------------------------------------------------------------- audio mix (on top of master volume)
        public enum Channel { Music, Rider, Rivals }

        const string KeyMusicOn = "settings.musicOn";
        static readonly string[] ChannelKeys = { "settings.vol.music", "settings.vol.rider", "settings.vol.rivals" };
        // Rivals sit below the player's own board so their carve/wind doesn't mask it.
        static readonly int[] ChannelDefaults = { 6, 10, 6 };
        static readonly float[] ChannelCache = { -1f, -1f, -1f };

        public static bool MusicOn => PlayerPrefs.GetInt(KeyMusicOn, 1) == 1;

        public static void SetMusicOn(bool on)
        {
            PlayerPrefs.SetInt(KeyMusicOn, on ? 1 : 0);
            PlayerPrefs.Save();
        }

        /// <summary>Channel volume in steps of 0..<see cref="VolumeSteps"/>.</summary>
        public static int ChannelVolume(Channel c) =>
            Mathf.Clamp(PlayerPrefs.GetInt(ChannelKeys[(int)c], ChannelDefaults[(int)c]), 0, VolumeSteps);

        /// <summary>Channel volume as a 0..1 gain. Cached: audio code reads it every frame.</summary>
        public static float ChannelGain(Channel c)
        {
            int i = (int)c;
            if (ChannelCache[i] < 0f) ChannelCache[i] = ChannelVolume(c) / (float)VolumeSteps;
            return ChannelCache[i];
        }

        public static void SetChannelVolume(Channel c, int step)
        {
            step = Mathf.Clamp(step, 0, VolumeSteps);
            PlayerPrefs.SetInt(ChannelKeys[(int)c], step);
            PlayerPrefs.Save();
            ChannelCache[(int)c] = step / (float)VolumeSteps;
        }

        public static void SetVSync(bool on)
        {
            PlayerPrefs.SetInt(KeyVsync, on ? 1 : 0);
            PlayerPrefs.Save();
            ApplyPacing(on, FpsCap);
        }

        public static void SetFpsCap(int fps)
        {
            PlayerPrefs.SetInt(KeyFps, fps);
            PlayerPrefs.Save();
            ApplyPacing(VSync, fps);
        }

        public static void SetQuality(int preset)
        {
            PlayerPrefs.SetInt(KeyQuality, preset);
            PlayerPrefs.Save();
            ApplyQuality(preset);
            ApplyPacing(VSync, FpsCap); // quality levels carry their own vSyncCount
        }

        public static void ApplyPacing(bool vsync, int cap)
        {
            QualitySettings.vSyncCount = vsync && !Application.isBatchMode ? 1 : 0;
            Application.targetFrameRate = cap;
            QualitySettings.maxQueuedFrames = 2;
        }

        static UniversalRenderPipelineAsset _pipeline;
        static int _pipelineLevel = -1;

        public static void ApplyQuality(int preset)
        {
            var p = Presets[Mathf.Clamp(preset, 0, Presets.Length - 1)];
            int level = Array.IndexOf(QualitySettings.names, p.Level);
            if (level < 0) level = QualitySettings.names.Length - 1;
            QualitySettings.SetQualityLevel(level, true);

            var src = QualitySettings.GetRenderPipelineAssetAt(level) as UniversalRenderPipelineAsset;
            if (src == null) return;
            // Edit a runtime copy so the project asset isn't modified (it would persist when run in the Editor).
            if (_pipelineLevel != level)
            {
                _pipeline = Object.Instantiate(src);
                _pipelineLevel = level;
            }
            _pipeline.renderScale = p.RenderScale;
            _pipeline.msaaSampleCount = p.Msaa;
            _pipeline.shadowDistance = p.ShadowDistance;
            QualitySettings.renderPipeline = _pipeline;
        }
    }
}
