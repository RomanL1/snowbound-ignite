using UnityEngine;

namespace Snowbound
{
    /// <summary>
    /// Rider sound: speed-driven wind/carve/grind/boost loops plus one-shots on board, trick and boost events.
    /// The carve loop follows the surface underfoot (D6.1): packed snow, powder hush or ice scrape, crossfaded.
    /// Mixer routing (D6.2): wind on Wind, board and grab sounds on Foley, everything else on SFX.
    /// The player hears itself in 2D and gets trick/combo/IGNITE cues; rivals are 3D and only make physical sounds.
    /// Read-only consumer: subscribes to events, never changes gameplay state.
    /// </summary>
    public class RiderAudio : MonoBehaviour
    {
        [Range(0, 1)] public float Volume = 0.8f;
        public float LoopFade = 4f;           // volume units per second
        public float RivalMaxDistance = 70f;

        BoardController _board;
        BoostManager _boost;
        TrickSystem _tricks;
        RivalSystem _rival;
        AudioSource _oneShot, _foley, _wind, _carve, _powder, _ice, _grind, _boostLoop;
        bool _grabbing, _wasBoosting, _wasBoostHeld;

        public bool IsPlayer { get; private set; }

        void Awake()
        {
            _board = GetComponent<BoardController>();
            _boost = GetComponent<BoostManager>();
            _tricks = GetComponent<TrickSystem>();
            _rival = GetComponent<RivalSystem>();
            IsPlayer = _rival != null && _rival.IsPlayer;

            _oneShot = NewSource(null, AudioMix.Sfx);
            _foley = NewSource(null, AudioMix.Foley);
            _wind = NewSource(SfxSynth.WindLoop, AudioMix.Wind);
            _carve = NewSource(SfxSynth.CarveLoop, AudioMix.Foley);
            _powder = NewSource(SfxSynth.PowderLoop, AudioMix.Foley);
            _ice = NewSource(SfxSynth.IceLoop, AudioMix.Foley);
            _grind = NewSource(SfxSynth.GrindLoop, AudioMix.Foley);
            _boostLoop = NewSource(SfxSynth.BoostLoop, AudioMix.Sfx);
        }

        AudioSource NewSource(AudioClip loop, UnityEngine.Audio.AudioMixerGroup group)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.outputAudioMixerGroup = group;
            s.playOnAwake = false;
            s.spatialBlend = IsPlayer ? 0f : 1f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 5f;
            s.maxDistance = RivalMaxDistance;
            s.dopplerLevel = IsPlayer ? 0f : 0.5f;
            if (loop != null)
            {
                s.clip = loop;
                s.loop = true;
                s.volume = 0f;
                // desync identical loops between riders
                s.timeSamples = Random.Range(0, loop.samples);
                s.Play();
            }
            return s;
        }

        void OnEnable()
        {
            if (_board != null)
            {
                _board.OnPop += HandlePop;
                _board.OnLand += HandleLand;
                _board.OnBail += HandleBail;
                _board.OnHit += HandleHit;
                _board.OnGrindStart += HandleGrindStart;
            }
            if (_rival != null) _rival.OnShoveLanded += HandleShoveLanded;
            if (!IsPlayer) return;
            if (_tricks != null)
            {
                _tricks.OnTrickLanded += HandleTrick;
                _tricks.OnComboBanked += HandleBanked;
                _tricks.OnComboLost += HandleLost;
                _tricks.OnIgniteLetter += HandleLetter;
                _tricks.OnUberStarted += HandleUber;
            }
            if (_boost != null)
            {
                _boost.OnIgnite += HandleIgnite;
                _boost.OnUberStateChanged += HandleUberState;
            }
        }

        void OnDisable()
        {
            if (_board != null)
            {
                _board.OnPop -= HandlePop;
                _board.OnLand -= HandleLand;
                _board.OnBail -= HandleBail;
                _board.OnHit -= HandleHit;
                _board.OnGrindStart -= HandleGrindStart;
            }
            if (_rival != null) _rival.OnShoveLanded -= HandleShoveLanded;
            if (_tricks != null)
            {
                _tricks.OnTrickLanded -= HandleTrick;
                _tricks.OnComboBanked -= HandleBanked;
                _tricks.OnComboLost -= HandleLost;
                _tricks.OnIgniteLetter -= HandleLetter;
                _tricks.OnUberStarted -= HandleUber;
            }
            if (_boost != null)
            {
                _boost.OnIgnite -= HandleIgnite;
                _boost.OnUberStateChanged -= HandleUberState;
            }
            foreach (var s in new[] { _wind, _carve, _powder, _ice, _grind, _boostLoop }) if (s != null) s.volume = 0f;
        }

        // Settings mix: own rider vs rivals (GameSettings audio page).
        float Gain => Volume * GameSettings.ChannelGain(IsPlayer ? GameSettings.Channel.Rider : GameSettings.Channel.Rivals);

        void Play(AudioClip clip, float volume = 1f) => _oneShot.PlayOneShot(clip, volume * Gain);
        void PlayFoley(AudioClip clip, float volume = 1f) => _foley.PlayOneShot(clip, volume * Gain);

        void HandlePop(float chargeMul) => PlayFoley(SfxSynth.Pop, Mathf.Lerp(0.6f, 1f, Mathf.InverseLerp(1f, 3f, chargeMul)));
        void HandleLand(LandingInfo info)
        {
            float hard = Mathf.Lerp(0.5f, 1f, Mathf.InverseLerp(0.2f, 1.5f, info.AirTime));
            PlayFoley(info.Clean ? SfxSynth.Land : SfxSynth.LandSloppy, hard);
            if (info.Surface == SurfaceType.Powder) PlayFoley(SfxSynth.PowderLand, hard);
            else if (info.Surface == SurfaceType.Ice) PlayFoley(SfxSynth.IceLand, hard);
        }
        void HandleBail() => PlayFoley(SfxSynth.Bail);
        void HandleHit(Vector3 _) => PlayFoley(SfxSynth.Hit);
        void HandleGrindStart(Rail _) => PlayFoley(SfxSynth.RailClank, 0.8f);
        void HandleShoveLanded(RivalSystem _) => Play(SfxSynth.Hit, 0.7f);
        void HandleTrick(string _, int __) => Play(SfxSynth.TrickChime, 0.6f);
        void HandleBanked(int _) => Play(SfxSynth.ComboBanked, 0.7f);
        void HandleLost() => Play(SfxSynth.ComboLost, 0.6f);
        void HandleLetter(int index) => Play(SfxSynth.IgniteLetter(index), 0.7f);
        void HandleUber(string _) => Play(SfxSynth.UberRise, 0.7f);
        void HandleIgnite() => Play(SfxSynth.Ignite);
        void HandleUberState(bool on) { if (on) Play(SfxSynth.UberState, 0.6f); }

        void Update()
        {
            if (_board == null) return;
            float speed01 = Mathf.Clamp01(_board.Speed / Mathf.Max(1f, _board.MaxIgniteSpeed));
            var state = _board.State;
            bool grounded = state == RiderState.Grounded && !_board.IsFrozen;
            bool airborne = state == RiderState.Air;
            float steer = Mathf.Abs(_board.CurrentInput.Move.x);

            Fade(_wind, (0.05f + 0.55f * speed01 * speed01 + (airborne ? 0.15f : 0f)) * 0.6f, 0.7f + 0.8f * speed01);
            float carve = grounded ? speed01 * (0.35f + 0.65f * steer) + (_board.IsBraking ? 0.4f * speed01 : 0f) : 0f;
            var surface = _board.Surface;
            Fade(_carve, surface == SurfaceType.PackedSnow ? carve * 0.7f : 0f, 0.8f + 0.5f * speed01);
            Fade(_powder, surface == SurfaceType.Powder ? (0.25f * speed01 + carve) * 0.6f : 0f, 0.85f + 0.3f * speed01);
            Fade(_ice, surface == SurfaceType.Ice ? (0.3f * speed01 + carve) * 0.55f : 0f, 0.9f + 0.4f * speed01);

            // Grab foley: a cloth/board rustle each time a grab starts in the air.
            bool grab = airborne && _board.CurrentInput.GrabHeld;
            if (grab && !_grabbing) PlayFoley(SfxSynth.GrabRustle, 0.7f);
            _grabbing = grab;
            Fade(_grind, state == RiderState.Grinding ? 0.5f : 0f, 0.9f + 0.3f * speed01);

            bool ignite = _boost != null && _boost.IgniteActive;
            bool boosting = _boost != null && _boost.IsBoosting;
            Fade(_boostLoop, boosting ? (ignite ? 0.55f : 0.35f) : 0f, ignite ? 1.3f : 1f);

            bool wantsBoost = _board.ControlEnabled && !_board.IsFrozen && _board.State != RiderState.Wipeout
                              && _board.CurrentInput.BoostHeld;
            if (boosting && !_wasBoosting) Play(SfxSynth.BoostStart, ignite ? 0.8f : 0.65f);
            // Player-only dry cue: pressed with an empty meter, or ran dry while still holding boost.
            if (IsPlayer && _boost != null && wantsBoost && _boost.Meter <= 0.001f
                && (!_wasBoostHeld || _wasBoosting))
                Play(SfxSynth.BoostEmpty, 0.8f);
            _wasBoosting = boosting;
            _wasBoostHeld = wantsBoost;
        }

        void Fade(AudioSource s, float volume, float pitch)
        {
            s.volume = Mathf.MoveTowards(s.volume, volume * Gain, LoopFade * Time.deltaTime);
            s.pitch = Mathf.Lerp(s.pitch, pitch, 1f - Mathf.Exp(-6f * Time.deltaTime));
        }
    }
}
