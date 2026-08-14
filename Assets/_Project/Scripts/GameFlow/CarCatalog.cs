using UnityEngine;
using RacingProject.Data;

namespace RacingProject.GameFlow
{
    /// <summary>
    /// THE FLEET — every drivable car, split into three clear groups with SMALL,
    /// honest stat gaps (±4-7%): SPEED / GRIP / DRIFT. A car's group also picks its
    /// physics archetype, so garage choice = look + feel in one tap.
    /// </summary>
    public static class CarCatalog
    {
        public enum Group { Speed, Grip, Drift }

        public struct Entry
        {
            public string Id;          // Resources/Cars/<Id>
            public string Display;
            public Group Group;
            public int BarSpeed, BarGrip, BarDrift;      // 1..5 UI bars
            public float SpeedMul, AccelMul, DriftGripMul;

            public VehicleArchetype Archetype => Group switch
            {
                Group.Speed => VehicleArchetype.ApexSpeedster,
                Group.Grip => VehicleArchetype.CorneringSpecialist,
                _ => VehicleArchetype.GTHybrid
            };

            public Color GroupColor => Group switch
            {
                Group.Speed => new Color(1f, 0.45f, 0.25f),
                Group.Grip => new Color(0.3f, 0.75f, 1f),
                _ => new Color(1f, 0.85f, 0.3f)
            };
        }

        public static readonly Entry[] Cars =
        {
            // ---- SPEED: fastest tops, twitchier ----
            // NEON BEAST — the Blender-built futuristic monster truck (glow accents)
            new Entry{ Id="future-truck", Display="NEON BEAST", Group=Group.Speed,
                BarSpeed=5, BarGrip=3, BarDrift=3, SpeedMul=1.06f, AccelMul=1.05f, DriftGripMul=1.02f },
            new Entry{ Id="hatchback-sports", Display="HOT HATCH", Group=Group.Speed,
                BarSpeed=5, BarGrip=2, BarDrift=3, SpeedMul=1.07f, AccelMul=1.03f, DriftGripMul=1f },
            new Entry{ Id="taxi", Display="TAXI TURBO", Group=Group.Speed,
                BarSpeed=4, BarGrip=3, BarDrift=2, SpeedMul=1.05f, AccelMul=1.02f, DriftGripMul=1.05f },
            new Entry{ Id="police", Display="INTERCEPTOR", Group=Group.Speed,
                BarSpeed=4, BarGrip=3, BarDrift=3, SpeedMul=1.04f, AccelMul=1.04f, DriftGripMul=1f },

            // ---- GRIP: planted, stable, a touch slower ----
            new Entry{ Id="suv", Display="TRAIL KING", Group=Group.Grip,
                BarSpeed=3, BarGrip=5, BarDrift=2, SpeedMul=0.98f, AccelMul=1f, DriftGripMul=1.14f },
            new Entry{ Id="sedan", Display="COMMUTER GT", Group=Group.Grip,
                BarSpeed=3, BarGrip=4, BarDrift=3, SpeedMul=0.99f, AccelMul=1f, DriftGripMul=1.08f },
            new Entry{ Id="ambulance", Display="MEDIC ONE", Group=Group.Grip,
                BarSpeed=2, BarGrip=4, BarDrift=2, SpeedMul=0.97f, AccelMul=0.99f, DriftGripMul=1.12f },

            // ---- DRIFT: loose tails, longest slides ----
            new Entry{ Id="van", Display="SLIDE VAN", Group=Group.Drift,
                BarSpeed=3, BarGrip=2, BarDrift=5, SpeedMul=0.98f, AccelMul=1.02f, DriftGripMul=0.85f },
            new Entry{ Id="delivery", Display="DRIFT EXPRESS", Group=Group.Drift,
                BarSpeed=3, BarGrip=2, BarDrift=4, SpeedMul=0.99f, AccelMul=1.01f, DriftGripMul=0.9f },
            new Entry{ Id="truck", Display="BIG SLIDER", Group=Group.Drift,
                BarSpeed=2, BarGrip=3, BarDrift=4, SpeedMul=0.96f, AccelMul=1.04f, DriftGripMul=0.88f },
        };

        public static Entry Selected => Cars[Mathf.Clamp(GameSession.SelectedCarIndex, 0, Cars.Length - 1)];
    }
}
