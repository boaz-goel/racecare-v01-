"""Point-mass lap simulator (TERRAIN_AND_TRACK_GENERATION.md §8.1).

Answers the question the whole handling conversation kept circling: at each corner,
how fast do you ARRIVE, how fast does the corner ALLOW, and how big is the gap the
player has to close with braking or drift? If the gap is near zero everywhere, no
skill is required and the game feels flat — which is exactly what Boaz reported.

Pure Python, no bpy. Reads a track's `_waypoints.txt` sidecar (x y z per line, metres).

THE KEY DISTINCTION this makes visible: a corner has TWO speed limits, and they are
different systems.
  · GRIP limit   v = sqrt(A_LAT · r)          -- how fast physics lets you corner
  · YAW-CAP limit v = yaw_rate_max · r         -- how fast the STEERING LIMITER lets you
The limiter (SpeedSteerLimiter) caps yaw rate at 26 deg/s at speed. If the yaw-cap
limit is BELOW the grip limit, the car is being held back by an assist, not by traction
-- it can never slide, so drift and brake have nothing to do. That is the mechanism
this tool exists to expose.

Run:  python tools-blender/corner_sim.py Assets/_Project/Art/TrackPieces/GEO_Track_PirateIsland_waypoints.txt
"""
import math
import sys

# ── constants CALIBRATED against FeelTelemetryProbe (rq_feel_summary.txt) ───────────
# The first pass guessed A_LAT from ArcadeHandlingTuning.MaxLateralG = 0.42, and the
# whole verdict was wrong because of it. The probe measured what the car ACTUALLY does:
#     max lateral G  1.13   (grip is 2.7x the 0.42 constant -- that constant is a
#                            reported-value cap, NOT the WheelCollider cornering grip)
#     0-100 km/h     0.9 s  (A_ACC ~= 30.9 m/s^2, not the 12.6 the spec targets)
#     max speed      302 km/h
#     drift time     0.0 s  <-- the perfect-line bot never drifts. The smoking gun.
G = 9.81
V_MAX = 302.0 / 3.6           # measured top speed
A_ACC = 27.8 / 0.9           # measured 0-100 km/h -> 30.9 m/s^2
A_DEC = 20.0                  # drift-scrub decel -- still a guess, but grip is so high
                             # the car rarely needs it; refine only if a corner binds
A_LAT = 1.13 * G             # MEASURED max sustained lateral g -> 11.1 m/s^2

YAW_FLOOR_DEG = 26.0          # SpeedSteerLimiter.MaxYawRateFloorDeg (at speed)
YAW_LOW_DEG = 95.0            # MaxYawRateLowSpeedDeg (crawling)
YAW_REF_KMH = 115.0           # YawRateRefKmh


def yaw_cap_rad(speed_kmh):
    """The steering limiter's yaw ceiling at a given speed, radians/s."""
    if speed_kmh <= 18.0:
        return math.radians(YAW_LOW_DEG)
    ratio = speed_kmh / YAW_REF_KMH
    cap = YAW_LOW_DEG / (1.0 + ratio * ratio)
    return math.radians(max(YAW_FLOOR_DEG, cap))


def load(path):
    pts = []
    for line in open(path):
        parts = line.split()
        if len(parts) >= 3:
            pts.append((float(parts[0]), float(parts[1]), float(parts[2])))
    return pts


def analyse(path):
    pts = load(path)
    n = len(pts)
    if n < 4:
        print("too few points"); return

    # per-segment geometry
    ds, heading, grade = [], [], []
    for i in range(n):
        a = pts[i]
        b = pts[(i + 1) % n]
        dx, dy, dz = b[0] - a[0], b[1] - a[1], b[2] - a[2]
        d = math.hypot(dx, dy)
        ds.append(max(0.5, d))
        heading.append(math.atan2(dy, dx))
        grade.append(math.asin(max(-1, min(1, dz / max(0.5, math.hypot(d, dz))))))

    # curvature -> radius, and the two corner limits
    kappa, radius, v_grip, v_yaw, v_lim = [], [], [], [], []
    for i in range(n):
        dth = heading[i] - heading[i - 1]
        while dth > math.pi: dth -= 2 * math.pi
        while dth < -math.pi: dth += 2 * math.pi
        k = abs(dth) / ds[i]
        kappa.append(k)
        r = 1e9 if k < 1e-6 else 1.0 / k
        radius.append(r)
        vg = min(V_MAX, math.sqrt(A_LAT * r))
        # yaw-cap limit: the steady corner speed is where v = yaw_cap(v)·r. The cap is
        # non-monotonic near its floor, so a fixed-point iteration OSCILLATES (the first
        # version bounced between 65 and 200 km/h and printed garbage). Scan upward and
        # take the highest speed the cap still permits — that is the real ceiling.
        vy = 1.0
        for kmh in range(2, int(V_MAX * 3.6) + 1, 2):
            vv = kmh / 3.6
            if vv <= yaw_cap_rad(kmh) * r:
                vy = vv
            else:
                break
        v_grip.append(vg); v_yaw.append(min(V_MAX, vy))
        v_lim.append(min(vg, vy))

    # forward pass (acceleration-limited), then backward pass (decel-limited)
    v = list(v_lim)
    for i in range(1, n):
        a_acc = A_ACC - G * math.sin(grade[i])
        v[i] = min(v[i], math.sqrt(max(0, v[i - 1] ** 2 + 2 * a_acc * ds[i])))
    for i in range(n - 2, -1, -1):
        a_dec = A_DEC + G * math.sin(grade[i])
        v[i] = min(v[i], math.sqrt(max(0, v[i + 1] ** 2 + 2 * a_dec * ds[i])))

    lap = sum(2 * ds[i] / (v[i] + v[(i + 1) % n]) for i in range(n))

    # ── corner report: only the real corners (radius < 120 m per §8.2) ──
    print(f"\ntrack: {path.split(chr(92))[-1]}")
    print(f"points {n} · length {sum(ds):.0f} m · lap {lap:.1f} s · "
          f"top {max(v)*3.6:.0f} km/h · slowest {min(v)*3.6:.0f} km/h\n")
    print(f"{'#':>3} {'radius':>7} {'grip':>6} {'yawcap':>7} {'ideal':>6} "
          f"{'arrive':>7} {'DROP':>6}  who-limits")
    print("-" * 66)
    shown = 0
    held_by_limiter = 0
    for i in range(n):
        if radius[i] >= 120:                    # straight-ish, skip
            continue
        arrive = v[i - 1] * 3.6
        allow = v_lim[i] * 3.6
        drop = arrive - v[i] * 3.6
        who = "LIMITER (assist)" if v_yaw[i] < v_grip[i] - 0.5 else "grip (physics)"
        if v_yaw[i] < v_grip[i] - 0.5:
            held_by_limiter += 1
        if drop > 3 or shown < 20:              # show the meaningful ones
            print(f"{i:>3} {radius[i]:>6.0f}m {v_grip[i]*3.6:>5.0f} "
                  f"{v_yaw[i]*3.6:>6.0f} {allow:>5.0f} {arrive:>6.0f} "
                  f"{drop:>5.0f}  {who}")
            shown += 1

    corners = sum(1 for r in radius if r < 120)
    print("-" * 66)
    print(f"\ncorners < 120 m: {corners}")
    print(f"corners the STEERING LIMITER caps below grip: {held_by_limiter} "
          f"({100*held_by_limiter/max(1,corners):.0f}%)")
    print("  -> where the limiter caps, the car CANNOT slide: no reason to brake or drift.")
    big = [1 for i in range(n) if radius[i] < 120 and (v[i-1]-v[i])*3.6 > 40]
    print(f"corners needing a >40 km/h speed drop (real braking zones): {len(big)}")


if __name__ == "__main__":
    analyse(sys.argv[1] if len(sys.argv) > 1 else
            r"Assets\_Project\Art\TrackPieces\GEO_Track_PirateIsland_waypoints.txt")
