using UnityEngine;

namespace RacingProject.Track
{
    /// <summary>
    /// Keeps the horizon silhouette bands at a constant APPARENT distance by riding the
    /// camera on X/Z.
    ///
    /// The first version was a static ring around the circuit, and the numbers killed it
    /// before a screenshot did: Vulture Pass has a track radius of ~1000 m, so a ring
    /// 320 m outside it stands 320 m from a car on the near side and 2,300 m from a car
    /// on the far side. With fog ending at 1050 m that means the same ridge looms in your
    /// face on one straight and is completely swallowed on the next. A ring cannot have
    /// one apparent distance around a circuit that wide.
    ///
    /// Riding the camera is how skyboxes and matte backdrops have always solved this. The
    /// height is untouched, so the bands still sit on the ground plane rather than
    /// floating, and the ring is large enough that the lack of parallax reads as distance
    /// rather than as sliding.
    /// </summary>
    [ExecuteAlways]
    public sealed class HorizonFollower : MonoBehaviour
    {
        /// <summary>
        /// How much of the camera's movement this layer copies.
        ///
        /// 1 = rides the camera exactly: constant apparent distance, and ZERO parallax —
        /// the mountains slide with you and the world feels like a painted backdrop on a
        /// turntable. That is what the first version did, and it is the opposite of what
        /// Boaz asked for.
        ///
        /// 0 = fully static: real parallax, but on a 1 km-radius circuit the ring is 320 m
        /// away on one straight and 2,300 m away on the next, so it looms and then vanishes.
        ///
        /// Between them is the classic matte-painting trick: move a FRACTION of the way, so
        /// the layer drifts slowly against the foreground — reading as enormous and far —
        /// while never falling outside its intended distance band. Nearer bands copy less
        /// (more parallax), far bands copy more (almost none), which is exactly how real
        /// depth behaves.
        /// </summary>
        [Range(0f, 1f)] public float follow = 0.75f;

        [SerializeField] private float yLock;
        private Vector3 _anchor;

        private void OnEnable()
        {
            yLock = transform.position.y;
            _anchor = transform.position;
        }

        private void LateUpdate()
        {
            Camera cam = null;
#if UNITY_EDITOR
            if (!Application.isPlaying && UnityEditor.SceneView.lastActiveSceneView != null)
                cam = UnityEditor.SceneView.lastActiveSceneView.camera;
#endif
            if (cam == null) cam = Camera.main;
            if (cam == null) return;

            Vector3 p = cam.transform.position;
            transform.position = new Vector3(
                Mathf.Lerp(_anchor.x, p.x, follow),
                yLock,
                Mathf.Lerp(_anchor.z, p.z, follow));
        }
    }
}
