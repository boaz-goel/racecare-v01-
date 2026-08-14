using UnityEngine;

namespace RacingProject.Vehicle
{
    /// <summary>
    /// Cartoon driver cube on the body — spring-damper "sensor" reacts to real chassis
    /// acceleration and yaw so the figure is thrown the opposite way (exaggerated, playful).
    /// </summary>
    [DefaultExecutionOrder(320)]
    public class DriverBobbleVisual : MonoBehaviour
    {
        [SerializeField] private Rigidbody _rb;
        [SerializeField] private Transform _body;
        [SerializeField] private Transform _driverMount;
        [SerializeField] private Transform _driverBody;
        [SerializeField] private Transform _driverHead;

        [Header("Seat")]
        [SerializeField] private Vector3 _seatLocalPosition = new Vector3(0f, 0.58f, -0.15f);

        [Header("Sensor gains (exaggerated)")]
        [SerializeField] private float _lateralThrowGain = 0.14f;
        [SerializeField] private float _longitudinalThrowGain = 0.11f;
        [SerializeField] private float _yawThrowGain = 0.22f;
        [SerializeField] private float _maxOffset = 0.42f;

        [Header("Spring feel")]
        [SerializeField] private float _spring = 38f;
        [SerializeField] private float _damping = 7.5f;
        [SerializeField] private float _headLag = 0.55f;
        [SerializeField] private float _headSpring = 28f;
        [SerializeField] private float _tiltDegreesPerMeter = 38f;

        [Header("Fighting-for-control feel")]
        [Tooltip("Head pitches back up to this many degrees as speed rises — reads as g-force.")]
        [SerializeField] private float _speedLeanBackDegrees = 20f;
        [Tooltip("Perlin micro-wobble at speed — the driver visibly strains to stay stable.")]
        [SerializeField] private float _wobbleDegrees = 6f;
        [SerializeField] private float _wobbleFrequency = 7f;

        private Vector3 _offset;
        private Vector3 _offsetVel;
        private Vector3 _headOffset;
        private Vector3 _headOffsetVel;
        private Vector3 _prevWorldVel;

        private void Awake()
        {
            if (_rb == null) _rb = GetComponent<Rigidbody>();
            if (_body == null)
            {
                var bodyT = transform.Find("Body");
                if (bodyT != null) _body = bodyT;
            }

            if (_driverMount == null && _body != null)
                _driverMount = _body.Find("DriverMount");

            if (_driverBody == null && _driverMount != null)
                _driverBody = _driverMount.Find("Driver");

            if (_driverBody == null)
                Ensure(gameObject, _body);
        }

        private void OnEnable()
        {
            if (_rb != null) _prevWorldVel = _rb.linearVelocity;
            _offset = Vector3.zero;
            _offsetVel = Vector3.zero;
            _headOffset = Vector3.zero;
            _headOffsetVel = Vector3.zero;
        }

        private void LateUpdate()
        {
            if (_rb == null || _driverMount == null || _driverBody == null) return;

            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            Vector3 worldVel = _rb.linearVelocity;
            if (IsBad(worldVel)) worldVel = Vector3.zero;

            Vector3 accelWorld = (worldVel - _prevWorldVel) / dt;
            if (IsBad(accelWorld)) accelWorld = Vector3.zero;
            _prevWorldVel = worldVel;

            Vector3 accelLocal = transform.InverseTransformDirection(accelWorld);
            Vector3 horizVel = new Vector3(worldVel.x, 0f, worldVel.z);
            float speed = horizVel.magnitude;
            float yawRate = _rb.angularVelocity.y;

            // Centripetal feel: faster turn + more speed → thrown to the outside of the corner.
            float lateralFeel = accelLocal.x + yawRate * speed * _yawThrowGain;
            float longFeel = accelLocal.z;

            Vector3 target = new Vector3(
                lateralFeel * _lateralThrowGain,
                0f,
                -longFeel * _longitudinalThrowGain);

            if (target.sqrMagnitude > _maxOffset * _maxOffset)
                target = target.normalized * _maxOffset;

            _offsetVel += (target - _offset) * _spring * dt;
            _offsetVel *= Mathf.Exp(-_damping * dt);
            _offset += _offsetVel * dt;

            if (_offset.sqrMagnitude > _maxOffset * _maxOffset)
            {
                _offset = _offset.normalized * _maxOffset;
                _offsetVel *= 0.5f;
            }

            _driverMount.localPosition = _seatLocalPosition + _offset;

            // High speed pins the head back (g-force), and a Perlin micro-wobble makes the
            // driver visibly fight to hold steady — the car's weight reads through the helmet.
            float speedT = Mathf.Clamp01(speed / 38f);
            float leanBack = speedT * speedT * _speedLeanBackDegrees;
            float strain = Mathf.Clamp01(speed / 22f) * _wobbleDegrees;
            float wobbleZ = (Mathf.PerlinNoise(Time.time * _wobbleFrequency, 0.37f) - 0.5f) * 2f * strain;
            float wobbleX = (Mathf.PerlinNoise(0.71f, Time.time * _wobbleFrequency * 0.8f) - 0.5f) * 2f * strain * 0.6f;

            float tiltZ = Mathf.Clamp(-_offset.x * _tiltDegreesPerMeter, -42f, 42f);
            float tiltX = Mathf.Clamp(_offset.z * _tiltDegreesPerMeter * 0.85f, -32f, 32f);
            _driverBody.localRotation = Quaternion.Euler(tiltX - leanBack * 0.35f, 0f, tiltZ);

            if (_driverHead != null)
            {
                Vector3 headTarget = _offset * (1f + _headLag);
                _headOffsetVel += (headTarget - _headOffset) * _headSpring * dt;
                _headOffsetVel *= Mathf.Exp(-_damping * 0.9f * dt);
                _headOffset += _headOffsetVel * dt;
                _driverHead.localPosition = new Vector3(0f, 0.55f, 0.02f) + _headOffset * 0.35f;
                _driverHead.localRotation = Quaternion.Euler(
                    tiltX * 1.25f - leanBack + wobbleX, 0f, tiltZ * 1.3f + wobbleZ);
            }
        }

        /// <summary>Creates or wires the driver cubes under Body (editor + runtime bootstrap).</summary>
        public static DriverBobbleVisual Ensure(GameObject car, Transform body = null)
        {
            if (car == null) return null;

            if (body == null)
            {
                var bodyT = car.transform.Find("Body");
                body = bodyT != null ? bodyT : car.transform;
            }

            var mount = body.Find("DriverMount");
            if (mount == null)
            {
                var mountGo = new GameObject("DriverMount");
                mountGo.transform.SetParent(body, false);
                mount = mountGo.transform;
            }

            Transform driver = mount.Find("Driver");
            if (driver == null)
            {
                var driverGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                driverGo.name = "Driver";
                StripCollider(driverGo);
                driverGo.transform.SetParent(mount, false);
                driverGo.transform.localScale = new Vector3(0.42f, 0.48f, 0.38f);
                driverGo.transform.localPosition = Vector3.zero;
                var torsoMat = new Material(Shader.Find("Universal Render Pipeline/Lit"))
                {
                    color = new Color(0.35f, 0.55f, 0.95f)
                };
                torsoMat.SetFloat("_Smoothness", 0.25f);
                driverGo.GetComponent<MeshRenderer>().sharedMaterial = torsoMat;
                driver = driverGo.transform;
            }

            Transform head = driver.Find("Head");
            if (head == null)
            {
                var headGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                headGo.name = "Head";
                StripCollider(headGo);
                headGo.transform.SetParent(driver, false);
                headGo.transform.localScale = new Vector3(0.55f, 0.5f, 0.5f);
                headGo.transform.localPosition = new Vector3(0f, 0.38f, 0.02f);
                var headMat = new Material(Shader.Find("Universal Render Pipeline/Lit"))
                {
                    color = new Color(0.98f, 0.82f, 0.68f)
                };
                headMat.SetFloat("_Smoothness", 0.2f);
                headGo.GetComponent<MeshRenderer>().sharedMaterial = headMat;
                head = headGo.transform;
            }

            var bobble = car.GetComponent<DriverBobbleVisual>();
            if (bobble == null) bobble = car.AddComponent<DriverBobbleVisual>();

            bobble._rb = car.GetComponent<Rigidbody>();
            bobble._body = body;
            bobble._driverMount = mount;
            bobble._driverBody = driver;
            bobble._driverHead = head;
            mount.localPosition = bobble._seatLocalPosition;

            return bobble;
        }

        private static bool IsBad(Vector3 v) =>
            float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) ||
            float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z);

        private static void StripCollider(GameObject go)
        {
            var col = go.GetComponent<Collider>();
            if (col == null) return;
            if (Application.isPlaying)
                Object.Destroy(col);
            else
                Object.DestroyImmediate(col);
        }
    }
}
