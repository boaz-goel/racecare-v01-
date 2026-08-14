using UnityEngine;

namespace RacingProject.GameFlow
{
    /// <summary>
    /// THE GARAGE ROOM — the low-poly Overcooked-bulky shell (Blender-built
    /// RQ_GarageRoom_A: walls, roll-up door, hanging lamps, tire stack, tool
    /// cabinet, cyan/orange neon trim) plus its atmosphere: warm lamp lighting,
    /// a light haze, and small dust motes drifting through the beams over the
    /// car stage. Spawned once at Garage scene start, same pattern as
    /// MobileTouchDriveHud/MenuUiAudio's Ensure().
    /// </summary>
    public static class GarageAtmosphere
    {
        private const string ModelPath = "Environment/RQ_GarageRoom_A";

        // matches the Blender build's DIM dict (LLM_3D_DIRECTOR reference card) —
        // keep in sync if the room geometry is rebuilt.
        private static readonly Vector3[] LampPositions =
        {
            new Vector3(-3.2f, 4.55f, 0.8f),
            new Vector3(0.0f, 4.55f, 0.8f),
            new Vector3(3.2f, 4.55f, 0.8f),
        };

        public static void Ensure()
        {
            if (GameObject.Find("GarageRoom") != null) return;

            var prefab = Resources.Load<GameObject>(ModelPath);
            if (prefab == null)
            {
                Debug.LogWarning("[GARAGE] RQ_GarageRoom_A not found in Resources/Environment — " +
                                  "run the Blender export/import before expecting the room to appear.");
                return;
            }

            var room = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
            room.name = "GarageRoom";

            RelightNeonMaterials(room);
            FinishStructureMaterials(room);
            AddLampLights(room.transform);
            ApplyHaze();
            SpawnDustMotes(room.transform);
        }

        /// <summary>"Finer look" pass (Boaz) — but ART_DIRECTION 1 bans photo/noise
        /// texture detail outright ("no noise detail... flat colors, simple
        /// gradients, hand-painted-look masks only"), so the fix isn't grunge, it's
        /// a soft vertical AO gradient (dark at the floor line, lifting toward the
        /// ceiling — cheap fake bounce light) plus a smoothness bump so surfaces
        /// stop reading as chalk-flat under the lamps.</summary>
        private static void FinishStructureMaterials(GameObject room)
        {
            var gradient = BuildVerticalAoGradient();
            var seen = new System.Collections.Generic.HashSet<Material>();
            foreach (var rend in room.GetComponentsInChildren<Renderer>())
            {
                foreach (var mat in rend.sharedMaterials)
                {
                    if (mat == null || seen.Contains(mat)) continue;
                    seen.Add(mat);
                    string key = mat.name.Replace(" (Instance)", "");
                    if (key != "MAT_Structure" && key != "MAT_LightStruct") continue;

                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", gradient);
                    else if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", gradient);
                    if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.42f);
                    else if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.42f);
                }
            }
        }

        private static Texture2D _aoGradientCache;
        private static Texture2D BuildVerticalAoGradient()
        {
            if (_aoGradientCache != null) return _aoGradientCache;
            const int h = 64;
            var tex = new Texture2D(4, h, TextureFormat.RGBA32, false)
            { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "TEX_GarageAoGradient" };
            for (int y = 0; y < h; y++)
            {
                float t = y / (float)(h - 1); // 0 floor -> 1 ceiling
                // dark contact shadow near the floor, gentle lift, soft highlight near the top
                float shade = Mathf.Lerp(0.62f, 1.08f, Mathf.SmoothStep(0f, 1f, t));
                var c = new Color(shade, shade, shade, 1f);
                for (int x = 0; x < 4; x++) tex.SetPixel(x, y, c);
            }
            tex.Apply();
            _aoGradientCache = tex;
            return tex;
        }

        /// <summary>FBX materials import flat (no emission) — flip the neon trim and
        /// lamp bulb materials back on so the cyan/orange accents actually glow,
        /// matching the main menu's neon language.</summary>
        private static void RelightNeonMaterials(GameObject room)
        {
            var glow = new System.Collections.Generic.Dictionary<string, (Color color, float strength)>
            {
                // APEX repaint: Electric Violet / Ignition Magenta neon trim, Xenon White bulbs.
                { "MAT_Cyan",      (new Color(0.541f, 0.361f, 1f),   2.2f) },
                { "MAT_Orange",    (new Color(1f, 0.122f, 0.42f),    2.2f) },
                { "MAT_Off_white", (new Color(0.961f, 0.941f, 1f),   1.6f) },
            };

            var seen = new System.Collections.Generic.HashSet<Material>();
            foreach (var rend in room.GetComponentsInChildren<Renderer>())
            {
                foreach (var mat in rend.sharedMaterials)
                {
                    if (mat == null || seen.Contains(mat)) continue;
                    seen.Add(mat);
                    string key = mat.name.Replace(" (Instance)", "");
                    if (!glow.TryGetValue(key, out var g)) continue;

                    mat.EnableKeyword("_EMISSION");
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    if (mat.HasProperty("_EmissionColor"))
                        mat.SetColor("_EmissionColor", g.color * g.strength);
                }
            }
        }

        /// <summary>Warm key lights at each hanging fixture — ART_DIRECTION 1.3:
        /// warm key (~4500K, tint toward Sunset Peach), soft colored shadows.</summary>
        private static void AddLampLights(Transform room)
        {
            foreach (var pos in LampPositions)
            {
                var go = new GameObject("GarageLamp");
                go.transform.SetParent(room, false);
                go.transform.position = pos;
                var light = go.AddComponent<Light>();
                light.type = LightType.Point;
                // A GARAGE AT NIGHT (Boaz 2026-08-07). 9 intensity over a 7 m range lit the
                // whole room evenly, and an evenly lit room has no darkness for anything to
                // stand out against. Dimmer and SHORTER-range gives pools of light with real
                // dark between them — which is the only thing that makes the turquoise motes
                // read at all. Cooler too: a sleepy night bay, not a service station.
                light.color = new Color(1f, 0.84f, 0.66f);
                light.intensity = 3.6f;
                light.range = 4.6f;
                light.shadows = LightShadows.Soft;
            }
        }

        /// <summary>Light exponential haze so the lamp beams read — ART_DIRECTION
        /// distance-fog language, tinted toward the near-black/indigo shadow color
        /// rather than a bright sky tint (this is an indoor space).</summary>
        private static void ApplyHaze()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.043f, 0.035f, 0.075f); // deeper than Plum Carbon
            RenderSettings.fogDensity = 0.040f;

            // Ambient down hard too — fog alone cannot make a room dark if every surface is
            // still being filled by the environment. Without this the "night garage" stays a
            // grey garage with fog in it (Boaz 2026-08-07).
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.055f, 0.070f, 0.095f);
            RenderSettings.ambientEquatorColor = new Color(0.040f, 0.045f, 0.062f);
            RenderSettings.ambientGroundColor = new Color(0.022f, 0.022f, 0.032f);
        }

        /// <summary>Small dust motes drifting slowly through the lamp beams above the
        /// car stage — ART_DIRECTION 4 Dust grammar (Dune Sand, alpha-blended, slow),
        /// scaled way down from the wheel-kicked-up version: sparse, tiny, ambient.</summary>
        private static void SpawnDustMotes(Transform room)
        {
            var go = new GameObject("GarageDustMotes");
            go.transform.SetParent(room, false);
            go.transform.position = new Vector3(0f, 2.6f, 0.8f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.03f, 0.09f);
            // GLOWING TURQUOISE MOTES IN A DARK ROOM (Boaz 2026-08-07: "more darkness,
            // turn the particles bright turquoise with glow, I want the background dark
            // so the particles stand out — a garage at night with dim light").
            //
            // The old motes were #3A2E52 at 35% alpha — a dark dust on a dark floor, which
            // is invisible by construction. A mote only reads if it is BRIGHTER than what
            // is behind it, so the fix is two-sided: the room goes darker (see AddLampLights
            // and ApplyHaze) and the motes go bright and emissive.
            //
            // HDR values above 1.0 on purpose: bloom only bites past its threshold, so a
            // mote at 0.9 glows nothing. This is the same lesson the elemental VFX learned
            // when its colours were LDR-clamped and the fire never lit up.
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.085f);
            main.startColor = new Color(0.35f, 2.6f, 2.4f, 0.85f);  // HDR turquoise
            main.gravityModifier = -0.01f; // hangs, drifts up almost imperceptibly
            main.maxParticles = 140;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 11f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(7f, 3.2f, 5f); // loose column spanning the lamp row + stage

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            // all three axes must share one curve mode (console warned: "Particle
            // Velocity curves must all be in the same mode") — TwoConstants for all.
            vel.x = new ParticleSystem.MinMaxCurve(-0.03f, 0.03f);
            vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.03f, 0.03f);

            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.227f, 0.180f, 0.322f), 0f), new GradientColorKey(new Color(0.227f, 0.180f, 0.322f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.35f, 0.15f), new GradientAlphaKey(0.35f, 0.8f), new GradientAlphaKey(0f, 1f) });
            colorOverLifetime.color = grad;

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            var mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            if (mat.shader == null) mat = new Material(Shader.Find("Sprites/Default"));
            mat.SetFloat("_Surface", 1f); // transparent, if the URP particle shader exposes it
            renderer.sharedMaterial = mat;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
        }
    }
}
