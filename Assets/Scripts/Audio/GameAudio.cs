using UnityEngine;
using UnityEngine.SceneManagement;

namespace Snowbound
{
    /// <summary>
    /// Spawns after the first scene load and survives reloads. On every scene load it adds a <see cref="RiderAudio"/>
    /// to each rider, and plays countdown beeps, GO and FINISH cues from <see cref="GameModeManager"/>.
    /// Master volume comes from <see cref="GameSettings.Volume"/>. Does nothing in batchmode (headless runs are silent).
    /// </summary>
    public class GameAudio : MonoBehaviour
    {
        [Range(0, 1)] public float Volume = 0.7f;

        AudioSource _ui;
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
            if (_game == null || _game.State != RunState.Countdown) return;
            int second = Mathf.CeilToInt(_game.Countdown);
            if (second != _lastBeep && second >= 1 && second <= 3) _ui.PlayOneShot(SfxSynth.CountBeep, Volume);
            _lastBeep = second;
        }
    }
}
