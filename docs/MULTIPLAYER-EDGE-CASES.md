# Multiplayer Edge Cases — Companion Spec

> **Canonical source:** the matching PDF next to this file (exported 2026-07-10 from
> Boaz's game-definition session). This markdown is a faithful text extraction for
> in-repo reading by agents and humans; if they ever disagree, the PDF wins.


## Multiplayer Edge Cases & Scenarios Document

Project: Multiverse Skill-Racing Platform
Status: Comprehensive Edge Case Reference — v1.0
Purpose: Catalog every edge case, collision scenario,
and multiplayer oddity. For each: describe the
scenario, state the design decision, and specify how
to test it.
Assumption: Perfect server conditions (no lag, no
desync, all systems working as designed). This
document focuses on logical/design edge cases, not
network failures.

## PART 1 — POINTS SYSTEM EDGE Cases

1.1 Rounding & Fractional Points

Scenario: A player accumulates points that should
result in 99.5, but the system rounds or truncates.
Design Decision: All rewards are integer values. No
fractional points. Rounding never happens because
inputs are discrete (10 pts per coin, 5 pts per
checkpoint, etc.).
Test: Verify all reward values in code are integers. No
bonuses create decimals.

1.2 Coin Grab Then Loss

Scenario: Player grabs a coin (+5 pts), then
immediately collides and the coin is "lost."
Design Decision: Points are banked the moment the
coin is grabbed. Collision does not retroactively
remove points. Once 5 pts is added to score, it stays.
Test: Grab coin, collide immediately after. Verify score
still includes the +5.

1.3 Negative Points

Scenario: Can a player's score go negative?
Design Decision: No negative points. Score has a
floor of 0. If any scenario would reduce points, it's
prevented; points never drop below 0.
Test: Trigger every scenario that might reduce points
(collision, failure, etc.). Verify score ≥ 0 always.

1.4 Bonus Stacking in Same Frame

Scenario: A player hits a checkpoint AND grabs a coin
in the exact same frame.
Design Decision: Both rewards apply independently. If
you cross a checkpoint (10 pts) and grab a coin (5
pts) simultaneously, you get 15 pts total.
Test: Design a level with a checkpoint and coin at the
same location. Grab both in one pass. Verify score
increases by 15.

1.5 Race Completion + Grace Period Boundary

Scenario: A player crosses the finish line at the exact
moment grace period ends.
Design Decision: Finish line crossing is processed
immediately; grace period starts after. If you cross at
12.00s and grace ends at 12.00s, the race has ended
for all other players; you still finish, but no grace
period for stragglers.
Test: Have one player cross finish line at exact grace
period end time. Verify race ends, no additional
scoring window.

1.6 Secondary Objective Cap

Scenario: Is there a maximum number of coins a
player can collect per race?
Design Decision: No hard cap. Players can collect as
many coins as exist on the map. If the map has 50
coins, players can grab all 50 (assuming no
collision/time limits prevent it).
Test: Play a race and collect every coin on the map.
Verify no hard cap is hit.

1.7 Penalty Points (If Damage Exists)

Scenario: Does crashing or taking damage reduce
points?
Design Decision: No penalty points. Collisions do not
subtract points. Collision might slow you down
(knockback) or prevent future scoring (brief stun), but
it never retroactively removes scored points.
Test: Crash into a wall multiple times. Verify score
never decreases, only stays same or increases.

1.8 Simultaneous Coin Grab (Two Players)

Scenario: Two players grab the exact same coin at the
same millisecond.
Design Decision: Server timestamp decides. First
player to send the grab message (by server clock)
gets the coin. The other gets nothing.
Test: Two players drive to the same coin with identical
speed. One should grab it, the other should see it
disappear.

## PART 2 — TIEBREAKER SCENARIOS

2.1 Four-Way Exact Tie on Tournament Points

Scenario: All four players score exactly 750 points
across four races.
Design Decision: Tie-breaker 1: Most individual races
won. If tied there, Tie-breaker 2: Fastest single lap
time in any racing mode. If tied there, Tie-breaker 3:
Declared co-champions (multiple players can be
"1st").
Test: Manually construct a tournament where four
players end with 750 points, all won 1 race each, all
have 42.3s lap time. Verify leaderboard declares all as
co-1st.

2.2 Late Joiner Ranking

Scenario: A player joins at race 3 of 4 (plays only 2
races out of 4). Can they be ranked against players
who played all 4?
Design Decision: Yes, they are ranked. Their score is
the raw sum of races they played (not
extrapolated/averaged). If they score 500 across 2
races and someone else scored 600 across 4, the
600-point player ranks higher.
Test: Have a player join race 3, play races 3 and 4.
Verify leaderboard ranks them by raw points, not
average.

2.3 Infinite Tie

Scenario: Two players have identical stats across
every metric (points, races won, fastest lap,
everything).
Design Decision: Use account creation date as final
tie-breaker. Older account ranks 1st.
Test: Two players achieve identical stats in a test
race. Verify leaderboard uses creation date to order
them.
2.4 Tied Within a Single Race

Scenario: Two players end a race with exactly 150
points.
Design Decision: Within a single race, tie-breaker is:
(1) Who achieved primary objective first (by
timestamp). If both achieved primary, then (2) Coins
collected. If tied there, (3) Checkpoints. If still tied, (4)
Co-rank within that race.
Test: Two players in racing mode both finish with 150
points. Verify race-specific tie-breaker is applied.

2.5 Never Played a Mode

Scenario: A player plays only Collector and Flag
modes (skips Racing and Checkpoint). Tie-breaker
says "fastest lap." They have no lap. Outcome?
Design Decision: If a player never played a mode, that
tie-breaker is skipped. Move to the next one. If all are
skipped, declare co-champions.
Test: Player never enters Racing mode. Force a tie on
tournament points with another player. Verify "fastest
lap" tie-breaker is skipped, move to next.

## PART 3 — COLLISION SYSTEM EDGE Cases

3.1 Head-On Collision at Full Speed
Scenario: Two players drive directly at each other,
both at max speed.
Design Decision: Both experience knockback equal
and opposite. Both lose momentum. Neither loses
points. Visual impact plays (smoke/sound).
Test: Two players accelerate toward each other. Verify
both bounce backward with equal force.

3.2 Stationary Player Hit by Moving Player

Scenario: A player has frozen in place (lagging), then
recovers. A moving player hits the frozen player.
Design Decision: Frozen player is treated as a solid
obstacle. Moving player bounces backward. No points
lost.
Test: Freeze a player in place (simulate via debug),
have another player collide with them. Verify collision
physics apply.

3.3 Collision During Rescue

Scenario: A player is in the rescue state (being re-
placed on track) when another player collides with
them.
Design Decision: Rescue is a "safe" state. During the 2
seconds of rescue, collisions do not occur. Player is
invulnerable until re-placed.
Test: Trigger rescue and immediately have another
player drive through the rescue zone. Verify no
collision.
3.4 Collision During Grace Period

Scenario: A player collides with another during the
grace period, knocking them away from a coin they
were reaching for.
Design Decision: Collision happens. Player is knocked
away. If they don't reach the coin in time, they don't
score it. Collision has real consequences during
grace.
Test: Set up a coin just within reach during grace.
Have another player collide with the first player before
they grab it. Verify coin is not grabbed.

3.5 Soft vs. Hard Collision

Scenario: Is there a speed threshold for collision? A
gentle tap (5 km/h) vs. a crash (150 km/h)?
Design Decision: All collisions are equal. Collision is
binary: it happens or it doesn't. There is no "soft
collision" vs. "hard collision" distinction. Speed affects
knockback magnitude, but all collisions are
registered.
Test: Collide at low speed (gentle bump) and high
speed (crash). Both should trigger collision physics.

3.6 Collision at Checkpoint

Scenario: A player crosses a checkpoint but
simultaneously collides with another player.
Design Decision: Checkpoint is registered first (on the
frame the checkpoint zone is entered), then collision
is processed. Checkpoint points are banked before
knockback occurs.
Test: Have two players drive toward the same
checkpoint. One collides with the other at checkpoint
entry. Verify checkpoint points are awarded before
knockback.

3.7 Chain Collision (A → B → C → Wall)

Scenario: Player A hits Player B, causing B to bounce
into Player C, causing C to hit a wall.
Design Decision: Each collision is resolved
independently in sequence. A→B happens, then B→C
happens (using B's post-collision velocity), then
C→Wall happens. All three are valid collisions.
Test: Set up a line of players. Have the first collide
with the second. Verify chain reaction occurs
correctly.

3.8 Flag Carrier Collision

Scenario: A player holding the flag gets hit by another
player.
Design Decision: Flag drops instantly when the carrier
is hit. The flag appears on the ground at the collision
point. Any player can pick it up.
Test: Flag holder gets collided with. Verify flag drops
and becomes available to all players.
3.9 Collision With Environment & Player
Simultaneously

Scenario: A player collides with both a wall and
another player in the same frame.
Design Decision: Both collisions are processed. The
player bounces off the wall AND experiences player-
to-player knockback. Additive forces.
Test: Position a player between a wall and another
player. Have the second player drive toward the first.
Verify both collisions affect the first player.

## PART 4 — SPAWN & POSITIONING Edge Cases

4.1 Four Players Spawn at Same Spot

Scenario: All four players enter the race at the same
time and spawn at the same location.
Design Decision: Spawn radius. Each player spawns
in a ring around the start point, evenly spaced (90
degrees apart for four players). No overlaps.
Test: Four players start simultaneously. Verify they
spawn in a circle, not on top of each other.

4.2 Spawn Facing Wrong Direction
Scenario: A player spawns facing backward (180
degrees off).
Design Decision: Spawn direction is always forward
(0 degrees). If a player glitches and faces backward,
the rescue system corrects it.
Test: Force a player to spawn backward. Verify they
are instantly rotated to face forward.

4.3 Spawn Inside a Coin

Scenario: A player spawns at a location where a coin
exists.
Design Decision: Coin spawn points avoid spawn
point radius. But if overlap happens (due to level
design), player grabs the coin instantly on frame 0.
Test: Place a coin at the spawn point. Verify player
grabs it immediately.

4.4 Spawn Inside a Wall

Scenario: A player spawns inside geometry due to a
level design error.
Design Decision: Spawn points are placed by the
designer and validated in level editor. This should
never happen. If it does, the rescue system is
triggered immediately and re-places the player at the
nearest safe spot.
Test: Attempt to spawn a player inside a collider.
Verify rescue system engages automatically.
4.5 Respawn After Disconnect

Scenario: A player disconnects and reconnects.
Where do they rejoin?
Design Decision: They rejoin at the starting line
(spawn point). Not where they disconnected. Fresh
start on reconnect.
Test: Disconnect a player mid-race. Reconnect them.
Verify they appear at the starting line.

4.6 Multiple Rescue Respawns in Quick
Succession

Scenario: A player gets knocked off-track twice in 10
seconds.
Design Decision: Each rescue re-places the player at
the same spawn point. No variation. If they're bad at
staying on track, they keep respawning at the start.
Test: Trigger rescue twice on the same player in quick
succession. Verify both times they spawn at the
starting point.

4.7 Respawn During Grace Period

Scenario: A player is rescued (respawned) during the
12-second grace period.
Design Decision: They have the full remaining grace
period to score. If grace ends in 5 seconds and they're
respawned in second 8, they have 4 seconds to
collect points.
Test: Trigger rescue at second 9 of grace (3 seconds
left). Verify player can still grab coins for those 3
seconds.

4.8 Spawn Collision With Existing Object

Scenario: A player spawns at a location, but a coin or
flag has recently spawned there too.
Design Decision: Spawn point for players is never
occupied by coins or flags. If a coin/flag spawns near
a spawn point, it spawns at an alternate location.
Player always has a clear space.
Test: Verify in level design that coin/flag spawn
locations are never at player spawn points.

## PART 5 — FLAG MECHANICS EDGE Cases

5.1 Two Players Reach Flag Simultaneously

Scenario: Two players arrive at the flag spawn at the
exact same millisecond.
Design Decision: Server timestamp decides. First
grab message received by server wins. The other
player gets nothing.
Test: Two players race to a flag with identical speed.
One should grab it, the other should see it disappear
immediately.
5.2 Flag Respawn Collision

Scenario: Flag respawns at a location where a player
is standing.
Design Decision: Player automatically grabs the flag
on respawn. No delay.
Test: Position a player at the respawn location. Have
a flag drop there. Verify player immediately holds the
flag.

5.3 Flag Carrier Collision

Scenario: A player holding the flag is hit by another
player.
Design Decision: Flag drops instantly. Flag appears
on the ground at the collision point.
Test: Collide with the flag carrier. Verify flag is
dropped and becomes available.

5.4 Flag Timeout (Held Too Long)

Scenario: A player grabs the flag but never makes it to
base. Does the flag stay with them forever?
Design Decision: No timeout. Flag stays with the
carrier until they bank it or get hit. There is no "flag
expires after 30 seconds" rule.
Test: Grab the flag and don't move. Verify it stays with
you indefinitely.

5.5 Flag During Rescue
Scenario: A player is holding the flag when they
trigger rescue (left the track).
Design Decision: Flag drops at the location where the
player was rescued from. Player is re-placed at spawn
without the flag. Any player can grab the dropped flag.
Test: Flag holder leaves the track. Verify flag is
dropped at old location and player respawns without
it.

5.6 Flag Carrier Advantages & Disadvantages

Scenario: Flag carrier moves 20% slower. Is this
balanced?
Design Decision: Yes. Carrying the flag is a
risk/reward. Slower movement makes it harder to
escape interceptors, but the 50-point reward is
significant. Players choose to pursue the flag knowing
the penalty.
Test: Measure flag carrier speed vs. normal speed.
Confirm it's 20% slower.

5.7 Rapid Capture (Grab, Drop, Regrab)

Scenario: A player grabs the flag, immediately gets hit
and drops it, immediately picks it back up.
Design Decision: Each grab and drop is a separate
action. Regrabbing the same flag (dropped) counts as
a new carry. If the player banked it, they get 50 points
and a new flag spawns. If they drop it again before
banking, the game continues until they bank it or lose
it.
Test: Grab flag, collide, regrab. Verify the sequence is
correct and points are awarded when banked.

5.8 Flag Carrier Dies (Crash Badly)

Scenario: Flag carrier crashes hard and must
respawn. Flag dropped?
Design Decision: Hard crash = instant rescue. Flag is
dropped at the crash location. Player respawns at
start without flag.
Test: Flag carrier crashes into a wall hard. Verify flag
is dropped and player respawns.

5.9 Flag at Finish Line

Scenario: The flag respawns exactly at the finish line.
Design Decision: Flag can spawn anywhere on the
map, including near the finish line. If it spawns there, a
player can grab it and immediately start carrying it
toward base. No special rule.
Test: Manually spawn flag at finish line location.
Verify it's grabable and game continues normally.

5.10 Two Flags Active

Scenario: Can two flags exist at the same time?
Design Decision: No. One flag at a time. When a flag
is banked (brought to base), it respawns at a new
location. Never two flags simultaneously.
Test: Verify flag state machine: one flag exists,
spawned. Grab it, carry it. Bank it: it despawns and
respawns elsewhere.

## PART 6 — CHECKPOINT EDGE CASES

6.1 Checkpoint Crossing at High Speed

Scenario: A player drives through a checkpoint so fast
the collision detection might miss it.
Design Decision: Checkpoint collision detection uses
continuous collision (not discrete). Even at high
speed, the checkpoint zone is checked every frame.
No miss.
Test: Drive through a checkpoint at maximum speed.
Verify it's always registered.

6.2 Backwards Checkpoint Crossing

Scenario: A player drives through a checkpoint while
facing backward.
Design Decision: Checkpoint is order-agnostic. Facing
direction doesn't matter. As long as the player enters
the zone, it counts (if in the correct sequence).
Test: Drive through a checkpoint in reverse. Verify it
counts.

6.3 Checkpoint Out of Order
Scenario: A player hits checkpoint 3, then 2, then 1.
Design Decision: None count. The sequence must be
1, 2, 3, 4, 5 in order. Hitting them out of order resets
progress. Player must start over with checkpoint 1.
Test: Hit checkpoint 3 first. Verify it doesn't count.
Then hit 1. Verify it counts and progresses.

6.4 Checkpoint Repeat Hit

Scenario: A player hits checkpoint 1, 2, 3, then drives
back and hits checkpoint 2 again.
Design Decision: The second hit of checkpoint 2
doesn't count. Checkpoints can only be progressed
forward. Once passed, they're locked. Hitting an
earlier checkpoint again does nothing.
Test: Hit 1, 2, 3. Drive back and hit 2. Verify the
second 2 doesn't register.

6.5 Checkpoint During Collision

Scenario: A player crosses a checkpoint while
colliding with another player.
Design Decision: Checkpoint is registered first (on
frame of entry), then collision is processed.
Checkpoint points are banked.
Test: Two players collide at a checkpoint. Verify
checkpoint points are awarded before knockback.

6.6 Checkpoint During Rescue
Scenario: A player is rescued (re-placed) and lands
inside a checkpoint zone.
Design Decision: If the player lands in a checkpoint
zone and it's the next checkpoint in sequence, they
get the points immediately.
Test: Respawn a player inside an uncompleted
checkpoint zone. Verify it counts if it's the next in
sequence.

6.7 Checkpoint Order Reset on Off-Track

Scenario: A player completes checkpoints 1, 2, 3.
Then leaves the track. On rescue, do they retain
progress at checkpoint 3, or reset to 1?
Design Decision: Progress is retained. If they were at
checkpoint 3 before leaving the track, they're still at
checkpoint 3 after rescue. They continue toward
checkpoint 4 next.
Test: Hit checkpoints 1, 2, 3. Leave track, get rescued.
Attempt checkpoint 4. Verify it counts.

6.8 Mandatory vs. Optional Checkpoints

Scenario: Are all checkpoints mandatory, or can a
player skip them and just collect coins?
Design Decision: In Checkpoint Race mode, all
checkpoints are mandatory (in order). In other modes
(Racing, Collector), checkpoints are optional. Players
can ignore them and pursue coins/other objectives
instead.
Test: Racing mode: ignore checkpoints, pursue coins
only. Verify game continues. Checkpoint Race mode:
ignore a checkpoint, attempt next one. Verify it
doesn't count.

6.9 Checkpoint Density Edge Case

Scenario: Two checkpoints are placed very close
together. A player at high speed could pass through
both in one frame.
Design Decision: Each checkpoint is a separate
collision zone. Both are registered if the player passes
through both in the same frame. Player gets points for
both.
Test: Place two checkpoints back-to-back. Drive
through at high speed. Verify both are counted.

6.10 Wrong Checkpoint Proximity Grab

Scenario: A player is aiming for checkpoint 3 but
accidentally passes very close to checkpoint 2 again.
Design Decision: Checkpoints are collision zones with
specific radius. If the player doesn't enter the zone, it
doesn't count, even if they're close.
Test: Drive near checkpoint 2 (but not fully through)
while heading to checkpoint 4. Verify no false
positive.

## PART 7 — COIN COLLECTION EDGE Cases

7.1 Coin and Collision Timing

Scenario: A player grabs a coin but simultaneously
collides with another player. Coin banked before
collision, or after?
Design Decision: Coin grab is processed first (same-
frame priority). Collision happens after. Coin points
are banked before knockback.
Test: Time a coin grab and collision for the same
frame. Verify coin points are added before the
collision knockback.

7.2 Coin Despawn Timeout

Scenario: If a coin isn't grabbed within a certain time,
does it disappear?
Design Decision: No timeout. Coins persist on the
map until grabbed. They never auto-despawn.
Test: Place a coin and wait 5 minutes without
grabbing it. Verify it's still there.

7.3 Coin Respawn Location

Scenario: After a coin is grabbed, where does it
respawn?
Design Decision: Coins are placed at level design
time. After being grabbed, they respawn at the same
location. Always the same spot.
Test: Grab a coin. Verify it respawns at the exact
same location immediately.

7.4 Coin Grab Rate Limiting

Scenario: If a player grabs 10 coins in 1 second, does
the system rate-limit?
Design Decision: No rate limiting. If a coin is there and
the player overlaps it, it's grabbed. Multiple coins can
be grabbed in rapid succession.
Test: Place 10 coins in close proximity. Drive through
and grab all. Verify all register, no rate limit.

7.5 Coin During Rescue

Scenario: A player is mid-grab of a coin when they
trigger rescue (left the track).
Design Decision: If the grab happens before rescue
triggers, coin points are banked. If rescue triggers first
(before grab completes), the coin is not grabbed.
Test: Position a coin right at the track boundary.
Leave track and attempt to grab simultaneously.
Verify timing is clear.

7.6 Coin During Grace Period Boundary

Scenario: A player grabs a coin at 11.9 seconds of
grace. Server processes it at 12.1 seconds (after
grace ends).
Design Decision: Grace period is a hard cutoff. Any
action that completes after grace ends is not credited.
The coin grab at 12.1 seconds does not count.
Test: Grab a coin at 11.95 seconds (within grace).
Then at 12.05 seconds (after grace). Verify only the
first counts.

7.7 Coin Pickup Range

Scenario: How close must a player be to grab a coin?
Exact center, or within 1 car-width?
Design Decision: Coins use a collision radius of ~1
car-width. If any part of the player's collision box
overlaps the coin's collision box, it's grabbed.
Test: Measure coin radius. Drive near a coin at various
distances. Verify grab happens when overlap is
detected.

7.8 Invisible Coins

Scenario: A coin spawns in a location hard to see
(shadow, under terrain).
Design Decision: Level design validation. Coin spawn
points should be visible. If a coin is placed in a hidden
spot, it's a level design flaw, not a system flaw.
Test: Design phase: ensure all coin locations are
visible and reachable.

7.9 Coin Stack Overflow

Scenario: Can a player accumulate so many coins
that the counter breaks (999,999)?
Design Decision: Coin counter is a 32-bit integer.
Overflow is theoretically possible but practically
impossible in a 5-minute race. If it becomes an issue,
the counter is expanded to 64-bit.
Test: Attempt to grab more than 2 billion coins. Verify
no overflow (or overflow is handled gracefully).

7.10 Contested Coin (Same Millisecond)

Scenario: Two players grab the same coin at the exact
same millisecond.
Design Decision: Server timestamp decides. First
message received gets the coin. The other player gets
nothing but sees the coin disappear.
Test: Two players drive to the same coin with identical
speed. One should grab it. The other should see it
vanish.

## PART 8 — GRACE PERIOD EDGE Cases

8.1 Grace Period Trigger Timing

Scenario: First player crosses finish line at 42.3
seconds. Timer starts. But what if another player
crosses at 42.301 seconds (during the frame grace
triggers)?
Design Decision: Grace period starts the moment the
first player crosses. Anyone crossing after that point
is evaluated during grace. If they cross at 42.301
seconds, they're within grace (ends at 54.3 seconds).
Test: Have two players cross finish line within 1
millisecond of each other. Verify both are within grace
and can score.

8.2 Grace Period Stacking

Scenario: If two players cross within milliseconds,
does grace period trigger twice or once?
Design Decision: Grace period triggers once, when the
first player crosses. Subsequent crossings during
grace don't reset the timer.
Test: First player crosses at 42s (grace ends at 54s).
Second player crosses at 42.5s. Verify grace still ends
at 54s, not 54.5s.

8.3 Action During Grace Boundary

Scenario: A player grabs a coin at 11.999 seconds.
Server confirms at 12.001 seconds (after grace ends).
Design Decision: Server timestamp is the source of
truth. Grab confirmed at 12.001 seconds is after
grace. Coin is not awarded.
Test: Trigger a grab at grace boundary. Verify server-
side timestamp is the deciding factor.

8.4 Grace Period on Checkpoint Mode
Scenario: In Checkpoint Race, when does grace
period start? When the first player hits the last
checkpoint or when they cross the finish line?
Design Decision: Checkpoint mode has no finish line.
Grace triggers when the first player completes all
checkpoints (hits the final checkpoint). 12 seconds
from then.
Test: Checkpoint mode: first player hits last
checkpoint at 3:45. Grace ends at 3:57. Verify only
that time window applies.

8.5 No Player Crosses (Time Limit Only)

Scenario: What if the race time limit is reached and no
one has crossed/completed the objective?
Design Decision: Grace period still applies. When time
limit is reached (no player crossed), a 12-second
grace period starts. Players can attempt to score in
those final 12 seconds.
Test: In a 5-minute race, at 5:00 no player has
completed objective. Grace starts at 5:00, ends at
5:12.

8.6 Disconnection During Grace

Scenario: A player disconnects during grace period.
Do their pending points get finalized?
Design Decision: If a player disconnects at second 8
of grace (4 seconds left), their last-known score is
finalized at that moment. Anything they hadn't
confirmed is lost.
Test: Disconnect a player mid-grace. Verify their score
is locked at the disconnect moment.

8.7 Grace Period UI Feedback

Scenario: Players need to see the 12-second grace
timer. Where on screen?
Design Decision: Bottom center of screen. Large,
visible counter: "12", "11", "10"... "3", "2", "1", "0". Race
ends.
Test: Verify timer is visible and counts down correctly
for all four players.

8.8 Early Finish (All Players Done Before
Grace)

Scenario: All four players finish the race before grace
period ends (say, at 8 seconds).
Design Decision: Race ends immediately. No reason
to wait. Grace period is cancelled/not needed.
Test: Set a very easy race. All four players finish in 2
minutes. Verify race ends at that moment, not waiting
for grace.

8.9 Grace Period During Rescue

Scenario: A player is rescued during grace period. Do
they still have time to score?
Design Decision: Yes. The 2-second rescue animation
happens, then the player has the remaining grace time
to score.
Test: Rescue a player at grace second 10 (2 seconds
left). Verify they can score for those remaining 2
seconds.

8.10 Grace Period Announcement

Scenario: Is it clear to players that grace period has
started?
Design Decision: Visual and audio feedback. When
the first player crosses, the UI flashes, a sound effect
plays, and the timer appears on screen.
Test: First player crosses. Verify visual and audio
feedback is clear to all players.

## PART 9 — LEADERBOARD & Ranking Edge Cases

9.1 Leaderboard During Race

Scenario: Does the leaderboard update in real-time as
players score, or only at the end?
Design Decision: Real-time updates. Every time a
player grabs a coin or crosses a checkpoint, the
leaderboard is refreshed.
Test: Play a race. Grab a coin. Check leaderboard
immediately. Verify your score updated.
9.2 Leaderboard for Incomplete Tournament

Scenario: Tournament is 4 races. After race 2, how are
players ranked?
Design Decision: By their 2-race total. Once all races
are complete, final leaderboard is the 4-race total.
Projections/averaging are not used.
Test: After race 2, check leaderboard. Verify it shows
race 1 + race 2 total, not projected total.

9.3 Leaderboard for Late Joiners

Scenario: A player joins at race 3. Leaderboard shows
their score as just races 3-4, or extrapolated?
Design Decision: Raw score. Only the races they
played. No extrapolation.
Test: Late joiner plays 2 races and scores 400.
Leaderboard shows 400, not 800 (as if they played all
4).

9.4 Leaderboard Ties Display

Scenario: Three players tie for 1st place. Leaderboard
shows all three as "1st" or "1st, 1st, 1st" or does it skip
to "4th" for the next?
Design Decision: All three show as "1" (tied for 1st).
The next player shows as "4" (three players ahead).
Test: Construct a three-way tie. Verify leaderboard
displays 1st, 1st, 1st, 4th.
9.5 Leaderboard Refresh Rate

Scenario: How often does the leaderboard update on-
screen? Every frame? Every second?
Design Decision: Every 0.1 seconds (10 times per
second). Frequent enough to feel responsive, not so
frequent it flickers.
Test: Grab coins rapidly. Verify leaderboard updates
smoothly without excessive flickering.

9.6 Historical Leaderboards

Scenario: Can players view past tournament rankings,
or only the current one?
Design Decision: Current tournament only. Once a
tournament ends, the leaderboard is archived
(viewable in "past results") but is not the active
leaderboard.
Test: Tournament ends. Verify new tournament starts
with a fresh leaderboard.

9.7 Leaderboard Sorting & Filtering

Scenario: Can players sort the leaderboard by "fastest
lap," "most coins," "most flags"?
Design Decision: Primary sort is by overall points. No
alternate sorts. Players can see raw data (coins, laps,
flags) on individual player profiles, but leaderboard is
always ranked by total points.
Test: Click on a player profile. Verify you can see their
breakdown (10 coins, 42.3s lap, etc.). But leaderboard
is sorted only by total points.

9.8 Leaderboard Scroll & Pagination

Scenario: Leaderboard shows 100 players. Can
players scroll to see more, or is it capped at 100?
Design Decision: Leaderboard shows top 100. Scroll
available to see all 100. Below 100th rank,
leaderboard ends.
Test: Play a large multiplayer session. Verify
leaderboard shows top 100, scrollable.

9.9 Leaderboard Privacy

Scenario: Can players hide their scores, or are all
scores public?
Design Decision: All scores are public on the
leaderboard. No privacy option.
Test: Any player can view any other player's score on
leaderboard.

9.10 Duplicate Names on Leaderboard

Scenario: Two players have identical usernames (one
with a space at the end?).
Design Decision: Usernames are unique. System
prevents duplicate usernames at account creation.
Test: Attempt to create two accounts with the same
name. Verify the second is rejected.

## PART 10 — DISCONNECTION & Rejoin Edge Cases

10.1 Disconnect at 30 Seconds, Reconnect at
4 Minutes

Scenario: A 5-minute race, player drops at 30s, comes
back at 4:00.
Design Decision: Player can rejoin. They enter the
race at the time of reconnection. Their prior score
(from the first 30s) is preserved. They have 1 minute
left to score.
Test: Disconnect at 30s, reconnect at 4:00. Verify
score from first 30s is kept and race continues.

10.2 Reconnect After Grace Period Ends

Scenario: Player disconnects at 3:30. Race grace
period ends at 4:12. Player reconnects at 4:15 (after
grace ended).
Design Decision: Too late. Race is over. Player sees
final leaderboard. They cannot rejoin that race.
Test: Disconnect late, reconnect after race ends.
Verify they cannot re-enter and see final results
instead.

10.3 Host Disconnects

Scenario: The host (player who started the game)
disconnects. Do the other three continue or does
everyone get kicked?
Design Decision: Host disconnect disconnects all
players. Everyone is returned to the main menu. Race
is void (scores not saved).
Test: Host leaves mid-race. Verify other three are
kicked to main menu.

10.4 New Host on Host Disconnect

Scenario: If host disconnects, does a new player
become host?
Design Decision: No host migration. Host disconnect
= everyone kicked.
Test: Host leaves. Verify no new host is assigned; all
players are ejected.

10.5 Reconnect Into Wrong Tournament

Scenario: Player A is in Tournament X. Disconnects.
Reconnects after Tournament X ended and
Tournament Y started. Do they join Tournament Y or
is there an option to rejoin X?
Design Decision: Once Tournament X ends,
Tournament Y begins immediately. Reconnecting
players are placed into Tournament Y (the current
tournament).
Test: Wait for a tournament to end mid-disconnect.
Verify reconnecting player joins the new tournament.

10.6 Reconnect With Different Network
Scenario: Player disconnects on WiFi, reconnects on
mobile data with a different IP.
Design Decision: Game recognizes the same player
by account ID (not IP). Player is treated as the same
person. State is restored.
Test: Disconnect on WiFi. Reconnect on cellular.
Verify game recognizes the same account.

10.7 Rapid Disconnect/Reconnect (0.5
Seconds)

Scenario: Network blip. Player disconnects for 0.5
seconds.
Design Decision: Brief disconnects are treated as
network lag recovery. Player is not ejected. The game
pauses for 0.5 seconds and resumes. Score is
preserved.
Test: Simulate a 0.5s network interruption. Verify
player stays in race and score is intact.

10.8 Disconnected Player Ghost State

Scenario: While a player is disconnected, what does
their car do on other players' screens?
Design Decision: Disconnected player's car freezes in
place. It becomes a static obstacle. Other players see
a "disconnected" indicator or greyed-out car.
Test: Disconnect a player. Verify their car is frozen for
other players and marked as disconnected.
10.9 Reconnect Mid-Grace

Scenario: Player disconnects at 2:00. Race ends at
4:12 (grace period at 4:00-4:12). Player reconnects at
4:05 (during grace).
Design Decision: Player can rejoin during grace. They
enter at time 4:05 and have 7 seconds left to score.
Their prior score is preserved.
Test: Disconnect at 2:00, reconnect at 4:05. Verify
score is kept and they can score during remaining
grace.

10.10 Reconnect Window

Scenario: How long can a player be disconnected
before they're considered permanently dropped (and
kicked from the tournament)?
Design Decision: No hard timeout. A player can
disconnect, come back hours later, and rejoin an
active tournament. No penalty.
Test: Disconnect for 10 minutes. Verify account is still
active when you try to reconnect.

## PART 11 — SIMULTANEOUS COMPLETION Edge Cases

11.1 Four-Way Exact Finish Tie
Scenario: All four players cross the finish line at the
exact same millisecond.
Design Decision: Server timestamp orders them. First
to send "finish" message is 1st. Subsequent
milliseconds are 2nd, 3rd, 4th.
Test: Four players race to finish. If they cross
simultaneously, verify server orders them by message
timestamp.

11.2 Coin Grab Tie

Scenario: All four players grab the same coin
simultaneously.
Design Decision: Server processes one at a time
(nanosecond precision). One player gets the coin.
Others get nothing.
Test: Four players converge on one coin. Verify only
one gets the grab.

11.3 Checkpoint Hit Tie

Scenario: All four players hit a checkpoint at the exact
same frame.
Design Decision: All four get the points. Checkpoint is
not a single-grab resource like a coin. Multiple players
can hit it simultaneously and all score.
Test: Four players hit a checkpoint together. Verify all
four get checkpoint points.

11.4 Collision Simultaneous Tie
Scenario: Two players are moving toward each other
and collide at the exact same moment (both claim
they hit the other first).
Design Decision: Server sees both collisions as
simultaneous. Both players are knocked back equally
and symmetrically. Neither "won" the collision.
Test: Two players accelerate head-on. Verify both
bounce back equally if they hit exactly simultaneously.

## PART 12 — SPECIAL STATE EDGE Cases

12.1 Scoring While in Rescue

Scenario: A player is in rescue state (being re-placed)
for 2 seconds. Can they score during this time?
Design Decision: No. Rescue is "invulnerable" but also
"inactive." Player cannot score or be scored against
during rescue. After 2 seconds, player is active again.
Test: Grab a coin during rescue animation. Verify it
doesn't count. Grab a coin 0.1s after rescue ends.
Verify it counts.

12.2 Spectating (Non-Participating Player)

Scenario: Can a player spectate a race without
participating?
Design Decision: Yes. A spectator joins as a "viewer."
They see the race, see the leaderboard, but don't
score or affect the game. They can chat.
Test: Join a race as a spectator. Verify you can view
but not interact mechanically.

12.3 Observer Mode During Tournament

Scenario: A player wants to watch a tournament
they're not in. Possible?
Design Decision: Yes. Spectator mode allows
observation of any active race or tournament.
Test: Start a tournament. Invite a non-participant as
spectator. Verify they can watch.

12.4 Player Voluntary Quit

Scenario: A player quits a race mid-race. Their car
disappears or becomes a ghost?
Design Decision: Quitting a race voids that race for
the player. Their car disappears immediately. Other
players are unaffected.
Test: Quit a race mid-play. Verify your car vanishes
and you're sent to menu. Others continue normally.

12.5 Tournament Mid-Play Car Change

Scenario: Between races 1 and 2 of a tournament, can
a player change their car?
Design Decision: Yes. Between races, players can
change cars, settings, etc. Once race countdown
starts, car is locked in.
Test: Complete race 1. Before race 2 starts, change
car. Race 2 begins with new car.

12.6 Pause During Race

Scenario: Can a player pause a multiplayer race?
Design Decision: No pause. Multiplayer races are real-
time and continuous. No pausing allowed.
Test: Attempt to pause during multiplayer race. Verify
pause is blocked.

12.7 Chat During Race

Scenario: Can players chat while racing?
Design Decision: Yes. A chat panel is available on the
side of the screen. Chat is optional and doesn't pause
the race.
Test: Race and chat simultaneously. Verify chat
appears in a side panel without blocking gameplay.

12.8 Player AFK (Away From Keyboard)

Scenario: A player's car sits idle in the race. Are they
kicked after a timeout?
Design Decision: No auto-kick. A player can sit idle for
the entire race. Their car remains in place. No points
scored.
Test: Start a race and don't move. Verify you remain in
the race even if idle for the full duration.

12.9 Network Lag (Assuming Perfect Server)
Scenario: This document assumes perfect server
conditions. If a player experiences personal lag (their
device is slow), what happens?
Design Decision: Out of scope for this document. This
document assumes all network is perfect. Local
device lag is not addressed.
Test: N/A for this edge case document.

## PART 13 — DESIGN DECISIONS & Test Validation

For each edge case above, the Design Decision is the
rule. The Test is how to verify the rule works.

Design Decision Summary (Quick Reference)

```text
  Category         Core Rule

```
                   Integer values only; no rounding; no
```text
  Points           negatives; no caps. Banked
```
                   immediately.

                   Races won → fastest lap →
  Tiebreakers
                   account age → co-champions

                   All collisions equal; knockback
```text
  Collision        effect; points banked before
```
                   knockback
 Category       Core Rule

                Ring distribution; always forward-
```text
 Spawn          facing; safe during rescue; clear
```
                zone

                One at a time; drops on hit; carries
 Flag
                until banked; no timeout

                In-order mandatory in Checkpoint
```text
 Checkpoint     mode; optional in other modes; no
```
                repeats

                No timeout; respawn same
 Coins
                location; first-grab wins; no caps

                12 seconds; hard cutoff; server
 Grace Period
                timestamp decides

                Real-time; top 100; public; ranked
 Leaderboard
                by total points

                Preserved score; can rejoin; host
 Disconnect
                disconnect = all kicked

                Server timestamp decides (except
```text
 Simultaneous   checkpoints & coins, which allow
```
                multiples)

Test Execution Matrix
                                  Expected
Edge Case      How to Test
                                  Outcome

Points         Accumulate odd     All integers, no
rounding       values             decimals

                                  Checkpoint
Collision at   Collide at
                                  counts, then
checkpoint     checkpoint entry
                                  knockback

Flag during    Carry flag,        Flag drops at
rescue         trigger rescue     old location

Coin at                           First counts,
               Grab at 11.9s,
grace                             second
               12.1s
boundary                          doesn't

                                  Server orders
Four-way       All cross
                                  1st, 2nd, 3rd,
finish tie     simultaneously
                                  4th

Host           Host leaves mid-   All players
disconnect     race               ejected

Checkpoint                        None count;
               Hit 3, 2, 1
out of order                      must restart

Rapid coin     Grab 10 coins in   All register; no
grabs          2 seconds          rate limit

Spectator                         Watch without
               Join as observer
mode                              scoring
                                       Expected
```text
  Edge Case       How to Test
```
                                       Outcome

                                       Score
```text
  Reconnect       Disconnect,
```
                                       preserved; 7s
```text
  mid-grace       rejoin at 4:05
```
                                       left to score

## Appendix — Open Design Questions

These are decisions that were identified but not yet
locked. They should be resolved before development.

Q1: Should Collisions Damage Cars?

Current: No damage. Knockback only.
Alternative: Collision causes a "damage" debuff (5%
speed reduction for 5 seconds).
Decision needed: Adds complexity or adds depth?

Q2: Should There Be a Mercy Rule?

Current: No mercy. Games play to completion.
Alternative: If one player is 500+ points ahead with
one race left, end the tournament early.
Decision needed: Competitive fairness or remove
excitement?
Q3: Should Late Joiners Get Catchup Bonus?

Current: No bonus. Raw points only.
Alternative: Joining at race 3 gives a +50 point
handicap.
Decision needed: Accessibility or fairness?

Q4: Should Coins Respawn Immediately or
With Delay?

Current: Immediate respawn.
Alternative: 5-second delay before respawn.
Decision needed: More strategic or more frustrating?

Q5: Should AFK Players Be Kicked?

Current: No kick. They can sit idle forever.
Alternative: Idle 5 minutes → auto-kick.
Decision needed: Prevents griefing or removes
flexibility?

End of Multiplayer Edge Cases & Scenarios Document
v1.0

