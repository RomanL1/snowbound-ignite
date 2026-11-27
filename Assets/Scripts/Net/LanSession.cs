using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using UnityEngine;

namespace Snowbound
{
    public enum LanMsg : byte { Beacon = 1, Ready, Start, State, Hit, HitResult, Finish, Restart, Bye }

    /// <summary>
    /// LAN 1v1 transport (DECISIONS D4.x). Survives scene reloads. Plain UDP, no package:
    /// <list type="bullet">
    /// <item>Discovery: every peer broadcasts a beacon to each port in <see cref="DiscoveryPort"/> ..
    /// + <see cref="DiscoveryPortCount"/> from its data socket. The first other peer heard (beacon or any data packet)
    /// becomes the partner. Lower id hosts (owns the start signal).</item>
    /// <item>Each copy binds the first free discovery port exclusively. A shared port (SO_REUSEPORT) doesn't work on
    /// Linux: it hashes each unicast datagram to one of the sockets, often the sender's own, so two copies on one
    /// machine could miss each other.</item>
    /// <item>Rounds: a scene load is one round. Restart bumps the round on both sides; packets of other rounds are dropped.</item>
    /// </list>
    /// Game code gets messages through <see cref="OnMessage"/>; it never touches sockets.
    /// </summary>
    public class LanSession : MonoBehaviour
    {
        public const int DiscoveryPort = 47777, DiscoveryPortCount = 4;
        const uint Magic = 0x53424931; // "SBI1"
        const float BeaconInterval = 0.5f, PeerTimeout = 5f;

        public static LanSession Instance { get; private set; }

        public int Id { get; private set; }
        public string LocalName { get; private set; }
        public bool Paired => _peer != null;
        public bool IsHost => Paired && Id < PeerId;
        public int PeerId { get; private set; }
        public string PeerName { get; private set; } = "";
        public int Round { get; private set; }
        public int PacketsIn { get; private set; }

        /// <summary>(type, reader positioned after the header). Only from the partner, only for the current round.</summary>
        public event Action<LanMsg, BinaryReader> OnMessage;
        public event Action OnPaired, OnPeerLost;

        UdpClient _data, _discovery;
        IPEndPoint _peer;
        float _lastHeard, _nextBeacon;
        readonly List<IPEndPoint> _beaconTargets = new List<IPEndPoint>();
        readonly MemoryStream _out = new MemoryStream(256);
        BinaryWriter _w;

        /// <summary>Starts (or returns) the session. Fails soft: logs and returns null when sockets can't open.</summary>
        public static LanSession Ensure()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("LanSession");
            DontDestroyOnLoad(go);
            var s = go.AddComponent<LanSession>();
            return s.Open() ? s : null;
        }

        /// <summary>Leaves LAN play: tells the partner and closes sockets.</summary>
        public static void Shutdown()
        {
            if (Instance == null) return;
            Instance.Send(LanMsg.Bye);
            Destroy(Instance.gameObject);
        }

        bool Open()
        {
            Instance = this;
            Id = new System.Random().Next(1, int.MaxValue);
            LocalName = Environment.MachineName;
            if (LocalName.Length > 16) LocalName = LocalName.Substring(0, 16);
            _w = new BinaryWriter(_out);
            try
            {
                _data = new UdpClient(new IPEndPoint(IPAddress.Any, 0)) { EnableBroadcast = true };
            }
            catch (Exception e)
            {
                Debug.LogError($"[LAN] socket open failed: {e.Message}");
                Destroy(gameObject);
                return false;
            }
            for (int p = DiscoveryPort; p < DiscoveryPort + DiscoveryPortCount && _discovery == null; p++)
            {
                // Mono enables address reuse on Unix unless told otherwise, so switch it off before binding.
                var u = new UdpClient(AddressFamily.InterNetwork);
                try
                {
                    u.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, false);
                    u.ExclusiveAddressUse = true;
                    u.Client.Bind(new IPEndPoint(IPAddress.Any, p));
                    _discovery = u;
                }
                catch (SocketException) { u.Close(); } // taken by another copy on this machine: try the next
            }
            // All taken: we still beacon, and the peer that hears us pairs by sending to our data socket.
            if (_discovery == null)
                Debug.LogWarning($"[LAN] discovery ports {DiscoveryPort}-{DiscoveryPort + DiscoveryPortCount - 1} unavailable; beacon-only");
            BuildBeaconTargets();
            string disc = _discovery != null ? ((IPEndPoint)_discovery.Client.LocalEndPoint).Port.ToString() : "none";
            Debug.Log($"[LAN] session id={Id} data port={((IPEndPoint)_data.Client.LocalEndPoint).Port} discovery port={disc}");
            return true;
        }

        void BuildBeaconTargets()
        {
            var addrs = new List<IPAddress> { IPAddress.Broadcast, IPAddress.Loopback }; // loopback: two copies on one machine
            try
            {
                foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up) continue;
                    foreach (var ua in nic.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(ua.Address) || ua.IPv4Mask == null) continue;
                        byte[] ip = ua.Address.GetAddressBytes(), mask = ua.IPv4Mask.GetAddressBytes();
                        for (int i = 0; i < 4; i++) ip[i] = (byte)(ip[i] | ~mask[i]);
                        addrs.Add(new IPAddress(ip));
                    }
                }
            }
            catch (Exception e) { Debug.LogWarning($"[LAN] interface scan failed: {e.Message}"); }

            // -lanpeer <ip>: unicast beacons for networks that drop broadcast.
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-lanpeer" && IPAddress.TryParse(args[i + 1], out var peer))
                    addrs.Add(peer);

            foreach (var a in addrs)
                for (int p = DiscoveryPort; p < DiscoveryPort + DiscoveryPortCount; p++)
                    _beaconTargets.Add(new IPEndPoint(a, p));
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            _data?.Close();
            _discovery?.Close();
        }

        void OnApplicationQuit() { if (Instance == this) Send(LanMsg.Bye); }

        void Update()
        {
            if (_data == null) return;
            if (Time.unscaledTime >= _nextBeacon && !Paired)
            {
                _nextBeacon = Time.unscaledTime + BeaconInterval;
                var pkt = Packet(LanMsg.Beacon);
                foreach (var t in _beaconTargets) TrySend(pkt, t);
            }
            Drain(_discovery);
            Drain(_data);
            if (Paired && Time.unscaledTime - _lastHeard > PeerTimeout) LosePeer("timeout");
        }

        void Drain(UdpClient sock)
        {
            if (sock == null) return;
            try
            {
                while (sock.Available > 0)
                {
                    var from = new IPEndPoint(IPAddress.Any, 0);
                    byte[] buf = sock.Receive(ref from);
                    Handle(buf, from);
                }
            }
            catch (SocketException) { } // ICMP port unreachable from a closed peer, etc.
            catch (ObjectDisposedException) { }
        }

        void Handle(byte[] buf, IPEndPoint from)
        {
            if (buf.Length < 13) return;
            using var r = new BinaryReader(new MemoryStream(buf));
            if (r.ReadUInt32() != Magic) return;
            var type = (LanMsg)r.ReadByte();
            int sender = r.ReadInt32();
            int round = r.ReadInt32();
            if (sender == Id) return; // our own broadcast

            if (!Paired)
            {
                if (type == LanMsg.Bye) return;
                _peer = from; // beacons come from the sender's data socket, so this is its data endpoint
                PeerId = sender;
                Round = Math.Max(Round, round); // both sides converge on the higher round
                _lastHeard = Time.unscaledTime;
                Debug.Log($"[LAN] paired with {sender} at {from} host={IsHost}");
                Send(LanMsg.Ready); // lets a peer that only heard our beacon learn our endpoint
                OnPaired?.Invoke();
            }
            if (sender != PeerId) return; // a third copy on the LAN: ignore
            _lastHeard = Time.unscaledTime;
            PacketsIn++;

            switch (type)
            {
                case LanMsg.Beacon: return;
                case LanMsg.Bye: LosePeer("left"); return;
                case LanMsg.Restart:
                    if (round > Round) { Round = round; OnMessage?.Invoke(type, r); }
                    return;
            }
            if (type == LanMsg.Ready) PeerName = r.BaseStream.Position < buf.Length ? r.ReadString() : PeerName;
            if (round != Round) return;
            OnMessage?.Invoke(type, r);
        }

        void LosePeer(string why)
        {
            Debug.Log($"[LAN] lost peer {PeerId}: {why}");
            _peer = null;
            PeerId = 0;
            PeerName = "";
            OnPeerLost?.Invoke();
        }

        /// <summary>Bumps the round for both sides; the caller reloads the scene.</summary>
        public void RequestRestart()
        {
            Round++;
            for (int i = 0; i < 3; i++) Send(LanMsg.Restart);
        }

        // ------------------------------------------------------------------ writing
        /// <summary>Starts a packet; write the payload to the returned writer, then call <see cref="Flush"/>.</summary>
        public BinaryWriter Begin(LanMsg type)
        {
            _out.SetLength(0);
            _w.Write(Magic);
            _w.Write((byte)type);
            _w.Write(Id);
            _w.Write(Round);
            if (type == LanMsg.Ready) _w.Write(LocalName);
            return _w;
        }

        public void Flush()
        {
            if (_peer != null) TrySend(_out.ToArray(), _peer);
        }

        public void Send(LanMsg type)
        {
            Begin(type);
            Flush();
        }

        byte[] Packet(LanMsg type)
        {
            Begin(type);
            return _out.ToArray();
        }

        void TrySend(byte[] pkt, IPEndPoint to)
        {
            try { _data?.Send(pkt, pkt.Length, to); }
            catch (SocketException) { } // unreachable broadcast address on some interfaces
            catch (ObjectDisposedException) { }
        }
    }
}
