using System;
using System.IO;
using UnityEngine;

namespace RacingProject.Network
{
    /// <summary>
    /// RaceQuest LAN wire protocol (RACEQUEST_NETWORKING_SPEC.md — Layer 1, Mode 3
    /// Head-to-Head). Custom UDP transport: Photon Fusion 2 is not installed yet, and
    /// pure same-router play needs no cloud relay. The input struct mirrors the spec's
    /// NetworkInputData so a later Fusion port is a transport swap, not a redesign.
    /// Host-authoritative: clients send input, host simulates, host broadcasts state.
    /// </summary>
    public static class LanProtocol
    {
        public const int GamePort = 47800;      // host listens here
        public const int DiscoveryPort = 47801; // "who is hosting?" broadcasts
        public const float StateSendRate = 20f; // Hz, per spec
        public const float InputSendRate = 30f; // Hz
        public const int MaxPlayers = 4;

        // message ids
        public const byte MsgDiscover = 1;   // client → broadcast
        public const byte MsgHostInfo = 2;   // host → client (reply to discover)
        public const byte MsgJoin = 3;       // client → host
        public const byte MsgWelcome = 4;    // host → client (assigned id + roster)
        public const byte MsgInput = 5;      // client → host
        public const byte MsgState = 6;      // host → all
        public const byte MsgStart = 7;      // host → all (countdown begin)
        public const byte MsgLeave = 8;      // either direction
        public const byte MsgPing = 9;       // keepalive
        // CLIENT AUTHORITY (MP-1): the client simulates its OWN car locally (zero
        // input lag) and streams its state to the host; the host adopts + rebroadcasts.
        // Family-LAN pragmatism over the spec's anti-cheat host authority.
        public const byte MsgClientState = 10; // client → host (own car state)

        /// <summary>Spec: NetworkInputData — steering, throttle, brake folded into
        /// throttle sign, handbrake = drift, plus RaceQuest's boost.</summary>
        public struct NetworkInputData
        {
            public float Steer;
            public float Throttle;
            public bool Drift;
            public bool EnergyActivate; // Energy-battery trigger (wire bit 2, unchanged)
        }

        public struct CarState
        {
            public byte Id;
            public Vector3 Position;
            public float YawDeg;
            public Vector3 Velocity;
            public float SteerVisualDeg;
            public bool Drifting;
        }

        public static byte[] EncodeInput(byte playerId, uint seq, in NetworkInputData input)
        {
            using var ms = new MemoryStream(20);
            using var w = new BinaryWriter(ms);
            w.Write(MsgInput);
            w.Write(playerId);
            w.Write(seq);
            w.Write((short)(Mathf.Clamp(input.Steer, -1f, 1f) * 10000f));
            w.Write((short)(Mathf.Clamp(input.Throttle, -1f, 1f) * 10000f));
            w.Write((byte)((input.Drift ? 1 : 0) | (input.EnergyActivate ? 2 : 0)));
            return ms.ToArray();
        }

        public static bool TryDecodeInput(BinaryReader r, out byte playerId, out uint seq,
            out NetworkInputData input)
        {
            playerId = r.ReadByte();
            seq = r.ReadUInt32();
            input = new NetworkInputData
            {
                Steer = r.ReadInt16() / 10000f,
                Throttle = r.ReadInt16() / 10000f
            };
            byte flags = r.ReadByte();
            input.Drift = (flags & 1) != 0;
            input.EnergyActivate = (flags & 2) != 0;
            return true;
        }

        public static void WriteCarState(BinaryWriter w, in CarState s)
        {
            w.Write(s.Id);
            w.Write(s.Position.x); w.Write(s.Position.y); w.Write(s.Position.z);
            w.Write(s.YawDeg);
            w.Write(s.Velocity.x); w.Write(s.Velocity.y); w.Write(s.Velocity.z);
            w.Write(s.SteerVisualDeg);
            w.Write((byte)(s.Drifting ? 1 : 0));
        }

        public static CarState ReadCarState(BinaryReader r)
        {
            return new CarState
            {
                Id = r.ReadByte(),
                Position = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()),
                YawDeg = r.ReadSingle(),
                Velocity = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()),
                SteerVisualDeg = r.ReadSingle(),
                Drifting = r.ReadByte() != 0
            };
        }

        public static byte[] EncodeClientState(uint seq, in CarState s)
        {
            using var ms = new MemoryStream(48);
            using var w = new BinaryWriter(ms);
            w.Write(MsgClientState);
            w.Write(seq);
            WriteCarState(w, s);
            return ms.ToArray();
        }

        public static byte[] EncodeString(byte msgId, string text)
        {
            using var ms = new MemoryStream();
            using var w = new BinaryWriter(ms);
            w.Write(msgId);
            w.Write(text ?? "");
            return ms.ToArray();
        }
    }
}
