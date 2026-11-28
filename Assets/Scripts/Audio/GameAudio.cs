using UnityEngine;
using UnityEngine.SceneManagement;

namespace Snowbound
{
    /// <summary>
    /// Spawns after the first scene load and survives reloads. On every scene load it adds a <see cref="RiderAudio"/>
    /// to each rider, and plays countdown beeps, GO and FINISH cues from <see cref="GameModeManager"/>.
    /// Music: during runs in every mode it plays the race playlist (every clip in Resources/Music, shuffled, back to
    /// back) until the finish line, then fades out; each run (re)load starts the current track from its top. In the
    /// front end it loops the menu track (Resources/MenuMusic). The two crossfade on scene changes. The player's finish
    /// also gets a 2D crowd cheer. Music pauses with the pause menu like every other sound. Music on/off and its volume
    /// come from <see cref="GameSettings"/>.
    /// Master and music volume drive the mixer's exposed volumes (<see cref="AudioMix"/>, D6.2). Air ducking (D6.3): while
    /// the player is airborne more than <see cref="DuckHeight"/> above the terrain the mixer blends to the Air snapshot
    /// (music low-passed, wind up) and snaps back on landing. Does nothing in batchmode (headless runs are silent).
    /// </summary>
    public class GameAudio : MonoBehaviour
    {
        [Range(0, 1)] public float Volume = 0.7f;
        [Range(0, 1)] public float MusicVolume = 0.6f;
        public float MusicFade = 1.5f; // seconds for a full fade in / out
        public float DuckHeight = 6f;  // m above terrain (GDD §7.5)
        public float DuckIn = 0.35f;   // s to muffle after crossing DuckHeight
        public float DuckOut = 0.12f;  // s for the beat to drop back in on landing

        AudioSource _ui, _music, _menuMusic;
        AudioClip[] _playlist;
        int _track;
        GameModeManager _game;
        BoardController _player;
        int _lastBeep;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Spawn()
        {
            if (Application.isBatchMode)
            {
                // Headless runs (agents, autotest) stay silent: no audio components, listener muted.
                AudioListener.volume = 0f;
                AudioListener.pause = true;
                return;
            }
            GameSettings.ApplyAudio();
            var go = new GameObject("GameAudio");
            DontDestroyOnLoad(go);
            go.AddComponent<GameAudio>();
        }

        void Awake()
        {
            _ui = gameObject.AddComponent<AudioSource>();
            _ui.playOnAwake = false;
            _ui.spatialBlend = 0f;
            _ui.outputAudioMixerGroup = AudioMix.Sfx;

            _music = NewMusicSource();
            _menuMusic = NewMusicSource();
            _menuMusic.loop = true;
            var menuClips = Resources.LoadAll<AudioClip>("MenuMusic");
            if (menuClips.Length > 0) _menuMusic.clip = menuClips[0];
            _playlist = Resources.LoadAll<AudioClip>("Music");
            for (int i = _playlist.Length - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (_playlist[i], _playlist[j]) = (_playlist[j], _playlist[i]);
            }
            _track = -1;

            SceneManager.sceneLoaded += OnSceneLoaded;
            Bind();
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Unbind();
        }

        void OnSceneLoaded(Scene _, LoadSceneMode __) => Bind();

        void Bind()
        {
            _player = null;
            foreach (var board in FindObjectsByType<BoardController>(FindObjectsInactive.Include))
            {
                if (board.GetComponent<RiderAudio>() == null) board.gameObject.AddComponent<RiderAudio>();
                var rival = board.GetComponent<RivalSystem>();
                if (rival != null && rival.IsPlayer) _player = board;
            }
            AudioMix.ResetAir();

            Unbind();
            _game = GameModeManager.Instance;
            _lastBeep = 0;
            _ui.Stop(); // don't carry the finish jingle or crowd into the next run
            if (_game != null)
            {
                _game.OnMessage += HandleMessage;
                BeginRunMusic();
            }
        }

        void Unbind()
        {
            if (_game != null) _game.OnMessage -= HandleMessage;
            _game = null;
        }

        /// <summary>D9.12 hook: an announcer sting next to the HUD line. Silent in batchmode (no GameAudio).</summary>
        public static void PlayAnnouncerCue()
        {
            var audio = FindAnyObjectByType<GameAudio>();
            if (audio != null) audio._ui.PlayOneShot(SfxSynth.AnnouncerSting, audio.Volume * 0.6f);
        }

        void HandleMessage(string title, float _)
        {
            if (title == "GO!") _ui.PlayOneShot(SfxSynth.CountGo, Volume);
            else if (title == "FINISH!")
            {
                _ui.PlayOneShot(SfxSynth.Finish, Volume);
                _ui.PlayOneShot(SfxSynth.CrowdCheer, Volume * 0.85f); // 2D: the finish-line crowd cheers for you
            }
        }

        void Update()
        {
            UpdateMix();
            UpdateMusic();
            if (_game == null || _game.State != RunState.Countdown) return;
            int second = Mathf.CeilToInt(_game.Countdown);
            if (second != _lastBeep && second >= 1 && second <= 3) _ui.PlayOneShot(SfxSynth.CountBeep, Volume);
            _lastBeep = second;
        }

        // Settings volumes onto the mixer every frame (cheap, and survives the mixer reloading), plus air ducking.
        void UpdateMix()
        {
            AudioMix.SetGain(AudioMix.MasterParam, GameSettings.Volume / (float)GameSettings.VolumeSteps);
            AudioMix.SetGain(AudioMix.MusicParam, GameSettings.ChannelGain(GameSettings.Channel.Music));
            bool duck = _player != null && ShouldDuck(_player.State, _player.HeightAboveGround, DuckHeight, AudioMix.InAir);
            AudioMix.SetAir(duck, AudioMix.InAir ? DuckOut : DuckIn);
        }

        /// <summary>
        /// Air ducking rule (D6.3): start once airborne above <paramref name="height"/>, hold for the rest of that
        /// airtime even when dropping below it, release on touchdown (or grind, wipeout).
        /// </summary>
        public static bool ShouldDuck(RiderState state, float heightAboveGround, float threshold, bool ducking)
        {
            if (state != RiderState.Air) return false;
            return ducking || heightAboveGround > threshold;
        }

        /// <summary>Race music runs until the finish line; the menu track owns the front end (D6.10).</summary>
        public static bool WantsRaceMusic(bool inRun, bool finished, bool musicOn, bool hasClips) =>
            inRun && !finished && musicOn && hasClips;

        AudioSource NewMusicSource()
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            s.priority = 0;
            s.outputAudioMixerGroup = AudioMix.Music;
            s.volume = 0f;
            return s;
        }

        /// <summary>A run scene loaded (first run, retry or mode change): start the current track from its top.</summary>
        void BeginRunMusic()
        {
            if (!GameSettings.MusicOn || _playlist.Length == 0) return;
            if (_track < 0) _track = 0;
            _music.clip = _playlist[_track];
            _music.Stop();
            _music.time = 0f;
            _music.Play();
        }

        // Run (any mode): race playlist until the finish line. Front end (no GameModeManager): menu loop.
        // Music off: both fade out.
        void UpdateMusic()
        {
            // The pause menu pauses the listener: hold the fades and track changes until it closes.
            if (AudioListener.pause) return;
            bool inRun = _game != null;
            bool finished = inRun && _game.State == RunState.Finished;
            bool wantRace = WantsRaceMusic(inRun, finished, GameSettings.MusicOn, _playlist.Length > 0);
            bool wantMenu = !inRun && GameSettings.MusicOn && _menuMusic.clip != null;
            float gain = MusicVolume;

            FadeMusic(_music, wantRace ? gain : 0f);
            FadeMusic(_menuMusic, wantMenu ? gain : 0f);

            if (wantMenu && !_menuMusic.isPlaying) _menuMusic.Play();
            // Track ended (or never started): next one. Unfocused apps report !isPlaying too, so only advance on focus.
            if (wantRace && !_music.isPlaying && Application.isFocused)
            {
                _track = (_track + 1) % _playlist.Length;
                _music.clip = _playlist[_track];
                _music.Play();
            }
        }

        void FadeMusic(AudioSource s, float target)
        {
            s.volume = Mathf.MoveTowards(s.volume, target, Time.unscaledDeltaTime / Mathf.Max(0.01f, MusicFade));
            if (target <= 0f && s.volume <= 0f && s.isPlaying) s.Stop();
        }
    }
}
