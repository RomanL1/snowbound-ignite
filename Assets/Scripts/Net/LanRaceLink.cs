using System.IO;
using UnityEngine;

namespace Snowbound
{
    /// <summary>
    /// Scene side of a LAN 1v1 race (DECISIONS D4.x). Added by <see cref="GameModeManager"/> in <see cref="GameMode.Lan"/>.
    /// Each machine is authoritative over its own rider: it sends that rider's inputs + state at
    /// <see cref="SendRate"/> Hz and simulates the partner's rider from the partner's inputs, pulled toward the
    /// partner's state. Shoves / aura knocks on the partner travel as <see cref="ShoveHit"/> and resolve over there.
    /// The host (lower session id) starts the countdown once both scenes are loaded.
    /// </summary>
    public class LanRaceLink : MonoBehaviour
    {
        const float SendRate = 30f, CorrectBlend = 0.3f, ResendInterval = 0.25f;

        public GameModeManager Game;
        public RivalSystem Local;
        public RivalSystem Remote;

        public int StatesIn { get; private set; }
        public float RemoteProgress { get; private set; }
        public bool RemoteFinished { get; private set; }
        public float RemoteTime { get; private set; }
        public bool Started { get; private set; }
        public string Status { get; private set; } = "";

        LanSession _net;
        NetInputSource _remoteInput;
        TrickSystem _localTricks;
        float _nextSend, _nextResend;
        int _uberCount, _hitSeq, _finishSends;
        readonly System.Collections.Generic.Dictionary<int, (RivalSystem victim, ShoveHit hit)> _pending =
            new System.Collections.Generic.Dictionary<int, (RivalSystem, ShoveHit)>();

        void Start()
        {
            _net = LanSession.Ensure();
            if (_net == null) { Status = "LAN UNAVAILABLE (network error)"; return; }
            _net.OnMessage += Handle;
            _net.OnPeerLost += PeerLost;
            _net.OnPaired += Repaired;
            RivalSystem.OnRemoteHit += SendHit;

            // The partner's body: an AI rider with its brain swapped for the network.
            var ai = Remote.GetComponent<AIInputSource>();
            if (ai != null) ai.enabled = false;
            _remoteInput = Remote.gameObject.AddComponent<NetInputSource>();
            Remote.Board.InputSource = _remoteInput;
            if (Remote.Boost != null) Remote.Boost.InputSource = _remoteInput;
            Remote.Board.RubberBand = 1f;
            Remote.IsRemote = true;
            Remote.RiderId = "LanPeer";
            Remote.DisplayName = "P2";
            Remote.gameObject.SetActive(_net.Paired);

            _localTricks = Local.GetComponent<TrickSystem>();
            if (_localTricks != null) _localTricks.OnUberStarted += _ => _uberCount++;
            PlaceRiders();
        }

        void OnDestroy()
        {
            RivalSystem.OnRemoteHit -= SendHit;
            if (_net == null) return;
            _net.OnMessage -= Handle;
            _net.OnPeerLost -= PeerLost;
            _net.OnPaired -= Repaired;
        }

        /// <summary>Host on the left lane, guest on the right, same on both screens.</summary>
        void PlaceRiders()
        {
            var course = CourseInfo.Instance;
            if (course == null || !_net.Paired) return;
            float side = _net.IsHost ? -3f : 3f;
            Place(Local, course.ToWorld(new Vector3(side, 0.5f, 10f)));
            Place(Remote, course.ToWorld(new Vector3(-side, 0.5f, 10f)));
        }

        static void Place(RivalSystem r, Vector3 pos)
        {
            var rb = r.GetComponent<Rigidbody>();
            rb.position = pos;
            r.transform.position = pos;
        }

        void Update()
        {
            if (_net == null) return;
            if (!_net.Paired) { Status = "LAN 1V1: SEARCHING FOR PLAYER 2..."; return; }
            if (!Remote.gameObject.activeSelf)
            {
                Remote.gameObject.SetActive(true);
                Remote.Board.SetFrozen(Game.State == RunState.Countdown);
                PlaceRiders();
            }
            Status = $"LAN 1V1 vs {(_net.PeerName.Length > 0 ? _net.PeerName : "P2")}{(_net.IsHost ? "  (HOST)" : "")}";

            float now = Time.unscaledTime;
            if (now >= _nextResend)
            {
                _nextResend = now + ResendInterval;
                if (!Started) _net.Send(LanMsg.Ready);
                else if (_net.IsHost && Game.State == RunState.Countdown) SendStart();
                if (_finishSends > 0) { _finishSends--; SendFinish(); }
            }
            if (Started && now >= _nextSend)
            {
                _nextSend = now + 1f / SendRate;
                SendState();
            }
            if (Remote.gameObject.activeSelf && CourseInfo.Instance != null)
                RemoteProgress = Mathf.Max(RemoteProgress, CourseInfo.Instance.Progress(Remote.transform.position));
        }

        void Handle(LanMsg type, BinaryReader r)
        {
            switch (type)
            {
                case LanMsg.Ready:
                    if (_net.IsHost && !Started) { SendStart(); BeginRace(Game.CountdownSeconds); }
                    break;
                case LanMsg.Start:
                    float remaining = r.ReadSingle();
                    if (!Started) BeginRace(remaining);
                    break;
                case LanMsg.State: ReadState(r); break;
                case LanMsg.Hit: ReadHit(r); break;
                case LanMsg.HitResult: ReadHitResult(r); break;
                case LanMsg.Finish:
                    if (RemoteFinished) break;
                    RemoteFinished = true;
                    RemoteTime = r.ReadSingle();
                    Game.RemoteFinished(Remote, RemoteTime);
                    break;
                case LanMsg.Restart: Game.ReloadForLan(); break;
            }
        }

        void BeginRace(float countdown)
        {
            Started = true;
            PlaceRiders();
            Game.BeginLanCountdown(countdown);
            Debug.Log($"[LAN] race start round={_net.Round} host={_net.IsHost} countdown={countdown:0.00}");
        }

        /// <summary>A new partner mid-race: start over so both sides go through the ready handshake.</summary>
        void Repaired()
        {
            if (Started) Game.ReloadForLan();
        }

        void PeerLost()
        {
            if (Remote != null) Remote.gameObject.SetActive(false);
            Game.LanPeerLost();
        }

        // ------------------------------------------------------------------ messages
        void SendStart()
        {
            var w = _net.Begin(LanMsg.Start);
            w.Write(Started ? Game.Countdown : Game.CountdownSeconds);
            _net.Flush();
        }

        void SendState()
        {
            var b = Local.Board;
            var input = b.CurrentInput;
            var w = _net.Begin(LanMsg.State);
            Write(w, Local.transform.position);
            Write(w, b.Velocity);
            Quaternion q = Local.transform.rotation;
            w.Write(q.x); w.Write(q.y); w.Write(q.z); w.Write(q.w);
            w.Write((byte)b.State);
            w.Write(input.Move.x); w.Write(input.Move.y);
            w.Write(input.TrickMove.x); w.Write(input.TrickMove.y);
            w.Write((byte)((input.JumpHeld ? 1 : 0) | (input.BoostHeld ? 2 : 0) | (input.GrabHeld ? 4 : 0) | (input.TweakHeld ? 8 : 0)
                | (Local.Boost != null && Local.Boost.IgniteActive ? 16 : 0)));
            w.Write(input.Press);
            w.Write((byte)input.Grab);
            w.Write(_uberCount);
            w.Write(Local.Boost != null ? Local.Boost.Meter : 0f);
            _net.Flush();
        }

        void ReadState(BinaryReader r)
        {
            Vector3 pos = Read(r), vel = Read(r);
            var rot = new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            var state = (RiderState)r.ReadByte();
            var input = new RiderInputState
            {
                Move = new Vector2(r.ReadSingle(), r.ReadSingle()),
                TrickMove = new Vector2(r.ReadSingle(), r.ReadSingle()),
            };
            byte flags = r.ReadByte();
            input.JumpHeld = (flags & 1) != 0;
            input.BoostHeld = (flags & 2) != 0;
            input.GrabHeld = (flags & 4) != 0;
            input.TweakHeld = (flags & 8) != 0;
            bool ignite = (flags & 16) != 0;
            input.Press = r.ReadSingle();
            input.Grab = (GrabKind)r.ReadByte();
            int uberCount = r.ReadInt32();
            float meter = r.ReadSingle();
            StatesIn++;
            if (!Remote.gameObject.activeSelf) return;

            _remoteInput.Apply(input, uberCount);
            if (Remote.Boost != null)
            {
                Remote.Boost.Meter = meter;
                // The partner's IGNITE comes from its own letters; replicate it so its hand aura shows here.
                if (ignite) Remote.Boost.ActivateIgnite();
            }
            // LAN latency is a few ms: extrapolate one send interval's worth isn't needed, blend straight in.
            Remote.Board.NetCorrect(pos, vel, rot.normalized, state, CorrectBlend);
        }

        void SendHit(RivalSystem attacker, RivalSystem victim, ShoveHit hit)
        {
            if (attacker != Local || victim != Remote || !_net.Paired) return;
            int id = ++_hitSeq;
            _pending[id] = (victim, hit);
            var w = _net.Begin(LanMsg.Hit);
            w.Write(id);
            w.Write(hit.Heavy);
            w.Write(hit.Aura);
            Write(w, hit.PushDir);
            _net.Flush();
        }

        void ReadHit(BinaryReader r)
        {
            int id = r.ReadInt32();
            var hit = new ShoveHit { AttackerId = Remote.RiderId, Heavy = r.ReadBoolean(), Aura = r.ReadBoolean(), PushDir = Read(r) };
            var result = Local.ReceiveHit(Remote, hit);
            if (hit.Aura) return;
            var w = _net.Begin(LanMsg.HitResult);
            w.Write(id);
            w.Write(result.Bailed);
            w.Write(result.Stolen);
            _net.Flush();
        }

        void ReadHitResult(BinaryReader r)
        {
            int id = r.ReadInt32();
            var result = new ShoveResult { Bailed = r.ReadBoolean(), Stolen = r.ReadSingle() };
            if (!_pending.TryGetValue(id, out var p)) return;
            _pending.Remove(id);
            Local.ConfirmRemoteHit(p.victim, p.hit, result);
        }

        /// <summary>Called by <see cref="GameModeManager"/> when the local rider crosses the line.</summary>
        public void LocalFinished()
        {
            _finishSends = 8; // a few resends: UDP, and the partner's result depends on it
            SendFinish();
        }

        void SendFinish()
        {
            var w = _net.Begin(LanMsg.Finish);
            w.Write(Game.RunTime);
            _net.Flush();
        }

        /// <summary>Asks the partner to reload too (R / Enter in LAN).</summary>
        public void RequestRestart()
        {
            if (_net != null && _net.Paired) _net.RequestRestart();
        }

        static void Write(BinaryWriter w, Vector3 v) { w.Write(v.x); w.Write(v.y); w.Write(v.z); }
        static Vector3 Read(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
    }
}
