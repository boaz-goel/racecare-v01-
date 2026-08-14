using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using UnityEngine;
using UnityEngine.SceneManagement;
using RacingProject.Track;

namespace RacingProject.Network
{
    /// <summary>
    /// LAN Head-to-Head session (RACEQUEST_NETWORKING_SPEC.md — Layer 1, Mode 3).
    /// Same-router play for 2-4 phones/PCs: one player HOSTS, others JOIN via
    /// auto-discovery (UDP broadcast) or direct IP. Host-authoritative:
    ///  - clients send NetworkInputData at 30 Hz,
    ///  - the host simulates every car with real VehicleController physics,
    ///  - the host broadcasts car state at 20 Hz; clients interpolate proxies.
    /// No cloud, no accounts, no Photon dependency — pure sockets. When Fusion 2
    /// lands, this class is the piece that gets replaced; inputs/state already
    /// match the spec's structs.
    /// All socket work happens on the main thread (non-blocking polls) — no locks.
    /// </summary>
    public class LanRaceSession : MonoBehaviour
    {
        public static LanRaceSession Instance { get; private set; }
        public static bool Active => Instance != null && Instance._role != Role.None;

        public enum Role { None, Host, Client }

        public class PlayerSlot
        {
            public byte Id;
            public string Name;
            public IPEndPoint EndPoint;       // host-side: where the client lives
            public NetworkInputRelay Relay;   // host-side: feeds the simulated car
            public RemoteVehicleProxy Proxy;  // interpolated proxy car (remote players)
            public GameObject Car;
            public float LastSeen;
            // CLIENT AUTHORITY: freshest state the client reported for its own car
            public LanProtocol.CarState LastState;
            public bool HasClientState;
            public uint LastClientSeq;
        }

        public Role CurrentRole => _role;
        public bool RaceStarted { get; private set; }
        public string HostName => _playerName;
        public IReadOnlyList<PlayerSlot> Players => _players;
        public string StatusLine { get; private set; } = "";

        public struct DiscoveredHost
        {
            public IPEndPoint EndPoint;
            public string Name;
            public int PlayerCount;
            public float FoundAt;
        }
        public readonly List<DiscoveredHost> Discovered = new();

        private Role _role = Role.None;
        private UdpClient _socket;          // game traffic
        private UdpClient _discoverySocket; // host: answers "who's there?"
        private IPEndPoint _hostEndPoint;   // client: where the host lives
        private readonly List<PlayerSlot> _players = new();
        private byte _myId;
        private string _playerName = "Racer";
        private uint _inputSeq;
        private float _nextStateSend, _nextInputSend, _nextPing, _nextDiscover;
        private float _nextJoinRetry;   // JOIN is UDP — resend until welcomed
        private bool _welcomed;         // client: host confirmed our id
        private uint _stateSeq;         // host: state broadcast counter
        private uint _lastStateSeen;    // client: newest state seq applied (stale-drop)
        private uint _clientStateSeq;   // client: own-state counter
        private GameObject _localCarTemplate;

        public static LanRaceSession Ensure()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("LanRaceSession");
            DontDestroyOnLoad(go);
            return go.AddComponent<LanRaceSession>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            _playerName = "Racer-" + UnityEngine.Random.Range(100, 999);
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            CloseSockets();
            if (Instance == this) Instance = null;
        }

        private Track.LapTracker _lapTracker;
        private bool _raceOverLogged;

        /// <summary>
        /// True once the LOCAL player has crossed the line. Relaying stops here: the race
        /// is decided, the results screen is up, and continuing to stream state means the
        /// UI is drawn on top of a still-running networked simulation.
        ///
        /// The session deliberately stays OPEN — other players may still be driving, and
        /// tearing the sockets down the instant one car finishes would drop everybody
        /// else. Teardown happens on leaving the race scene (see OnSceneLoaded).
        /// </summary>
        private bool LocalRaceOver
        {
            get
            {
                if (_lapTracker == null)
                {
                    var rm = GameObject.Find("RaceManager");
                    if (rm != null) _lapTracker = rm.GetComponent<Track.LapTracker>();
                    if (_lapTracker == null) return false;
                }
                bool over = _lapTracker.RaceFinished;
                if (over && !_raceOverLogged)
                {
                    _raceOverLogged = true;
                    Debug.Log("[LAN] local race finished - relay stopped, session still open");
                }
                return over;
            }
        }

        // ------------------------------------------------ lobby API (used by HUD)

        public void StartHosting()
        {
            Leave();
            try
            {
                _socket = new UdpClient(LanProtocol.GamePort);
                _discoverySocket = new UdpClient(LanProtocol.DiscoveryPort);
                _socket.Client.Blocking = false;
                _discoverySocket.Client.Blocking = false;
            }
            catch (SocketException e)
            {
                StatusLine = "Port busy — is another host running? (" + e.SocketErrorCode + ")";
                CloseSockets();
                return;
            }
            _role = Role.Host;
            _myId = 0;
            _players.Clear();
            _players.Add(new PlayerSlot { Id = 0, Name = _playerName + " (HOST)", LastSeen = Time.unscaledTime });
            StatusLine = "Hosting on " + LocalIp() + " — waiting for players…";
            RacingProject.Utility.GameLogger.Log("LAN host started on " + LocalIp(), RacingProject.Utility.Tag.NET);
        }

        public void StartDiscovery()
        {
            Leave();
            _socket = new UdpClient(0) { EnableBroadcast = true };
            _socket.Client.Blocking = false;
            _role = Role.Client;
            StatusLine = "Searching for hosts on this Wi-Fi…";
            _nextDiscover = 0f;
            Discovered.Clear();
        }

        public void JoinHost(IPEndPoint host)
        {
            if (_socket == null) StartDiscovery();
            _hostEndPoint = host;
            Send(LanProtocol.EncodeString(LanProtocol.MsgJoin, _playerName), host);
            StatusLine = "Joining " + host.Address + "…";
        }

        public void JoinByIp(string ip)
        {
            if (IPAddress.TryParse(ip.Trim(), out var addr))
                JoinHost(new IPEndPoint(addr, LanProtocol.GamePort));
            else
                StatusLine = "Not a valid IP: " + ip;
        }

        /// <summary>Host presses START RACE — everyone loads the race scene.</summary>
        public void BeginRace()
        {
            if (_role != Role.Host) return;
            RaceStarted = true;
            Broadcast(new[] { LanProtocol.MsgStart });
            LoadRaceScene();
        }

        public void Leave()
        {
            if (_role == Role.Client && _hostEndPoint != null && _socket != null)
                Send(new[] { LanProtocol.MsgLeave, _myId }, _hostEndPoint);
            if (_role == Role.Host)
                Broadcast(new[] { LanProtocol.MsgLeave, (byte)0 });
            CloseSockets();
            _role = Role.None;
            RaceStarted = false;
            _players.Clear();
            Discovered.Clear();
            _hostEndPoint = null;
            _welcomed = false;
            // The LapTracker belonged to the race scene that is going away; keeping the
            // reference would leave the next session reading a destroyed component.
            _lapTracker = null;
            _raceOverLogged = false;
            _lastStateSeen = 0;
            _stateSeq = 0;
            _clientStateSeq = 0;
            StatusLine = "";
        }

        private void CloseSockets()
        {
            try { _socket?.Close(); } catch { /* shutting down */ }
            try { _discoverySocket?.Close(); } catch { /* shutting down */ }
            _socket = null;
            _discoverySocket = null;
        }

        public static string LocalIp()
        {
            // UDP-connect trick: asks the OS which interface routes outward — reliable
            // where DNS enumeration returned the wrong adapter (VPN, emulator, USB).
            try
            {
                using var probe = new UdpClient();
                probe.Connect("8.8.8.8", 65530);
                if (probe.Client.LocalEndPoint is IPEndPoint ep && !IPAddress.IsLoopback(ep.Address))
                    return ep.Address.ToString();
            }
            catch { /* offline — fall through */ }
            try
            {
                foreach (var ip in Dns.GetHostEntry(Dns.GetHostName()).AddressList)
                    if (ip.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip))
                        return ip.ToString();
            }
            catch { /* no network */ }
            return "127.0.0.1";
        }

        // ------------------------------------------------ pump

        private void Update()
        {
            if (_role == Role.None) return;
            PumpSocket(_socket);
            if (_role == Role.Host) PumpSocket(_discoverySocket);

            float now = Time.unscaledTime;

            if (_role == Role.Client)
            {
                // lobby: re-broadcast discovery every second until joined.
                // BOTH broadcast flavors — many routers/phone hotspots drop the
                // global 255.255.255.255 but pass the subnet-directed x.y.z.255.
                if (_hostEndPoint == null && now >= _nextDiscover)
                {
                    _nextDiscover = now + 1f;
                    var msg = new[] { LanProtocol.MsgDiscover };
                    try
                    {
                        _socket.Send(msg, msg.Length,
                            new IPEndPoint(IPAddress.Broadcast, LanProtocol.DiscoveryPort));
                        var subnet = SubnetBroadcast();
                        if (subnet != null)
                            _socket.Send(msg, msg.Length,
                                new IPEndPoint(subnet, LanProtocol.DiscoveryPort));
                    }
                    catch (SocketException) { /* wifi hiccup — retry next tick */ }
                    Discovered.RemoveAll(d => now - d.FoundAt > 6f);
                }

                // JOIN over UDP can vanish — retry every second until WELCOME lands
                // (the old one-shot join left "Joining…" hanging forever on one drop)
                if (_hostEndPoint != null && !_welcomed && now >= _nextJoinRetry)
                {
                    _nextJoinRetry = now + 1f;
                    Send(LanProtocol.EncodeString(LanProtocol.MsgJoin, _playerName), _hostEndPoint);
                    StatusLine = "Joining " + _hostEndPoint.Address + "… (retrying)";
                }

                if (_hostEndPoint != null && now >= _nextPing)
                {
                    _nextPing = now + 2f;
                    Send(new[] { LanProtocol.MsgPing, _myId }, _hostEndPoint);
                }

                // CLIENT AUTHORITY: stream our own simulated car to the host
                if (RaceStarted && !LocalRaceOver && _welcomed && now >= _nextInputSend)
                {
                    _nextInputSend = now + 1f / LanProtocol.InputSendRate;
                    SendLocalState();
                }
            }

            if (_role == Role.Host)
            {
                if (RaceStarted && !LocalRaceOver && now >= _nextStateSend)
                {
                    _nextStateSend = now + 1f / LanProtocol.StateSendRate;
                    BroadcastState();
                }
                // prune silent clients (10s)
                for (int i = _players.Count - 1; i >= 1; i--)
                    if (now - _players[i].LastSeen > 10f)
                    {
                        StatusLine = _players[i].Name + " disconnected.";
                        if (_players[i].Car != null) Destroy(_players[i].Car);
                        _players.RemoveAt(i);
                    }
            }
        }

        private void PumpSocket(UdpClient socket)
        {
            if (socket == null) return;
            for (int guard = 0; guard < 64; guard++)
            {
                if (socket.Available <= 0) return;
                IPEndPoint from = new(IPAddress.Any, 0);
                byte[] data;
                try { data = socket.Receive(ref from); }
                catch (SocketException) { return; }
                if (data == null || data.Length == 0) continue;
                HandlePacket(data, from, socket == _discoverySocket);
            }
        }

        private void HandlePacket(byte[] data, IPEndPoint from, bool onDiscovery)
        {
            using var ms = new MemoryStream(data);
            using var r = new BinaryReader(ms);
            byte msg = r.ReadByte();

            switch (msg)
            {
                case LanProtocol.MsgDiscover when _role == Role.Host:
                    var reply = LanProtocol.EncodeString(LanProtocol.MsgHostInfo,
                        _playerName + "|" + _players.Count);
                    (onDiscovery ? _discoverySocket : _socket)?.Send(reply, reply.Length, from);
                    break;

                case LanProtocol.MsgHostInfo when _role == Role.Client:
                {
                    string[] parts = r.ReadString().Split('|');
                    var host = new IPEndPoint(from.Address, LanProtocol.GamePort);
                    Discovered.RemoveAll(d => d.EndPoint.Equals(host));
                    Discovered.Add(new DiscoveredHost
                    {
                        EndPoint = host,
                        Name = parts[0],
                        PlayerCount = parts.Length > 1 && int.TryParse(parts[1], out int c) ? c : 1,
                        FoundAt = Time.unscaledTime
                    });
                    StatusLine = Discovered.Count + " host(s) found";
                    break;
                }

                case LanProtocol.MsgJoin when _role == Role.Host:
                {
                    if (_players.Count >= LanProtocol.MaxPlayers) break;
                    string name = r.ReadString();
                    var existing = _players.Find(p => from.Equals(p.EndPoint));
                    byte id = existing?.Id ?? (byte)_players.Count;
                    if (existing == null)
                        _players.Add(new PlayerSlot
                        {
                            Id = id, Name = name, EndPoint = from, LastSeen = Time.unscaledTime
                        });
                    var welcome = LanProtocol.EncodeString(LanProtocol.MsgWelcome, id.ToString());
                    _socket.Send(welcome, welcome.Length, from);
                    StatusLine = name + " joined (" + _players.Count + "/" + LanProtocol.MaxPlayers + ")";
                    if (RaceStarted)
                    {
                        // late joiner — tell them to load in, give them a car
                        Send(new[] { LanProtocol.MsgStart }, from);
                        EnsureHostCar(_players.Find(p => p.Id == id));
                    }
                    break;
                }

                case LanProtocol.MsgWelcome when _role == Role.Client:
                    if (byte.TryParse(r.ReadString(), out _myId))
                        StatusLine = "Joined! Waiting for host to start…";
                    _hostEndPoint = new IPEndPoint(from.Address, LanProtocol.GamePort);
                    _welcomed = true;
                    break;

                case LanProtocol.MsgStart when _role == Role.Client:
                    if (!RaceStarted)
                    {
                        RaceStarted = true;
                        LoadRaceScene();
                    }
                    break;

                case LanProtocol.MsgInput when _role == Role.Host:
                {
                    // LEGACY (pre client-authority): older clients streamed inputs for
                    // the host to simulate. Kept only as a keepalive — current clients
                    // send MsgClientState instead.
                    LanProtocol.TryDecodeInput(r, out byte pid, out _, out _);
                    var slot = _players.Find(p => p.Id == pid);
                    if (slot != null) slot.LastSeen = Time.unscaledTime;
                    break;
                }

                case LanProtocol.MsgState when _role == Role.Client:
                {
                    // STALE-DROP: UDP reorders — an old packet applied as "newest"
                    // snapped cars BACKWARD (the strange jumps). Sequence-guarded now.
                    uint seq = r.ReadUInt32();
                    if (seq != 0 && _lastStateSeen != 0 && seq <= _lastStateSeen) break;
                    _lastStateSeen = seq;

                    byte count = r.ReadByte();
                    for (int i = 0; i < count; i++)
                    {
                        var state = LanProtocol.ReadCarState(r);
                        // CLIENT AUTHORITY: never apply host echoes to our OWN car —
                        // we simulate it locally (zero input lag)
                        if (state.Id == _myId) continue;
                        var slot = _players.Find(p => p.Id == state.Id);
                        if (slot == null)
                        {
                            slot = new PlayerSlot { Id = state.Id, Name = "P" + state.Id };
                            _players.Add(slot);
                        }
                        slot.LastSeen = Time.unscaledTime;
                        if (slot.Proxy == null && RaceStarted) EnsureClientCar(slot);
                        if (slot.Proxy != null) slot.Proxy.ApplySnapshot(state);
                    }
                    break;
                }

                case LanProtocol.MsgClientState when _role == Role.Host:
                {
                    // client's own-car state: adopt it into that player's proxy car
                    uint cseq = r.ReadUInt32();
                    var cstate = LanProtocol.ReadCarState(r);
                    var cslot = _players.Find(p => p.Id == cstate.Id);
                    if (cslot == null || (cslot.LastClientSeq != 0 && cseq <= cslot.LastClientSeq)) break;
                    cslot.LastClientSeq = cseq;
                    cslot.LastSeen = Time.unscaledTime;
                    cslot.LastState = cstate;
                    cslot.HasClientState = true;
                    if (cslot.Car == null && RaceStarted) EnsureHostCar(cslot);
                    if (cslot.Proxy != null) cslot.Proxy.ApplySnapshot(cstate);
                    break;
                }

                case LanProtocol.MsgPing when _role == Role.Host:
                {
                    byte pid = r.ReadByte();
                    var slot = _players.Find(p => p.Id == pid);
                    if (slot != null) slot.LastSeen = Time.unscaledTime;
                    break;
                }

                case LanProtocol.MsgLeave:
                {
                    byte pid = r.ReadByte();
                    if (_role == Role.Client && pid == 0)
                    {
                        StatusLine = "Host left the session.";
                        Leave();
                    }
                    else if (_role == Role.Host)
                    {
                        int idx = _players.FindIndex(p => p.Id == pid);
                        if (idx > 0)
                        {
                            if (_players[idx].Car != null) Destroy(_players[idx].Car);
                            _players.RemoveAt(idx);
                        }
                    }
                    break;
                }
            }
        }

        private void Send(byte[] data, IPEndPoint to)
        {
            try { _socket?.Send(data, data.Length, to); }
            catch (SocketException) { /* transient — UDP */ }
        }

        private void Broadcast(byte[] data)
        {
            foreach (var p in _players)
                if (p.EndPoint != null)
                    Send(data, p.EndPoint);
        }

        // ------------------------------------------------ race wiring

        private static void LoadRaceScene()
        {
            var settings = GameFlow.GameFlowSettings.Instance;
            string race = settings != null ? settings.raceScene : "Prototype";
            GameFlow.LoadingScreenController.NextScene = race;
            SceneManager.LoadScene(settings != null ? settings.loadingScene : "Loading");
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (_role == Role.None) return;
            var settings = GameFlow.GameFlowSettings.Instance;
            string race = settings != null ? settings.raceScene : "Prototype";

            // LEAVING THE RACE ENDS THE SESSION (Boaz's playtest with his brothers,
            // 2026-08-07: "when the race finishes the screen goes black and nothing works,
            // you have to force-quit the app").
            //
            // The networking layer had NO concept of a race ending — `grep -c RaceFinished`
            // over this file returned 0, and Leave() was only ever called from the lobby.
            // So the session survived the scene change (it is DontDestroyOnLoad), kept
            // RaceStarted true, kept the sockets open and kept relaying input for cars that
            // no longer existed. Whatever loaded next was standing on a live race.
            //
            // Any scene that is not the race scene means the race is over, however the
            // player got there — results screen, menu button, or a crash-out. One rule,
            // no path can miss it.
            if (scene.name != race)
            {
                if (RaceStarted || _welcomed)
                {
                    Debug.Log("[LAN] left the race scene - closing the session");
                    Leave();
                }
                return;
            }
            if (!RaceStarted) return;
            // Defer one frame so Quick Play bootstrap (PlayerCar etc.) finishes Awake.
            StartCoroutine(SetupAfterLoad());
        }

        private System.Collections.IEnumerator SetupAfterLoad()
        {
            yield return null;
            var playerCar = GameObject.Find("PlayerCar");
            if (playerCar == null)
            {
                StatusLine = "Race scene has no PlayerCar — run Quick Play Setup.";
                yield break;
            }
            _localCarTemplate = playerCar;
            DisableSceneBots();
            PlaceOnGrid(playerCar, _role == Role.Host ? (byte)0 : _myId);

            if (_role == Role.Host)
            {
                foreach (var slot in _players)
                {
                    if (slot.Id == 0) { slot.Car = playerCar; continue; }
                    EnsureHostCar(slot);
                }
            }
            else
            {
                // Local car becomes a host-driven proxy; input keeps being read + sent.
                var mySlot = _players.Find(p => p.Id == _myId) ??
                             new PlayerSlot { Id = _myId, Name = _playerName };
                if (!_players.Contains(mySlot)) _players.Add(mySlot);
                mySlot.Car = playerCar;
                // CLIENT AUTHORITY (MP-1): our own car keeps FULL local physics —
                // the old proxy-of-host-state here was the 100-200ms input lag that
                // made client driving feel broken. We stream our state to the host.
            }
        }

        private void EnsureHostCar(PlayerSlot slot)
        {
            // CLIENT AUTHORITY (MP-1): the host no longer SIMULATES client cars from
            // relayed inputs — each client owns its own car and streams state. On the
            // host, client cars are interpolated proxies, same as remote cars on clients.
            if (slot.Car != null || _localCarTemplate == null) return;
            slot.Car = CloneCar(slot, out var go);
            slot.Proxy = go.AddComponent<RemoteVehicleProxy>();
            slot.Proxy.Configure(slot.Id);
        }

        private void EnsureClientCar(PlayerSlot slot)
        {
            if (slot.Proxy != null || slot.Id == _myId || _localCarTemplate == null) return;
            slot.Car = CloneCar(slot, out var go);
            slot.Proxy = go.AddComponent<RemoteVehicleProxy>();
            slot.Proxy.Configure(slot.Id);
        }

        /// <summary>
        /// Put a car on its OWN grid slot. This is the fix for Boaz's playtest report
        /// (2026-08-07): "the player who connected was positioned at exactly the same
        /// point I was."
        ///
        /// He was right, and it was not a rendering artefact — there was no grid at all.
        /// Every player spawned their own PlayerCar at the scene's single spawn point and
        /// then streamed THAT position over the network, so every car really did occupy
        /// the same metre of tarmac. CloneCar's 3.2 m nudge only moved the placeholder
        /// until the first state packet arrived and snapped it back on top.
        ///
        /// Two rows of two, staggered back — the same shape as a real starting grid, and
        /// far enough apart that the physics does not fight over the same space at the
        /// lights. Applied to the LOCAL car before the first packet is ever sent, so the
        /// position that goes out on the wire is already correct.
        /// </summary>
        private static void PlaceOnGrid(GameObject car, byte gridIndex)
        {
            if (car == null) return;
            const float LaneHalf = 2.6f;   // sideways offset from the centreline
            const float RowGap = 7.0f;     // metres between rows

            int row = gridIndex / 2;
            int side = gridIndex % 2 == 0 ? -1 : 1;
            Vector3 local = new(side * LaneHalf, 0f, -RowGap * row);

            var t = car.transform;
            t.position += t.TransformVector(local);

            // A Rigidbody that was already asleep at the old spot keeps its stale pose
            // unless it is told; without this the visual moves and the physics does not.
            var rb = car.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.position = t.position;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            Debug.Log($"[LAN] {car.name} placed on grid slot {gridIndex} (row {row}, " +
                      $"{(side < 0 ? "left" : "right")})");
        }

        private GameObject CloneCar(PlayerSlot slot, out GameObject go)
        {
            go = Instantiate(_localCarTemplate);
            go.name = "NetCar_" + slot.Id;
            // strip player-only pieces from the clone
            foreach (var comp in go.GetComponents<InputSystem.PlayerVehicleInput>()) Destroy(comp);
            foreach (var comp in go.GetComponents<Vehicle.CleanFlowSystem>()) Destroy(comp);
            foreach (var comp in go.GetComponents<Vehicle.FeelTelemetryProbe>()) Destroy(comp);
            foreach (var comp in go.GetComponents<RemoteVehicleProxy>()) Destroy(comp);
            foreach (var comp in go.GetComponents<NetworkInputRelay>()) Destroy(comp);
            // Placeholder pose only — the proxy overwrites this the moment real state
            // arrives. It still uses the grid so a car that has not reported yet sits
            // somewhere sensible instead of inside the local car.
            go.transform.position = _localCarTemplate.transform.position;
            go.transform.rotation = _localCarTemplate.transform.rotation;
            PlaceOnGrid(go, slot.Id);
            return go;
        }

        private static void DisableSceneBots()
        {
            foreach (var bot in FindObjectsByType<Vehicle.SplineFollowBotDriver>(FindObjectsSortMode.None))
                if (bot.gameObject.name != "PlayerCar")
                    bot.gameObject.SetActive(false);
        }

        /// <summary>CLIENT AUTHORITY: stream our locally-simulated car to the host.</summary>
        private void SendLocalState()
        {
            var car = _players.Find(p => p.Id == _myId)?.Car;
            if (car == null || _hostEndPoint == null) return;
            var vc = car.GetComponent<Vehicle.VehicleController>();
            var rb = car.GetComponent<Rigidbody>();
            var state = new LanProtocol.CarState
            {
                Id = _myId,
                Position = car.transform.position,
                YawDeg = car.transform.eulerAngles.y,
                Velocity = rb != null ? rb.linearVelocity : Vector3.zero,
                SteerVisualDeg = vc != null ? vc.VisualSteerAngle : 0f,
                Drifting = vc != null && vc.IsDrifting
            };
            Send(LanProtocol.EncodeClientState(++_clientStateSeq, state), _hostEndPoint);
        }

        private void BroadcastState()
        {
            using var ms = new MemoryStream(12 + _players.Count * 40);
            using var w = new BinaryWriter(ms);
            w.Write(LanProtocol.MsgState);
            w.Write(++_stateSeq); // sequence — clients drop stale/reordered packets
            w.Write((byte)_players.Count);
            foreach (var p in _players)
            {
                // client-owned cars: echo the client's own freshest report (its proxy
                // on the host lags by the interp delay; the report is the truth —
                // and it carries the real velocity, which a kinematic proxy loses)
                if (p.HasClientState)
                {
                    LanProtocol.WriteCarState(w, p.LastState);
                    continue;
                }
                if (p.Car == null) { LanProtocol.WriteCarState(w, new LanProtocol.CarState { Id = p.Id }); continue; }
                var vc = p.Car.GetComponent<Vehicle.VehicleController>();
                var rb = p.Car.GetComponent<Rigidbody>();
                LanProtocol.WriteCarState(w, new LanProtocol.CarState
                {
                    Id = p.Id,
                    Position = p.Car.transform.position,
                    YawDeg = p.Car.transform.eulerAngles.y,
                    Velocity = rb != null ? rb.linearVelocity : Vector3.zero,
                    SteerVisualDeg = vc != null ? vc.VisualSteerAngle : 0f,
                    Drifting = vc != null && vc.IsDrifting
                });
            }
            Broadcast(ms.ToArray());
        }

        /// <summary>Subnet-directed broadcast (x.y.z.255) from our local IPv4.</summary>
        private static IPAddress SubnetBroadcast()
        {
            var ip = LocalIp();
            int cut = ip.LastIndexOf('.');
            if (cut <= 0) return null;
            return IPAddress.TryParse(ip.Substring(0, cut) + ".255", out var addr) ? addr : null;
        }
    }
}
