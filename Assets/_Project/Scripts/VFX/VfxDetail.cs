using UnityEngine;

namespace RacingProject.VFX
{
    /// <summary>
    /// Who gets the full VFX suite, and who gets the cheap one.
    ///
    /// Boaz, 2026-08-11, from on-device telemetry: a 333 ms frame landing during the
    /// countdown, immediately before "GO!". Every other frame of the lap held 16.9 ms, so
    /// this is not a budget problem — it is a one-off cost paid at the worst possible
    /// moment, in the last second before the player is asked to react.
    ///
    /// The cause is arithmetic. A scene audit counted 180 particle systems, and each car
    /// builds roughly fourteen of them in Awake: tyre smoke, offroad dust, two exhausts,
    /// speed motes, launch dust, four wheel puffs, four wheel dusts. Thirteen cars start at
    /// once, so ~180 ParticleSystem components are constructed inside a single frame.
    ///
    /// The fix is not to make them cheaper but to notice that TWELVE OF THE THIRTEEN CARS
    /// ARE NEVER LOOKED AT CLOSELY. A bot is seen from behind at distance, usually for a
    /// second or two. Tyre smoke at the contact patch, motes drifting past the camera and
    /// launch dust under the chassis are all detail the player cannot resolve on a bot and
    /// has no reason to want. Dust and exhaust are what makes a car ahead read as ALIVE,
    /// so bots keep those and lose the rest.
    ///
    /// This buys the hitch back AND buys headroom for the player's dust to be richer, which
    /// is the second half of what he asked for in the same breath.
    /// </summary>
    public static class VfxDetail
    {
        /// <summary>
        /// The player's car, by the name the rest of the project already keys on — the
        /// diagnostics tools all find it with GameObject.Find("PlayerCar"), so agreeing
        /// with them is safer than inventing a second definition that can drift out of step.
        /// </summary>
        public static bool IsPlayer(GameObject go) => go != null && go.name == "PlayerCar";

        /// <summary>True when this car should skip everything but dust and exhaust.</summary>
        public static bool IsDistantCar(GameObject go) => !IsPlayer(go);
    }
}
