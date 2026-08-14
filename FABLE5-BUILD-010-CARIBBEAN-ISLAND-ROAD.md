# BUILD 010: CARIBBEAN ISLAND RACING CIRCUIT
## Fable 5 Optimized Prompt - Single Perfect Road

---

## CRITICAL FIXES FIRST

Before building environment, fix these bugs:

### FIX 1: Cross Product Normal Direction (FLOATING BUG)
**File:** `Assets/_Project/Scripts/Track/FlatLoopTrackMesh.cs`
**Line:** 136

```csharp
// WRONG (causes floating):
up = Vector3.Cross(right, tangent).normalized;

// CORRECT:
up = Vector3.Cross(tangent, right).normalized;
```

### FIX 2: Vehicle Wheel Size & Positioning
**File:** `Assets/_Project/Scripts/Vehicle/VehicleController.cs`

Update wheel parameters:
```csharp
// Increase wheel size by 30%
public float Radius = 0.62f;  // was 0.48, now 0.62
public float WheelWidth = 0.30f;  // was 0.25, now 0.30

// Better positioning (already done in Build 008)
public float OffsetX = 1.65f;  // Wheels at vehicle edges
public float OffsetZ = 1.30f;  // Front/rear positioning
```

### FIX 3: Remove Vehicle Distortions & Extrusions
**File:** `Assets/_Project/Prefabs/PlayerCar.prefab` (or active vehicle in scene)

Check visual mesh:
- Remove any protruding parts
- Ensure clean geometry
- Verify no overlapping meshes
- Clean up material assignments

### FIX 4: Vehicle Model Positioning in Camera
**File:** `Assets/_Project/Scripts/CameraRig/ChaseCamera.cs`

Adjust vehicle anchor:
```csharp
// Position vehicle slightly lower & more forward in frame
vehicleAnchorOffset = new Vector3(0, -0.3f, 0.5f);  // Better visibility
```

---

## MISSION: BUILD ONE PERFECT ROAD

**Location:** Caribbean Remote Island  
**Goal:** Create a fun, fast, tricky road with zero glitches  
**Standard:** Landscape artist quality with professional color theory

---

## TRACK SPECIFICATIONS

### Terrain Topology (Road Layout)

**Route:** Single circuit, 5.2 km total

```
START: Beach resort flat section (500m straight, 0m elevation)
  ↓
CLIMB: Winding jungle path to overlook (+60m over 1200m, switchbacks)
  ↓
PEAK: Island overlook vista (200m, scenic brake zone)
  ↓
DESCENT: Thrilling jungle drop back to coast (-60m over 800m)
  ↓
COAST: Fast flowing coastal circuit (2500m at sea level)
  ↓
FINISH: Beach return (0m elevation)
```

### Track Geometry Rules

- **Straights:** 300-500m (acceleration zones)
- **Medium curves:** 50-70m radius (flowing, enjoyable)
- **Technical turns:** 30-40m radius (skill required, 4-6 per lap)
- **Banking:** 12-18° on main curves (natural, not extreme)
- **Max slope:** 22° (climbing/descending, safe but challenging)
- **Road width:** 12m (allows drifting, not too wide)
- **No overlaps:** Geometry must not cross itself
- **Drivability:** Smooth, no sudden jumps or gaps

**Checkpoint placement:**
1. Start line (beach, 0m, 0km)
2. Jungle entry (800m, +20m elev)
3. Peak vista (2000m, +60m elev) ← Hardest section
4. Descent exit (2800m, +5m elev)
5. Coastal section (3800m, 0m elev)
6. Finish (5200m, 0m elev)

---

## VISUAL DESIGN: CARIBBEAN ISLAND

### Landscape Architecture

**Overall aesthetic:** Remote tropical island paradise with realistic natural beauty

**Terrain features:**
- Sandy beaches with gentle dunes (start/finish zone)
- Jungle canopy corridor (climbing section, 40-60m tall trees)
- Rocky outcrops and stone formations (scattered throughout)
- Fresh water waterfall (peak area, visual anchor)
- Coral reef visible from coastal section (far distance)
- Sand dunes and sand blockers (30-50m high) creating visual variety
- Dramatic cliff faces (3-4 locations, 40m+ tall)

### Color Palette (Professional Color Theory)

**Primary colors:** (High saturation, carefully balanced)
- Ocean water: Deep turquoise (#1B8A8A) to light turquoise (#4DD0E1)
- Sand: Warm cream (#F5DEB3) to golden honey (#DAA520)
- Sky: Clear Caribbean blue (#87CEEB) with hints of turquoise
- Vegetation: Multiple greens:
  - Jungle dark: Forest green (#228B22)
  - Palm light: Lime green (#32CD32)
  - Grass: Sea green (#2E8B57)

**Secondary colors:** (Accent, depth)
- Rock: Gray with red undertones (#A9927D)
- Shadow: Deep purple-blue (#2C3E50)
- Light/highlight: Cream white (#FFF8DC)

**Color relationships:**
- Warm sand + cool water = depth contrast
- Multi-green vegetation = natural complexity
- Purple shadows under trees = depth & mystery
- Golden light through leaves = magical quality

### Flora & Vegetation (Creative, Detailed)

**Large vegetation (landscape structure):**
- Coconut palms: 50-60m tall, spread throughout jungle (8-12 visible)
- Banyans: Huge root systems, ancient appearance (2-3 per zone)
- Mangroves: Water's edge, twisted roots (coastal section)
- Bamboo groves: Thin tall stalks, whispering aesthetic (jungle paths)

**Medium vegetation (zone definition):**
- Palm clusters: Group of 3-5 palms (mark racing line naturally)
- Flowering trees: Bright pink/purple blooms (Bougainvillea style)
- Ferns: Large fronds, jungle floor (3-5 varieties)
- Vines: Hanging from trees, swaying gently
- Hibiscus bushes: Red, pink, yellow flowers scattered

**Small vegetation (detail & color):**
- Wildflowers: Purple orchids, yellow daisies, red trumpet flowers
- Ground flowers: Scattered colorful dots in grass
- Moss: Green/gray on rocks and tree bases
- Fallen leaves: Scattered naturally on ground

**Flora distribution:**
- Jungle zones: Dense, layered vegetation (canopy, understory, ground)
- Coastal zones: Sparse, windblown appearance
- Open areas: Scattered trees with clear sightlines
- Total asset count: 80-120 vegetation pieces per scene

### Rocks & Sand Features

**Rock formations (major visual elements):**
- Granite boulders: 5-10m tall, scattered strategically
- Rocky outcrops: Create natural curves, guide racing line
- Stone arches: Natural formations (1-2 major ones, scenic)
- Cliff faces: 40-80m tall, dramatic backdrops
- Rock pools: Small water pools, reflective surfaces

**Sand & beach:**
- Beach sand: Fine, warm colored (golden hour lighting)
- Sand dunes: 20-40m high, rolling formations
- Sand blockers: Large dune walls (30-50m tall) creating depth
- Shell/coral fragments: Scattered on beach surface (detail)

**Rock color variation:**
- Primary: Gray (#A9927D) with rust/red undertones
- Shadow areas: Deep purple-gray (#4A4A5A)
- Highlight areas: Tan/cream (#D4C5B0)
- Moss/lichen: Green (#7BA428) and gray (#9FA8A3)

---

## LIGHTING & ATMOSPHERE

### Light Design (Golden Hour)

**Time of day:** Late afternoon (4-5pm), golden hour lighting
- Sun angle: 35-45° from horizon (dramatic long shadows)
- Light color: Warm golden (#FFD700) with hints of orange
- Shadow color: Deep purple-blue (#6A5ACD) - complementary
- Rim lighting: Strong on tree edges, vegetation

**Light through foliage:**
- God rays: Light penetrating dense canopy (volumetric effect)
- Dappled shadows: Broken light through leaves on ground
- Leaf backlight: Translucent leaves glowing in sunlight
- Color shift: Warm light + cool shadows = depth illusion

### Atmospheric Effects

**Particles (ABUNDANT, like Aphrodita but MORE):**
- Flying particles: 400-600 total across scene (NOT 20-40, scale up dramatically)
  - Flying insects: Butterflies (cute, colorful), bees, dragonflies
  - Particle effects: Pollen, dust motes in light rays
  - Sea spray: Salt mist on coastal sections
  - Leaf particles: Falling/floating leaves (gentle animation)
  - Water spray: Waterfall mist in distance

**Animated elements:**
- Tree leaves: Swaying in tropical breeze (subtle, constant)
- Palm fronds: Rustling and moving (wind animation)
- Water: Gentle waves on beach, flowing waterfall
- Grass: Bending in wind (shader animation)
- Flags/cloth: Waving (if any structures present)

**Sky & distance:**
- Sky gradient: Turquoise at horizon, blue at zenith
- Clouds: Soft, fluffy clouds (moving slowly)
- Distance mountains: 3 layers of mountains (parallax effect):
  - Near mountains: Clear detail, warm color (15-20km distance)
  - Mid mountains: Medium clarity, cooler tone (50km distance)
  - Far mountains: Hazy blue (100km+ distance, atmospheric perspective)
- Horizon: Clear water/land horizon line visible from peak

### Parallax & Depth Layers

**Layer structure (far to near):**
1. **Sky & far mountains** (100+ km away, purple-blue, hazy)
2. **Mid-distance mountains** (50km, cool blue, fading detail)
3. **Near mountains** (15-20km, warm browns/greens, clearer)
4. **Tree canopy** (background, 500m, detailed)
5. **Vegetation** (100-200m, detailed coloring)
6. **Track & immediate terrain** (0m, hyper-detailed)

**Parallax calculation:**
- Far layer: Moves 5% with camera
- Mid layer: Moves 20% with camera
- Near layer: Moves 60% with camera
- Track: Moves 100% (follows camera)

**Result:** Strong depth illusion, 3D feel, sense of scale

---

## ASSET SPECIFICATIONS

### Large Landscape Assets

- **Waterfall:** 40m tall cascade, mist at base, flowing water animation
- **Palm clusters:** Groups of 3-7 palms (12-15 clusters total)
- **Banyans:** Massive root systems, 50m tall (2 major, multiple smaller)
- **Cliff formations:** 40-80m tall rock faces (3-4 major formations)
- **Sand dune field:** 20-40m tall dunes (visible from multiple angles)

### Medium Assets

- **Coconut palms:** Individual 40m tall palms (scattered 20-30 total)
- **Flowering trees:** Pink/purple blooming trees (8-12 placed)
- **Rock boulders:** 5-15m granite formations (15-20 scattered)
- **Tree clusters:** Vegetation groupings (10-15 clusters)
- **Natural rock arches:** Stone formations (1-2 major)

### Small Assets (Detail)

- **Wildflowers:** Purple orchids, yellow flowers (100+ scattered)
- **Butterflies:** Cute flying animated (20-30 total, colorful varieties)
- **Shell/coral fragments:** Ground scatter (hundreds for detail)
- **Small rocks:** Pebbles scattered (natural distribution)
- **Vines:** Hanging from trees (organic coverage)

**Total asset count: 150-250 per scene** (rich, detailed environment)

---

## TECHNICAL REQUIREMENTS

### Mesh Generation

- **Road mesh:** Smooth centerline (50 waypoints, no gaps)
- **Terrain mesh:** Natural topology, no harsh angles
- **Asset meshes:** Low-poly cute style (200-2000 polys each)
- **Total polygons:** <50,000 visible per frame (60fps target)

### Colliders

- **Road collider:** MeshCollider, Convex OFF (allows drivability)
- **Terrain collider:** Ground-aligned (no floating)
- **Asset colliders:** Minimal (no collision on purely visual elements)

### Performance

- **Target FPS:** 60fps on mobile
- **Draw calls:** <300 total
- **Particle count:** 400-600 (flying insects, effects)
- **Animation complexity:** Minimal (wind sway, waterfall, leaf float)

### No Glitches Rule

- ✓ Road geometry must NOT cross itself
- ✓ No gaps in centerline
- ✓ All terrain smooth (no sudden jumps)
- ✓ Assets don't block driving path
- ✓ Checkpoints positioned ON road surface
- ✓ Colliders match visual geometry
- ✓ No floating issues (cross product fixed)

---

## RACING EXPERIENCE GOALS

### "Fun, Fast, Tricky"

**Fun:**
- Beautiful environment to drive through
- Variety in terrain and scenery
- Rewarding visual reveals at peaks
- Sense of exploration and adventure

**Fast:**
- Acceleration zones on straights
- Flowing curves (50-70m radius) maintain speed naturally
- Coastal section feels like high-speed flight
- Open sightlines for planning moves

**Tricky:**
- Technical turns require precision (30-40m radius)
- Elevation changes add challenge
- Switchbacks demand skill
- Peak section is challenging but fair

---

## DELIVERABLES

After agent execution:

1. ✓ Single perfect Caribbean island road (5.2 km)
2. ✓ Professional landscape artist quality visuals
3. ✓ Zero floating issues (cross product fixed)
4. ✓ Zero geometry overlaps
5. ✓ 80-120 vegetation assets
6. ✓ 400-600 flying particles (animated)
7. ✓ Multiple parallax sky layers
8. ✓ Distant mountains with perspective
9. ✓ Waterfall, waterfalls, dramatic rock formations
10. ✓ Delicate color palette (color theory)
11. ✓ Cute butterflies and flying life
12. ✓ Golden hour lighting with god rays
13. ✓ 60fps performance maintained
14. ✓ Drivable, fun, fast, tricky road
15. ✓ Build 010.apk ready for phone testing

---

## VALIDATION CHECKLIST

Road is "perfect" when:

- [ ] Drive 3 laps without floating
- [ ] No collision with scenery
- [ ] No route overlaps
- [ ] Checkpoints trigger correctly
- [ ] Visual design is stunning
- [ ] Colors are harmonious (color theory applied)
- [ ] Parallax depth effect noticeable
- [ ] Flying particles abundant (400+)
- [ ] Butterflies visible and cute
- [ ] Lighting creates golden hour magic
- [ ] 60fps maintained throughout lap
- [ ] Racing feels fun, fast, and challenging
- [ ] Bots can race on track successfully

---

## SPECIAL NOTES

### For Fable 5 Optimization

- **Be specific:** Exact color hex codes, exact dimensions
- **Prioritize:** Road geometry first, visuals second
- **Performance:** Low-poly is non-negotiable
- **Quality:** Landscape artist level execution
- **Testing:** Agent should generate then verify (no glitches)

### Creative Direction

- Caribbean = Tropical paradise aesthetic
- Remote island = Untouched natural beauty
- Exotic planetary = Fantastical but grounded
- Wild & huge = Dramatic scale (big trees, tall cliffs)
- Delicate details = Butterflies, flowers, leaf light

### Success = ONE perfect road ready for Build 011+

Once this road passes validation, we scale to 4 themed worlds using same system.

---

## GO BUILD THE PERFECT ROAD!

Agent should:
1. Fix bugs (wheels, vehicle, cross product)
2. Generate Caribbean island road geometry
3. Place 150-250 assets (rocks, vegetation, water)
4. Create 400-600 flying particles
5. Implement parallax skies & distant mountains
6. Add golden hour lighting & god rays
7. Validate: No glitches, 60fps, drivable
8. Output: Ready for Build 010.apk testing

