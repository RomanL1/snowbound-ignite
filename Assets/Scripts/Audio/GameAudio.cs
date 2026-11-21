using UnityEngine;
using UnityEngine.SceneManagement;

namespace Snowbound
{
    /// <summary>
    /// Spawns after the first scene load and survives reloads. On every scene load it adds a <see cref="RiderAudio"/>
    /// to each rider, and plays countdown beeps, GO and FINISH cues from <see cref="GameModeManager"/>.
    /// Music: during runs in every mode it plays the race playlist (every clip in Resources/Music, shuffled, back to
    /// back), which keeps going across restarts; in the front end it loops the menu track (Resources/MenuMusic). The two
    /// crossfade on scene changes. Music pauses with the pause menu like every other sound. Music on/off and its volume
    /// come from <see cref="GameSettings"/>.
    /// Master volume comes from <see cref="GameSettings.Volume"/>. Does nothing in batchmode (headless runs are silent).
    /// </summary>
    public class GameAudio : MonoBehaviour
    {
        [Range(0, 1)] public float Volume = 0.7f;
        [Range(0, 1)] public float MusicVolume = 0.6f;
        public float MusicFade = 1.5f; // seconds for a full fade in / out

        AudioSource _ui, _music, _menuMusic;
        AudioClip[] _playlist;
        int _track;
        GameModeManager _game;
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
            GameSettings.ApplyVolume(GameSettings.Volume);
            var go = new GameObject("GameAudio");
            DontDestroyOnLoad(go);
            go.AddComponent<GameAudio>();
        }

        void Awake()
        {
            _ui = gameObject.AddComponent<AudioSource>();
            _ui.playOnAwake = false;
            _ui.spatialBlend = 0f;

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
            foreach (var board in FindObjectsByType<BoardController>(FindObjectsInactive.Include))
                if (board.GetComponent<RiderAudio>() == null) board.gameObject.AddComponent<RiderAudio>();

            Unbind();
            _game = GameModeManager.Instance;
            _lastBeep = 0;
            if (_game != null) _game.OnMessage += HandleMessage;
        }

        void Unbind()
        {
            if (_game != null) _game.OnMessage -= HandleMessage;
            _game = null;
        }

        void HandleMessage(string title, float _)
        {
            if (title == "GO!") _ui.PlayOneShot(SfxSynth.CountGo, Volume);
            else if (title == "FINISH!") _ui.PlayOneShot(SfxSynth.Finish, Volume);
        }

        void Update()
        {
            UpdateMusic();
            if (_game == null || _game.State != RunState.Countdown) return;
            int second = Mathf.CeilToInt(_game.Countdown);
            if (second != _lastBeep && second >= 1 && second <= 3) _ui.PlayOneShot(SfxSynth.CountBeep, Volume);
            _lastBeep = second;
        }

        AudioSource NewMusicSource()
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            s.priority = 0;
            s.volume = 0f;
            return s;
        }

        // Run (any mode): race playlist. Front end (no GameModeManager): menu loop. Music off: both fade out.
        void UpdateMusic()
        {
            // The pause menu pauses the listener: hold the fades and track changes until it closes.
            if (AudioListener.pause) return;
            bool inRun = _game != null;
            bool wantRace = inRun && GameSettings.MusicOn && _playlist.Length > 0;
            bool wantMenu = !inRun && GameSettings.MusicOn && _menuMusic.clip != null;
            float gain = MusicVolume * GameSettings.ChannelGain(GameSettings.Channel.Music);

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
