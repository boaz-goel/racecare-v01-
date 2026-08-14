# BUILD 010: WORLD ENVIRONMENT SPECIFICATIONS
## Preview of Exactly What Will Be Built

---

## 🎯 DESIGN PHILOSOPHY

**Core Principle:** Track-Integrated Environments
- Terrain is part of gameplay (not just scenery)
- Environment guides racing line naturally
- Assets create visual storytelling
- Animations add life without performance cost
- Low-poly cute aesthetic (60fps guaranteed)

---

## 🌍 WORLD 1: PIRATE COVE RACING
### Theme: Beach Harbor Pirate Adventure

**Terrain Topology:**
```
Start: Sandy beach (flat, 0m elevation)
  ↓
Climbing path: Winding uphill through palm forest (+40m)
  ↓
Pirate Peak: Overlook with ship wrecks (+60m, scenic viewpoint)
  ↓
Descent: Steep drop back to beach (-60m) - THRILLING
  ↓
Coastal loop: Circle back along shoreline (0m, fast)
  ↓
Finish: Beach start/finish line (4.2 km total)
```

**Elevation Profile:**
- Max: +60m (pirate peak)
- Min: 0m (beach)
- Total elevation variation: 120m
- Climbing sections: 2 switchbacks (technical)
- Descent sections: 1 steep drop (thrilling)
- Flat sections: Coastal straight (speed building)

**Assets Placement:**
```
LARGE ASSETS (Create landscape):
- Mountain peak in distance (backdrop, not drivable)
- Shipwreck on beach (visual landmark)
- Pirate ship rigging structure (top of peak)
- Driftwood forest corridor (climbing section)

MEDIUM ASSETS (Guide racing line):
- Palm trees along shoreline (visual corridor)
- Dock structures at start (checkpoint marker)
- Anchor monuments (turn markers)
- Barrels scattered (visual interest, not collision)

SMALL ASSETS (Detail & fun):
- Treasure chests (scattered, glowing)
- Pirate flags waving (animated)
- Seagulls flying (background animation)
- Rope bridges (decorative)
- Cannon balls stacked (visual detail)

TOTAL ASSETS: 40-60 per scene
```

**Racing Track Integration:**
- Start: Beach flat section (400m straight, acceleration zone)
- Climb: Winding through palm forest (600m, technical turns 30m radius)
- Peak: Vista point flat section (200m, scenic brake zone)
- Descent: Steep thrilling drop (400m, max 28° slope, technical curves)
- Coast: Shoreline curve (1600m, smooth fast turn, 100m radius)
- Finish: Back at beach (0m, victory lap feeling)

**Checkpoints:**
1. Start line (beach, 0m)
2. Forest entry (600m, +20m elevation)
3. Peak viewpoint (1200m, +60m elevation) ← Hardest section
4. Descent exit (1600m, +10m elevation)
5. Coastal section (2800m, 0m elevation)
6. Finish (4200m, 0m elevation)

**Animated Elements:**
- Pirate flags: Wave in wind (constant)
- Seagulls: Fly patterns in background (ambient)
- Water: Gentle wave animation at shore (loop)
- Particles: Sea spray on beach (wind effect)

**Visual Style:**
- Colors: Turquoise water, sandy yellows, palm greens, ocean blues
- Lighting: Sunset/sunrise (golden hour)
- Weather: Light breeze (animated flags, particles)
- Mood: Adventure, fun, pirate fantasy

---

## 🏰 WORLD 2: D&D CASTLE REALM
### Theme: Fantasy Medieval Adventure

**Terrain Topology:**
```
Start: Castle courtyard (flat, 0m)
  ↓
Approach: Path to wizard tower (+30m climb through forest)
  ↓
Tower Peak: Wizard tower overlook (+50m, magical vista)
  ↓
Dungeon Descent: Steep drop to underground level (-40m, dark)
  ↓
Enchanted Forest: Winding circuit through magical trees (varied ±20m)
  ↓
Finish: Back at castle (3.8 km total)
```

**Elevation Profile:**
- Max: +50m (wizard tower)
- Min: -40m (dungeon level)
- Total elevation variation: 90m
- Climbing: Tower approach (2 switchbacks, technical)
- Descent: To dungeon (steep, scary feeling)
- Forest circuit: Rolling terrain (varied elevation)

**Assets Placement:**
```
LARGE ASSETS:
- Castle keep (start/finish landmark)
- Wizard tower (climbing destination, tall spire)
- Dungeon entrance cave (descent start)
- Ancient forest trees (thick, gnarled, magical)

MEDIUM ASSETS:
- Stone bridges (arch style, crossing ravines)
- Archer towers (turn markers)
- Rune stones (positioned on track)
- Magical crystal formations (glowing points of interest)

SMALL ASSETS:
- Torches (magical blue flame, animated glow)
- Spell books scattered (curiosity items)
- Dragon statues (fierce but friendly)
- Potion bottles (shiny glass, reflection)
- Goblin mushroom circle (whimsical)

TOTAL ASSETS: 50-70 per scene
```

**Racing Track Integration:**
- Start: Castle courtyard straight (300m, introduction)
- Climb: Forest path to tower (700m, technical switchbacks)
- Peak: Tower vista flat (200m, scenic section)
- Descent: To dungeon (500m, steep thrilling section, 25° max slope)
- Forest loop: Enchanted forest circuit (1500m, smooth rolling curves)
- Finish: Castle entrance (0m, triumphant return)

**Checkpoints:**
1. Castle start (0m, 0m elev)
2. Forest entry (300m, +10m)
3. Tower peak (1000m, +50m) ← Highest point, hard climb
4. Dungeon entrance (1500m, -30m) ← Scary descent
5. Forest peak (2500m, +20m)
6. Finish (3800m, 0m)

**Animated Elements:**
- Torch flames: Magical blue glow (flickering)
- Crystal glow: Pulsing magical light (hypnotic)
- Wind: Trees sway (ambient motion)
- Magic particles: Sparkles around crystals (atmospheric)
- Wizard tower light: Beam scanning across landscape (dramatic)

**Visual Style:**
- Colors: Deep purples, forest greens, stone grays, magical blues
- Lighting: Twilight magical glow
- Weather: Mystical mist on ground
- Mood: Fantasy, magical, slightly spooky-fun

---

## 🏔️ WORLD 3: ALPINE MOUNTAIN CIRCUIT
### Theme: Extreme Alpine Racing

**Terrain Topology:**
```
Start: Alpine village (0m, flat)
  ↓
Climb: Steep switchback ascent (+80m, challenging)
  ↓
Summit: Mountain peak plateau (+80m, flat scenic)
  ↓
Descent: Aggressive steep drop (-70m, extreme)
  ↓
Valley: Flowing curves through alpine valley (varied ±30m)
  ↓
Finish: Return to village (4.5 km total)
```

**Elevation Profile:**
- Max: +80m (mountain peak)
- Min: -70m (valley floor)
- Total elevation variation: 150m (MOST EXTREME)
- Climbing: Steep technical switchbacks (6 turns, 30m radius)
- Descent: Aggressive (-28° max, expert challenge)
- Valley: Fast flowing section (high-speed curves)

**Assets Placement:**
```
LARGE ASSETS:
- Mountain peak (imposing, majestic backdrop)
- Alpine lodge (village start point)
- Cable car station (cliff-side, dramatic)
- Glacial valley formation (U-shaped, scenic)

MEDIUM ASSETS:
- Wooden signposts (turn markers)
- Ski lifts (off-track but visible)
- Alpine cabins scattered (village aesthetic)
- Stone mountain walls (cliff faces)

SMALL ASSETS:
- Alpine flowers (wildflower meadows)
- Mountain goats (standing on rocks, atmospheric)
- Rope fences (along steep sections)
- Campfire with smoke (cozy village)
- Flag poles (wind-blown, animated)

TOTAL ASSETS: 45-60 per scene
```

**Racing Track Integration:**
- Start: Alpine village (flat 400m, warm-up)
- Climb: Steep mountain road (1000m, technical switchbacks 30m radius)
- Peak: Summit plateau (300m, scenic coast-down)
- Descent: Extreme steep drop (900m, -28° slope, technical curves, HARDEST)
- Valley: Fast flowing (1200m, smooth alpine curves 60m radius)
- Finish: Village return (200m, victory lap)

**Checkpoints:**
1. Village start (0m, 0m)
2. First switchback cluster (400m, +20m)
3. Mountain peak (1400m, +80m) ← Highest, massive climb
4. Descent start (1700m, +70m)
5. Valley entry (2600m, -30m) ← After extreme descent
6. Finish (4500m, 0m)

**Animated Elements:**
- Wind: Flags flapping hard (strong wind effect)
- Clouds: Moving across peaks (sky animation)
- Avalanche risk indicator: Particles on steep sections (danger effect)
- Mountain goats: Jumping between rocks (background life)
- Snow sparkle: On peak (altitude effect)

**Visual Style:**
- Colors: Snowy whites, rocky grays, sky blues, evergreen greens
- Lighting: High altitude bright (clear air)
- Weather: Alpine wind, possible light snow
- Mood: Extreme, challenging, beautiful, majestic

---

## 🌴 WORLD 4: TROPICAL ISLAND SPRINT
### Theme: Beach Paradise Racing

**Terrain Topology:**
```
Start: Beach resort (flat, 0m)
  ↓
Jungle: Winding through lush jungle (rolling, ±20m)
  ↓
Waterfall: Climbing to waterfall vista (+40m)
  ↓
Drop: Waterfall descent (-40m)
  ↓
Coral Coast: Coastal curves (0m, flat fast section)
  ↓
Finish: Back to beach (3.2 km total)
```

**Elevation Profile:**
- Max: +40m (waterfall area)
- Min: -40m (jungle valley)
- Total elevation variation: 80m
- Climbing: Waterfall ascent (smooth, not too steep)
- Descent: Waterfall drop (thrilling but navigable)
- Flat: Beach straight (speed zone)
- Jungle: Rolling curves (fun, accessible)

**Assets Placement:**
```
LARGE ASSETS:
- Waterfall cascade (major visual, climbing destination)
- Beach resort hotel (start/finish landmark)
- Jungle canopy (dense forest corridor)
- Coral reef structure (coastal landmark)

MEDIUM ASSETS:
- Palm trees (abundant, create corridors)
- Beach huts (scattered village)
- Tiki torches (ambient lighting markers)
- Vines & hanging vegetation (jungle atmosphere)

SMALL ASSETS:
- Tropical flowers (colorful, scattered)
- Coconuts (ground scatter)
- Surfboards (beach decoration)
- Beach umbrellas (colorful dots)
- Parrots (flying background animation)
- Tiki masks (decorative)

TOTAL ASSETS: 55-75 per scene (dense, lush)
```

**Racing Track Integration:**
- Start: Beach straight (500m, acceleration zone)
- Jungle: Winding path (800m, smooth curves 40-50m radius)
- Waterfall: Climb to vista (400m, scenic challenging section)
- Drop: Waterfall descent (300m, thrilling drop -40m)
- Coral: Coastal circuit (800m, fast smooth turns 80m radius)
- Finish: Beach return (400m, victory lap)

**Checkpoints:**
1. Beach start (0m, 0m)
2. Jungle entry (300m, +10m)
3. Waterfall peak (1100m, +40m) ← Scenic high point
4. Waterfall base (1400m, 0m) ← After thrilling descent
5. Coral section (2000m, 0m)
6. Finish (3200m, 0m)

**Animated Elements:**
- Waterfall: Cascading water (constant flow)
- Parrots: Flying patterns (background life)
- Leaves: Swaying in breeze (ambient motion)
- Water sparkle: Sun glint on ocean (shimmer effect)
- Clouds: Drifting across sky (lazy motion)

**Visual Style:**
- Colors: Turquoise water, lush greens, sand yellows, sky blues
- Lighting: Bright tropical daylight
- Weather: Warm breeze, tropical humidity feel
- Mood: Relaxing, fun, vacation, accessible

---

## 🎮 RACING INTEGRATION RULES

**All worlds follow these principles:**

### Track Design for Fun & Fast:
1. **Straight sections** (300-600m): Acceleration zones
   - Player builds speed
   - High RPM throttle state
   - Reward for smooth driving

2. **Medium curves** (50-80m radius): Flowing section
   - Smooth drifting possible
   - Maintains speed naturally
   - Feel of flow state

3. **Technical turns** (30-40m radius): Skill sections
   - Requires precision
   - Braking necessary
   - Rewarding if done well

4. **Elevation changes**: Gameplay elements
   - Climbing = skill test (need traction)
   - Descending = risk/reward (fast but traction matters)
   - Varying terrain = strategic gameplay

### Checkpoint Strategy:
- Every 800-1000m of driving
- At interesting locations (peaks, valleys, visual markers)
- Always on drivable surface
- Guides player naturally through world

### Asset Placement Strategy:
- Assets guide racing line (subconsciously)
- Natural corridors form optimal path
- Scenery doesn't block visibility
- Visual storytelling supports gameplay

### Performance Budget:
- 60fps maintained on mobile (low-poly)
- Max 5000 polygon assets per view
- Animated elements: 50-100 total (efficient)
- Particles: Minimal, high-impact (wind, spray, sparkles)

---

## 📊 COMPARISON TABLE

| Aspect | Pirate Cove | D&D Castle | Alpine Peak | Tropical Sprint |
|--------|------------|-----------|------------|-----------------|
| **Total Length** | 4.2 km | 3.8 km | 4.5 km | 3.2 km |
| **Max Elevation** | +60m | +50m | +80m | +40m |
| **Total Variation** | 120m | 90m | 150m | 80m |
| **Difficulty** | Medium | Medium-Hard | Hard | Easy-Medium |
| **Speed Focus** | High (coastal fast) | Medium | Low (technical) | High (flowing) |
| **Scenic Value** | High (adventure) | High (fantasy) | Very High (extreme) | High (relaxing) |
| **Gameplay Feel** | Fun pirate adventure | Magical quest | Extreme racing | Vacation vibes |
| **Best For** | Speed lovers | Story fans | Skill players | Casual/fun |

---

## 🎨 VISUAL CONSISTENCY

**All worlds share:**
- Low-poly cute aesthetic (rounded, simple shapes)
- Vibrant but natural color palettes
- Clear visual hierarchy (gameplay important elements clear)
- Animated life (flags, flowers, wind, animals)
- Cartoon but not silly (professional polish)

**Each world unique:**
- Distinct color scheme (Pirate=blues/golds, D&D=purples/grays, Alpine=whites/greens, Tropical=turquoise/greens)
- Themed assets (pirates vs wizards vs mountains vs beaches)
- Unique music/ambience (ocean vs magical vs wind vs tropical)
- Different seasonal variants possible (winter alpine, storm pirate, etc.)

---

## ✅ SUCCESS CRITERIA

**Build 010 Complete when:**
- ✓ 4 worlds generated (terrain + assets + animations)
- ✓ All 4 tracks drivable (0 floating issues)
- ✓ 60fps maintained on all worlds
- ✓ Checkpoints work correctly
- ✓ Bots race successfully
- ✓ Visual theme consistent & appealing
- ✓ Racing feel = "fun and fast"
- ✓ Build 010.apk built and tested on phone

---

## 🚀 NEXT PHASE (Build 011+)

After Build 010 success:
- Seasonal variants (winter, spring, summer, fall for each world)
- Weather systems (rain, snow, storms)
- Dynamic time of day (sunrise to sunset racing)
- Additional themed worlds (Space, Candy Land, Steampunk, etc.)
- Multiplayer racing on same worlds

---

## 📝 FINAL NOTES

This specification prioritizes:
1. **Gameplay first** - Terrain shapes fun racing experience
2. **Visual appeal** - Cute, colorful, animated worlds
3. **Performance** - 60fps guaranteed (low-poly)
4. **Storytelling** - Each world has unique narrative
5. **Replayability** - Different worlds, different challenges

**The racing experience should feel:**
- Fast and smooth (good track design)
- Challenging but fair (elevation/curves balanced)
- Beautiful and immersive (rich environments)
- Rewarding (progression, mastery, scenery reveals)

---

## ❓ READY TO BUILD?

This specification describes EXACTLY what will be created.

Do you approve this vision? Any changes before agents build?

