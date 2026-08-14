namespace RacingProject.Data
{
    /// <summary>
    /// The three asymmetric vehicle archetypes. Balance is by physical ability, never pay-to-win.
    /// See docs/design-feel.md and .cursor/rules/vehicle-archetypes.mdc.
    /// </summary>
    public enum VehicleArchetype
    {
        /// <summary>High top speed + acceleration, low grip. Demands skill; shines on straights.</summary>
        ApexSpeedster,

        /// <summary>Great grip + turning, lower top speed. Shines on twisty tracks.</summary>
        CorneringSpecialist,

        /// <summary>Balanced with burst acceleration. Quick direction changes; no extreme edge.</summary>
        GTHybrid
    }
}
