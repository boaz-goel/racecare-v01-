"""Does the crossing check tell an overpass apart from a collision?

The shape is a loop that genuinely runs back through its own first leg:

      leg A goes north, the lap detours east on wide (r=60) corners, then the
      last leg runs west straight through leg A.

Wide corners matter: with a tight radius the two sides of a hairpin sit closer
than the road is wide, which is a real collision and would mask the result we
are actually testing.

Only the height of the detour changes between cases. Flat -> the last leg hits
leg A. Raised past VERTICAL_CLEARANCE -> it flies over it.
"""
import sys
sys.path.insert(0, r"C:\Users\Boaz\cars project\tools-blender")
import lap_validator as V

R = 60.0


def case(total_climb):
    half = total_climb / 2.0
    return [
        {"trackType": "straight", "length": 400, "elevation_change": 0.0},   # leg A
        {"trackType": "turn", "angle": 90, "dir": 1, "radius": R},
        {"trackType": "hill_up",  "length": 200, "elevation_change": half},
        {"trackType": "turn", "angle": 90, "dir": 1, "radius": R},
        {"trackType": "hill_up",  "length": 200, "elevation_change": half},
        {"trackType": "turn", "angle": 90, "dir": 1, "radius": R},
        {"trackType": "straight", "length": 400, "elevation_change": 0.0},   # crosses leg A
    ]


print(f"ROAD_WIDTH = {V.ROAD_WIDTH} m   VERTICAL_CLEARANCE = {V.VERTICAL_CLEARANCE} m\n")

ok = True
for label, climb, expected in [
    ("flat   - last leg drives into leg A",   0.0, True),
    ("+4 m   - under clearance, still hits",  4.0, True),
    ("+7.9 m - just under clearance",         7.9, True),
    ("+8.1 m - just over clearance",          8.1, False),
    ("+30 m  - a real overpass",             30.0, False),
]:
    seq = case(climb)
    got = V._self_intersects(seq)
    zs = [p[2] for p in V._centerline_samples(seq)]
    good = got == expected
    ok &= good
    print(f"[{'PASS' if good else 'FAIL'}] {label}")
    print(f"         crosses={got!s:<5} expected={expected!s:<5} "
          f"z {min(zs):.1f}..{max(zs):.1f} m")

# The overpass must survive repair_lap without being thrown away for a rectangle.
seq, report = V.repair_lap([dict(p) for p in case(30.0)])
rebuilt = any("4-corner" in line for line in report)
print(f"\n[{'PASS' if not rebuilt else 'FAIL'}] repair_lap keeps the overpass "
      f"({len(seq)} pieces, rectangle fallback used: {rebuilt})")
for line in report:
    print("   -", line)

print(f"\n{'ALL PASS' if ok and not rebuilt else 'SOME FAILED'}")
