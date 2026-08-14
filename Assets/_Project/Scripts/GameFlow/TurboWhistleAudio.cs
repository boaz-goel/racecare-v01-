using UnityEngine;

namespace RacingProject.GameFlow
{
    /// <summary>
    /// RETIRED (Boaz, 2026-07-06): every synthesized engine attempt sounded bad —
    /// the ORIGINAL EngineLoopAudio is the engine sound again. This tombstone class
    /// only removes itself from any object it was saved on (player prefab in the
    /// scene still carries it), so the original engine plays untouched.
    /// </summary>
    public class TurboWhistleAudio : MonoBehaviour
    {
        private void Awake() => Destroy(this);
    }
}
