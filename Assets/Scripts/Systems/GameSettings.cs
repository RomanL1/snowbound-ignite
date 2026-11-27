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

        // ---------------------------------------------------------------- display (Phase 8)
        /// <summary>Resolution choices offered by the pause menu. Fixed so the setting works headless and on every host.</summary>
        public static readonly (int w, int h)[] Resolutions =
        {
            (1280, 720), (1600, 900), (1920, 1080), (2560, 1440), (3840, 2160),
        };
        const string KeyFullscreen = "settings.fullscreen", KeyResolution = "settings.resolution";
        public static bool Fullscreen => PlayerPrefs.GetInt(KeyFullscreen, 0) == 1;
        public static int ResolutionIndex => Mathf.Clamp(PlayerPrefs.GetInt(KeyResolution, 2), 0, Resolutions.Length - 1);
        public static string ResolutionLabel
        {
            get { var r = Resolutions[ResolutionIndex]; return $"{r.w} X {r.h}"; }
        }

        public static void SetFullscreen(bool on)
        {
            PlayerPrefs.SetInt(KeyFullscreen, on ? 1 : 0);
            PlayerPrefs.Save();
            ApplyDisplay();
        }

        public static void SetResolution(int index)
        {
            PlayerPrefs.SetInt(KeyResolution, Mathf.Clamp(index, 0, Resolutions.Length - 1));
            PlayerPrefs.Save();
            ApplyDisplay();
        }

        /// <summary>Applies windowed/fullscreen and resolution. Skipped in batch mode (the headless player has no window).</summary>
        public static void ApplyDisplay()
        {
            if (Application.isBatchMode) return;
            var r = Resolutions[ResolutionIndex];
            Screen.SetResolution(r.w, r.h, Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
        }

        // ---------------------------------------------------------------- camera (Phase 8)
        const string KeyFov = "settings.camera.fov", KeyShake = "settings.camera.shake";
        public static float CameraFov => Mathf.Clamp(PlayerPrefs.GetFloat(KeyFov, 65f), 55f, 80f);
        /// <summary>Landing-shake strength, 0–100%.</summary>
        public static int CameraShake => Mathf.Clamp(PlayerPrefs.GetInt(KeyShake, 100), 0, 100);

        public static void SetCameraFov(float fov)
        {
            PlayerPrefs.SetFloat(KeyFov, Mathf.Clamp(fov, 55f, 80f));
            PlayerPrefs.Save();
        }

        public static void SetCameraShake(int percent)
        {
            PlayerPrefs.SetInt(KeyShake, Mathf.Clamp(percent, 0, 100));
            PlayerPrefs.Save();
        }

        // ---------------------------------------------------------------- accessibility (Phase 8)
        const string KeyReducedMotion = "settings.a11y.reducedMotion",
            KeyColorblind = "settings.a11y.colorblind", KeySubtitles = "settings.a11y.subtitles";
        public static bool ReducedMotion => PlayerPrefs.GetInt(KeyReducedMotion, 0) == 1;
        public static bool Colorblind => PlayerPrefs.GetInt(KeyColorblind, 0) == 1;
        /// <summary>Show text captions for callouts and audio cues (on by default).</summary>
        public static bool Subtitles => PlayerPrefs.GetInt(KeySubtitles, 1) == 1;

        public static void SetReducedMotion(bool on)
        {
            PlayerPrefs.SetInt(KeyReducedMotion, on ? 1 : 0);
            PlayerPrefs.Save();
        }

        public static void SetColorblind(bool on)
        {
            PlayerPrefs.SetInt(KeyColorblind, on ? 1 : 0);
            PlayerPrefs.Save();
        }

        public static void SetSubtitles(bool on)
        {
            PlayerPrefs.SetInt(KeySubtitles, on ? 1 : 0);
            PlayerPrefs.Save();
        }

        // Colourblind-safe palettes: blue/orange/white rather than cyan/gold/red, and blue vs amber freshness.
        public static Color BoostColor(bool ignite, bool supercharged) => ignite
            ? Colorblind ? Color.white : new Color(0.82f, 0.92f, 1f)
            : supercharged ? Colorblind ? new Color(1f, 0.55f, 0f) : new Color(1f, 0.78f, 0.15f)
            : Colorblind ? new Color(0.1f, 0.5f, 1f) : new Color(0.2f, 0.85f, 1f);
        public static Color FreshColor => Colorblind ? new Color(0.25f, 0.7f, 1f) : new Color(0.37f, 0.88f, 1f);
        public static Color StaleColor => Colorblind ? new Color(1f, 0.82f, 0.1f) : new Color(1f, 0.42f, 0.35f);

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
        /// <summary>Mixer groups with their own exposed volume (D6.2).</summary>
        public enum MixGroup { Music, Sfx, Wind, Foley }

        const string KeyMusicOn = "settings.musicOn";
        static readonly string[] MixKeys = { "settings.mix.music", "settings.mix.sfx", "settings.mix.wind", "settings.mix.foley" };
        static readonly int[] MixDefaults = { 6, 10, 10, 10 };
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

        /// <summary>Mixer-group volume in steps of 0..<see cref="VolumeSteps"/>.</summary>
        public static int MixVolume(MixGroup g) =>
            Mathf.Clamp(PlayerPrefs.GetInt(MixKeys[(int)g], MixDefaults[(int)g]), 0, VolumeSteps);

        public static void SetMixVolume(MixGroup g, int step)
        {
            step = Mathf.Clamp(step, 0, VolumeSteps);
            PlayerPrefs.SetInt(MixKeys[(int)g], step);
            PlayerPrefs.Save();
            ApplyMixGroup(g);
        }

        public static void ApplyMixGroup(MixGroup g)
        {
            string group = g == MixGroup.Music ? AudioMix.MusicGroup
                : g == MixGroup.Sfx ? AudioMix.SfxGroup
                : g == MixGroup.Wind ? AudioMix.WindGroup : AudioMix.FoleyGroup;
            AudioMix.SetGain(AudioMix.ParamFor(group), MixVolume(g) / (float)VolumeSteps);
        }

        /// <summary>Re-applies every persisted volume (startup, or after a settings page edit).</summary>
        public static void ApplyAudio()
        {
            ApplyVolume(Volume);
            foreach (MixGroup g in Enum.GetValues(typeof(MixGroup))) ApplyMixGroup(g);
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
