using UnityEngine;
using RacingProject.UI;

namespace RacingProject.Track
{
    /// <summary>
    /// The big physical start light on the gantry. Mirrors RaceCountdownHud:
    /// lamps fill red one by one, snap green at lights-out, then dim a few seconds later.
    /// Lamps are child renderers named "Lamp_0..2" (created by TrackDressingKit).
    /// </summary>
    public class StartLightRig : MonoBehaviour
    {
        private static readonly Color Off = new Color(0.09f, 0.06f, 0.06f);
        private static readonly Color Red = new Color(1f, 0.12f, 0.08f);
        private static readonly Color Green = new Color(0.15f, 1f, 0.3f);
        private const float GreenHoldSeconds = 5f;

        private Renderer[] _lamps;
        private Material[] _mats;
        private float _greenSince = -1f;

        private void Awake()
        {
            _lamps = new Renderer[3];
            _mats = new Material[3];
            for (int i = 0; i < 3; i++)
            {
                var t = transform.Find($"Lamp_{i}");
                if (t == null) continue;
                _lamps[i] = t.GetComponent<Renderer>();
                if (_lamps[i] == null) continue;
                // Instance material so rigs never share state; emissive so it reads from far away.
                _mats[i] = _lamps[i].material;
                _mats[i].EnableKeyword("_EMISSION");
            }
        }

        private void Update()
        {
            bool released = RaceCountdownHud.Released || !RaceStartGate.IsLocked && RaceCountdownHud.LitLights > 0;

            if (released && _greenSince < 0f)
                _greenSince = Time.time;

            for (int i = 0; i < 3; i++)
            {
                if (_mats[i] == null) continue;

                Color c;
                if (released)
                    c = Time.time - _greenSince > GreenHoldSeconds ? Off : Green;
                else
                    c = i < RaceCountdownHud.LitLights ? Red : Off;

                _mats[i].color = c;
                _mats[i].SetColor("_EmissionColor", c == Off ? Color.black : c * 2.2f);
            }
        }

        private void OnDestroy()
        {
            if (_mats == null) return;
            foreach (var m in _mats)
                if (m != null) Destroy(m);
        }
    }
}
