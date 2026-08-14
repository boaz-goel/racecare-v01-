using Dudy.VectorTool;
using UnityEngine;

namespace RacingProject.Track
{
    /// <summary>
    /// Electric pulses running along the track shoulders, in time with the music.
    ///
    /// Boaz, 2026-08-11: "most important — I want pulses of electricity on the shoulders.
    /// Make a long vector down both shoulders, make it invisible, and run really fast
    /// pulses in time with the beat of the music."
    ///
    /// "Invisible" is the instruction that makes this cheap and makes it read. The line
    /// itself is transparent; only the DASHES are lit. So the shoulder is dark until a
    /// pulse travels down it, which is what an electrical surge looks like — and it means
    /// the effect costs nothing when nothing is happening.
    ///
    /// WHY THIS IS AFFORDABLE AT ALL: VectorShapeLine rebuilds its whole mesh every frame
    /// when NoiseWaveSpeed is non-zero — the package author calls it "the most expensive
    /// path in the package". Dash flow does not. It animates one shader uniform, so a
    /// pulse racing down a kilometre of shoulder is a single SetFloat. Everything here is
    /// built on dash flow for that reason.
    /// </summary>
    [ExecuteAlways]
    public sealed class TrackEdgePulse : MonoBehaviour
    {
        /// <summary>
        /// Boaz, 2026-08-11: "the pulses still aren't right, they don't really serve
        /// anything. Maybe fire them when you press the TURBO."
        ///
        /// He is right, and the reason is worth stating: a pulse on a music beat is
        /// DECORATION — it happens whatever the player does, so after ten seconds the eye
        /// filters it out. A pulse on the boost is FEEDBACK: it fires because the player
        /// chose something, and the track itself reacts. Same effect, opposite meaning.
        ///
        /// It also earns its brightness. Constant flashing had to be dim to be bearable;
        /// something that only fires on a deliberate action can afford to be loud.
        /// </summary>
        [Header("Trigger")]
        [Tooltip("Fire on the player's boost instead of on a beat. This is the mode that " +
                 "makes the effect mean something.")]
        public bool driveFromBoost = true;

        [Header("Beat (used only when driveFromBoost is off)")]
        [Tooltip("Beats per minute. The pulse lands on the beat, not near it.")]
        public float bpm = 128f;

        [Tooltip("Pulses per beat. 1 = on the beat, 2 = eighths, 4 = sixteenths.")]
        public int pulsesPerBeat = 2;

        [Tooltip("Optional. When set, BPM is ignored and the pulse follows this source's " +
                 "loudness instead — for tracks whose tempo is not known.")]
        public AudioSource follow;

        [Header("Look")]
        public Color pulseColour = new Color(0.30f, 0.92f, 1f);   // electric cyan
        [Tooltip("Brightness at the instant of the beat.")] public float peak = 5.5f;
        [Tooltip("How fast a pulse fades after its beat. Higher = snappier.")]
        public float decay = 9f;

        private VectorShapeLine _line;
        private Vehicle.VehicleController _car;
        private float _level;
        private float _lastBeat = -1f;
        private float _lastHeartbeat;

        private void OnEnable()
        {
            _line = GetComponent<VectorShapeLine>();
            if (_line == null) return;
            // the ribbon itself stays dark; the dashes carry all the light
            _line.DashEnabled = true;
            _line.GlowEnabled = true;
            _line.FillEnabled = false;
        }

        private void Update()
        {
            if (_line == null) return;

            float t = Time.time;
#if UNITY_EDITOR
            if (!Application.isPlaying) t = (float)UnityEditor.EditorApplication.timeSinceStartup;
#endif

            if (driveFromBoost)
            {
                // THE PLAYER'S CAR, NOT ANY CAR. This is why the shoulder pulses never lit
                // on the phone, measured 2026-08-12: the heartbeat read `car=ok surge=0.00`
                // on every frame while Boaz was driving. A car was found and it was the
                // wrong one.
                //
                // FindAnyObjectByType returns whichever VehicleController the engine reaches
                // first — on a grid of thirteen that is almost never the player — and the
                // result was cached forever by the null check. Point it at a car that is not
                // moving and CurrentSpeed stays zero, so the surge stays zero and the line
                // sits at its 0.05 floor: drawn, correct, and invisible.
                //
                // It also hid behind my own instrument. I logged `car=ok`, which only ever
                // proved a reference was non-null — the question was WHICH car, and I had
                // not asked it.
                if (_car == null) _car = FindPlayerCar();
                ElectricBus.Tick(_car);

                // SPEED IS THE BASELINE, BOOST IS THE SPIKE.
                //
                // Boaz: "the pulses happen at the start and then you never see them again."
                // Not a bug — my design. Tying them to the boost ALONE meant they only ran
                // when a charge was banked and spent, which is a handful of seconds in a
                // whole lap. It did exactly what I asked it to do, and asking that was the
                // mistake.
                //
                // A shoulder that answers SPEED is alive the whole lap and still says
                // something true — it reads faster because you are going faster — and the
                // boost then arrives as a genuine spike on top of a living baseline rather
                // than as the only time anything happens at all.
                // ONE SURGE, SHARED WITH THE CAR'S ARCS. Boaz: "the shoulder pulses should
                // be stronger during the turbo, and there should be synergy between the
                // two." They used to be two effects reading the same input separately, with
                // their own envelopes, so their peaks never quite coincided and the eye read
                // them as unrelated. ElectricBus computes the surge once a frame and both
                // consume it, so the shoulder brightens BECAUSE the car is discharging.
                //
                // The old line took max(speed, burst), which cannot make anything stronger:
                // once the burst passed the baseline it discarded the speed entirely and the
                // level pinned at 1. The bus stacks them instead, so a turbo at 200 km/h
                // reads harder than one from a standstill.
                _level = Mathf.Max(_level, ElectricBus.Surge);
            }
            else if (follow != null && follow.isPlaying)
            {
                // loudness-driven: no tempo needed, and it tracks a build or a drop
                _level = Mathf.Max(_level, Loudness(follow) * 2.4f);
            }
            else
            {
                // beat-driven. Counting whole pulses and firing on the CHANGE keeps the
                // hit exactly on the beat; scaling a sine by tempo drifts and always
                // lands slightly late, which is the thing the ear notices.
                float perSecond = (bpm / 60f) * Mathf.Max(1, pulsesPerBeat);
                float count = Mathf.Floor(t * perSecond);
                if (count != _lastBeat) { _lastBeat = count; _level = 1f; }
            }

            _level = Mathf.Max(0f, _level - Time.unscaledDeltaTime * decay);

            // A HEARTBEAT, because "I see nothing" has too many causes to guess between.
            // The line can be drawing at zero brightness (no car found, so no surge), or be
            // bright but off-screen, or not be drawing at all — and from the driver's seat
            // those are the same picture with three different fixes. Twice a second is
            // nothing next to a fifteen-minute rebuild spent on the wrong one.
            if (Application.isPlaying && Time.time - _lastHeartbeat > 2f)
            {
                _lastHeartbeat = Time.time;
                // NAME the car and print its SPEED. "car=ok" cost a full measurement round:
                // it proved only that a reference existed, when the fault was that the
                // reference pointed at the wrong vehicle. A diagnostic that cannot
                // distinguish the failure it is looking for is not a diagnostic.
                // THE CEILING, not just the speed. Boaz has asked three times for 300 km/h
                // and the config has read 300 every time while the car sat at 165. The two
                // things that can hold it down are invisible from the driver's seat: the
                // SURFACE multiplier is the MINIMUM across all four wheels, so one wheel on
                // a kerb quietly scales the whole cap down; and the track may simply have no
                // straight long enough. Printing the live cap separates those in one lap.
                float capKmh = _car == null ? 0f
                    : _car.Data.maxSpeed * _car.SurfaceSpeedMultiplier * 3.6f;
                Debug.Log($"[EDGE] '{name}' car={(_car == null ? "NULL" : _car.gameObject.name)} " +
                          $"kmh={(_car == null ? 0f : _car.CurrentSpeed * 3.6f):F0} " +
                          $"cap={capKmh:F0} surf={(_car == null ? 0f : _car.SurfaceSpeedMultiplier):F2} " +
                          $"surge={ElectricBus.Surge:F2} burst={ElectricBus.Burst:F2} " +
                          $"level={_level:F2} glow={_line.GlowIntensity:F2} " +
                          $"active={gameObject.activeInHierarchy} width={_line.LineWidth:F2} " +
                          $"dash={_line.DashEnabled} shape={(_line.Shape == null ? "NULL" : "ok")}");
            }

            // the pulse travels: scroll speed rides the level, so the dash does not just
            // brighten in place, it RUNS down the shoulder
            _line.DashScrollSpeed = 2.2f + _level * 26f;
            _line.GlowIntensity = 0.05f + _level * peak;

            // On the turbo the shoulder runs HOTTER, not just brighter. Brightness alone
            // saturates and stops reading past a point; a shift toward white says "more
            // current" the way a real filament does, and it matches the arcs under the car,
            // which run whiter the stronger they are. Same cue, both ends of the circuit.
            _line.Color = Color.Lerp(pulseColour, Color.white,
                                     Mathf.Clamp01(ElectricBus.Burst) * 0.5f);
        }

        /// <summary>
        /// The player's VehicleController, by the name every diagnostic in this project
        /// already keys on. Falls back to any car so a track-dressing scene with no player
        /// still animates rather than sitting dead — but the fallback is the exception now,
        /// not the default it used to be.
        /// </summary>
        private static Vehicle.VehicleController FindPlayerCar()
        {
            var player = GameObject.Find("PlayerCar");
            if (player != null)
            {
                var vc = player.GetComponent<Vehicle.VehicleController>()
                      ?? player.GetComponentInChildren<Vehicle.VehicleController>();
                if (vc != null) return vc;
            }
            return Object.FindAnyObjectByType<Vehicle.VehicleController>();
        }

        private static float Loudness(AudioSource src)
        {
            var buf = new float[128];
            src.GetOutputData(buf, 0);
            float sum = 0f;
            for (int i = 0; i < buf.Length; i++) sum += buf[i] * buf[i];
            return Mathf.Sqrt(sum / buf.Length);
        }
    }
}
