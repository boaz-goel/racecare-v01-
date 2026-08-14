namespace RacingProject.InputSystem
{
    /// <summary>
    /// Abstraction over input sources so the vehicle controller is agnostic to
    /// keyboard / gamepad / phone tilt. Phase 1 ships a keyboard implementation;
    /// gamepad + tilt (new Input System) plug in later without touching the controller.
    /// </summary>
    public interface IVehicleInput
    {
        /// <summary>Forward/back, range [-1, 1].</summary>
        float Throttle { get; }

        /// <summary>Steer left/right, range [-1, 1].</summary>
        float Steer { get; }

        /// <summary>True while the manual-drift input is held.</summary>
        bool Drift { get; }

        /// <summary>
        /// Analog drift intensity [0,1] — half lift = partial drift, full lift = max
        /// (touch lift-to-drift). Digital sources (keys/pads/bots/LAN) return Drift ? 1 : 0.
        /// (Plain member, not a C#8 default implementation — the fast compile-check
        /// toolchain targets a runtime without DIM support.)
        /// </summary>
        float DriftAmount { get; }

        /// <summary>True while the Energy-battery trigger is held (Shift / RB / ENERGY
        /// touch button). The burst itself fires only on a FULL battery — see
        /// EnergyBattery.cs. Bots return false so the skill reward stays player-only.</summary>
        bool EnergyActivate { get; }
    }
}
