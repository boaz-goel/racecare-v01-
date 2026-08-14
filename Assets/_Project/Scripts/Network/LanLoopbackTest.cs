using System.IO;
using System.Net;
using System.Net.Sockets;
using UnityEngine;

namespace RacingProject.Network
{
    /// <summary>
    /// MULTIPLAYER SELF-TEST AGENT (Boaz: "build an agent to simulate multiplayer and
    /// test the log/screen"). Spawns a SIMULATED second player over REAL UDP loopback
    /// against a REAL hosted session — the full network stack (discovery-less direct
    /// join, retry, welcome, race start, client-authority state streaming, sequence
    /// guarding, proxy interpolation) is exercised on ONE machine, no second phone.
    /// The sim car drives a circle; the agent measures and prints a PASS/FAIL report:
    ///   [NETTEST] JOIN / START / PROXY / SMOOTH / RATES
    /// Run via menu 55 while in Play mode, or add the component manually.
    /// </summary>
    public class LanLoopbackTest : MonoBehaviour
    {
        private enum Phase { Boot, Hosting, Joining, Starting, Racing, Done }

        private Phase _phase = Phase.Boot;
        private float _phaseT;
        private LanRaceSession _session;

        // --- simulated client (raw sockets — deliberately NOT LanRaceSession) ---
        private UdpClient _sim;
        private byte _simId = 255;
        private bool _simWelcomed, _simStarted;
        private int _simWelcomeCount, _simJoinSends, _simStateRx, _simStaleRx;
        private uint _simLastSeq;
        private float _simNextJoin, _simNextStream, _simAngle;
        private Vector3 _orbitCenter = new Vector3(0f, 2f, 0f);
        private bool _orbitAnchored;
        private uint _simSeq;

        // --- host-side proxy motion metrics ---
        private Transform _proxyCar;
        private Vector3 _proxyLastPos;
        private float _proxyMaxStep, _proxyAvgStep;
        private int _proxySamples;

        private void Awake() => DontDestroyOnLoad(gameObject);

        private void Update()
        {
            _phaseT += Time.unscaledDeltaTime;
            PumpSim();

            switch (_phase)
            {
                case Phase.Boot:
                    _session = LanRaceSession.Ensure();
                    _session.StartHosting();
                    Debug.Log("[NETTEST] hosting started on " + LanRaceSession.LocalIp());
                    Next(Phase.Hosting);
                    break;

                case Phase.Hosting:
                    if (_phaseT < 0.5f) return;
                    _sim = new UdpClient(0);
                    _sim.Client.Blocking = false;
                    Debug.Log("[NETTEST] sim client up — joining via loopback (retry loop live)");
                    Next(Phase.Joining);
                    break;

                case Phase.Joining:
                    // sim joins with the SAME retry discipline real clients use
                    if (!_simWelcomed && Time.unscaledTime >= _simNextJoin)
                    {
                        _simNextJoin = Time.unscaledTime + 0.5f;
                        _simJoinSends++;
                        SimSend(LanProtocol.EncodeString(LanProtocol.MsgJoin, "SIM-BOT"));
                    }
                    if (_simWelcomed && _session.Players.Count >= 2)
                    {
                        Debug.Log($"[NETTEST] JOIN PASS — welcomed as id {_simId} after " +
                                  $"{_simJoinSends} join send(s); host sees {_session.Players.Count} players");
                        _session.BeginRace();
                        Next(Phase.Starting);
                    }
                    else if (_phaseT > 10f)
                        Fail($"JOIN FAIL — no welcome after 10s ({_simJoinSends} sends). " +
                             "Check host sockets / firewall.");
                    break;

                case Phase.Starting:
                    if (!_simStarted)
                    {
                        if (_phaseT > 10f) Fail("START FAIL — sim never received MsgStart.");
                        return;
                    }
                    if (_phaseT < 3f) return; // let the scene reload settle
                    Debug.Log("[NETTEST] race started — sim streaming a circle for 15s…");
                    Next(Phase.Racing);
                    break;

                case Phase.Racing:
                    RunSimCar();
                    MeasureProxy();
                    if (_phaseT >= 15f) Report();
                    break;
            }
        }

        private void Next(Phase p) { _phase = p; _phaseT = 0f; }

        private void Fail(string why)
        {
            Debug.LogError("[NETTEST] ===== RESULT: FAIL — " + why);
            Cleanup();
        }

        // ------------------------------------------------ sim client internals

        private void SimSend(byte[] data)
        {
            try { _sim?.Send(data, data.Length, new IPEndPoint(IPAddress.Loopback, LanProtocol.GamePort)); }
            catch (SocketException) { }
        }

        private void PumpSim()
        {
            if (_sim == null) return;
            for (int guard = 0; guard < 64; guard++)
            {
                if (_sim.Available <= 0) return;
                IPEndPoint from = new(IPAddress.Any, 0);
                byte[] data;
                try { data = _sim.Receive(ref from); }
                catch (SocketException) { return; }
                if (data == null || data.Length == 0) continue;

                using var ms = new MemoryStream(data);
                using var r = new BinaryReader(ms);
                byte msg = r.ReadByte();
                switch (msg)
                {
                    case LanProtocol.MsgWelcome:
                        _simWelcomeCount++;
                        if (!_simWelcomed && byte.TryParse(r.ReadString(), out _simId))
                            _simWelcomed = true;
                        break;
                    case LanProtocol.MsgStart:
                        _simStarted = true;
                        break;
                    case LanProtocol.MsgState:
                    {
                        uint seq = r.ReadUInt32();
                        if (_simLastSeq != 0 && seq <= _simLastSeq) { _simStaleRx++; break; }
                        _simLastSeq = seq;
                        _simStateRx++;
                        byte count = r.ReadByte();
                        for (int i = 0; i < count; i++)
                        {
                            var st = LanProtocol.ReadCarState(r);
                            // anchor the sim orbit around the HOST car once known
                            if (st.Id == 0 && !_orbitAnchored && st.Position.sqrMagnitude > 0.01f)
                            {
                                _orbitCenter = st.Position + Vector3.up * 0.5f;
                                _orbitAnchored = true;
                            }
                        }
                        break;
                    }
                }
            }
        }

        private void RunSimCar()
        {
            // never stream before the orbit is anchored — re-anchoring mid-stream
            // teleported the sim car 25m and the report blamed the netcode (v1 bug)
            if (!_orbitAnchored)
            {
                if (_phaseT > 4f) _orbitAnchored = true; // host car unknown — orbit origin, but FIXED
                else return;
            }
            if (!_simWelcomed || Time.unscaledTime < _simNextStream) return;
            _simNextStream = Time.unscaledTime + 1f / LanProtocol.InputSendRate;
            _simAngle += 0.9f / LanProtocol.InputSendRate; // ~0.9 rad/s → ~22 m/s on r=25
            const float R = 25f;
            Vector3 pos = _orbitCenter + new Vector3(Mathf.Cos(_simAngle), 0f, Mathf.Sin(_simAngle)) * R;
            Vector3 vel = new Vector3(-Mathf.Sin(_simAngle), 0f, Mathf.Cos(_simAngle)) * (R * 0.9f);
            SimSend(LanProtocol.EncodeClientState(++_simSeq, new LanProtocol.CarState
            {
                Id = _simId,
                Position = pos,
                YawDeg = (_simAngle + Mathf.PI * 0.5f) * Mathf.Rad2Deg,
                Velocity = vel,
                SteerVisualDeg = 0f,
                Drifting = false
            }));
        }

        private int _proxyWarmup;

        private void MeasureProxy()
        {
            if (_proxyCar == null)
            {
                var go = GameObject.Find("NetCar_" + _simId);
                if (go == null) return;
                _proxyCar = go.transform;
                _proxyLastPos = _proxyCar.position;
                _proxyWarmup = 45; // skip spawn-settling frames (clone → first snapshot snap)
                Debug.Log("[NETTEST] PROXY PASS — host spawned NetCar_" + _simId);
                return;
            }
            float step = Vector3.Distance(_proxyCar.position, _proxyLastPos);
            _proxyLastPos = _proxyCar.position;
            if (_proxyWarmup > 0) { _proxyWarmup--; return; }
            if (step <= 0.0001f) return; // idle frame — interpolation not fed yet
            // measure SPEED, not per-frame distance: a slow editor frame moves the
            // car further in one frame at the SAME velocity — that is not a jump.
            float dt = Mathf.Max(Time.unscaledDeltaTime, 0.001f);
            float speed = step / dt;
            _proxyMaxStep = Mathf.Max(_proxyMaxStep, speed);
            _proxyAvgStep = (_proxyAvgStep * _proxySamples + speed) / (_proxySamples + 1);
            _proxySamples++;
        }

        private void Report()
        {
            bool proxyOk = _proxyCar != null && _proxySamples > 60;
            // a real teleport is a huge instantaneous SPEED spike; smooth interpolation
            // keeps worst-frame speed within ~2.5× the average (+small absolute slack)
            bool smooth = proxyOk && _proxyMaxStep < _proxyAvgStep * 2.5f + 8f;
            float rxRate = _simStateRx / Mathf.Max(1f, _phaseT);

            string verdict = (proxyOk && smooth && rxRate > 10f) ? "PASS" : "FAIL";
            var log = "[NETTEST] ===== RESULT: " + verdict + " =====\n" +
                      $"  join: welcomed as id {_simId} ({_simJoinSends} join sends, {_simWelcomeCount} welcomes)\n" +
                      $"  state rx: {_simStateRx} pkts ({rxRate:F1}/s), stale dropped: {_simStaleRx}\n" +
                      $"  proxy: {(proxyOk ? "moving" : "MISSING/static")}, samples {_proxySamples}, " +
                      $"avg speed {_proxyAvgStep:F1}m/s, worst {_proxyMaxStep:F1}m/s → {(smooth ? "SMOOTH" : "JUMPY")}";
            if (verdict == "PASS") Debug.Log(log); else Debug.LogError(log);
            Cleanup();
        }

        private void Cleanup()
        {
            _phase = Phase.Done;
            try { _sim?.Close(); } catch { }
            _sim = null;
            if (_session != null) _session.Leave();
            Destroy(gameObject, 1f);
        }
    }
}
