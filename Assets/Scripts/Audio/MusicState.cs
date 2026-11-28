using UnityEngine;

namespace Snowbound
{
    /// <summary>
    /// D9.13 reactive music rules: the race track is the base layer; a lead and pulse layer enter with speed/air and
    /// lift in the super state, the Air snapshot filters the bed in big air, and landings get a short surge.
    /// Pure so the headless check can exercise the state changes.
    /// </summary>
    public static class MusicState
    {
        public static float LayerLevel(float speed01, float heightAboveGround, bool super)
        {
            float air = Mathf.Clamp01((heightAboveGround - 4f) / 22f);
            return Mathf.Clamp01(0.25f + 0.5f * Mathf.Clamp01(speed01) + 0.22f * air + (super ? 0.35f : 0f));
        }

        public static bool Ducks(RiderState state, float heightAboveGround, bool alreadyDucking) =>
            state == RiderState.Air && (alreadyDucking || heightAboveGround > 6f);

        /// <summary>0..1 surge after a landing (0.9 s decay).</summary>
        public static float Surge(float secondsSinceLanding) => Mathf.Clamp01(1f - secondsSinceLanding / 0.9f);

        public static float AirCutoff(bool ducking) => ducking ? 650f : 22000f;

        public static float LeadGain(float layer) => Mathf.Clamp01(layer) * 0.8f;
    }

    /// <summary>
    /// Runtime driver for the D9.13 layers. It owns two quiet procedural loops on top of GameAudio's playlist and
    /// pushes their level through the mixer's MusicLead parameter. No clips/sources in batchmode; the state still runs.
    /// </summary>
    public class MusicDirector : MonoBehaviour
    {
        public BoardController Board;
        public BoostManager Boost;

        public static MusicDirector Instance { get; private set; }
        public static float LayerLevel { get; private set; }
        public static float Surge01 { get; private set; }
        public static bool Ducking { get; private set; }

        AudioSource _lead, _pulse;
        float _landedAt = -99f;
        bool _ducking;

        void Awake() => Instance = this;

        /// <summary>Called by the HUD after its refs are assigned.</summary>
        public void Init(BoardController board, BoostManager boost)
        {
            Board = board;
            Boost = boost;
            if (Board != null) Board.OnLand += _ => _landedAt = Time.time;
            if (Application.isBatchMode) return;
            _lead = NewSource(SfxSynth.MusicLeadLoop);
            _pulse = NewSource(SfxSynth.MusicPulseLoop);
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        AudioSource NewSource(AudioClip clip)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = true;
            s.spatialBlend = 0f;
            s.priority = 32;
            s.clip = clip;
            s.outputAudioMixerGroup = AudioMix.Music; // the Music group owns the low-pass and volume
            s.volume = 0f;
            s.Play();
            return s;
        }

        void Update()
        {
            if (Board == null) return;
            float speed01 = Mathf.Clamp01(Board.Speed / Mathf.Max(1f, Board.MaxBoostSpeed));
            LayerLevel = MusicState.LayerLevel(speed01, Board.HeightAboveGround, Boost != null && Boost.SuperActive);
            Surge01 = MusicState.Surge(Time.time - _landedAt);
            _ducking = MusicState.Ducks(Board.State, Board.HeightAboveGround, _ducking);
            Ducking = _ducking;
            float level = Mathf.Clamp01(LayerLevel + 0.25f * Surge01);
            if (_lead != null) _lead.volume = level * 0.32f;
            if (_pulse != null) _pulse.volume = Mathf.Clamp01(level - 0.2f) * 0.22f;
            AudioMix.SetGain(AudioMix.MusicLeadParam, MusicState.LeadGain(level));
        }
    }
}
