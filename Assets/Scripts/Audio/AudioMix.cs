using UnityEngine;
using UnityEngine.Audio;

namespace Snowbound
{
    /// <summary>
    /// Runtime side of the game mixer (D6.2): loads <c>Resources/GameMixer</c> (built by
    /// <c>EditorTools.MixerBuilder</c>), hands out its groups and drives the exposed volumes and the Ground/Air
    /// snapshots. Every call is safe without the asset: groups come back null (sources play straight to the listener).
    /// </summary>
    public static class AudioMix
    {
        public const string ResourceName = "GameMixer";
        public const string MusicGroup = "Music", SfxGroup = "SFX", WindGroup = "Wind", FoleyGroup = "Foley";
        /// <summary>D9.13 child of Music for the procedural lead/pulse layers; the Music slider still owns it.</summary>
        public const string MusicLeadGroup = "MusicLead";
        public static readonly string[] Groups = { MusicGroup, SfxGroup, WindGroup, FoleyGroup };
        public const string GroundSnapshot = "Ground", AirSnapshot = "Air";
        public const string MasterParam = "MasterVolume", MusicParam = "MusicVolume", MusicLeadParam = "MusicLeadVolume",
            SfxParam = "SfxVolume", WindParam = "WindVolume", FoleyParam = "FoleyVolume";
        /// <summary>The exposed volume parameter for a mixer group (D6.2, Phase 8 settings).</summary>
        public static string ParamFor(string group) => group == MusicGroup ? MusicParam
            : group == SfxGroup ? SfxParam : group == WindGroup ? WindParam : FoleyParam;

        static AudioMixer _mixer;
        static bool _loaded;
        static AudioMixerGroup _music, _sfx, _wind, _foley;
        static AudioMixerSnapshot _ground, _air;

        public static AudioMixer Mixer { get { Load(); return _mixer; } }
        public static AudioMixerGroup Music { get { Load(); return _music; } }
        public static AudioMixerGroup Sfx { get { Load(); return _sfx; } }
        public static AudioMixerGroup Wind { get { Load(); return _wind; } }
        public static AudioMixerGroup Foley { get { Load(); return _foley; } }

        /// <summary>True while the Air snapshot is the target (music low-passed).</summary>
        public static bool InAir { get; private set; }

        static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            _mixer = Resources.Load<AudioMixer>(ResourceName);
            if (_mixer == null) return;
            _music = Find(MusicGroup);
            _sfx = Find(SfxGroup);
            _wind = Find(WindGroup);
            _foley = Find(FoleyGroup);
            _ground = _mixer.FindSnapshot(GroundSnapshot);
            _air = _mixer.FindSnapshot(AirSnapshot);
        }

        static AudioMixerGroup Find(string name)
        {
            var found = _mixer.FindMatchingGroups("Master/" + name);
            return found.Length > 0 ? found[0] : null;
        }

        /// <summary>Sets an exposed volume from a 0..1 gain.</summary>
        public static void SetGain(string param, float gain)
        {
            if (Mixer != null) _mixer.SetFloat(param, gain > 0.0001f ? 20f * Mathf.Log10(gain) : -80f);
        }

        /// <summary>Blends to the Air or Ground snapshot over <paramref name="seconds"/>; no-op when already there.</summary>
        public static void SetAir(bool air, float seconds)
        {
            if (air == InAir) return;
            InAir = air;
            var target = air ? _air : _ground;
            if (Mixer != null && target != null) target.TransitionTo(seconds);
        }

        /// <summary>Jumps straight back to Ground (scene loads, restarts).</summary>
        public static void ResetAir()
        {
            InAir = true;
            SetAir(false, 0f);
        }
    }
}
