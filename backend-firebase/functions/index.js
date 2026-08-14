// RaceQuest — Firebase Cloud Functions
// Deploy: cd backend-firebase && firebase deploy --only functions

const { onCall, HttpsError } = require("firebase-functions/v2/https");
const { initializeApp }      = require("firebase-admin/app");
const { getFirestore }       = require("firebase-admin/firestore");

initializeApp();
const db = getFirestore();

// Minimum plausible lap time per track (seconds). Any faster = impossible → reject.
const MIN_LAP = {
  Race_SunsetLoop:        30,
  Race_StaticAlley:       30,
  Race_VulturePass:       30,
  Race_DriftwoodBay:      30,
  Race_TropicanaDownhill: 30,
  default:                30,
};

/**
 * onRaceResult — called by BackendService.SubmitRaceResultAsync
 *
 * Input  { uid, trackName, lapTime, opponentElo, playerWon, kRaces }
 * Output { newElo, eloChange }
 *
 * Responsibilities:
 *  1. Verify caller is authenticated.
 *  2. Anti-cheat: reject implausible lap times.
 *  3. Load current Elo from Firestore.
 *  4. Compute new Elo (K=40 for first 20 races, K=16 after).
 *  5. Persist updated Elo + race count.
 *  6. Update per-track leaderboard if new personal best.
 */
exports.onRaceResult = onCall(async (request) => {
  // 1. Auth check
  if (!request.auth) {
    throw new HttpsError("unauthenticated", "Must be signed in.");
  }
  const callerUid = request.auth.uid;

  const { trackName, lapTime, opponentElo, playerWon, kRaces } = request.data;

  // 2. Input validation
  if (typeof lapTime !== "number" || typeof opponentElo !== "number") {
    throw new HttpsError("invalid-argument", "lapTime and opponentElo must be numbers.");
  }
  const minTime = MIN_LAP[trackName] ?? MIN_LAP.default;
  if (lapTime < minTime) {
    throw new HttpsError("invalid-argument",
      `Lap time ${lapTime}s is below minimum ${minTime}s for ${trackName}.`);
  }

  // 3. Load player Elo
  const playerRef  = db.collection("players").doc(callerUid);
  const playerSnap = await playerRef.get();
  const currentElo = playerSnap.exists ? (playerSnap.data().elo ?? 1200) : 1200;
  const totalRaces = playerSnap.exists ? (playerSnap.data().races ?? 0)  : 0;

  // 4. Elo update (Glicko-lite: K-factor only, no RD yet)
  const K        = (kRaces ?? 0) < 20 ? 40 : 16;
  const expected = 1 / (1 + Math.pow(10, (opponentElo - currentElo) / 400));
  const actual   = playerWon ? 1 : 0;
  const eloChange = Math.round(K * (actual - expected));
  const newElo    = Math.max(800, currentElo + eloChange); // floor: Bronze floor

  // 5. Persist
  await playerRef.set(
    { elo: newElo, races: totalRaces + 1, lastActive: new Date() },
    { merge: true }
  );

  // 6. Leaderboard
  const lbRef  = db.collection("leaderboards").doc(trackName)
                   .collection("entries").doc(callerUid);
  const lbSnap = await lbRef.get();
  if (!lbSnap.exists || lapTime < lbSnap.data().lapTime) {
    await lbRef.set({ uid: callerUid, lapTime, elo: newElo, achievedAt: new Date() });
  }

  return { newElo, eloChange };
});
