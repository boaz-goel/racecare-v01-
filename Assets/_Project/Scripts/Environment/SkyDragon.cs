using UnityEngine;
using RacingProject.Track;
using RacingProject.Vehicle;

namespace RacingProject.Environment
{
    public class SkyDragon : MonoBehaviour
    {
        [SerializeField] private float _cruiseHeight = 80f;
        [SerializeField] private float _speed = 0.05f;
        [SerializeField] private float _meshScale = 5f;

        private Transform _root;
        private Transform _wingL, _wingR, _head, _tail;
        private float _phase;
        private Vector3 _center;
        private Vector3 _prevPos;

        private LapTracker _lap;
        private VehicleController _player;
        private bool _celebrating;
        private float _celebrateTimer;

        private void Start()
        {
            Destroy(gameObject);
            return;
            _center = transform.position;
            _phase = Random.Range(0f, Mathf.PI * 2f);
            BuildDragon();

            _lap = FindFirstObjectByType<LapTracker>();
            var go = GameObject.Find("PlayerCar");
            _player = go != null ? go.GetComponent<VehicleController>() : null;
        }

        private void BuildDragon()
        {
            var prefab = Resources.Load<GameObject>("Models/Dragon");
            if (prefab == null)
            {
                Debug.LogWarning("[DRAGON] Models/Dragon not found in Resources");
                enabled = false;
                return;
            }

            var instance = Instantiate(prefab, transform);
            instance.name = "DragonMesh";
            _root = instance.transform;
            _root.localPosition = Vector3.zero;
            _root.localRotation = Quaternion.identity;
            _root.localScale = Vector3.one * _meshScale;

            var dark = new Material(Shader.Find("Universal Render Pipeline/Lit"))
                { color = new Color(0.15f, 0.07f, 0.05f) };
            dark.SetFloat("_Smoothness", 0.5f);

            foreach (var r in instance.GetComponentsInChildren<MeshRenderer>())
                r.sharedMaterial = dark;

            foreach (var col in instance.GetComponentsInChildren<Collider>())
                Object.Destroy(col);

            _wingL = FindDeep(_root, "Wing_L");
            _wingR = FindDeep(_root, "Wing_R");
            _head = FindDeep(_root, "DragonHead");
            _tail = FindDeep(_root, "DragonTail");

            _prevPos = _center + Vector3.up * _cruiseHeight;
        }

        private static Transform FindDeep(Transform parent, string name)
        {
            foreach (Transform child in parent)
            {
                if (child.name == name) return child;
                var found = FindDeep(child, name);
                if (found != null) return found;
            }
            return null;
        }

        private void Update()
        {
            if (_root == null) return;

            if (!_celebrating && _lap != null && _lap.RaceFinished)
            {
                _celebrating = true;
                _celebrateTimer = 0f;
            }

            Vector3 pos;
            if (_celebrating)
                pos = CelebrateUpdate();
            else
                pos = CruiseUpdate();

            // Smooth facing from velocity
            Vector3 vel = pos - _prevPos;
            if (vel.sqrMagnitude > 0.0001f)
            {
                Vector3 fwd = vel.normalized;
                float bankDot = Vector3.Dot(vel.normalized, _root.right);
                float bank = Mathf.Clamp(-bankDot * 600f, -40f, 40f);
                float pitch = Mathf.Clamp(-vel.y * 8f, -25f, 25f);

                Quaternion target = Quaternion.LookRotation(fwd, Vector3.up)
                                    * Quaternion.Euler(-pitch, 0f, bank);
                _root.rotation = Quaternion.Slerp(_root.rotation, target, 5f * Time.deltaTime);
            }
            _root.position = pos;
            _prevPos = pos;

            AnimateBody();
        }

        /// <summary>
        /// Serpentine cruise: figure-8 that crosses the track center multiple times,
        /// with snake-like vertical undulation.
        /// </summary>
        private Vector3 CruiseUpdate()
        {
            float t = Time.time * _speed + _phase;

            // Figure-8 (lemniscate) that crosses through the center
            float denom = 1f + Mathf.Sin(t) * Mathf.Sin(t);
            float fx = Mathf.Cos(t) / denom * 150f;
            float fz = Mathf.Sin(t) * Mathf.Cos(t) / denom * 150f;

            float snakeX = Mathf.Sin(t * 3.2f) * 20f;
            float snakeZ = Mathf.Cos(t * 2.7f) * 15f;

            float distFromCenter = new Vector2(fx, fz).magnitude / 150f;
            float swoopDown = (1f - distFromCenter) * 25f;
            float waveY = Mathf.Sin(t * 2.1f) * 12f + Mathf.Sin(t * 4.3f) * 4f;
            float y = _cruiseHeight + waveY - swoopDown;

            return _center + new Vector3(fx + snakeX, y, fz + snakeZ);
        }

        /// <summary>
        /// Celebration: dragon descends to circle tightly around the winning car,
        /// doing playful swooping spirals that get closer and lower.
        /// </summary>
        private Vector3 CelebrateUpdate()
        {
            _celebrateTimer += Time.deltaTime;

            Vector3 carPos = _player != null ? _player.transform.position : _center;

            // Spiral in over 4 seconds, then tight orbit
            float approach = Mathf.Clamp01(_celebrateTimer / 4f);
            float orbitR = Mathf.Lerp(100f, 20f, approach);
            float orbitH = Mathf.Lerp(_cruiseHeight, 18f, approach);
            float orbitSpeed = Mathf.Lerp(_speed * 2f, 0.6f, approach);

            float ct = _celebrateTimer * orbitSpeed + _phase;

            float x = Mathf.Cos(ct) * orbitR;
            float z = Mathf.Sin(ct) * orbitR;

            // Playful bobbing
            float bob = Mathf.Sin(_celebrateTimer * 2.5f) * 5f * approach;
            // Occasional swoop dive
            float swoop = Mathf.Max(0f, Mathf.Sin(_celebrateTimer * 1.2f)) * 8f * approach;

            return carPos + new Vector3(x, orbitH + bob - swoop, z);
        }

        private void AnimateBody()
        {
            float t = Time.time;
            float flapSpeed = _celebrating ? 3.0f : 1.8f;
            float flapAngle = _celebrating ? 35f : 28f;

            float flap = Mathf.Sin(t * flapSpeed) * flapAngle;
            float flapAccent = Mathf.Sin(t * flapSpeed * 2f) * 4f;

            if (_wingL != null)
                _wingL.localRotation = Quaternion.Euler(0f, 0f, flap + flapAccent);
            if (_wingR != null)
                _wingR.localRotation = Quaternion.Euler(0f, 0f, -(flap + flapAccent));

            if (_head != null)
            {
                float headBob = Mathf.Sin(t * 1.4f) * 5f;
                float headYaw = Mathf.Sin(t * 0.9f) * 6f;
                _head.localRotation = Quaternion.Euler(headBob, headYaw, 0f);
            }

            if (_tail != null)
            {
                float tailWag = Mathf.Sin(t * 1.6f + 0.7f) * 12f;
                float tailPitch = Mathf.Sin(t * 1.1f) * 5f;
                _tail.localRotation = Quaternion.Euler(tailPitch, tailWag, 0f);
            }
        }
    }
}
