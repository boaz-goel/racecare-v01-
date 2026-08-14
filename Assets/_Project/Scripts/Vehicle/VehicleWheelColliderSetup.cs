using UnityEngine;

namespace RacingProject.Vehicle
{
    /// <summary>Creates/configures four Unity WheelColliders and parents visual meshes to them.</summary>
    public static class VehicleWheelColliderSetup
    {
        private static readonly string[] WheelNames = { "WheelCollider_FL", "WheelCollider_FR", "WheelCollider_RL", "WheelCollider_RR" };
        private static readonly string[] VisualNames = { "Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR" };
        private static readonly Vector3[] Signs =
        {
            new Vector3(-1f, 0f,  1f),
            new Vector3( 1f, 0f,  1f),
            new Vector3(-1f, 0f, -1f),
            new Vector3( 1f, 0f, -1f),
        };

        public static WheelCollider[] Ensure(Transform car, VehicleController.Config config)
        {
            var root = car.Find("WheelColliders");
            if (root == null)
            {
                var go = new GameObject("WheelColliders");
                go.transform.SetParent(car, false);
                root = go.transform;
            }

            var wheels = new WheelCollider[4];
            var legacyRoot = car.Find("Wheels");
            Transform visualsRoot = car.Find("WheelVisuals");
            int vehicleLayer = LayerMask.NameToLayer(VehiclePhysicsLayers.Vehicle);
            if (visualsRoot == null)
            {
                var go = new GameObject("WheelVisuals");
                go.transform.SetParent(car, false);
                visualsRoot = go.transform;
            }

            for (int i = 0; i < 4; i++)
            {
                Transform wt = root.Find(WheelNames[i]);
                if (wt == null)
                {
                    var go = new GameObject(WheelNames[i]);
                    go.transform.SetParent(root, false);
                    wt = go.transform;
                    go.AddComponent<WheelCollider>();
                }
                else if (wt.GetComponent<WheelCollider>() == null)
                    wt.gameObject.AddComponent<WheelCollider>();

                Vector3 local = new Vector3(
                    Signs[i].x * config.OffsetX,
                    config.AnchorY,
                    Signs[i].z * config.OffsetZ);
                wt.localPosition = local;
                wt.localRotation = Quaternion.identity;
                if (vehicleLayer >= 0)
                    wt.gameObject.layer = vehicleLayer;

                var wc = wt.GetComponent<WheelCollider>();
                ApplyConfig(wc, config);
                wheels[i] = wc;

                AttachVisual(visualsRoot, legacyRoot, wt, VisualNames[i], config);
                ClearWheelColliderChildren(wt);
            }

            if (legacyRoot != null && legacyRoot.childCount == 0)
                legacyRoot.gameObject.SetActive(false);

            return wheels;
        }

        public static void ApplyConfig(WheelCollider[] wheels, VehicleController.Config config)
        {
            if (wheels == null) return;
            foreach (var wc in wheels)
            {
                if (wc != null) ApplyConfig(wc, config);
            }
        }

        private static void ApplyConfig(WheelCollider wc, VehicleController.Config config)
        {
            wc.mass = config.WheelMass;
            wc.radius = config.Radius;
            wc.suspensionDistance = config.SuspensionDistance;
            wc.forceAppPointDistance = config.ForceAppPointDistance;
            wc.wheelDampingRate = config.WheelDampingRate;

            var spring = wc.suspensionSpring;
            spring.spring = config.SuspensionSpring;
            spring.damper = config.SuspensionDamper;
            spring.targetPosition = config.SuspensionTarget;
            wc.suspensionSpring = spring;

            wc.forwardFriction = BuildFriction(config.ForwardFrictionStiffness);
            wc.sidewaysFriction = BuildFriction(config.SidewaysFrictionStiffness);
        }

        private static WheelFrictionCurve BuildFriction(float stiffness)
        {
            return new WheelFrictionCurve
            {
                extremumSlip = 0.48f,
                extremumValue = 1f,
                asymptoteSlip = 0.92f,
                asymptoteValue = 0.9f,
                stiffness = stiffness
            };
        }

        private static void AttachVisual(Transform visualsRoot, Transform legacyRoot, Transform wheelColliderTf,
            string visualName, VehicleController.Config config)
        {
            Transform visual = FindWheelVisual(visualsRoot, legacyRoot, wheelColliderTf, visualName);

            if (visual == null)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                go.name = visualName;
                RemoveCollider(go);
                visual = go.transform;
                var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"))
                {
                    color = new Color(0.08f, 0.08f, 0.08f)
                };
                go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            }
            else
                StripColliders(visual.gameObject);

            visual.SetParent(visualsRoot, false);
            visual.localPosition = Vector3.zero;
            visual.localRotation = Quaternion.Euler(90f, 0f, 0f);
            float rear = visualName.Contains("_R") ? config.RearVisualScale : 1f;

            // THE ROOT of every "wheels look wrong" bug: this scaling assumes a UNIT
            // primitive cylinder. Authored meshes (Blender FBX) are exported at true
            // world size — force-scaling them crushed the deep-dish into a thin disc
            // on every rebuild. Authored mesh => scale 1; primitive => legacy sizing.
            var mf = visual.GetComponent<MeshFilter>();
            bool authored = mf != null && mf.sharedMesh != null && mf.sharedMesh.name != "Cylinder";
            if (authored)
            {
                float k = config.AuthoredVisualScale > 0.01f ? config.AuthoredVisualScale : 1f;
                visual.localScale = Vector3.one * rear * k;
            }
            else
            {
                float d = config.Radius * 2f * rear;
                visual.localScale = new Vector3(d, config.WheelWidth * 0.5f, d);
            }
        }

        private static Transform FindWheelVisual(Transform visualsRoot, Transform legacyRoot, Transform wheelColliderTf,
            string visualName)
        {
            Transform visual = visualsRoot.Find(visualName);
            if (visual != null) return visual;
            visual = wheelColliderTf.Find(visualName);
            if (visual != null) return visual;
            return legacyRoot != null ? legacyRoot.Find(visualName) : null;
        }

        private static void ClearWheelColliderChildren(Transform wheelColliderTf)
        {
            for (int c = wheelColliderTf.childCount - 1; c >= 0; c--)
            {
                var child = wheelColliderTf.GetChild(c);
                if (Application.isPlaying) Object.Destroy(child.gameObject);
                else Object.DestroyImmediate(child.gameObject);
            }
        }

        /// <summary>Visual meshes must never carry colliders — only WheelColliders touch the track.</summary>
        public static void StripColliders(GameObject go)
        {
            foreach (var col in go.GetComponents<Collider>())
            {
                if (Application.isPlaying) Object.Destroy(col);
                else Object.DestroyImmediate(col);
            }
            foreach (Transform child in go.transform)
                StripColliders(child.gameObject);
        }

        private static void RemoveCollider(GameObject go)
        {
            var col = go.GetComponent<Collider>();
            if (col == null) return;
            if (Application.isPlaying) Object.Destroy(col);
            else Object.DestroyImmediate(col);
        }
    }
}
